# Paints the spider tunnel's nest textures (RGBA, straight alpha).
#   T_GlowMoss.png   1024x1024: clumps of glowing cave moss (alpha = moss), bright tips = glow (DungeonStone _SelfLightTex)
#   T_SpiderEgg.png   512x512 : leathery egg membrane: pale yellow-green, veins, blotches, a dark curled shape inside
#   T_EggSlime.png    512x512 : a splat of green slime (alpha), wet highlights
import sys, math
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom

out = sys.argv[1]


def fbm(h, w, scales, seed, wrap=False):
    r = np.random.default_rng(seed)
    acc = np.zeros((h, w)); amp = 1.0; tot = 0
    for s in scales:
        gh, gw = max(2, h // s), max(2, w // s)
        g = r.random((gh, gw))
        if wrap:
            g = np.pad(g, ((0, 1), (0, 1)), mode='wrap')
            z = zoom(g, ((h + h / gh) / (gh + 1), (w + w / gw) / (gw + 1)), order=3)[:h, :w]
        else:
            z = zoom(g, (h / gh, w / gw), order=3)[:h, :w]
        acc += amp * z; tot += amp; amp *= 0.55
    acc /= tot
    return (acc - acc.min()) / (acc.max() - acc.min() + 1e-9)


def save(name, rgb, a):
    img = np.dstack([np.clip(rgb, 0, 1), np.clip(a, 0, 1)])
    Image.fromarray((img * 255).astype(np.uint8), 'RGBA').save(f"{out}/{name}")


# ---------------------------------------------------------------- moss
N = 1024
yy, xx = np.mgrid[0:N, 0:N] / N
rng = np.random.default_rng(21)
cover = fbm(N, N, [256, 128, 64, 24], 3)
# soft edge to the patch: fades towards the border so carpets don't show a square
rr = np.sqrt((xx - 0.5) ** 2 + (yy - 0.5) ** 2) + (fbm(N, N, [128, 48], 4) - 0.5) * 0.18
edge = np.clip((0.46 - rr) / 0.2, 0, 1) ** 1.3
dens = np.clip((cover - 0.34) * 3.0, 0, 1) * edge
fine = fbm(N, N, [16, 8, 4], 5)
alpha = np.clip(dens * 1.6 - (1 - fine) * 0.45, 0, 1)
alpha = gaussian_filter(alpha, 0.8)
base = np.dstack([0.12 + 0.10 * fine, 0.28 + 0.20 * fine, 0.16 + 0.10 * fine])
# glowing tips: small dots where the moss is thick
tips = np.zeros((N, N))
for _ in range(9000):
    x, y = rng.integers(0, N, 2)
    if rng.random() < dens[y, x]:
        r = rng.uniform(1.0, 2.6)
        y0, y1, x0, x1 = max(0, y - 6), min(N, y + 7), max(0, x - 6), min(N, x + 7)
        gy, gx = np.mgrid[y0:y1, x0:x1]
        tips[y0:y1, x0:x1] = np.maximum(tips[y0:y1, x0:x1], np.exp(-((gx - x) ** 2 + (gy - y) ** 2) / (r * r)) * rng.uniform(0.5, 1))
halo = gaussian_filter(tips, 3) * 1.2
glow = np.clip(tips + halo, 0, 1)
col = np.array([0.5, 1.0, 0.8])
base = base * 0.55
rgb = base * (1 - glow[..., None]) + col * glow[..., None]
alpha = np.clip(np.maximum(alpha, glow * 0.9 * edge), 0, 1)
save("T_GlowMoss.png", rgb, alpha)

# ---------------------------------------------------------------- egg membrane (u around, v from bottom to top)
N = 512
yy, xx = np.mgrid[0:N, 0:N] / N
mott = fbm(N, N, [128, 64, 32, 12], 11, wrap=True)
grain = fbm(N, N, [8, 4, 2], 12, wrap=True)
rgb = np.dstack([0.78 + 0.1 * mott, 0.80 + 0.08 * mott, 0.52 + 0.06 * mott])
# darker blotches
blot = np.clip((fbm(N, N, [96, 48, 24], 13, wrap=True) - 0.6) * 3, 0, 1)
rgb *= (1 - 0.35 * blot[..., None]) * np.array([1, 0.97, 0.85])
# veins: ridged noise lines
v1 = 1 - np.abs(fbm(N, N, [64, 32, 16], 14, wrap=True) * 2 - 1)
v2 = 1 - np.abs(fbm(N, N, [48, 24, 12], 15, wrap=True) * 2 - 1)
veins = np.clip((v1 - 0.955) * 22, 0, 1) + 0.6 * np.clip((v2 - 0.965) * 25, 0, 1)
veins = gaussian_filter(veins, 0.7)
rgb = rgb * (1 - 0.32 * veins[..., None]) + np.array([0.45, 0.3, 0.2]) * 0.25 * veins[..., None]
# the shadow of the curled spiderling inside (front side, middle height), seen through the membrane
cx, cy = 0.5, 0.48
d = np.sqrt(((xx - cx) * 1.3) ** 2 + ((yy - cy)) ** 2)
body = np.clip(1 - d / 0.17, 0, 1) ** 0.7
legs = np.zeros((N, N))
for k in range(8):
    a = k / 8 * 2 * math.pi + 0.3
    for s in np.linspace(0.1, 0.28, 30):
        bend = 0.05 * math.sin(s * 18)
        px = cx + math.cos(a + bend) * s / 1.3
        py = cy + math.sin(a + bend) * s * 0.9
        ix, iy = int(px * N) % N, int(py * N)
        if 0 <= iy < N:
            legs[max(0, iy - 3):iy + 4, max(0, ix - 3):ix + 4] = 1
legs = gaussian_filter(legs, 3)
shadow = np.clip(body + legs * 0.7, 0, 1)
shadow = gaussian_filter(shadow, 4) * 0.85
rgb *= (1 - shadow[..., None] * np.array([0.6, 0.45, 0.7]))
rgb *= (0.88 + 0.12 * grain[..., None])
# slime wet at the bottom
wet = np.clip((0.25 - yy) / 0.25, 0, 1) * mott
rgb = rgb * (1 - 0.3 * wet[..., None]) + np.array([0.3, 0.55, 0.15]) * 0.3 * wet[..., None]
save("T_SpiderEgg.png", rgb, np.ones((N, N)))

# ---------------------------------------------------------------- slime splat
yy, xx = np.mgrid[0:N, 0:N] / N - 0.5
ang = np.arctan2(yy, xx)
r = np.sqrt(xx * xx + yy * yy)
rng = np.random.default_rng(31)
lobes = sum(rng.uniform(0.012, 0.04) / (1 + k * 0.08) * np.cos(ang * k + rng.uniform(0, 6.28)) for k in (2, 3, 5, 7, 9, 13))
blob = np.clip((0.3 + lobes - r) / 0.03, 0, 1)
# droplets around
drops = np.zeros((N, N))
for _ in range(60):
    a = rng.uniform(0, 2 * math.pi); dist = rng.uniform(0.25, 0.47); rad = rng.uniform(0.006, 0.025) * (1 - dist)
    px, py = math.cos(a) * dist, math.sin(a) * dist
    drops = np.maximum(drops, np.clip((rad - np.sqrt((xx - px) ** 2 + (yy - py) ** 2)) / 0.004, 0, 1))
a = np.clip(blob + drops, 0, 1)
thick = gaussian_filter(a, 6)
m = fbm(N, N, [64, 32, 16], 33)
rgb = np.dstack([0.18 + 0.2 * thick, 0.45 + 0.45 * thick, 0.08 + 0.12 * thick]) * (0.8 + 0.3 * m[..., None])
spec = np.clip((m - 0.72) * 5, 0, 1) * thick
rgb += spec[..., None] * np.array([0.7, 0.9, 0.6])
save("T_EggSlime.png", rgb, a * (0.75 + 0.25 * thick))
print("ok")
