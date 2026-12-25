using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stage 5a: the basilisk's head, made of shapes (pure maths, no Unity objects, so it can also be tested alone).
/// Head space: +z = forward (the way the snake looks), +y = up, +x = right. The eyes of the old head are at (+-0.35, 0.2, 0.85):
/// the new skull is built around them (the eyes and the beams stay exactly where they were).
///   - Skull: a long, wide, triangular head (wide cheeks, narrow snout), with a bony brow ridge over each eye, a crest of spikes,
///     a horn at each temple, bony bumps at the nose, the roof of the mouth and the nostrils.
///   - Lower jaw (a separate piece that turns round the hinge, built around the hinge point): cheek spikes, small teeth.
///   - Two long fangs and a row of small teeth in the upper jaw.
///   - Forked tongue (a separate piece, scaled in and out).
/// Second UV: x = 0 (distance along the snake: the head is the start), y = what it is made of: 0 scales, 1 flesh (mouth, tongue), 2 teeth.
/// </summary>
public sealed class SnakeMeshData
{
    public readonly List<Vector3> positions = new List<Vector3>();
    public readonly List<Vector3> normals = new List<Vector3>();
    public readonly List<Vector4> tangents = new List<Vector4>();
    public readonly List<Vector2> uv = new List<Vector2>();
    public readonly List<Vector2> uv2 = new List<Vector2>();
    public readonly List<int> triangles = new List<int>();

    public int Add(Vector3 p, Vector2 texCoord, float surface)
    {
        positions.Add(p);
        uv.Add(texCoord);
        uv2.Add(new Vector2(0f, surface));
        return positions.Count - 1;
    }

    public void Triangle(int a, int b, int c)
    {
        triangles.Add(a); triangles.Add(b); triangles.Add(c);
    }

    public void Offset(Vector3 d)
    {
        for (int i = 0; i < positions.Count; i++)
            positions[i] += d;
    }

    static long Key(Vector3 p)
    {
        long x = (long)Mathf.RoundToInt(p.x * 5000f), y = (long)Mathf.RoundToInt(p.y * 5000f), z = (long)Mathf.RoundToInt(p.z * 5000f);
        return (x & 0x1FFFFF) | ((y & 0x1FFFFF) << 21) | ((z & 0x1FFFFF) << 42);
    }

    /// <summary>Smooth normals: the faces that meet at the same point share one normal (also across the texture's seam).</summary>
    public void ComputeNormalsAndTangents()
    {
        int n = positions.Count;
        var sum = new Dictionary<long, Vector3>();
        var tan = new Vector3[n];
        var bit = new Vector3[n];
        for (int i = 0; i < triangles.Count; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            Vector3 e1 = positions[b] - positions[a], e2 = positions[c] - positions[a];
            Vector3 fn = Vector3.Cross(e1, e2);                 // its length is twice the area: bigger faces count more
            foreach (int v in new[] { a, b, c })
            {
                long k = Key(positions[v]);
                Vector3 old;
                sum.TryGetValue(k, out old);
                sum[k] = old + fn;
            }
            Vector2 d1 = uv[b] - uv[a], d2 = uv[c] - uv[a];
            float det = d1.x * d2.y - d2.x * d1.y;
            if (Mathf.Abs(det) < 1e-12f)
                continue;
            float r = 1f / det;
            Vector3 t = (e1 * d2.y - e2 * d1.y) * r;
            Vector3 bt = (e2 * d1.x - e1 * d2.x) * r;
            tan[a] += t; tan[b] += t; tan[c] += t;
            bit[a] += bt; bit[b] += bt; bit[c] += bt;
        }
        normals.Clear();
        tangents.Clear();
        for (int i = 0; i < n; i++)
        {
            Vector3 normal = sum[Key(positions[i])].normalized;
            if (normal.sqrMagnitude < 0.5f)
                normal = Vector3.up;
            normals.Add(normal);
            Vector3 t = tan[i] - normal * Vector3.Dot(normal, tan[i]);
            if (t.sqrMagnitude < 1e-12f)
                t = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right);
            t = t.normalized;
            float w = Vector3.Dot(Vector3.Cross(normal, t), bit[i]) < 0f ? -1f : 1f;
            tangents.Add(new Vector4(t.x, t.y, t.z, w));
        }
    }
}

