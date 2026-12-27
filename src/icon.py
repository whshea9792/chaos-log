"""chaoslog.ico: the Chaos Sanctuary seal, a glowing pentagram in a gold ring. Drawn big, one picture per icon size."""
import math, os
from PIL import Image, ImageDraw, ImageFilter
S = 1024; C = S / 2; here = os.path.dirname(os.path.abspath(__file__))
def disc(d, r, **k): d.ellipse((C - r, C - r, C + r, C + r), **k)
def art(small):  # small sizes: thicker lines, no fine ring
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    disc(d, 500, fill=(46, 30, 12, 255))
    for i in range(60):  # gold rim, light from above
        t = i / 59; disc(d, 488 - i * (1.5 if small else 1.1), fill=(int(232 - 120 * t), int(190 - 110 * t), int(96 - 66 * t), 255))
    inner = 398 if small else 420
    for i in range(80):  # dark red floor, hotter in the middle
        t = i / 79; disc(d, inner * (1 - t * .98), fill=(int(28 + 92 * t ** 1.6), int(8 + 14 * t), int(8 + 4 * t), 255))
    pts = [(C + (inner - 26) * math.sin(k * 2 * math.pi * 2 / 5), C - (inner - 26) * math.cos(k * 2 * math.pi * 2 / 5)) for k in range(5)]
    def star(w, col):
        l = Image.new('RGBA', (S, S), (0, 0, 0, 0)); q = ImageDraw.Draw(l); q.line(pts + pts[:2], fill=col, width=w, joint='curve')
        if not small: q.ellipse((C - inner + 26, C - inner + 26, C + inner - 26, C + inner - 26), outline=col, width=w * 2 // 3)
        return l
    w = 74 if small else 40
    im.alpha_composite(star(w * 2, (255, 60, 10, 230)).filter(ImageFilter.GaussianBlur(26)))
    im.alpha_composite(star(w, (255, 120, 30, 255))); im.alpha_composite(star(w // 2, (255, 226, 130, 255)))
    return im
if __name__ == '__main__':
    pics = [art(n <= 32).resize((n, n), Image.LANCZOS) for n in (256, 128, 64, 48, 32, 24, 20, 16)]
    pics[0].save(os.path.join(here, 'chaoslog.ico'), sizes=[p.size for p in pics], append_images=pics[1:])
    sheet = Image.new('RGB', (620, 290), (32, 32, 36)); x = 10
    for p in pics: sheet.paste(p, (x, 15), p); x += p.width + 12
    sheet.save(os.path.join(here, 'icon-preview.png')); print(sorted(Image.open(os.path.join(here, 'chaoslog.ico')).info['sizes']))
