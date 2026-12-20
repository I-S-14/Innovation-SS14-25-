# SPDX-License-Identifier: AGPL-3.0-or-later
"""Assemble the department reference sheet from unmodified game sprite frames.

Run from any directory: python Tools/_IS14/Art/build_department_design_doc.py
Requires Pillow. Sprite paths, captions and palette values live beside the output.
"""

import hashlib
import json
from pathlib import Path

from PIL import Image, ImageColor, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[3]
DOC = ROOT / "Docs/_IS14/departments-design-2026-12-20"
TEXTURES = ROOT / "Resources/Textures"
FONT = ROOT / "Resources/Fonts/_CorvaxGoob/Grand9KCyrillic/Grand9KPixelCyrillic.ttf"
WIDTH, HEIGHT = 2400, 3280
MARGIN, GAP = 64, 32
CARD_WIDTH, CARD_HEIGHT, ROW_GAP = 1120, 548, 24
INK, MUTED = "#1D2938", "#566477"


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def wrap(draw, text, font, width):
    """Wrap captions without cropping even when an individual word is too long."""
    lines, line = [], ""
    for word in text.split():
        candidate = f"{line} {word}".strip()
        if draw.textlength(candidate, font=font) <= width:
            line = candidate
            continue
        if line:
            lines.append(line)
        line = ""
        for character in word:
            if line and draw.textlength(line + character, font=font) > width:
                lines.append(line)
                line = ""
            line += character
    if line:
        lines.append(line)
    return lines


def caption(draw, text, center, y, font, width):
    lines = wrap(draw, text, font, width)
    if len(lines) > 3:
        raise ValueError(f"Caption needs more than three lines: {text}")
    for index, line in enumerate(lines):
        x = int(center - draw.textlength(line, font=font) / 2)
        draw.text((x, y + index * 28), line, font=font, fill=INK, anchor="lt")


def load_sprite(entry):
    path = (TEXTURES / entry["texture"]).resolve()
    if not path.is_relative_to(TEXTURES.resolve()):
        raise ValueError(f"Sprite is outside Resources/Textures: {path}")
    meta_path = path.parent / "meta.json"
    meta = read_json(meta_path)
    if not any(state["name"] == path.stem for state in meta["states"]):
        raise ValueError(f"Missing RSI state: {path}")
    width, height = int(meta["size"]["x"]), int(meta["size"]["y"])
    with Image.open(path) as source:
        if source.width < width or source.height < height:
            raise ValueError(f"Invalid frame dimensions: {path}")
        frame = source.convert("RGBA").crop((0, 0, width, height))
    bounds = frame.getchannel("A").getbbox()
    if bounds is None:
        raise ValueError(f"Empty sprite frame: {path}")
    frame = frame.crop(bounds)
    attribution = {
        "texture": path.relative_to(ROOT).as_posix(),
        "metadata": meta_path.relative_to(ROOT).as_posix(),
        "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
        "frame": 0,
        "license": meta.get("license"),
        "copyright": meta.get("copyright"),
    }
    return frame, attribution