public static class SnakeHeadGeometry
{
    public const float HingeY = -0.14f, HingeZ = -0.5f;       // where the lower jaw turns (head space)
    public const float TextureLength = 3.46f;                 // metres of snake per picture (2 pi * 0.55): the same scale as the body
    const float ReferenceRadius = 0.55f;

    // ---------------------------------------------------------------- the skull and the jaw (lofts)

    struct Section
    {
        public float z, w, top, bottom, n;
        public Section(float z, float w, float top, float bottom, float n) { this.z = z; this.w = w; this.top = top; this.bottom = bottom; this.n = n; }
    }

    static readonly Section[] SkullSections =
    {
        new Section(-1.28f, 0.00f,  0.00f,  0.00f, 2.2f),
        new Section(-1.22f, 0.30f,  0.30f, -0.30f, 2.2f),
        new Section(-1.12f, 0.46f,  0.46f, -0.46f, 2.2f),
        new Section(-1.00f, 0.56f,  0.51f, -0.49f, 2.2f),
        new Section(-0.85f, 0.64f,  0.52f, -0.46f, 2.3f),
        new Section(-0.55f, 0.74f,  0.52f, -0.40f, 2.5f),
        new Section(-0.20f, 0.62f,  0.47f, -0.22f, 2.6f),
        new Section( 0.15f, 0.50f,  0.44f, -0.13f, 2.7f),
        new Section( 0.55f, 0.40f,  0.40f, -0.12f, 2.7f),
        new Section( 0.85f, 0.32f,  0.36f, -0.12f, 2.6f),
        new Section( 1.05f, 0.27f,  0.30f, -0.11f, 2.5f),
        new Section( 1.22f, 0.23f,  0.24f, -0.10f, 2.4f),
        new Section( 1.33f, 0.17f,  0.16f, -0.08f, 2.3f),
        new Section( 1.38f, 0.08f,  0.08f, -0.05f, 2.2f),
        new Section( 1.40f, 0.00f,  0.00f, -0.065f, 2.2f),
    };

    static readonly Section[] JawSections =
    {
        new Section(-0.68f, 0.00f, -0.10f, -0.46f, 2.2f),
        new Section(-0.62f, 0.40f, -0.10f, -0.32f, 2.2f),
        new Section(-0.40f, 0.56f, -0.08f, -0.40f, 2.4f),
        new Section( 0.05f, 0.46f, -0.08f, -0.42f, 2.5f),
        new Section( 0.45f, 0.37f, -0.09f, -0.38f, 2.5f),
        new Section( 0.85f, 0.29f, -0.09f, -0.33f, 2.4f),
        new Section( 1.10f, 0.22f, -0.09f, -0.26f, 2.4f),
        new Section( 1.24f, 0.15f, -0.09f, -0.19f, 2.3f),
        new Section( 1.30f, 0.06f, -0.10f, -0.14f, 2.2f),
        new Section( 1.32f, 0.00f, -0.12f, -0.13f, 2.2f),
    };

    static float Interp(Section[] s, int field, float z)
    {
        for (int i = 0; i < s.Length - 1; i++)
            if (z >= s[i].z && z <= s[i + 1].z)
            {
                float t = (z - s[i].z) / (s[i + 1].z - s[i].z);
                t = t * t * (3f - 2f * t);
                float a = field == 0 ? s[i].w : (field == 1 ? s[i].top : s[i].bottom);
                float b = field == 0 ? s[i + 1].w : (field == 1 ? s[i + 1].top : s[i + 1].bottom);
                return Mathf.Lerp(a, b, t);
            }
        return 0f;
    }

    static float SignedPow(float v, float e)
    {
        return Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
    }

    // surfaceOf(z, angle in degrees from the top) tells what the surface is (0 scales, 1 flesh).
    delegate float Surface(float z, float angleDeg);

