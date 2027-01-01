"""Draws the app icon: a page whose lines lead to three programs. Run: python tools/make_icon.py"""
from pathlib import Path
from PIL import Image, ImageDraw

S = 1024
img = Image.new("RGBA", (S, S))
d = ImageDraw.Draw(img)
d.rounded_rectangle((32, 32, 992, 992), 210, fill="#4338CA")
d.rounded_rectangle((150, 210, 500, 814), 50, fill="white")
for y, w in ((330, 230), (440, 190), (550, 230), (660, 140)):
    d.rounded_rectangle((210, y, 210 + w, y + 44), 22, fill="#A5B4FC")
for y, color in ((290, "#34D399"), (512, "#FBBF24"), (734, "#FB7185")):
    d.line((500, 512, 610, 512), fill="white", width=40)
    d.line((610, 512, 610, y), fill="white", width=40)
    d.line((590, y, 730, y), fill="white", width=40)
    d.ellipse((700, y - 85, 870, y + 85), fill=color)
out = Path(__file__).parent.parent / "src/EditCustomizer"
img.resize((256, 256), Image.LANCZOS).save(out / "Assets/app.ico", sizes=[(n, n) for n in (16, 20, 24, 32, 48, 64, 128, 256)])
