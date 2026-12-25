# Spider stage-2 textures: eye glow mask (from spider_fur.png), a flying web (orb web) and a web across the view.
import sys, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

fur, out = sys.argv[1], sys.argv[2]

# ---- eye mask: red eye pixels -> blobs, bright core, soft falloff
a = np.array(Image.open(fur).convert('RGB')).astype(float)
red = ((a[:, :, 0] > 140) & (a[:, :, 1] < 100) & (a[:, :, 2] < 100)).astype(float)
m = Image.fromarray((red * 255).astype(np.uint8))
core = np.array(m.filter(ImageFilter.GaussianBlur(2.5))).astype(float)
halo = np.array(m.filter(ImageFilter.GaussianBlur(6))).astype(float)
v = np.clip(core / max(core.max(), 1) * 1.0, 0, 1) * 0.75 + np.clip(halo / max(halo.max(), 1), 0, 1) * 0.45
v = np.clip(v, 0, 1)
Image.fromarray((v * 255).astype(np.uint8)).convert('RGB').save(out + '/T_SpiderEyeMask.png')

def line(d, p, q, w, alpha, sag=0.0, steps=24):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        x = p[0] + (q[0] - p[0]) * t
        y = p[1] + (q[1] - p[1]) * t + sag * 4 * t * (1 - t)
        pts.append((x, y))
    d.line(pts, fill=(255, 255, 255, alpha), width=w)

# ---- flying orb web (alpha in A, white lines)
random.seed(7)
S = 512
img = Image.new('RGBA', (S, S), (255, 255, 255, 0))
d = ImageDraw.Draw(img)
c = S / 2
n = 15
angs = sorted([(i + random.uniform(-0.3, 0.3)) / n * 2 * math.pi for i in range(n)])
radii = [random.uniform(0.82, 0.97) * c for _ in range(n)]
for ang, r in zip(angs, radii):
    line(d, (c, c), (c + math.cos(ang) * r, c + math.sin(ang) * r), 3, 230)
# spiral: rings between neighbouring spokes, slightly sagging inwards
ring = 0.14
k = 0
while ring < 0.95:
    for i in range(n):
        a0, a1 = angs[i], angs[(i + 1) % n] + (2 * math.pi if i == n - 1 else 0)
        r0 = min(ring + k * 0.002, radii[i] / c - 0.02) * c
        r1 = min(ring + (k + 1) * 0.002, radii[(i + 1) % n] / c - 0.02) * c
        p = (c + math.cos(a0) * r0, c + math.sin(a0) * r0)
        q = (c + math.cos(a1) * r1, c + math.sin(a1) * r1)
        if random.random() < 0.93:
            line(d, p, q, 2, 200, steps=6)
        k += 1
    ring += random.uniform(0.055, 0.075)
glow = img.filter(ImageFilter.GaussianBlur(3))
img = Image.alpha_composite(glow, img)
# alpha also into rgb (additive Glow shader uses rgb * a)
arr = np.array(img).astype(float)
arr[:, :, :3] = 255
img = Image.fromarray(arr.astype(np.uint8))
img.save(out + '/T_SpitWeb.png')

# ---- web across the view: strands from the edges, corner webs, a torn orb in one corner
random.seed(11)
S = 1024
img = Image.new('RGBA', (S, S), (235, 240, 235, 0))
d = ImageDraw.Draw(img)
def edge_pt():
    s = random.randint(0, 3); t = random.uniform(0, S)
    return [(t, -10), (S + 10, t), (t, S + 10), (-10, t)][s]
for _ in range(38):
    p, q = edge_pt(), edge_pt()
    line(d, p, q, random.choice([2, 2, 3, 4]), random.randint(110, 200), sag=random.uniform(-40, 60), steps=30)
# corner fans
for (cx, cy) in [(0, 0), (S, 0), (0, S), (S, S), (S * 0.15, S * 0.55)]:
    for j in range(9):
        ang = random.uniform(0, 2 * math.pi); r = random.uniform(200, 460)
        line(d, (cx, cy), (cx + math.cos(ang) * r, cy + math.sin(ang) * r), 3, 190)
    for rr in range(40, 380, random.randint(26, 40)):
        prev = None
        for j in range(0, 25):
            ang = j / 24 * 2 * math.pi
            r = rr * random.uniform(0.93, 1.07)
            pt = (cx + math.cos(ang) * r, cy + math.sin(ang) * r)
            if prev and random.random() < 0.85:
                line(d, prev, pt, 2, 150, steps=3)
            prev = pt
img = img.filter(ImageFilter.GaussianBlur(0.8))
# clumps of sticky web (milky, soft patches where strands meet)
milk = Image.new('RGBA', (S, S), (235, 240, 235, 0))
dm = ImageDraw.Draw(milk)
for _ in range(22):
    x, y = edge_pt()
    x = min(max(x, 0), S); y = min(max(y, 0), S)
    r = random.uniform(30, 110)
    dm.ellipse([x - r, y - r * random.uniform(0.4, 1), x + r, y + r], fill=(235, 240, 235, random.randint(25, 60)))
milk = milk.filter(ImageFilter.GaussianBlur(35))
img = Image.alpha_composite(milk, img)
arr = np.array(img).astype(float)
# keep the middle clearer: the player must still see
yy, xx = np.mgrid[0:S, 0:S]
rr = np.sqrt(((xx - S / 2) / (S / 2)) ** 2 + ((yy - S / 2) / (S / 2)) ** 2)
arr[:, :, 3] *= np.clip(0.35 + rr * 0.8, 0, 1)
# and nothing at the border: the quad's edge must never show
bx = np.minimum(xx, S - 1 - xx) / (S * 0.16)
by = np.minimum(yy, S - 1 - yy) / (S * 0.16)
border = np.clip(np.minimum(bx, by), 0, 1)
arr[:, :, 3] *= border * border * (3 - 2 * border)
Image.fromarray(arr.astype(np.uint8)).save(out + '/T_ScreenWeb.png')
print('ok')