    static void Loft(SnakeMeshData m, Section[] sections, int radial, Surface surface)
    {
        int first = m.positions.Count;
        float v = 0f;
        float prevZ = sections[0].z;
        float prevRatio = 0.3f;
        for (int s = 0; s < sections.Length; s++)
        {
            var sec = sections[s];
            float mid = 0.5f * (sec.top + sec.bottom);
            float hT = sec.top - mid, hB = mid - sec.bottom;
            float ratio = Mathf.Max(0.12f, Mathf.Sqrt(0.5f * (sec.w * sec.w + (hT + hB) * 0.5f * (hT + hB) * 0.5f)) / ReferenceRadius);
            if (s > 0)
                v += (sec.z - prevZ) / (TextureLength * 0.5f * (ratio + prevRatio));
            prevZ = sec.z;
            prevRatio = ratio;
            for (int j = 0; j <= radial; j++)
            {
                float a = (float)j / radial * Mathf.PI * 2f;
                float sx = Mathf.Sin(a), cy = Mathf.Cos(a);
                float e = 2f / sec.n;
                float x = sec.w * SignedPow(sx, e);
                float y = mid + (cy >= 0f ? hT : hB) * SignedPow(cy, e);
                float deg = (float)j / radial * 360f;
                m.Add(new Vector3(x, y, sec.z), new Vector2((float)j / radial, v), surface != null ? surface(sec.z, deg) : 0f);
            }
        }
        int stride = radial + 1;
        for (int s = 0; s < sections.Length - 1; s++)
            for (int j = 0; j < radial; j++)
            {
                int a = first + s * stride + j, b = a + 1, c = a + stride, d = c + 1;
                m.Triangle(a, c, b);
                m.Triangle(b, c, d);
            }
    }

    // ---------------------------------------------------------------- tubes (horns, teeth, ridges, tongue)

    // A round tube along a path (the radius changes along it). Ends are left open: they are always tiny or hidden inside something.
    static void Tube(SnakeMeshData m, Vector3[] path, float[] radius, int sides, float surface, Vector3 up, float uRepeat = 1f)
    {
        int n = path.Length;
        int first = m.positions.Count;
        Vector3 prevN = Vector3.zero;
        float arc = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector3 t = (path[Mathf.Min(n - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized;
            Vector3 nn;
            if (i == 0)
            {
                nn = up - t * Vector3.Dot(up, t);
                if (nn.sqrMagnitude < 1e-6f)
                    nn = Vector3.Cross(t, Vector3.right);
            }
            else
            {
                nn = prevN - t * Vector3.Dot(prevN, t);
                if (nn.sqrMagnitude < 1e-6f)
                    nn = Vector3.Cross(t, Vector3.right);
                arc += Vector3.Distance(path[i], path[i - 1]);
            }
            nn = nn.normalized;
            prevN = nn;
            Vector3 bb = Vector3.Cross(t, nn);
            float ratio = Mathf.Max(0.12f, radius[i] / ReferenceRadius);
            for (int j = 0; j <= sides; j++)
            {
                float a = (float)j / sides * Mathf.PI * 2f;
                Vector3 radial = nn * Mathf.Cos(a) + bb * Mathf.Sin(a);
                m.Add(path[i] + radial * radius[i], new Vector2((float)j / sides * uRepeat, arc / (TextureLength * ratio)), surface);
            }
        }
        int stride = sides + 1;
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = first + i * stride + j, b = a + 1, c = a + stride, d = c + 1;
                m.Triangle(a, b, c);
                m.Triangle(b, d, c);
            }
    }

    // Points along a quadratic curve from p0 to p2 bent towards p1.
    static Vector3[] Curve(Vector3 p0, Vector3 p1, Vector3 p2, int count)
    {
        var r = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / (count - 1);
            r[i] = (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
        }
        return r;
    }

    static float[] Taper(int count, float start, float end, float power)
    {
        var r = new float[count];
        for (int i = 0; i < count; i++)
            r[i] = Mathf.Lerp(start, end, Mathf.Pow((float)i / (count - 1), power));
        return r;
    }

    // A curved horn / spike / tooth: from "root" (the radius there is "radius"; the root is put a little inside the surface), along "direction", bent towards "bend".
    static void Spike(SnakeMeshData m, Vector3 root, Vector3 direction, float length, float radius, Vector3 bend, int sides, float surface, float tip = 0.004f)
    {
        direction = direction.normalized;
        Vector3 p0 = root;
        Vector3 p2 = root + direction * length + bend * (length * 0.25f);
        Vector3 p1 = root + direction * (length * 0.55f);
        int count = 7;
        Vector3 up = Mathf.Abs(direction.y) < 0.9f ? Vector3.up : Vector3.forward;
        Tube(m, Curve(p0, p1, p2, count), Taper(count, radius, tip, 0.8f), sides, surface, up);
    }

    static void Ellipsoid(SnakeMeshData m, Vector3 center, Vector3 radii, int rings, int sides, float surface)
    {
        int first = m.positions.Count;
        for (int r = 0; r <= rings; r++)
        {
            float phi = (float)r / rings * Mathf.PI;
            for (int j = 0; j <= sides; j++)
            {
                float a = (float)j / sides * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Sin(phi) * Mathf.Sin(a) * radii.x, Mathf.Cos(phi) * radii.y, Mathf.Sin(phi) * Mathf.Cos(a) * radii.z);
                m.Add(center + p, new Vector2((float)j / sides, (float)r / rings * 0.3f), surface);
            }
        }
        int stride = sides + 1;
        for (int r = 0; r < rings; r++)
            for (int j = 0; j < sides; j++)
            {
                int a = first + r * stride + j, b = a + 1, c = a + stride, d = c + 1;
                m.Triangle(a, b, c);
                m.Triangle(b, d, c);
            }
    }

