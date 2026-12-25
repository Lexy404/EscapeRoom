using UnityEngine;

/// <summary>
/// Stage 5a: paints the snake's scales (pure maths, no Unity objects, so it can also be tested alone).
/// Makes two square, seamless pictures (both repeat in both directions):
///   - albedo: dark green, black and olive scales, each a little different; wide, lighter belly plates along the middle of the
///     picture (u = 0.5 is the belly, u = 0 / 1 is the back); dark gaps under every scale; soft darker bands across the back.
///     The alpha channel is the shine (the keel and the free edge of each scale are the shiniest).
///   - normal: the relief of the same scales (overlapping like roof tiles, with a ridge down the middle of each), as a tangent-space
///     normal map. +x is the direction of u (round the body), +y is the direction of v (along the body, towards the tail).
/// Coordinates: x / y are pixels, y = 0 is the bottom row (v = 0), like Unity's textures.
/// </summary>
public static class SnakeSkinTextures
{
    public const int Columns = 56;      // scales round the body (even, so the staggered rows repeat)
    public const int Rows = 56;         // rows along one picture (even)
    const float BellyHalfWidth = 0.20f; // the belly plates cover u in 0.5 +- this
    const float Brightness = 0.5f;      // the room is dark and the old snake was very dark green: the colours below are scaled down by this

    // ---------------------------------------------------------------- noise

    static uint Hash(uint x, uint y, uint seed)
    {
        uint h = x * 374761393u + y * 668265263u + seed * 2246822519u;
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return h;
    }

    static float Rand(int x, int y, int seed)
    {
        return (Hash((uint)x, (uint)y, (uint)seed) & 0xFFFFFFu) / 16777216f;
    }

    static int Wrap(int v, int n)
    {
        v %= n;
        return v < 0 ? v + n : v;
    }

