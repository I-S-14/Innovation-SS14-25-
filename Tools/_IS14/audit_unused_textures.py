#!/usr/bin/env python3
# SPDX-License-Identifier: AGPL-3.0-or-later
"""Conservative static texture-reference audit. Never deletes or changes assets."""

from __future__ import annotations

import argparse
import bisect
import collections
import csv
import datetime
import json
import re
import subprocess
from pathlib import Path


IMAGE_EXTENSIONS = {".png", ".svg", ".webp", ".jpg", ".jpeg", ".bmp", ".tga", ".dds", ".ico", ".ktx", ".ktx2"}
TEXT_EXTENSIONS = {
    ".cs", ".xaml", ".yml", ".yaml", ".json", ".xml", ".ftl", ".swsl", ".glsl",
    ".toml", ".cfg", ".config", ".txt", ".md", ".rst", ".html", ".css", ".js",
    ".ts", ".py", ".ps1", ".sh", ".bat", ".props", ".targets", ".csproj", ".resx",
    ".rc", ".rc2", ".desktop", ".plist", ".manifest", ".svg", ".ini", ".nix",
    ".lua", ".less", ".razor", ".h", ".c", ".cpp", ".rs", ".go", ".adoc",
}
ASSET_TOKEN = re.compile(
    r"(?<![A-Za-z0-9_./{}$()@:+*,?=\\-])"
    r"[A-Za-z0-9_./{}$()@:+*,?=\\-]+\.(?:rsi|png|svg|webp|jpe?g|bmp|tga|dds|ico|ktx2?)(?![\w.])", re.I
)
# Some production filenames contain spaces or apostrophes (lobby art, MisandryBox).
PATH_WITH_SPACES = re.compile(
    r'(?<![A-Za-z0-9_./\\-])(?:/?[A-Za-z0-9_.-]+[/\\])+[^\r\n"<>]*?'
    r'\.(?:rsi|png|svg|webp|jpe?g|bmp|tga|dds|ico|ktx2?)(?![\w.])', re.I
)
STRING = re.compile(r'@?"((?:\\.|[^"\\])*)"')
ASSIGNMENT = re.compile(r'\b(\w+)\s*=\s*([^;\r\n]+)')
INTERPOLATION = re.compile(r'\{[^{}]*\}')


def git_files(root: Path) -> set[Path]:
    result = subprocess.check_output(
        ["git", "-C", str(root), "ls-files", "-z", "--cached", "--others", "--exclude-standard"]
    )
    return {root / name.decode("utf-8") for name in result.split(b"\0") if name}


def normalize(value: str) -> str:
    value = value.replace("\\\\", "/").replace("\\", "/").strip().lstrip("/")
    for prefix in ("Resources/Textures/", "Textures/"):
        if value.startswith(prefix):
            return value[len(prefix):]
    return value


def evaluate(expression: str, constants: dict[str, str]) -> str | None:
    expression = expression.strip()
    wrapper = re.fullmatch(r'new\s*(?:ResPath\s*)?\((.*)\)', expression)
    if wrapper:
        expression = wrapper.group(1).strip()
    pieces = re.split(r'\s*\+\s*(?=(?:[^"]*"[^"]*")*[^"]*$)', expression)
    values = []
    for piece in pieces:
        literal = re.fullmatch(r'@?"((?:\\.|[^"\\])*)"', piece.strip())
        if literal:
            values.append(literal.group(1))
        elif piece.strip() in constants:
            values.append(constants[piece.strip()])
        else:
            return None
    return "".join(values)


def write_csv(path: Path, rows: list[dict], columns: list[str]) -> None:
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=columns, lineterminator="\n")
        writer.writeheader()
        writer.writerows({key: row.get(key, "") for key in columns} for row in rows)


