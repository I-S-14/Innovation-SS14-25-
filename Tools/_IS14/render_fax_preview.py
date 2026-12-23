#!/usr/bin/env python3
# SPDX-License-Identifier: AGPL-3.0-or-later
"""Render before/after PNG and GIF from actual fax layers and RSI timings (requires Pillow)."""
import argparse
import io
import json
import subprocess
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

RSI = "Resources/Textures/Structures/Machines/fax_machine.rsi"
STATES = [
    ("icon", "Выключен"),
    ("idle", "Включен"),
    ("inserting", "Вставка бумаги"),
    ("printing", "Печать"),
    ("inserting_hamster", "Хомяк"),
    ("inserting_mouse", "Мышь"),
    ("inserting_mothroach", "Моль"),
]


class Rsi:
    def __init__(self, read):
        self.meta = json.loads(read("meta.json"))
        self.images = {s["name"]: Image.open(io.BytesIO(read(s["name"] + ".png"))).convert("RGBA")
                       for s in self.meta["states"]}
        self.states = {s["name"]: s for s in self.meta["states"]}

    def frame(self, state, time):
        delays = self.states[state].get("delays", [[1]])[0]
        time %= sum(delays)
        index = len(delays) - 1
        for i, delay in enumerate(delays):
            if time < delay:
                index = i
                break
            time -= delay
        width, height = self.meta["size"]["x"], self.meta["size"]["y"]
        sheet = self.images[state]
        x, y = index % (sheet.width // width) * width, index // (sheet.width // width) * height
        return sheet.crop((x, y, x + width, y + height))

    def composite(self, state, time):
        result = self.frame("icon", time)
        if state != "icon":
            result.alpha_composite(self.frame("idle", time))
        if state not in ("icon", "idle"):
            result.alpha_composite(self.frame(state, time))
        return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--before", required=True, help="Git revision containing the original sprites")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[2]
    before = Rsi(lambda name: subprocess.check_output(
        ["git", "show", f"{args.before}:{RSI}/{name}"], cwd=root))
    after = Rsi(lambda name: (root / RSI / name).read_bytes())
    font_path = next((p for p in [Path("C:/Windows/Fonts/segoeui.ttf"),
                                 Path("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf")] if p.exists()), None)
    font = ImageFont.truetype(str(font_path), 19) if font_path else ImageFont.load_default()

    def render(time):
        canvas = Image.new("RGB", (580, 1150), "#18212c")
        draw = ImageDraw.Draw(canvas)
        draw.text((24, 14), "Респрайт факса · исходные игровые слои · 4×", font=font, fill="white")
        draw.text((270, 50), "ДО", font=font, fill="#a9b7ca")
        draw.text((450, 50), "ПОСЛЕ", font=font, fill="#ffb880")
        for row, (state, label) in enumerate(STATES):
            top = 85 + row * 146
            draw.text((14, top + 52), label, font=font, fill="white")
            for column, rsi in enumerate((before, after)):
                left = 232 + column * 174
                for y in range(8):
                    for x in range(8):
                        color = "#354151" if (x + y) % 2 else "#2d3745"
                        draw.rectangle((left + x * 16, top + y * 16,
                                        left + x * 16 + 15, top + y * 16 + 15), fill=color)
                sprite = rsi.composite(state, time).resize((128, 128), Image.Resampling.NEAREST)
                canvas.paste(sprite, (left, top), sprite)
        draw.text((24, 1120), "Сравнение спрайтов; не скриншот игрового клиента", font=font, fill="#a9b7ca")
        return canvas

    args.output.mkdir(parents=True, exist_ok=True)
    render(0.8).save(args.output / "fax-before-after.png")
    # 16.8 seconds aligns the 2.4-second idle/insertion and 2.8-second printing cycles.
    frames = [render(i * 0.2).quantize(colors=128) for i in range(84)]
    frames[0].save(args.output / "fax-before-after.gif", save_all=True, append_images=frames[1:],
                   duration=200, loop=0, optimize=False, disposal=2)


if __name__ == "__main__":
    main()