def main():
    palette = read_json(DOC / "palette.json")
    references = read_json(DOC / "sprites.json")
    if len(palette["departments"]) != 10 or len(references["departments"]) != 10:
        raise ValueError("The design document must contain ten departments")
    fonts = {size: ImageFont.truetype(str(FONT), size) for size in [20, 22, 24, 30, 34, 38, 72]}
    canvas = Image.new("RGBA", (WIDTH, HEIGHT), "#E9EDF2")
    draw = ImageDraw.Draw(canvas)
    draw.fontmode = "1"
    for x in range(0, WIDTH, 32):
        draw.line((x, 0, x, HEIGHT), fill="#E1E6ED")
    for y in range(0, HEIGHT, 32):
        draw.line((0, y, WIDTH, y), fill="#E1E6ED")
    draw.text((MARGIN, 32), "INNOVATION STATION / ДИЗАЙН-ДОКУМЕНТ", font=fonts[24], fill=INK, anchor="lt")
    draw.text((MARGIN, 80), "ЦВЕТА ОТДЕЛОВ", font=fonts[72], fill=INK, anchor="lt")
    draw.text((MARGIN, 174), "Игровые спрайты одежды и предметов. Эталонные палитры отделов.",
              font=fonts[24], fill=MUTED, anchor="lt")
    attributions, checks = [], []
    for index, (department, examples) in enumerate(zip(palette["departments"], references["departments"])):
        if department["name"] != examples["name"]:
            raise ValueError("Palette and sprite department names do not match")
        if len(examples["clothing"]) != 2 or len(examples["items"]) != 3:
            raise ValueError("Each department must show two clothing and three equipment references")
        x = MARGIN + index % 2 * (CARD_WIDTH + GAP)
        y = 228 + index // 2 * (CARD_HEIGHT + ROW_GAP)
        draw.rectangle((x, y, x + CARD_WIDTH, y + CARD_HEIGHT), fill="#F8FAFC", outline="#BBC5D2", width=2)
        draw.rectangle((x + 2, y + 2, x + CARD_WIDTH - 2, y + 86), fill=department["primary"])
        heading_font = fonts[38]
        if draw.textlength(department["name"], font=heading_font) > CARD_WIDTH - 48:
            heading_font = fonts[30]
        draw.text((x + 24, y + 22), department["name"], font=heading_font,
                  fill=department["accent"], anchor="lt")
        for offset, key, label in [(24, "primary", "ОСНОВА"), (404, "accent", "АКЦЕНТ")]:
            color = department[key]
            sx, sy = x + offset, y + 112
            draw.rectangle((sx, sy, sx + 92, sy + 68), fill=color, outline="#8390A1", width=2)
            draw.text((sx + 112, sy + 2), label, font=fonts[20], fill=MUTED, anchor="lt")
            draw.text((sx + 112, sy + 31), color, font=fonts[34], fill=INK, anchor="lt")
            checks.append(((sx + 46, sy + 34), ImageColor.getrgb(color) + (255,)))
        draw.text((x + CARD_WIDTH - 140, y + 132), f"{index + 1:02d} / 10", font=fonts[24],
                  fill=MUTED, anchor="lt")
        draw.line((x + 24, y + 197, x + CARD_WIDTH - 24, y + 197), fill="#D7DFE8", width=2)
        slot = (CARD_WIDTH - 48) / 5
        separator = int(x + 24 + 2 * slot)
        draw.text((x + 24, y + 213), "ОДЕЖДА", font=fonts[20], fill=MUTED, anchor="lt")
        draw.text((separator + 24, y + 213), "ПРЕДМЕТЫ", font=fonts[20], fill=MUTED, anchor="lt")
        draw.line((separator, y + 211, separator, y + CARD_HEIGHT - 24), fill="#D7DFE8", width=2)
        for position, entry in enumerate(examples["clothing"] + examples["items"]):
            frame, attribution = load_sprite(entry)
            scale = min(8, 180 // frame.width, 180 // frame.height)
            if scale < 1:
                raise ValueError(f"Sprite does not fit at integer scale: {entry['texture']}")
            enlarged = frame.resize((frame.width * scale, frame.height * scale), Image.Resampling.NEAREST)
            center = x + 24 + (position + 0.5) * slot
            canvas.alpha_composite(enlarged, (int(center - enlarged.width / 2), int(y + 340 - enlarged.height / 2)))
            caption(draw, entry["label"], center, y + 450, fonts[22], slot - 28)
            attributions.append({"department": department["name"], "label": entry["label"],
                                 "scale": scale, **attribution})
    footer = 3110
    draw.line((MARGIN, footer, WIDTH - MARGIN, footer), fill="#ABB8C8", width=2)
    lines = [
        "Исходные цвета игровых спрайтов. Увеличение целочисленное, NEAREST.",
        "Точные HEX приведены в образцах. Источники и подписи: sprites.json.",
        "Шрифт: Grand9K Pixel Cyrillic / Grand Chaos, Zagovori / CC-BY-SA-3.0.",
        "Атрибуции спрайтов: source-attributions.json и исходные RSI meta.json.",
    ]
    for index, line in enumerate(lines):
        draw.text((MARGIN, footer + 22 + index * 32), line, font=fonts[20], fill=MUTED, anchor="lt")
    for point, expected in checks:
        if canvas.getpixel(point) != expected:
            raise ValueError(f"Palette swatch does not match its HEX at {point}")
    canvas.convert("RGB").save(DOC / "department-colors.png", optimize=True)
    credits = {
        "rendering": "Original RSI frame RGBA, transparent margins cropped, integer NEAREST scaling; no recolouring.",
        "font": {"file": FONT.relative_to(ROOT).as_posix(),
                 "attributions": FONT.with_name("attributions.yml").relative_to(ROOT).as_posix()},
        "sprites": attributions,
    }
    (DOC / "source-attributions.json").write_text(
        json.dumps(credits, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"Saved {DOC / 'department-colors.png'} ({WIDTH}x{HEIGHT})")
    print(f"Verified {len(checks)} exact HEX swatches; placed {len(attributions)} original game sprite frames")


if __name__ == "__main__":
    main()
