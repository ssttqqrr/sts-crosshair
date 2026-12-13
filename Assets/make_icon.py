"""Generate Assets/icon.ico (+ preview icon.png) matching the STS logo:
light-gradient rounded square with bold black 'STS' lettering."""
import os
from PIL import Image, ImageDraw, ImageFont

S = 1024
OUT_DIR = os.path.dirname(os.path.abspath(__file__))

# --- vertical gradient clipped to a rounded square ---
gradient = Image.new("RGB", (S, S))
gd = ImageDraw.Draw(gradient)
top = (250, 250, 250)
bottom = (216, 216, 218)
for y in range(S):
    t = y / (S - 1)
    gd.line([(0, y), (S, y)], fill=tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)))

mask = Image.new("L", (S, S), 0)
md = ImageDraw.Draw(mask)
inset = 10
radius = 235
md.rounded_rectangle([inset, inset, S - inset, S - inset], radius=radius, fill=255)

icon = Image.new("RGBA", (S, S), (0, 0, 0, 0))
icon.paste(gradient, (0, 0), mask)

overlay = ImageDraw.Draw(icon)
overlay.rounded_rectangle(
    [inset + 2, inset + 2, S - inset - 2, S - inset - 2],
    radius=radius - 2, outline=(0, 0, 0, 46), width=4,
)

# --- 'STS' lettering ---
FONT_CANDIDATES = [
    r"C:\Windows\Fonts\ariblk.ttf",    # Arial Black
    r"C:\Windows\Fonts\arialbd.ttf",   # Arial Bold
    r"C:\Windows\Fonts\segoeuib.ttf",  # Segoe UI Bold
]

def load_font(target_width=690):
    for path in FONT_CANDIDATES:
        if os.path.exists(path):
            for size in range(420, 80, -4):
                font = ImageFont.truetype(path, size)
                box = ImageDraw.Draw(Image.new("RGBA", (8, 8))).textbbox((0, 0), "STS", font=font)
                if box[2] - box[0] <= target_width:
                    return font, box
    return ImageFont.load_default(), (0, 0, 300, 80)

font, box = load_font()
text_layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
td = ImageDraw.Draw(text_layer)
tw, th = box[2] - box[0], box[3] - box[1]
x = (S - tw) / 2 - box[0]
y = (S - th) / 2 - box[1]
td.text((x, y), "STS", font=font, fill=(0, 0, 0, 255))

# Slight horizontal stretch to match the wide letterforms in the logo.
stretch = 1.16
w2 = int(S * stretch)
stretched = text_layer.resize((w2, S), Image.LANCZOS)
left = (w2 - S) // 2
text_layer = stretched.crop((left, 0, left + S, S))

icon.alpha_composite(text_layer)

icon_path = os.path.join(OUT_DIR, "icon.ico")
icon.save(
    icon_path,
    format="ICO",
    sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)],
)
preview = icon.resize((512, 512), Image.LANCZOS)
preview_path = os.path.join(OUT_DIR, "icon.png")
preview.save(preview_path)
print("wrote", icon_path)
print("wrote", preview_path)
