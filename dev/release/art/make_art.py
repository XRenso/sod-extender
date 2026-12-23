"""Draws the SOD Extender logo (SVG source + PNG) and the GitHub banner (PNG). Usage: py dev/release/art/make_art.py"""
from math import cos, radians, sin
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).parent
NIGHT, BLACK, BONE, RED, OCHRE = "#17150F", "#050504", "#E9E1CF", "#C8281C", "#D79A1E"
NAME, TEXT, INK = "SOD EXTENDER", 30, "#3A352B"
SS = 4  # supersampling


def rect(cx, cy, w, h, angle, colour):
    a = radians(angle)
    pts = [(cx + x * cos(a) - y * sin(a), cy + x * sin(a) + y * cos(a))
           for x, y in ((-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2))]
    return pts, colour


def mark():
    """The mark on a 1024 grid: the black square, and a beam that extends it past its frame."""
    shapes = [(470, 560, 560, 560, -7, BONE), (470, 560, 452, 452, -7, BLACK),
              (668, 356, 640, 74, -45, RED), (842, 560, 96, 96, -45, OCHRE)]
    return [rect(x, y, w, h, a, c) for x, y, w, h, a, c in shapes]


def main():
    size = 1024
    img = Image.new("RGB", (size * SS, size * SS), NIGHT)
    d = ImageDraw.Draw(img)
    svg = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {size} {size}">', f'<rect width="{size}" height="{size}" fill="{NIGHT}"/>']
    for pts, colour in mark():
        d.polygon([(x * SS, y * SS) for x, y in pts], fill=colour)
        svg.append(f'<polygon fill="{colour}" points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in pts)}"/>')
    plain = img.copy()
    # The name sits on the lower edge of the frame, like a caption on a painting.
    font = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", TEXT * SS)
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    widths = [font.getlength(c) for c in NAME]
    gap = (452 * SS - sum(widths)) / (len(NAME) - 1)  # spread over the width of the black square
    x = (470 - 226) * SS
    for c, w in zip(NAME, widths):
        ld.text((x, (560 + 253) * SS), c, font=font, fill=INK, anchor="lm")
        x += w + gap
    layer = layer.rotate(7, resample=Image.BICUBIC, center=(470 * SS, 560 * SS))
    img.paste(layer, (0, 0), layer)
    svg.append(f'<text x="244" y="{560 + 253 + TEXT * 0.36:.0f}" textLength="452" transform="rotate(-7 470 560)" '
               f'font-family="Bahnschrift, DIN, sans-serif" font-size="{TEXT}" fill="{INK}">{NAME}</text>')
    img.resize((size, size), Image.LANCZOS).save(HERE / "logo.png", optimize=True)
    (HERE / "logo.svg").write_text("\n".join(svg + ["</svg>"]) + "\n", encoding="utf-8")
    banner(plain)


def banner(logo):
    """1280x640: README header and the repository's social preview. The logo bleeds into the same dark ground."""
    w, h = 1280, 640
    img = Image.new("RGB", (w * 2, h * 2), NIGHT)
    img.paste(logo.resize((h * 2, h * 2), Image.LANCZOS), (0, 0))
    d = ImageDraw.Draw(img)
    fonts = [ImageFont.truetype(f"C:/Windows/Fonts/{n}", px * 2) for n, px in (("bahnschrift.ttf", 76), ("bahnschrift.ttf", 27))]
    for text, y, font, colour, track in (("SOD EXTENDER", 334, fonts[0], BONE, 4), ("CODE MODS FOR SHADOWS OF DOUBT", 388, fonts[1], "#A79F8D", 3.4)):
        x = 622 * 2
        for c in text:
            d.text((x, y * 2), c, font=font, fill=colour, anchor="ls")
            x += font.getlength(c) + track * 2
    img.resize((w, h), Image.LANCZOS).save(HERE / "banner.png", optimize=True)


main()