    // ---------------------------------------------------------------- the pieces

    /// <summary>The skull with everything fixed to it (crest, horns, brow, fangs, upper teeth, nostrils). Head space.</summary>
    public static SnakeMeshData BuildSkull()
    {
        var m = new SnakeMeshData();
        // the roof of the mouth is flesh (from behind the jaw's hinge to the snout), the rest are scales
        Loft(m, SkullSections, 40, (z, deg) => (z > -0.30f && z < 1.30f && deg > 146f && deg < 214f) ? 1f : 0f);

        // bony brow over each eye (the eyes are at +-0.35, 0.2, 0.85, radius 0.1)
        foreach (float side in new[] { -1f, 1f })
        {
            var brow = Curve(new Vector3(side * 0.12f, 0.30f, 1.10f), new Vector3(side * 0.46f, 0.43f, 0.80f), new Vector3(side * 0.52f, 0.20f, 0.30f), 14);
            var r = new float[14];
            for (int i = 0; i < 14; i++)
                r[i] = 0.028f + 0.052f * Mathf.Sin(Mathf.PI * (0.15f + 0.7f * i / 13f));
            Tube(m, brow, r, 8, 0f, Vector3.up);
            // a horn at the temple, curving back and up
            Spike(m, new Vector3(side * 0.47f, 0.30f, 0.12f), new Vector3(side * 0.55f, 0.55f, -0.75f), 0.42f, 0.075f, Vector3.up * 0.9f, 8, 0f);
            Spike(m, new Vector3(side * 0.52f, 0.12f, -0.30f), new Vector3(side * 0.9f, 0.25f, -0.55f), 0.26f, 0.055f, Vector3.up * 0.6f, 7, 0f);
            // a bony bump over the nostril
            Ellipsoid(m, new Vector3(side * 0.085f, 0.145f, 1.20f), new Vector3(0.045f, 0.03f, 0.07f), 5, 8, 0f);
            // the nostril itself: a dark patch
            Ellipsoid(m, new Vector3(side * 0.10f, 0.115f, 1.27f), new Vector3(0.03f, 0.02f, 0.035f), 4, 7, 1f);
        }
        // a ridge at the bridge of the nose and the crest of spikes along the back of the head
        Tube(m, Curve(new Vector3(0f, 0.20f, 1.28f), new Vector3(0f, 0.36f, 1.0f), new Vector3(0f, 0.40f, 0.60f), 8), Taper(8, 0.03f, 0.05f, 1f), 8, 0f, Vector3.up);
        float[] zs = { 0.55f, 0.25f, -0.05f, -0.35f, -0.65f, -0.92f };
        float[] hs = { 0.12f, 0.19f, 0.25f, 0.30f, 0.27f, 0.20f };
        for (int i = 0; i < zs.Length; i++)
        {
            float top = Interp(SkullSections, 1, zs[i]);
            Spike(m, new Vector3(0f, top - 0.05f, zs[i]), new Vector3(0f, 1f, -0.55f), hs[i] + 0.05f, 0.055f, new Vector3(0f, 0f, -1f), 7, 0f);
        }

        // upper teeth: two long fangs and small teeth along the lip
        foreach (float side in new[] { -1f, 1f })
        {
            Spike(m, new Vector3(side * 0.17f, -0.06f, 0.80f), new Vector3(side * 0.03f, -1f, -0.18f), 0.62f, 0.058f, new Vector3(0f, 0f, -1f), 8, 2f, 0.004f);
            float[] tz = { 0.08f, 0.28f, 0.48f, 0.64f, 1.0f, 1.14f };
            float[] tl = { 0.11f, 0.13f, 0.15f, 0.15f, 0.13f, 0.10f };
            for (int i = 0; i < tz.Length; i++)
            {
                float w = Interp(SkullSections, 0, tz[i]);
                float bottom = Interp(SkullSections, 2, tz[i]);
                Spike(m, new Vector3(side * w * 0.80f, bottom + 0.035f, tz[i]), new Vector3(-side * 0.12f, -1f, -0.15f), tl[i] + 0.035f, 0.024f, new Vector3(0f, 0f, -1f), 6, 2f, 0.003f);
            }
        }
        m.ComputeNormalsAndTangents();
        return m;
    }