def audit(root: Path, output: Path) -> dict:
    textures = root / "Resources/Textures"
    files = sorted(path for path in textures.rglob("*") if path.is_file())
    rsi_dirs = sorted(path for path in textures.rglob("*.rsi") if path.is_dir())
    assets: dict[str, dict] = {}
    members: dict[str, list[Path]] = collections.defaultdict(list)
    for path in files:
        relative = path.relative_to(textures).as_posix()
        match = re.match(r'^(.*?\.rsi)(?:/|$)', relative)
        if match:
            key = match.group(1)
            members[key].append(path)
        elif path.suffix.lower() in IMAGE_EXTENSIONS:
            assets[relative] = {"kind": "image", "files": [path]}
    for directory in rsi_dirs:
        key = directory.relative_to(textures).as_posix()
        if not any(part.endswith(".rsi") for part in directory.relative_to(textures).parts[:-1]):
            assets[key] = {"kind": "rsi", "files": members[key]}

    suffixes: dict[str, set[str]] = collections.defaultdict(set)
    lowercase: dict[str, set[str]] = collections.defaultdict(set)
    for key in assets:
        parts = key.split("/")
        for index in range(len(parts)):
            suffixes["/".join(parts[index:])].add(key)
        lowercase[key.lower()].add(key)

    # Evidence priority: exact path > resolved concatenation > uncertain fragment/dynamic path.
    evidence: dict[str, dict[str, set[str]]] = collections.defaultdict(lambda: collections.defaultdict(set))
    dynamic_rules: dict[tuple[str, str], set[str]] = collections.defaultdict(set)
    unresolved_tokens: collections.Counter[str] = collections.Counter()
    extension_counts = collections.Counter(path.suffix.lower() or "(none)" for path in files)

    def reference(value: str, where: str, category: str) -> None:
        value = normalize(value)
        match = re.match(r'^(.*?\.rsi)(?:/|$)', value)
        if match:
            value = match.group(1)
        if value in assets:
            evidence[value][category].add(where)
        elif value.lower() in lowercase:
            for key in lowercase[value.lower()]:
                evidence[key]["case_mismatch"].add(where)
        elif value in suffixes:
            # A relative fragment may be joined to a directory at runtime.
            for key in suffixes[value]:
                evidence[key]["possible_fragment"].add(where)
        else:
            unresolved_tokens[value] += 1

    sources = git_files(root)
    engine = root / "RobustToolbox"
    if (engine / ".git").exists():
        sources |= git_files(engine)
    scanned_count = scanned_bytes = 0
    skipped = []
    for path in sorted(sources):
        if not path.is_file() or path.suffix.lower() not in TEXT_EXTENSIONS:
            continue
        relative = path.relative_to(root).as_posix()
        if (path.resolve() == Path(__file__).resolve() or path.is_relative_to(output)
                or path.is_relative_to(textures)
                or relative.startswith(("TestResults/", "Reports/", "Content.Docfx/api/"))
                or Path(relative).name.startswith("upstream-")):
            continue
        try:
            raw = path.read_bytes()
            if b"\0" in raw[:4096]:
                continue
            text = raw.decode("utf-8-sig")
        except (UnicodeError, OSError) as error:
            skipped.append({"path": relative, "reason": str(error)})
            continue
        scanned_count += 1
        scanned_bytes += len(raw)
        line_ends = [match.start() for match in re.finditer("\n", text)]

        def location(offset: int) -> str:
            return f"{relative}:{bisect.bisect_left(line_ends, offset) + 1}"

        is_auxiliary = (relative.startswith(("Docs/", "Tools/", "Schemas/", ".github/", "Content.Docfx/"))
                        or path.suffix.lower() in {".md", ".rst"}
                        or "Test" in relative.split("/")[0])
        for match in ASSET_TOKEN.finditer(text):
            reference(match.group(), location(match.start()), "auxiliary" if is_auxiliary else "literal")
        for match in PATH_WITH_SPACES.finditer(text):
            reference(match.group(), location(match.start()), "auxiliary" if is_auxiliary else "literal")

        # The window icon set is a directory: Clyde loads every image in it.
        for match in re.finditer(r'(?m)^\s*windowIconSet:\s*[\'"]?([^\s\'"#]+)', text):
            prefix = normalize(match.group(1)).rstrip("/") + "/"
            for key in assets:
                if key.startswith(prefix):
                    evidence[key]["resolved"].add(location(match.start()))

        if path.suffix.lower() != ".cs":
            continue
        constants = {"SpriteSpecifierSerializer.TextureRoot": "/Textures/"}
        assignments = list(ASSIGNMENT.finditer(text))
        for _ in range(5):
            changed = False
            for match in assignments:
                result = evaluate(match.group(2), constants)
                if result is not None and constants.get(match.group(1)) != result:
                    constants[match.group(1)] = result
                    changed = True
            if not changed:
                break
        expression_pattern = re.compile(r'(?:@?"(?:\\.|[^"\\])*"|\b\w+(?:\.\w+)*)'
                                        r'(?:\s*\+\s*(?:@?"(?:\\.|[^"\\])*"|\b\w+(?:\.\w+)*))+')
        for match in expression_pattern.finditer(text):
            result = evaluate(match.group(), constants)
            if result:
                for token in ASSET_TOKEN.finditer(result):
                    reference(token.group(), location(match.start()), "auxiliary" if is_auxiliary else "resolved")

        # Preserve uncertainty for runtime interpolation and directory + filename loaders.
        # Global cache preloading / credits enumeration is not a gameplay reference to every asset.
        if relative.endswith(("ResourceCache.Preload.cs", "CreditsWindow.xaml.cs")):
            continue
        for match in STRING.finditer(text):
            value = normalize(match.group(1))
            if "\n" in value or "\r" in value:
                continue
            where = location(match.start())
            if "{" in value and "/" in value:
                pattern = INTERPOLATION.sub("*", value)
                if len(pattern.split("/")) >= 3 and not pattern.startswith("*"):
                    dynamic_rules[("interpolation", pattern)].add(where)
            elif value.endswith("/") and len(value.strip("/").split("/")) >= 2:
                if any(key.startswith(value) for key in assets):
                    dynamic_rules[("directory", value + "*")].add(where)

    # UITheme appends .png and resolves relative keys within each configured theme.
    for path in sorted(p for p in sources if p.is_file() and p.suffix.lower() in {".yml", ".yaml"}
                       and p.is_relative_to(root / "Resources/Prototypes")):
        text = path.read_text(encoding="utf-8-sig")
        for block in re.split(r'(?m)(?=^- type:)', text):
            if not re.match(r'- type:\s*uiTheme\b', block):
                continue
            match = re.search(r'(?m)^\s+path:\s*[\'"]?([^\s\'"#]+)', block)
            if match:
                prefix = normalize(match.group(1)).rstrip("/") + "/"
                dynamic_rules[("ui_theme", prefix + "*")].add(path.relative_to(root).as_posix())

    dynamic_rows = []
    for (kind, pattern), locations in sorted(dynamic_rules.items()):
        regex = re.compile("^" + ".*".join(re.escape(part) for part in pattern.split("*")) + "$")
        matches = [key for key in assets if regex.match(key)]
        if not matches:
            continue
        for key in matches:
            evidence[key]["possible_dynamic"].update(locations)
        dynamic_rows.append({"kind": kind, "pattern": pattern, "matching_assets": len(matches),
                             "sources": " | ".join(sorted(locations))})

    rows = []
    for key, asset in sorted(assets.items()):
        refs = evidence[key]
        if refs.get("literal"):
            status = "referenced_literal"
        elif refs.get("resolved"):
            status = "referenced_resolved"
        elif refs.get("case_mismatch"):
            status = "case_mismatch"
        elif refs.get("possible_dynamic") or refs.get("possible_fragment"):
            status = "possible_dynamic"
        elif refs.get("auxiliary"):
            status = "auxiliary_only"
        else:
            status = "unreferenced"
        state_count = ""
        metadata = textures / key / "meta.json"
        if asset["kind"] == "rsi" and metadata.is_file():
            try:
                state_count = len(json.loads(metadata.read_text(encoding="utf-8-sig")).get("states", []))
            except (ValueError, AttributeError):
                state_count = "invalid_metadata"
        size = sum(p.stat().st_size for p in asset["files"])
        refs_flat = sorted({location for locations in refs.values() for location in locations})
        rows.append({"path": "Resources/Textures/" + key, "kind": asset["kind"], "status": status,
                     "bytes": size, "mib": round(size / 1048576, 6), "file_count": len(asset["files"]),
                     "png_count": sum(p.suffix.lower() == ".png" for p in asset["files"]),
                     "states": state_count, "top_folder": key.split("/")[0],
                     "reference_count": len(refs_flat), "evidence": " | ".join(refs_flat[:5])})

    output.mkdir(parents=True, exist_ok=True)
    columns = ["path", "kind", "status", "bytes", "mib", "file_count", "png_count", "states",
               "top_folder", "reference_count", "evidence"]
    write_csv(output / "all_assets.csv", rows, columns)
    for kind in ("rsi", "image"):
        selected = [row for row in rows if row["kind"] == kind and row["status"] == "unreferenced"]
        write_csv(output / f"unreferenced_{kind}.csv", selected, columns)
    review = [row for row in rows if row["status"] in {"possible_dynamic", "auxiliary_only", "case_mismatch"}]
    write_csv(output / "needs_review.csv", review, columns)
    write_csv(output / "dynamic_rules.csv", dynamic_rows, ["kind", "pattern", "matching_assets", "sources"])
    write_csv(output / "skipped_sources.csv", skipped, ["path", "reason"])
    unused_paths = {row["path"] for row in rows if row["status"] == "unreferenced"}
    member_rows = [{"asset": "Resources/Textures/" + key, "path": p.relative_to(root).as_posix(),
                    "bytes": p.stat().st_size}
                   for key, asset in sorted(assets.items()) if "Resources/Textures/" + key in unused_paths
                   for p in asset["files"]]
    write_csv(output / "unreferenced_files.csv", member_rows, ["asset", "path", "bytes"])
    (output / "unreferenced_paths.txt").write_text(
        "".join(row["path"] + "\n" for row in rows if row["status"] == "unreferenced"), encoding="utf-8")
    folder_rows = []
    for folder in sorted({row["top_folder"] for row in rows}):
        selected = [row for row in rows if row["top_folder"] == folder]
        unused = [row for row in selected if row["status"] == "unreferenced"]
        folder_rows.append({"folder": folder, "total_assets": len(selected),
                            "unreferenced_rsi": sum(row["kind"] == "rsi" for row in unused),
                            "unreferenced_images": sum(row["kind"] == "image" for row in unused),
                            "unreferenced_rsi_bytes": sum(row["bytes"] for row in unused if row["kind"] == "rsi"),
                            "unreferenced_bytes": sum(row["bytes"] for row in unused)})
    folder_rows.sort(key=lambda row: row["unreferenced_bytes"], reverse=True)
    write_csv(output / "by_folder.csv", folder_rows,
              ["folder", "total_assets", "unreferenced_rsi", "unreferenced_images",
               "unreferenced_rsi_bytes", "unreferenced_bytes"])
    totals = {}
    for kind in ("rsi", "image"):
        selected = [row for row in rows if row["kind"] == kind]
        totals[kind] = {"count": len(selected), "bytes": sum(row["bytes"] for row in selected), "statuses": {}}
        for status in sorted({row["status"] for row in selected}):
            subset = [row for row in selected if row["status"] == status]
            totals[kind]["statuses"][status] = {"count": len(subset), "bytes": sum(row["bytes"] for row in subset)}
    summary = {"created_utc": datetime.datetime.now(datetime.timezone.utc).isoformat(),
               "git_head": subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root, text=True).strip(),
               "source_files_scanned": scanned_count, "source_bytes_scanned": scanned_bytes,
               "skipped_sources": len(skipped), "texture_files": len(files),
               "texture_bytes": sum(p.stat().st_size for p in files),
               "texture_extensions": dict(extension_counts), "totals": totals}
    (output / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return summary


def write_report(summary: dict, output: Path) -> None:
    def size(value: int) -> str:
        return f"{value:,} байт ({value / 1048576:.2f} МиБ)"

    totals = summary["totals"]
    lines = [
        "Аудит ссылок на Resources/Textures",
        "================================",
        f"Дата UTC: {summary['created_utc']}",
        f"HEAD: {summary['git_head']}",
        "Проверено фактическое рабочее дерево, включая незакоммиченные файлы.",
        "",
        f"Всего файлов в Textures: {summary['texture_files']:,}",
        f"Общий размер Textures: {size(summary['texture_bytes'])}",
        f"Проверено текстовых файлов: {summary['source_files_scanned']:,}",
        f"Объём проверенных исходных данных: {size(summary['source_bytes_scanned'])}",
        f"Не прочитано текстовых файлов: {summary['skipped_sources']}",
        "",
    ]
    for kind, title in (("rsi", "RSI"), ("image", "Самостоятельные изображения вне RSI")):
        item = totals[kind]
        lines += [f"{title}: {item['count']:,}; {size(item['bytes'])}"]
        for status, values in item["statuses"].items():
            lines.append(f"  {status}: {values['count']:,}; {size(values['bytes'])}")
        lines.append("")
    lines += [
        "Как читать результаты",
        "---------------------",
        "unreferenced — не найдены прямые ссылки, разрешённые склейки строк, ссылки по суффиксу,",
        "динамические шаблоны пути и вспомогательные упоминания. Это кандидаты на ручной разбор.",
        "referenced_literal — полный путь найден в игровых ресурсах или исходном коде.",
        "referenced_resolved — путь восстановлен из склейки строк и локальных констант C#.",
        "possible_dynamic — есть совпадение с динамическим шаблоном, каталогом темы UI",
        "или относительным фрагментом пути; исключено из основного списка кандидатов.",
        "auxiliary_only — найдены только упоминания в тестах, документации или инструментах.",
        "case_mismatch — найден путь, отличающийся регистром; требует проверки на Linux.",
        "",
        "Методика и ограничения",
        "---------------------",
        "Проверяются текстовые файлы рабочего дерева, известные Git (tracked и untracked),",
        "включая исходники подмодуля RobustToolbox. Игнорируемые Git файлы не являются источниками.",
        "Исключены сами текстуры и их атрибуции, отчёты этого аудита, временные upstream-отчёты,",
        "TestResults и сгенерированная документация. Метаданные не считаются использованием RSI.",
        "Учитываются ссылки из карт, прототипов, C#/XAML, переводов, конфигурации и документации.",
        "Консервативно учитываются также комментарии и объявления абстрактных прототипов:",
        "это аудит наличия ссылок, а не достижимости всех игровых сущностей.",
        "Предзагрузка всех текстур движком и перечисление авторов не считаются игровым использованием.",
        "Склейки констант разрешаются локально внутри файла; это не полноценный анализ компилятора C#.",
        "Каталог windowIconSet из manifest.yml учитывается как загрузка содержащихся в нём изображений.",
        "Произвольные вычисляемые пути, внешние ресурсы и ввод администратора статически не доказуемы.",
        "Отсутствие ссылок не является гарантией безопасного удаления. Ресурсы не изменялись.",
        "Для используемых RSI не проверяется использование каждого отдельного PNG-состояния.",
        "Размер RSI — сумма размеров всех файлов в каталоге: PNG, meta.json и остальных файлов.",
        "Это размер содержимого на диске без округления до кластеров, не VRAM и не размер архива.",
        "Самостоятельные изображения включают PNG, SVG, WebP и другие графические форматы вне RSI.",
        "Шейдеры SWSL, атрибуции и прочие служебные файлы входят в общий объём Textures,",
        "но не включаются в список графических ресурсов. Полный состав расширений — summary.json.",
        "",
        "Файлы отчёта",
        "------------",
        "unreferenced_rsi.csv — все RSI без найденных ссылок и размер каждого каталога.",
        "unreferenced_image.csv — самостоятельные изображения без найденных ссылок.",
        "unreferenced_paths.txt — общий список путей кандидатов, по одному на строку.",
        "unreferenced_files.csv — все файлы внутри кандидатов RSI и самостоятельные изображения.",
        "needs_review.csv — косвенные/динамические ссылки, вспомогательные упоминания и регистр.",
        "all_assets.csv — полная классификация RSI и самостоятельных изображений.",
        "by_folder.csv — статистика по верхним папкам Textures.",
        "dynamic_rules.csv — шаблоны вычисляемых путей и места их обнаружения.",
        "skipped_sources.csv — ошибки чтения/кодировки исходных файлов, если они есть.",
        "summary.json — машиночитаемые итоговые числа и размер в байтах.",
        "",
        "Повторный запуск из корня репозитория:",
        "python Tools/_IS14/audit_unused_textures.py",
    ]
    (output / "REPORT.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--output", type=Path, default=Path("Reports/texture-audit"))
    args = parser.parse_args()
    root = args.root.resolve()
    output = (root / args.output).resolve()
    summary = audit(root, output)
    write_report(summary, output)
    print(json.dumps(summary, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
