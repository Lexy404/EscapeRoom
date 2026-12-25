# Paints the spider tunnel's web textures (RGBA, straight alpha).
#   T_SpiderWebSheet.png 2048x1024: left = dense matted sheet (corner/ceiling sheets), right = torn hanging sheet
#   T_SpiderWebWall.png  1024x1024: the thick plug that closes a passage (burnt by Incendio)
import sys, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import gaussian_filter, zoom

out = sys.argv[1]
rng = np.random.default_rng(7)
random.seed(7)
SS = 2  # supersampling


def fbm(h, w, scales, seed):
    r = np.random.default_rng(seed)
    acc = np.zeros((h, w))
    amp = 1.0
    tot = 0
    for s in scales:
        g = r.random((max(2, h // s), max(2, w // s)))
        acc += amp * zoom(g, (h / g.shape[0], w / g.shape[1]), order=3)[:h, :w]
        tot += amp
        amp *= 0.55
    acc /= tot
    return (acc - acc.min()) / (acc.max() - acc.min() + 1e-9)


def network(draw, M, w, h, n, lw, alpha, kmin, kmax, reach, seed):
    """Taut silk: anchor points (more where M is high) joined to a few neighbours by straight threads."""
    r = np.random.default_rng(seed)
    pts = []
    while len(pts) < n:
        x, y = r.uniform(0, w), r.uniform(0, h)
        if r.random() < M[min(h - 1, int(y)), min(w - 1, int(x))]:
            pts.append((x, y))
    P = np.array(pts)
    from scipy.spatial import cKDTree
    tree = cKDTree(P)
    for i, p in enumerate(P):
        k = int(r.integers(kmin, kmax + 1))
        ds, js = tree.query(p, k=k + 1 + 3, distance_upper_bound=reach)
        js = [j for d, j in zip(ds, js) if j != i and j < len(P) and np.isfinite(d)]
        r.shuffle(js)
        for j in js[:k]:
            q = P[j]
            a = int(alpha * r.uniform(0.35, 1.0))
            c = int(r.integers(196, 236))
            draw.line([(p[0] * SS, p[1] * SS), (q[0] * SS, q[1] * SS)], fill=(c, c - 4, c - 14, a),
                      width=max(1, int(lw * r.uniform(0.7, 1.3) * SS)))


def guys(draw, M, w, h, n, lw, alpha, seed):
    """Long straight guy lines across the sheet."""
    r = np.random.default_rng(seed)
    for _ in range(n):
        x, y = r.uniform(0, w), r.uniform(0, h)
        if M[int(y), int(x)] < 0.25:
            continue
        ang = r.uniform(0, math.pi)
        L = r.uniform(120, 420)
        dx, dy = math.cos(ang) * L / 2, math.sin(ang) * L / 2
        a = int(alpha * r.uniform(0.5, 1))
        draw.line([((x - dx) * SS, (y - dy) * SS), ((x + dx) * SS, (y + dy) * SS)], fill=(225, 220, 208, a), width=max(1, int(lw * SS)))


def sheet(w, h, torn, seed):
    W, H = w * SS, h * SS
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img, "RGBA")
    dens = fbm(h, w, [256, 96, 32], seed)
    holes = fbm(h, w, [128, 48], seed + 1)
    yy, xx = np.mgrid[0:h, 0:w] / np.array([h, w])[:, None, None]
    # sheet body: dense near the top (where it hangs from), thins out below; torn sheets end in a ragged lower edge
    if torn:
        edge = 0.55 + 0.3 * fbm(1, w, [64, 16], seed + 2)[0] + 0.1 * np.sin(np.linspace(0, 9, w))
        body = np.clip((edge[None, :] - yy) * 6, 0, 1)
    else:
        rad = np.sqrt((xx - 0.5) ** 2 * 1.2 + (yy - 0.45) ** 2)
        body = np.clip((0.62 - rad + 0.18 * (dens - 0.5)) * 5, 0, 1)
    m = body * (0.35 + 0.65 * dens) * np.clip((holes - 0.2) * 4, 0, 1)
    M = m

    network(d, M, w, h, 11000, 0.9, 105, 2, 4, 30, seed + 10)
    network(d, M, w, h, 1600, 1.2, 140, 2, 3, 80, seed + 11)
    guys(d, M, w, h, 90, 1.8, 185, seed + 12)
    img = img.resize((w, h), Image.LANCZOS)
    a = np.asarray(img).astype(np.float32)
    # matted silk haze: a soft film where the sheet is thick
    film = gaussian_filter(m, 2.5) * (0.3 + 0.7 * fbm(h, w, [24, 8], seed + 3)) * 115
    alpha = np.clip(a[..., 3] + film, 0, 255)
    rgb = a[..., :3].copy()
    base = np.array([214, 208, 196], np.float32)
    rgb = np.where(a[..., 3:4] > 0, rgb, base)
    # dirt: dust settled in the silk, brown stains, specks, a few dried husks
    dirt = fbm(h, w, [64, 20, 6], seed + 4)
    rgb *= (0.62 + 0.38 * (1 - dirt))[..., None]
    rgb[..., 2] *= 0.92
    specks = rng.random((h, w)) > 0.9965
    specks = gaussian_filter(specks.astype(float), 0.8) > 0.08
    rgb[specks] = [58, 46, 34]
    alpha[specks] = np.maximum(alpha[specks], 210)
    for _ in range(14 if not torn else 8):  # husks: dried insects wrapped in silk
        cx, cy = rng.integers(40, w - 40), rng.integers(30, int(h * 0.6))
        if m[cy, cx] < 0.3:
            continue
        rr = rng.uniform(4, 9)
        Y, X = np.ogrid[:h, :w]
        e = ((X - cx) / (rr * 0.6)) ** 2 + ((Y - cy) / rr) ** 2
        k = np.clip(1.3 - e, 0, 1)
        rgb = rgb * (1 - k[..., None] * 0.7) + np.array([70, 58, 44]) * k[..., None] * 0.7
        alpha = np.maximum(alpha, k * 235)
    # soft, ragged rim: nothing reaches the quad's edge except the top of a torn sheet (where it hangs from)
    rim = fbm(h, w, [48, 12], seed + 5)
    ex = np.minimum(xx, 1 - xx)
    ey = yy if torn else np.minimum(yy, 1 - yy)
    edge = np.minimum(ex, ey) + 0.06 * (rim - 0.5)
    fade = np.clip(edge / 0.16, 0, 1) ** 1.4
    if torn:
        fade = np.maximum(fade, np.clip(1 - yy / 0.05, 0, 1) * np.clip(ex / 0.1, 0, 1))
    alpha = alpha * fade
    return np.dstack([np.clip(rgb, 0, 255), np.clip(alpha, 0, 255)]).astype(np.uint8)


left = sheet(1024, 1024, False, 11)
right = sheet(1024, 1024, True, 21)
atlas = np.concatenate([left, right], axis=1)
# a silk thread band for the thread ribbons: bottom 24 rows of the right half (uv v 0..0.022)
band = np.zeros((24, 1024, 4), np.float32)
prof = np.exp(-((np.arange(24) - 11.5) / 4.2) ** 2)
streak = 0.75 + 0.25 * fbm(1, 1024, [64, 8], 99)[0]
band[..., 0] = 222; band[..., 1] = 216; band[..., 2] = 200
band[..., 3] = 240 * prof[:, None] * streak[None, :]
atlas[1000:1024, 1024:2048] = band.astype(np.uint8)
Image.fromarray(atlas, "RGBA").save(out + "/T_SpiderWebSheet.png")

# the plug: many sheets on top of each other, almost opaque in the middle, ragged and thinner at the rim
w = h = 1024
layers = [sheet(1024, 1024, False, 100 + i) for i in range(4)]
acc = np.zeros((h, w, 3), np.float32)
al = np.zeros((h, w), np.float32)
for L in layers:
    a = L[..., 3].astype(np.float32) / 255
    acc = acc * (1 - a[..., None]) + L[..., :3] * a[..., None]
    al = al + a * (1 - al)
yy, xx = np.mgrid[0:h, 0:w] / h
rad = np.sqrt((xx - 0.5) ** 2 + (yy - 0.5) ** 2)
core = np.clip((0.47 - rad + 0.08 * (fbm(h, w, [64, 16], 5) - 0.5)) * 8, 0, 1)
al = np.clip(al * 0.55 + core * 0.62 * (0.75 + 0.25 * fbm(h, w, [32, 8], 6)), 0, 1)
acc *= (0.8 + 0.2 * fbm(h, w, [128, 32], 8))[..., None]
Image.fromarray(np.dstack([np.clip(acc, 0, 255), al * 255]).astype(np.uint8), "RGBA").save(out + "/T_SpiderWebWall.png")
print("ok")
