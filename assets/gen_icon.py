# Regenerates assets/rr.ico (the exe + tray icon). Pillow: PIL ImageDraw, master at
# 1024px supersampled, saved at 256/64/48/32/16. Run with any Pillow-capable python.
from PIL import Image, ImageDraw

S = 1024
BG, EDGE, WHITE, GREEN = (24, 26, 32), (46, 50, 60), (242, 244, 247), (74, 222, 128)

img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
d.rounded_rectangle([16, 16, S-16, S-16], radius=200, fill=BG, outline=EDGE, width=10)

cx, cy, r = S//2, S//2 + 66, 320

# crown on top, separated from the case by a clear gap
d.rounded_rectangle([cx-44, cy-r-128, cx+44, cy-r+14], radius=30, fill=WHITE)

# case ring white; green 270-degree sweep from 12 o'clock clockwise to 9
d.ellipse([cx-r, cy-r, cx+r, cy+r], outline=WHITE, width=52)
d.arc([cx-r, cy-r, cx+r, cy+r], start=-90, end=180, fill=GREEN, width=52)

# hand into the remaining white quarter (up-left), white pin
hx, hy = cx - 168, cy - 168
d.line([cx, cy, hx, hy], fill=WHITE, width=44)
d.ellipse([cx-50, cy-50, cx+50, cy+50], fill=BG)
d.ellipse([cx-34, cy-34, cx+34, cy+34], fill=WHITE)

img.save("/home/enigma/robrun-timers/assets/preview.png")
img.save("/home/enigma/robrun-timers/assets/rr.ico",
         sizes=[(256, 256), (64, 64), (48, 48), (32, 32), (16, 16)])
# a 16px preview strip to judge small-size legibility
small = img.resize((256, 256)).resize((16, 16), Image.LANCZOS).resize((128, 128), Image.NEAREST)
small.save("/home/enigma/robrun-timers/assets/preview_16.png")
print("ok")