    /// <summary>The lower jaw (everything is relative to the hinge, so rotating the piece about its origin opens the mouth).</summary>
    public static SnakeMeshData BuildJaw()
    {
        var m = new SnakeMeshData();
        // the inside (the top of the jaw) is flesh
        Loft(m, JawSections, 36, (z, deg) => (z > -0.32f && (deg < 40f || deg > 320f)) ? 1f : 0f);
        foreach (float side in new[] { -1f, 1f })
        {
            // spikes on the cheek, small teeth along the jaw
            Spike(m, new Vector3(side * 0.50f, -0.30f, -0.42f), new Vector3(side * 0.9f, -0.15f, -0.65f), 0.32f, 0.06f, new Vector3(0f, -0.2f, -1f), 7, 0f);
            Spike(m, new Vector3(side * 0.47f, -0.36f, -0.10f), new Vector3(side * 0.8f, -0.45f, -0.45f), 0.22f, 0.05f, new Vector3(0f, -0.2f, -1f), 7, 0f);
            float[] tz = { 0.0f, 0.22f, 0.46f, 0.70f, 0.92f, 1.08f };
            float[] tl = { 0.12f, 0.14f, 0.16f, 0.15f, 0.12f, 0.10f };
            for (int i = 0; i < tz.Length; i++)
            {
                float w = Interp(JawSections, 0, tz[i]);
                float top = Interp(JawSections, 1, tz[i]);
                Spike(m, new Vector3(side * w * 0.72f, top - 0.03f, tz[i]), new Vector3(side * 0.10f, 1f, 0.12f), tl[i] + 0.03f, 0.024f, new Vector3(0f, 0f, 1f), 6, 2f, 0.003f);
            }
        }
        m.Offset(new Vector3(0f, -HingeY, -HingeZ));
        m.ComputeNormalsAndTangents();
        return m;
    }

    /// <summary>The forked tongue: root at the origin, pointing along +z, 1.85 m long when fully out (the script scales it along z).</summary>
    public static SnakeMeshData BuildTongue()
    {
        var m = new SnakeMeshData();
        const int count = 12;
        var shaft = new Vector3[count];
        for (int i = 0; i < count; i++)
            shaft[i] = new Vector3(0f, 0.012f * Mathf.Sin(i * 0.4f), 1.35f * i / (count - 1));
        Tube(m, shaft, Taper(count, 0.038f, 0.024f, 1f), 8, 1f, Vector3.up);
        foreach (float side in new[] { -1f, 1f })
        {
            var prong = Curve(new Vector3(0f, 0f, 1.35f), new Vector3(side * 0.07f, 0f, 1.55f), new Vector3(side * 0.20f, 0.01f, 1.85f), 8);
            Tube(m, prong, Taper(8, 0.024f, 0.004f, 0.9f), 8, 1f, Vector3.up);
        }
        m.ComputeNormalsAndTangents();
        return m;
    }
}