    // Value noise that repeats every "period" cells (so the picture tiles).
    static float Noise(float x, float y, int period, int seed)
    {
        float fx = x * period, fy = y * period;
        int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
        float tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        float a = Rand(Wrap(ix, period), Wrap(iy, period), seed);
        float b = Rand(Wrap(ix + 1, period), Wrap(iy, period), seed);
        float c = Rand(Wrap(ix, period), Wrap(iy + 1, period), seed);
        float d = Rand(Wrap(ix + 1, period), Wrap(iy + 1, period), seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }

    static float Fbm(float x, float y, int basePeriod, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        int period = basePeriod;
        for (int o = 0; o < 4; o++)
        {
            sum += amp * Noise(x, y, period, seed + o * 17);
            norm += amp;
            amp *= 0.5f;
            period *= 2;
        }
        return sum / norm;
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // ---------------------------------------------------------------- one scale

    struct Scale
    {
        public bool valid;
        public float id;         // random number of this scale (0..1)
        public float fx, fy;     // place inside the scale: fx across (0..1), fy along (0 = root, 1 = the line of the next row)
        public float dx;         // 0 in the middle of the scale, 1 at its sides
        public float edge;       // where its free end is (in fy units)
        public float t;          // 0 at the root .. 1 at the free end
        public float edgeDistance; // how far the point is from the free end (in rows)
        public bool belly;
    }

    // The scale of "row" whose cell contains (gx, fy) -- fy measured from the root of that row's scales (can be > 1: the free end overlaps the next row).
    static Scale Evaluate(float x, int row, float fy, int seed)
    {
        var s = new Scale();
        bool belly = Mathf.Abs(x - 0.5f) < BellyHalfWidth;
        float fxAcross;
        int col;
        if (belly)
        {
            // one wide plate per row across the belly
            float u = (x - (0.5f - BellyHalfWidth)) / (2f * BellyHalfWidth);
            fxAcross = u;
            col = 1000;
        }
        else
        {
            float gx = x * Columns + ((row & 1) != 0 ? 0.5f : 0f);
            col = Mathf.FloorToInt(gx);
            fxAcross = gx - col;
            col = Wrap(col, Columns);
        }
        s.belly = belly;
        s.fx = fxAcross;
        s.fy = fy;
        s.dx = Mathf.Abs(fxAcross - 0.5f) * 2f;
        s.id = Rand(col, Wrap(row, Rows), seed);
        float overhang = belly ? 0.22f : 0.42f;
        float shape = belly ? (1f - Mathf.Pow(s.dx, 3f)) : (1f - s.dx * s.dx);
        s.edge = 1f + overhang * shape - (belly ? 0f : 0.10f * (1f - shape));
        s.valid = fy >= 0f && fy < s.edge;
        s.t = Mathf.Clamp01(fy / s.edge);
        s.edgeDistance = (s.edge - fy);
        return s;
    }

    // ---------------------------------------------------------------- the picture

    public static void Generate(int size, int seed, out byte[] albedoRgba, out byte[] normalRgba)
    {
        var height = new float[size * size];
        var colorR = new float[size * size];
        var colorG = new float[size * size];
        var colorB = new float[size * size];
        var shine = new float[size * size];
        var shade = new float[size * size];

        for (int py = 0; py < size; py++)
        {
            for (int px = 0; px < size; px++)
            {
                float x = (px + 0.5f) / size;
                float y = (py + 0.5f) / size;
                float ry = y * Rows;
                int row = Mathf.FloorToInt(ry);
                float fy = ry - row;

                // the scale of the row before this one overlaps the top of this row's cell with its free end
                Scale above = Evaluate(x, row - 1, fy + 1f, seed);
                Scale mine = Evaluate(x, row, fy, seed);
                bool coveredByAbove = above.valid;
                Scale s = coveredByAbove ? above : mine;
                if (!s.valid)
                    s = mine;                         // (cannot normally happen; the gaps are filled by the next scale)
                int i = py * size + px;

                // shape of the height: rises from the root to the free end, a ridge down the middle, the sides slope away
                float ramp = 0.30f + 0.70f * Mathf.Pow(s.t, 1.6f);
                float sideFall = 1f - 0.45f * Smooth(0.35f, 1f, s.dx);
                float keel = (s.belly ? 0.05f : 0.20f) * Mathf.Pow(1f - s.dx, 2f) * (0.35f + 0.65f * s.t);
                float rim = Smooth(0f, 0.16f, s.edgeDistance);            // the free end rounds off a little before it drops
                float bump = 0.9f + 0.2f * s.id;
                float h = (ramp * sideFall + keel) * (0.88f + 0.12f * rim) * bump;
                // fine grain on the scales and tiny scratches
                float grain = Fbm(x, y, 96, seed + 5) - 0.5f;
                h += grain * 0.05f;
                height[i] = h;

                // the gap under the free end of the scale above (a dark crevice) and the side gaps
                float crevice = 1f;
                if (!coveredByAbove)
                {
                    float below = fy + 1f - above.edge;               // how far below the free end of the scale above
                    crevice = 0.35f + 0.65f * Smooth(0f, 0.24f, below);
                }
                float sideGap = 1f - 0.45f * Smooth(0.82f, 1f, s.dx);
                shade[i] = crevice * sideGap;

                // colour
                float broad = Fbm(x, y, 5, seed + 11);                        // big soft patches
                float mid = Fbm(x, y, 14, seed + 23);
                float tone = Mathf.Clamp01(0.55f * s.id + 0.45f * mid);
                // black <-> dark green <-> olive
                float r, g, b;
                if (tone < 0.5f)
                {
                    float k = tone / 0.5f;
                    r = Mathf.Lerp(0.022f, 0.050f, k); g = Mathf.Lerp(0.030f, 0.140f, k); b = Mathf.Lerp(0.024f, 0.058f, k);
                }
                else
                {
                    float k = (tone - 0.5f) / 0.5f;
                    r = Mathf.Lerp(0.050f, 0.185f, k * k); g = Mathf.Lerp(0.140f, 0.195f, k); b = Mathf.Lerp(0.058f, 0.050f, k);
                }
                float olive = Smooth(0.55f, 0.85f, broad);
                r = Mathf.Lerp(r, r * 0.8f + 0.09f, olive * 0.55f);
                g = Mathf.Lerp(g, g * 0.85f + 0.07f, olive * 0.45f);
                b = Mathf.Lerp(b, b * 0.8f + 0.01f, olive * 0.4f);

                // darker saddle bands across the back (the back is near u = 0 and u = 1)
                float back = 1f - Smooth(0.10f, 0.32f, Mathf.Min(x, 1f - x) * 1f);        // 1 on the back, 0 on the flanks
                float band = 0.5f + 0.5f * Mathf.Sin((y * 6f + 0.35f * broad) * Mathf.PI * 2f);
                float bandDark = 1f - 0.35f * back * Smooth(0.55f, 0.95f, band);
                r *= bandDark; g *= bandDark; b *= bandDark;

                // lighter flanks and the belly: wide, paler plates
                float flank = Smooth(0.18f, 0.36f, Mathf.Abs(x - 0.5f) * 1f);               // 0 near the belly, 1 on the back side
                float bellyW = 1f - Smooth(BellyHalfWidth - 0.03f, BellyHalfWidth + 0.04f, Mathf.Abs(x - 0.5f));
                float lighten = 1f + 0.55f * (1f - flank) * (1f - bellyW);
                r *= lighten; g *= lighten; b *= lighten;
                if (bellyW > 0f)
                {
                    float plate = 0.85f + 0.3f * s.id;
                    float br = 0.30f * plate, bg = 0.30f * plate, bb2 = 0.15f * plate;
                    br *= 0.8f + 0.2f * mid; bg *= 0.8f + 0.2f * mid;
                    r = Mathf.Lerp(r, br, bellyW); g = Mathf.Lerp(g, bg, bellyW); b = Mathf.Lerp(b, bb2, bellyW);
                }

                // free end highlight and keel highlight
                float freeEnd = Smooth(0.35f, 0.0f, s.edgeDistance) * 0.28f;
                float keelLight = 0.18f * Mathf.Pow(1f - s.dx, 4f) * (0.4f + 0.6f * s.t);
                float light = 1f + freeEnd + keelLight;
                // each scale is a little different in brightness
                light *= (0.9f + 0.2f * s.id);
                colorR[i] = r * light * Brightness; colorG[i] = g * light * Brightness; colorB[i] = b * light * Brightness;
                shine[i] = Mathf.Clamp01(0.30f + 0.45f * s.t + 0.35f * keelLight * 4f + (s.belly ? 0.1f : 0f));
            }
        }

        // albedo with the crevices and cavity darkening baked in
        albedoRgba = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++)
        {
            float cav = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(height[i] * 1.3f));
            float k = shade[i] * cav;
            albedoRgba[i * 4 + 0] = ToByte(Linear01ToSrgb(colorR[i] * k));
            albedoRgba[i * 4 + 1] = ToByte(Linear01ToSrgb(colorG[i] * k));
            albedoRgba[i * 4 + 2] = ToByte(Linear01ToSrgb(colorB[i] * k));
            albedoRgba[i * 4 + 3] = ToByte(shine[i] * Mathf.Lerp(0.5f, 1f, shade[i]));
        }

        // normal map from the height
        normalRgba = new byte[size * size * 4];
        const float strength = 7f;
        for (int py = 0; py < size; py++)
        {
            for (int px = 0; px < size; px++)
            {
                int xl = Wrap(px - 1, size), xr = Wrap(px + 1, size), yd = Wrap(py - 1, size), yu = Wrap(py + 1, size);
                float dhx = height[py * size + xr] - height[py * size + xl];
                float dhy = height[yu * size + px] - height[yd * size + px];
                float nx = -dhx * strength, ny = -dhy * strength, nz = 1f;
                float inv = 1f / Mathf.Sqrt(nx * nx + ny * ny + nz * nz);
                nx *= inv; ny *= inv; nz *= inv;
                int i = (py * size + px) * 4;
                normalRgba[i + 0] = ToByte(nx * 0.5f + 0.5f);
                normalRgba[i + 1] = ToByte(ny * 0.5f + 0.5f);
                normalRgba[i + 2] = ToByte(nz * 0.5f + 0.5f);
                normalRgba[i + 3] = 255;
            }
        }
    }

    static byte ToByte(float v)
    {
        return (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
    }

    // The colours above are chosen as linear values; the picture file holds sRGB.
    static float Linear01ToSrgb(float c)
    {
        c = Mathf.Clamp01(c);
        return c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
    }
}
