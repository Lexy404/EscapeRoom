using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the spider tunnel behind room 3 (prefab SpiderTunnel under Dungeon_Zone, dungeon space, floor y 0):
/// the rock is one closed surface (surface nets over a distance field: tunnels with elliptic cross-sections, the
/// lair as an ellipsoid with a hollow in its ceiling, pillars cut out), so the fork, the loop and the lair join
/// without seams. Then webs (corner sheets, torn hanging sheets, threads), cocoons, glowing egg sacs and the web
/// plug that closes the lair's passage (BurningWeb, burnt by Incendio). Run SpiderTunnelBuilder.Build().
/// </summary>
public static class SpiderTunnelBuilder
{
    const string MeshDir = "Assets/Art/Dungeon/Meshes/SpiderTunnel";
    const string TexDir = "Assets/Art/Dungeon/Textures";
    const string MatDir = "Assets/Materials/Dungeon/SpiderTunnel";
    const string PrefabPath = "Assets/Prefabs/Dungeon/SpiderTunnel.prefab";
    const string StalPrefabDir = "Assets/Prefabs/Dungeon/SpiderTunnel";
    const float Cell = 0.34f;

    // ---------------------------------------------------------------- layout (dungeon space)

    struct Node
    {
        public Vector2 p; public float w, h, yc;
        public Node(float x, float z, float w, float h, float yc) { p = new Vector2(x, z); this.w = w; this.h = h; this.yc = yc; }
    }

    struct Seg { public Node a, b; public int group; }

    static readonly List<Seg> s_Segs = new List<Seg>();
    // the nest: twice the floor of the first try, pushed further in so the plug's passage stays a passage
    static Vector3 s_Lair = new Vector3(-8f, 3f, 111.5f);
    static Vector3 s_LairR = new Vector3(10.6f, 6f, 12.1f);
    static Vector3 s_Hollow = new Vector3(-8f, 0f, 112.5f);
    static readonly Vector3[] s_Pillars = { new Vector3(-13f, 0.95f, 106.5f), new Vector3(-3.2f, 1.1f, 115.8f), new Vector3(-11.5f, 0.85f, 118.6f), new Vector3(-3.6f, 0.75f, 106.8f) };

    // the mouth starts inside room 3's north wall (z 70.0-70.4), wider and taller than its door (x +-1, arch ~3.2 m)
    static Node N0 = new Node(0f, 70.3f, 0.85f, 1.2f, 1.2f);
    static Node NA = new Node(0.1f, 72.9f, 1.55f, 2.0f, 1.0f);
    static Node N1 = new Node(0.25f, 75.6f, 1.25f, 1.6f, 1.05f);
    static Node N2 = new Node(0.85f, 79.4f, 2.8f, 3.0f, 2.2f);
    static Node N3 = new Node(1.6f, 84.2f, 3.2f, 3.4f, 2.45f);
    static Node N4 = new Node(0.8f, 89.6f, 3.0f, 3.2f, 2.3f);
    static Node L1 = new Node(-2.5f, 94.5f, 1.95f, 2.25f, 1.6f);
    static Node L2 = new Node(-4.8f, 99.0f, 1.9f, 2.25f, 1.6f);
    static Node L3 = new Node(-6.0f, 101.8f, 2.4f, 2.8f, 1.9f);
    static Node R1 = new Node(5.4f, 94.6f, 1.6f, 1.85f, 1.3f);
    static Node R2 = new Node(10.4f, 93.2f, 1.6f, 1.85f, 1.3f);
    static Node R3 = new Node(12.4f, 87.0f, 1.7f, 1.95f, 1.4f);
    static Node R4 = new Node(11.4f, 80.6f, 1.6f, 1.85f, 1.3f);
    static Node R5 = new Node(6.6f, 78.0f, 1.6f, 1.85f, 1.3f);
    static Node RJ = new Node(2.6f, 80.4f, 1.8f, 2.0f, 1.4f);

    static void Layout()
    {
        s_Segs.Clear();
        Add(N0, NA, 0); Add(NA, N1, 0); Add(N1, N2, 0); Add(N2, N3, 0); Add(N3, N4, 0);
        Add(N4, L1, 1); Add(L1, L2, 1); Add(L2, L3, 1);
        Add(N4, R1, 2); Add(R1, R2, 2); Add(R2, R3, 2); Add(R3, R4, 2); Add(R4, R5, 2); Add(R5, RJ, 2);
    }

    static void Add(Node a, Node b, int g) { s_Segs.Add(new Seg { a = a, b = b, group = g }); }

    /// <summary>How deep in the tunnel a point is: 0 at the mouth, about 0.4 at the fork and in the loop, 1 in the lair.
    /// Webs, moss and stalactites grow denser with it.</summary>
    static float Depth(Vector3 p)
    {
        float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(0.2f, 71.5f));
        return Mathf.Clamp01((d - 1.5f) / 35f);
    }

    /// <summary>Where the web plug hangs: in the passage to the lair, half way from L1 to L2.</summary>
    static Vector3 PlugCenter { get { var p = Vector2.Lerp(L1.p, L2.p, 0.5f); return new Vector3(p.x, 1.7f, p.y); } }

    // ---------------------------------------------------------------- distance field (negative = air)

    static float SegDist(Vector3 q, Seg s)
    {
        var p = new Vector2(q.x, q.z);
        var ab = s.b.p - s.a.p;
        float t = Mathf.Clamp01(Vector2.Dot(p - s.a.p, ab) / ab.sqrMagnitude);
        var c = s.a.p + ab * t;
        float w = Mathf.Lerp(s.a.w, s.b.w, t), h = Mathf.Lerp(s.a.h, s.b.h, t), yc = Mathf.Lerp(s.a.yc, s.b.yc, t);
        float dx = (p - c).magnitude / w, dy = (q.y - yc) / h;
        return (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(w, h);
    }

    static float SMin(float a, float b, float k)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
        return Mathf.Lerp(b, a, h) - k * h * (1f - h);
    }

    static float Field(Vector3 q)
    {
        float d = 1e9f;
        foreach (var s in s_Segs)
            d = SMin(d, SegDist(q, s), 0.9f);
        // the mouth hugs room 3's north door (2 m wide, straight sides to 1.6 m, round top to 2.6 m), a little wider,
        // so no wall shows round it from the tunnel; past the wall it flares into the cave
        float side = Mathf.Max(Mathf.Abs(q.x) - 1.07f, q.y - 1.6f);
        float round = new Vector2(q.x, q.y - 1.6f).magnitude - 1.07f;
        float door = Mathf.Max(Mathf.Min(side, round), q.z - 71.0f);
        d = SMin(d, door, 0.55f);
        var e = new Vector3((q.x - s_Lair.x) / s_LairR.x, (q.y - s_Lair.y) / s_LairR.y, (q.z - s_Lair.z) / s_LairR.z);
        d = SMin(d, (e.magnitude - 1f) * 6f, 1.4f);
        // the queen's hollow: a shaft up from the lair's ceiling
        float hy = Mathf.Clamp(q.y, 7.5f, 13f);
        float hollow = new Vector3(q.x - s_Hollow.x, q.y - hy, q.z - s_Hollow.z).magnitude - 1.75f;
        d = SMin(d, hollow, 1.0f);
        // rock pillars in the lair to hide behind
        foreach (var pl in s_Pillars)
        {
            float pd = new Vector2(q.x - pl.x, q.z - pl.z).magnitude - pl.y * (1f + 0.18f * Mathf.Abs(q.y - 2.4f) / 3f);
            d = Mathf.Max(d, -pd);
        }
        // the rock is rough: big bulges, smaller lumps, grit (none at the mouth, which must stay clear of room 3's door)
        float amp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(71.2f, 74.5f, q.z));
        float n = 0.42f * Noise(q * 0.42f) + 0.17f * Noise(q * 1.15f + new Vector3(31f, 7f, 3f)) + 0.055f * Noise(q * 3.1f + new Vector3(5f, 17f, 11f));
        d += amp * n * (q.y < 0.25f ? 0.4f : 1f);
        // the floor: flat enough to walk on
        // at the door it tucks 2 cm under room 3's floor (which ends at z 70.2): no gap, no flicker
        float sill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(70.3f, 70.9f, q.z));
        float floor = 0.025f * Noise(q * 1.7f) * sill - 0.02f * (1f - sill);
        d = Mathf.Max(d, floor - q.y);
        return d;
    }

    static Vector3 Grad(Vector3 q)
    {
        const float e = 0.05f;
        return new Vector3(Field(q + Vector3.right * e) - Field(q - Vector3.right * e),
            Field(q + Vector3.up * e) - Field(q - Vector3.up * e),
            Field(q + Vector3.forward * e) - Field(q - Vector3.forward * e)) / (2f * e);
    }

    // value noise in -1..1
    static float Hash(int x, int y, int z)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff * 2f - 1f;
    }

    static float Noise(Vector3 p)
    {
        int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
        float fx = p.x - x, fy = p.y - y, fz = p.z - z;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
        float a = Mathf.Lerp(Hash(x, y, z), Hash(x + 1, y, z), fx), b = Mathf.Lerp(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), fx);
        float c = Mathf.Lerp(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), fx), d = Mathf.Lerp(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), fx);
        return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
    }

    /// <summary>From p (in the air) along dir to the rock; returns the hit point (or p + dir * max).</summary>
    static Vector3 March(Vector3 p, Vector3 dir, float max = 14f)
    {
        float t = 0f;
        for (int i = 0; i < 200 && t < max; i++)
        {
            float d = Field(p + dir * t);
            if (d > -0.01f)
                return p + dir * t;
            t += Mathf.Max(0.03f, -d * 0.7f);
        }
        return p + dir * max;
    }

    // ---------------------------------------------------------------- surface nets

    static Mesh[] BuildRock(out int tris)
    {
        var min = new Vector3(-20.2f, -0.7f, 69.88f);
        var max = new Vector3(15.8f, 15.6f, 125.4f);
        int nx = Mathf.CeilToInt((max.x - min.x) / Cell) + 1, ny = Mathf.CeilToInt((max.y - min.y) / Cell) + 1, nz = Mathf.CeilToInt((max.z - min.z) / Cell) + 1;
        var f = new float[nx, ny, nz];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
                for (int k = 0; k < nz; k++)
                {
                    var q = min + new Vector3(i, j, k) * Cell;
                    float v = Field(q);
                    // the grid's border is rock, except where the mouth opens through room 3's north wall (k == 0)
                    if ((i == 0 || j == 0 || i == nx - 1 || j == ny - 1 || k == nz - 1) && v < 0.05f)
                        v = 0.05f;
                    f[i, j, k] = v;
                }
        var vid = new int[nx, ny, nz];
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        int[,] edges = { { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };
        var corner = new Vector3[8];
        var val = new float[8];
        for (int i = 0; i < nx - 1; i++)
            for (int j = 0; j < ny - 1; j++)
                for (int k = 0; k < nz - 1; k++)
                {
                    vid[i, j, k] = -1;
                    int neg = 0;
                    for (int c = 0; c < 8; c++)
                    {
                        int ci = i + (c & 1), cj = j + ((c >> 1) & 1), ck = k + ((c >> 2) & 1);
                        val[c] = f[ci, cj, ck];
                        corner[c] = min + new Vector3(ci, cj, ck) * Cell;
                        if (val[c] < 0f) neg++;
                    }
                    if (neg == 0 || neg == 8)
                        continue;
                    var sum = Vector3.zero;
                    int n = 0;
                    for (int e = 0; e < 12; e++)
                    {
                        float a = val[edges[e, 0]], b = val[edges[e, 1]];
                        if ((a < 0f) == (b < 0f))
                            continue;
                        float t = a / (a - b);
                        sum += Vector3.Lerp(corner[edges[e, 0]], corner[edges[e, 1]], t);
                        n++;
                    }
                    var pos = sum / n;
                    vid[i, j, k] = verts.Count;
                    verts.Add(pos);
                    var g = Grad(pos);
                    norms.Add(g.sqrMagnitude > 1e-8f ? -g.normalized : Vector3.up);
                }
        // quads: one per grid edge that crosses the surface, from the four cells around it
        var quads = new List<int>();
        var quadAir = new List<Vector3>();
        for (int i = 0; i < nx - 1; i++)
            for (int j = 0; j < ny - 1; j++)
                for (int k = 0; k < nz - 1; k++)
                {
                    float v0 = f[i, j, k];
                    for (int axis = 0; axis < 3; axis++)
                    {
                        int ai = axis == 0 ? 1 : 0, aj = axis == 1 ? 1 : 0, ak = axis == 2 ? 1 : 0;
                        float v1 = f[i + ai, j + aj, k + ak];
                        if ((v0 < 0f) == (v1 < 0f))
                            continue;
                        // the four cells sharing the edge (i,j,k)-(i+ai,...) lie at offsets -1/0 in the two other axes
                        int c0, c1, c2, c3;
                        if (axis == 0)
                        {
                            if (j == 0 || k == 0) continue;
                            c0 = vid[i, j - 1, k - 1]; c1 = vid[i, j, k - 1]; c2 = vid[i, j, k]; c3 = vid[i, j - 1, k];
                        }
                        else if (axis == 1)
                        {
                            if (i == 0 || k == 0) continue;
                            c0 = vid[i - 1, j, k - 1]; c1 = vid[i - 1, j, k]; c2 = vid[i, j, k]; c3 = vid[i, j, k - 1];
                        }
                        else
                        {
                            if (i == 0 || j == 0) continue;
                            c0 = vid[i - 1, j - 1, k]; c1 = vid[i, j - 1, k]; c2 = vid[i, j, k]; c3 = vid[i - 1, j, k];
                        }
                        if (c0 < 0 || c1 < 0 || c2 < 0 || c3 < 0)
                            continue;
                        // face the air: the side of the negative end of the edge
                        var air = new Vector3(ai, aj, ak) * (v0 < 0f ? -1f : 1f);
                        var nrm = Vector3.Cross(verts[c1] - verts[c0], verts[c2] - verts[c0]);
                        if (Vector3.Dot(nrm, air) < 0f)
                        {
                            int tmp = c1; c1 = c3; c3 = tmp;
                        }
                        quads.Add(c0); quads.Add(c1); quads.Add(c2); quads.Add(c3);
                        quadAir.Add(air);
                    }
                }
        // split into chunks of about 9 x 9 m for culling
        const float chunk = 9f;
        var buckets = new Dictionary<Vector2Int, List<int>>();
        var airOf = new Dictionary<Vector2Int, List<Vector3>>();
        for (int q = 0; q < quads.Count; q += 4)
        {
            var c = (verts[quads[q]] + verts[quads[q + 1]] + verts[quads[q + 2]] + verts[quads[q + 3]]) * 0.25f;
            var key = new Vector2Int(Mathf.FloorToInt(c.x / chunk), Mathf.FloorToInt(c.z / chunk));
            List<int> list;
            if (!buckets.TryGetValue(key, out list))
            {
                buckets[key] = list = new List<int>();
                airOf[key] = new List<Vector3>();
            }
            for (int a = 0; a < 4; a++) list.Add(quads[q + a]);
            airOf[key].Add(quadAir[q / 4]);
        }
        var meshes = new List<Mesh>();
        tris = 0;
        foreach (var kv in buckets)
        {
            var map = new Dictionary<int, int>();
            var mv = new List<Vector3>();
            var mn = new List<Vector3>();
            var idx = new List<int>();
            var l = kv.Value;
            var airs = airOf[kv.Key];
            for (int q = 0; q < l.Count; q += 4)
            {
                var air = airs[q / 4];
                int[] c = new int[4];
                for (int a = 0; a < 4; a++)
                {
                    int g;
                    if (!map.TryGetValue(l[q + a], out g))
                    {
                        g = mv.Count;
                        map[l[q + a]] = g;
                        mv.Add(verts[l[q + a]]);
                        mn.Add(norms[l[q + a]]);
                    }
                    c[a] = g;
                }
                // split the quad along its shorter diagonal; each triangle faces the air (the vertex normals)
                if ((mv[c[0]] - mv[c[2]]).sqrMagnitude <= (mv[c[1]] - mv[c[3]]).sqrMagnitude)
                {
                    Tri(idx, mv, mn, c[0], c[1], c[2], air); Tri(idx, mv, mn, c[0], c[2], c[3], air);
                }
                else
                {
                    Tri(idx, mv, mn, c[0], c[1], c[3], air); Tri(idx, mv, mn, c[1], c[2], c[3], air);
                }
            }
            // at sharp creases (floor against wall, pillar foot) the field's gradient lies: there the faces' own normals count
            var faceN = new Vector3[mv.Count];
            for (int i = 0; i < idx.Count; i += 3)
            {
                var fc = Vector3.Cross(mv[idx[i + 1]] - mv[idx[i]], mv[idx[i + 2]] - mv[idx[i]]);
                faceN[idx[i]] += fc; faceN[idx[i + 1]] += fc; faceN[idx[i + 2]] += fc;
            }
            for (int i = 0; i < mv.Count; i++)
            {
                var fn = faceN[i].sqrMagnitude > 1e-12f ? faceN[i].normalized : mn[i];
                float agree = Vector3.Dot(fn, mn[i]);
                if (agree < 0.8f)
                    mn[i] = Vector3.Slerp(fn, mn[i], Mathf.Clamp01(agree / 0.8f) * 0.5f).normalized;
            }
            var m = new Mesh { name = "SpiderTunnel_Rock_" + kv.Key.x + "_" + kv.Key.y };
            m.indexFormat = mv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(mv);
            m.SetNormals(mn);
            m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            tris += idx.Count / 3;
            meshes.Add(m);
        }
        return meshes.ToArray();
    }

    /// <summary>A triangle facing the air: by the grid edge it came from (air = towards the edge's air end), which is
    /// right even at sharp creases; by the vertex normals only when the triangle stands edge-on to it.</summary>
    static void Tri(List<int> idx, List<Vector3> v, List<Vector3> n, int a, int b, int c, Vector3 air)
    {
        var face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        float side = Vector3.Dot(face, air);
        if (Mathf.Abs(side) < 0.15f * face.magnitude)
            side = Vector3.Dot(face, n[a] + n[b] + n[c]);
        if (side < 0f) { int t = b; b = c; c = t; }
        idx.Add(a); idx.Add(b); idx.Add(c);
    }

    // ---------------------------------------------------------------- webs

    static System.Random s_Rnd;
    static float R(float a, float b) { return a + (float)s_Rnd.NextDouble() * (b - a); }

    /// <summary>A sagging sheet between four points (a b = upper edge, d c = lower edge), grid res x res, both sides.
    /// uv rect in the web atlas.</summary>
    static void Sheet(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 sag, Rect r, int res = 5)
    {
        int start = v.Count;
        for (int y = 0; y <= res; y++)
            for (int x = 0; x <= res; x++)
            {
                float u = x / (float)res, w = y / (float)res;
                var p = Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), w);
                p += sag * (4f * u * (1f - u)) * (4f * w * (1f - w));
                p += new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)) * 0.03f;
                v.Add(p);
                uv.Add(new Vector2(r.xMin + r.width * u, r.yMax - r.height * w));
            }
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                int i0 = start + y * (res + 1) + x, i1 = i0 + 1, i2 = i0 + res + 1, i3 = i2 + 1;
                t.Add(i0); t.Add(i1); t.Add(i3); t.Add(i0); t.Add(i3); t.Add(i2);
            }
    }

    /// <summary>Makes a one-sided mesh two-sided: the back side gets its own vertices with the normals turned round
    /// (shared vertices would average the normals of both sides to nothing).</summary>
    static Mesh TwoSided(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
    {
        var m = new Mesh { name = name };
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals();
        var n = new List<Vector3>(m.normals);
        int count = v.Count;
        var v2 = new List<Vector3>(v); var uv2 = new List<Vector2>(uv); var n2 = new List<Vector3>(n); var t2 = new List<int>(t);
        for (int i = 0; i < count; i++) { v2.Add(v[i]); uv2.Add(uv[i]); n2.Add(-n[i]); }
        for (int i = 0; i < t.Count; i += 3) { t2.Add(t[i] + count); t2.Add(t[i + 2] + count); t2.Add(t[i + 1] + count); }
        m.Clear();
        m.indexFormat = v2.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        m.SetVertices(v2); m.SetUVs(0, uv2); m.SetNormals(n2); m.SetTriangles(t2, 0);
        m.RecalculateBounds();
        return m;
    }

    /// <summary>A sagging silk thread from a to b: two crossed ribbons.</summary>
    static void Thread(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, float sag, float width)
    {
        const int n = 8;
        var along = (b - a).normalized;
        var side1 = Vector3.Cross(along, Vector3.up).normalized;
        if (side1.sqrMagnitude < 0.01f) side1 = Vector3.right;
        var side2 = Vector3.Cross(along, side1).normalized;
        foreach (var side in new[] { side1, side2 })
        {
            int start = v.Count;
            for (int i = 0; i <= n; i++)
            {
                float s = i / (float)n;
                var p = Vector3.Lerp(a, b, s) + Vector3.down * sag * 4f * s * (1f - s);
                v.Add(p - side * width * 0.5f); uv.Add(new Vector2(0.5f + 0.5f * s, 0.0f));
                v.Add(p + side * width * 0.5f); uv.Add(new Vector2(0.5f + 0.5f * s, 0.022f));
            }
            for (int i = 0; i < n; i++)
            {
                int i0 = start + i * 2;
                t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 3); t.Add(i0); t.Add(i0 + 3); t.Add(i0 + 2);
            }
        }
    }

    static IEnumerable<Vector3> PathSamples(float step)
    {
        foreach (var s in s_Segs)
        {
            float len = (s.b.p - s.a.p).magnitude;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / step));
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                var p = Vector2.Lerp(s.a.p, s.b.p, t);
                yield return new Vector3(p.x, Mathf.Lerp(s.a.yc, s.b.yc, t), p.y);
            }
        }
    }

    static Vector3 PathDir(Vector3 p)
    {
        float best = 1e9f;
        var dir = Vector3.forward;
        foreach (var s in s_Segs)
        {
            var q = new Vector2(p.x, p.z);
            var ab = s.b.p - s.a.p;
            float t = Mathf.Clamp01(Vector2.Dot(q - s.a.p, ab) / ab.sqrMagnitude);
            float d = (q - (s.a.p + ab * t)).sqrMagnitude;
            if (d < best) { best = d; dir = new Vector3(ab.x, 0f, ab.y).normalized; }
        }
        return dir;
    }

    static Vector3 NearestOnPath(Vector3 p)
    {
        float best = 1e9f;
        var at = p;
        foreach (var s in s_Segs)
        {
            var q = new Vector2(p.x, p.z);
            var ab = s.b.p - s.a.p;
            float t = Mathf.Clamp01(Vector2.Dot(q - s.a.p, ab) / ab.sqrMagnitude);
            var c = s.a.p + ab * t;
            float d = (q - c).sqrMagnitude;
            if (d < best) { best = d; at = new Vector3(c.x, p.y, c.y); }
        }
        return at;
    }

    static Mesh BuildWebs(out Mesh threads)
    {
        s_Rnd = new System.Random(5);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        var tv = new List<Vector3>(); var tuv = new List<Vector2>(); var tt = new List<int>();
        var dense = new Rect(0f, 0.02f, 0.5f, 0.98f);
        var torn = new Rect(0.5f, 0.05f, 0.5f, 0.95f);
        var plug = PlugCenter;
        int side = 1;
        foreach (var p in PathSamples(1.4f))
        {
            if (p.z < 72.6f || (p - plug).magnitude < 2.2f)
                continue;
            float depth = Depth(p);
            if (R(0f, 1f) > 0.45f + 0.55f * depth)
                continue;
            var fwd = PathDir(p);
            var right = Vector3.Cross(Vector3.up, fwd).normalized;
            side = s_Rnd.NextDouble() < 0.7 ? -side : side;
            var lat = right * side;
            // corner sheets: from the wall up to the ceiling, over 1.6-2.6 m of tunnel; deep in, in both corners
            for (int corner = 0; corner < (depth > 0.55f && s_Rnd.NextDouble() < depth ? 2 : 1); corner++)
            if (s_Rnd.NextDouble() < 0.8)
            {
                if (corner == 1) lat = -lat;
                float len = R(1.6f, 2.6f);
                var p0 = p - fwd * len * 0.5f; var p1 = p + fwd * len * 0.5f;
                var w0 = March(p0, (lat * 1f + Vector3.up * R(0.35f, 0.8f)).normalized);
                var w1 = March(p1, (lat * 1f + Vector3.up * R(0.35f, 0.8f)).normalized);
                var c0 = March(p0, (lat * R(0.15f, 0.45f) + Vector3.up).normalized);
                var c1 = March(p1, (lat * R(0.15f, 0.45f) + Vector3.up).normalized);
                var mid = (w0 + w1 + c0 + c1) * 0.25f;
                var sag = (p - mid).normalized * R(0.06f, 0.22f) + Vector3.down * R(0.02f, 0.12f);
                Sheet(v, uv, t, c0, c1, w1, w0, sag, dense);
            }
            // torn sheet hanging from the ceiling, lower edge high enough to walk under
            if (s_Rnd.NextDouble() < 0.25 + 0.45 * depth)
            {
                var top = March(p + lat * R(0.3f, 1.2f), Vector3.up);
                float width = R(1.2f, 2.4f);
                var across = Quaternion.AngleAxis(R(-35f, 35f), Vector3.up) * right;
                float drop = Mathf.Min(R(1.0f, 1.9f), top.y - 2.3f);
                if (drop > 0.5f)
                {
                    var a = March(top - across * width * 0.5f + Vector3.down * 0.3f, Vector3.up, 3f);
                    var b = March(top + across * width * 0.5f + Vector3.down * 0.3f, Vector3.up, 3f);
                    Sheet(v, uv, t, a, b, b + Vector3.down * drop, a + Vector3.down * drop * R(0.7f, 1f), fwd * R(-0.2f, 0.2f), torn, 4);
                }
            }
            // threads across the tunnel, above head height
            int nThreads = s_Rnd.NextDouble() < 0.4 + 0.5 * depth ? s_Rnd.Next(1, 3 + Mathf.RoundToInt(depth * 2f)) : 0;
            for (int i = 0; i < nThreads; i++)
            {
                var o = p + Vector3.up * R(0.4f, 1.8f) + fwd * R(-1f, 1f);
                if (o.y < 2.4f) o.y = 2.4f;
                var a = March(o, (right + Vector3.up * R(-0.3f, 0.5f) + fwd * R(-0.4f, 0.4f)).normalized);
                var b = March(o, (-right + Vector3.up * R(-0.3f, 0.5f) + fwd * R(-0.4f, 0.4f)).normalized);
                if ((a - b).magnitude > 1f)
                    Thread(tv, tuv, tt, a, b, R(0.08f, 0.4f), R(0.006f, 0.012f));
            }
        }
        // the lair: big sheets under the ceiling and threads everywhere
        for (int i = 0; i < 70; i++)
        {
            var o = s_Lair + new Vector3(R(-8f, 8f), R(-0.5f, 2.4f), R(-9.5f, 9.5f));
            if (Field(o) > -0.5f) continue;
            var dirA = Random3(); var dirB = Random3();
            var a = March(o, (dirA + Vector3.up * 0.8f).normalized);
            var b = March(o, (dirB + Vector3.up * 0.8f).normalized);
            if ((a - b).magnitude > 1.2f && Mathf.Min(a.y, b.y) > 2.4f)
                Thread(tv, tuv, tt, a, b, R(0.2f, 0.9f), R(0.008f, 0.016f));
            if (i % 2 == 0)
            {
                var c0 = March(o, (dirA + Vector3.up * 2.2f).normalized);
                var c1 = March(o, (dirB + Vector3.up * 2.2f).normalized);
                var w0 = March(o, (dirA * 1.5f + Vector3.up * 0.25f).normalized);
                var w1 = March(o, (dirB * 1.5f + Vector3.up * 0.25f).normalized);
                if (Mathf.Min(w0.y, w1.y) > 2.0f && (c0 - c1).magnitude < 7f)
                    Sheet(v, uv, t, c0, c1, w1, w0, Vector3.down * R(0.2f, 0.5f), dense);
            }
        }
        // a funnel of silk around the hollow's mouth
        for (int i = 0; i < 8; i++)
        {
            float a0 = i * 45f + R(-8, 8), a1 = a0 + 45f;
            var d0 = Quaternion.AngleAxis(a0, Vector3.up) * Vector3.forward;
            var d1 = Quaternion.AngleAxis(a1, Vector3.up) * Vector3.forward;
            var hc = new Vector3(s_Hollow.x, 8.4f, s_Hollow.z);
            var up0 = March(hc, (d0 + Vector3.up * 0.9f).normalized);
            var up1 = March(hc, (d1 + Vector3.up * 0.9f).normalized);
            var lo0 = March(hc + Vector3.down * 1.2f, (d0 + Vector3.up * 0.25f).normalized);
            var lo1 = March(hc + Vector3.down * 1.2f, (d1 + Vector3.up * 0.25f).normalized);
            if (i % 3 != 2)
                Sheet(v, uv, t, up0, up1, lo1, lo0, Vector3.down * 0.4f, i % 2 == 0 ? dense : torn);
        }
        threads = TwoSided("SpiderTunnel_Threads", tv, tuv, tt);
        return TwoSided("SpiderTunnel_Webs", v, uv, t);
    }

    /// <summary>A carpet of web lying on the rock: a grid in the rock's tangent plane, every vertex pressed onto the
    /// surface and lifted a few centimetres off it. One-sided, facing the air.</summary>
    static void Carpet(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 hit, float size, Rect r)
    {
        var n = -Grad(hit).normalized;
        var t1 = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        var t2 = Vector3.Cross(n, t1);
        float rot = R(0f, Mathf.PI * 2f);
        var a1 = t1 * Mathf.Cos(rot) + t2 * Mathf.Sin(rot);
        var a2 = Vector3.Cross(n, a1);
        const int res = 5;
        int start = v.Count;
        float sx = size * R(0.8f, 1.25f), sy = size * R(0.6f, 1f);
        float cell = Mathf.Max(sx, sy) / res;
        for (int y = 0; y <= res; y++)
            for (int x = 0; x <= res; x++)
            {
                float u = x / (float)res, w = y / (float)res;
                var q = hit + a1 * (u - 0.5f) * sx + a2 * (w - 0.5f) * sy;
                var on = March(q + n * 0.7f, -n, 2.5f);
                var nn = -Grad(on).normalized;
                v.Add(on + nn * R(0.03f, 0.06f));
                uv.Add(new Vector2(r.xMin + r.width * u, r.yMin + r.height * w));
            }
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                int i0 = start + y * (res + 1) + x, i1 = i0 + 1, i2 = i0 + res + 1, i3 = i2 + 1;
                // facing the air: wind so the triangle's normal points along n
                bool flip = Vector3.Dot(Vector3.Cross(v[i1] - v[i0], v[i3] - v[i0]), n) <= 0f;
                CarpetTri(v, t, i0, flip ? i3 : i1, flip ? i1 : i3, cell);
                CarpetTri(v, t, i0, flip ? i2 : i3, flip ? i3 : i2, cell);
            }
    }

    /// <summary>One carpet triangle, unless it folded over a crease: stretched far beyond its grid cell, or turned
    /// away from the rock under it (it would show dark).</summary>
    static void CarpetTri(List<Vector3> v, List<int> t, int a, int b, int c, float cell)
    {
        float max = cell * 2.2f;
        // never out through the door into room 3
        if (v[a].z < 70.5f || v[b].z < 70.5f || v[c].z < 70.5f)
            return;
        if ((v[a] - v[b]).magnitude > max || (v[b] - v[c]).magnitude > max || (v[c] - v[a]).magnitude > max)
            return;
        var face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        if (face.sqrMagnitude < 1e-10f)
            return;
        var rockN = -Grad((v[a] + v[b] + v[c]) / 3f).normalized;
        if (Vector3.Dot(face.normalized, rockN) < 0.35f)
            return;
        t.Add(a); t.Add(b); t.Add(c);
    }

    static Mesh BuildCarpets()
    {
        s_Rnd = new System.Random(9);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        var dense = new Rect(0f, 0.02f, 0.5f, 0.98f);
        var plug = PlugCenter;
        foreach (var p in PathSamples(1.5f))
        {
            if (p.z < 71.4f || (p - plug).magnitude < 1.6f)
                continue;
            var fwd = PathDir(p);
            var right = Vector3.Cross(Vector3.up, fwd).normalized;
            int n = s_Rnd.Next(1, 3) + Mathf.RoundToInt(Depth(p) * 4f);
            for (int i = 0; i < n; i++)
            {
                // walls and ceiling, not the floor: angle from straight up, -115..115 degrees around the path
                float ang = R(-115f, 115f) * Mathf.Deg2Rad;
                var dir = (Vector3.up * Mathf.Cos(ang) + right * Mathf.Sin(ang) + fwd * R(-0.3f, 0.3f)).normalized;
                var hit = March(p, dir);
                if (-Grad(hit).normalized.y > 0.55f)
                    continue;
                Carpet(v, uv, t, hit, R(1.3f, 2.6f), dense);
            }
        }
        // the lair: thick with web on walls and ceiling
        for (int i = 0; i < 240; i++)
        {
            var o = s_Lair + new Vector3(R(-6f, 6f), R(-1.2f, 1.8f), R(-7.5f, 7.5f));
            if (Field(o) > -0.6f) continue;
            var dir = new Vector3(R(-1f, 1f), R(-0.25f, 1f), R(-1f, 1f)).normalized;
            var hit = March(o, dir, 16f);
            if (-Grad(hit).normalized.y > 0.55f)
                continue;
            Carpet(v, uv, t, hit, R(1.8f, 3.2f), dense);
        }
        var m = new Mesh { name = "SpiderTunnel_Carpets" };
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Vector3 Random3()
    {
        var d = new Vector3(R(-1, 1), 0f, R(-1, 1));
        return d.sqrMagnitude < 0.01f ? Vector3.forward : d.normalized;
    }

    /// <summary>The plug: three curved layers that fill the passage's cross-section (each vertex pushed out to the rock).</summary>
    static Mesh BuildPlugLayer(Vector3 center, Vector3 fwd, float offset, float bulge, int seed)
    {
        s_Rnd = new System.Random(seed);
        var right = Vector3.Cross(Vector3.up, fwd).normalized;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const int rings = 6, spokes = 18;
        var c = center + fwd * offset;
        v.Add(c + fwd * bulge); uv.Add(new Vector2(0.5f, 0.5f));
        for (int r = 1; r <= rings; r++)
            for (int s = 0; s < spokes; s++)
            {
                float ang = s / (float)spokes * Mathf.PI * 2f;
                var dir = (right * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang)).normalized;
                var wall = March(c, dir, 5f);
                float reach = (wall - c).magnitude + 0.25f;
                float k = r / (float)rings;
                var p = c + dir * reach * k + fwd * bulge * (1f - k * k) + new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)) * 0.06f * k;
                if (p.y < -0.05f) p.y = -0.05f;
                v.Add(p);
                uv.Add(new Vector2(0.5f + 0.5f * k * Mathf.Cos(ang), 0.5f + 0.5f * k * Mathf.Sin(ang)));
            }
        for (int s = 0; s < spokes; s++)
        {
            int a = 1 + s, b = 1 + (s + 1) % spokes;
            t.Add(0); t.Add(a); t.Add(b);
        }
        for (int r = 1; r < rings; r++)
            for (int s = 0; s < spokes; s++)
            {
                int a = 1 + (r - 1) * spokes + s, b = 1 + (r - 1) * spokes + (s + 1) % spokes;
                int c2 = 1 + r * spokes + s, d = 1 + r * spokes + (s + 1) % spokes;
                t.Add(a); t.Add(c2); t.Add(d); t.Add(a); t.Add(d); t.Add(b);
            }
        return TwoSided("SpiderTunnel_Plug_" + seed, v, uv, t);
    }

    const string CorpsePath = "Assets/Art/Dungeon/Models/CocoonCorpse/";

    /// <summary>The cocoon with a dead body in it (Meshy AI model, CC BY 4.0) cut down for the Quest: the importer's
    /// own simplified level (MeshLodUtility) lod of it as a mesh of its own, the model's turn and scale baked in,
    /// the pivot at its top middle (it hangs from there, along -y), length 1 m.</summary>
    static Mesh BuildCorpseMesh(int lod)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(CorpsePath + "CocoonCorpse.fbx");
        if (imp.importAnimation || imp.materialImportMode != ModelImporterMaterialImportMode.None || imp.isReadable)
        {
            imp.importAnimation = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = false;
            imp.SaveAndReimport();
        }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(CorpsePath + "CocoonCorpse.fbx");
        var src = model.GetComponentInChildren<MeshFilter>().sharedMesh;
        var mf = model.GetComponentInChildren<MeshFilter>().transform;
        var tmp = Object.Instantiate(src);
        MeshLodUtility.GenerateMeshLods(tmp, lod);
        var all = tmp.GetIndices(0, Mathf.Min(lod, tmp.lodCount - 1), true);
        var pos = tmp.vertices; var nor = tmp.normals; var uv = tmp.uv; var tan = tmp.tangents;
        Object.DestroyImmediate(tmp);
        // the model's own turn and scale (the importer puts them on its node)
        var mtx = Matrix4x4.TRS(Vector3.zero, mf.localRotation, mf.localScale);
        var map = new Dictionary<int, int>();
        var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var tg = new List<Vector4>(); var t = new List<int>();
        for (int i = 0; i < all.Length; i++)
        {
            int k = all[i], j;
            if (!map.TryGetValue(k, out j))
            {
                j = v.Count; map[k] = j;
                v.Add(mtx.MultiplyPoint3x4(pos[k]));
                n.Add(mtx.MultiplyVector(nor[k]).normalized);
                u.Add(uv[k]);
                if (tan.Length > 0) { var d = mtx.MultiplyVector(tan[k]).normalized; tg.Add(new Vector4(d.x, d.y, d.z, tan[k].w)); }
            }
            t.Add(j);
        }
        // pivot at the top middle, 1 m long
        var b = new Bounds(v[0], Vector3.zero);
        foreach (var p in v) b.Encapsulate(p);
        float sc = 1f / b.size.y;
        var top = new Vector3(b.center.x, b.max.y, b.center.z);
        for (int i = 0; i < v.Count; i++) v[i] = (v[i] - top) * sc;
        var m = new Mesh { name = "SpiderTunnel_CocoonCorpse_L" + lod };
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u);
        m.SetTriangles(t, 0);
        if (tg.Count == v.Count) m.SetTangents(tg); else m.RecalculateTangents();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>The far wall of the nest, behind the half circle of eggs, is cracked: room 4 lies behind it and its
    /// warm light comes through. A glowing jagged crack (main crack + branches, each a ribbon soft at its edges, with
    /// a wider faint halo), shafts of light from it into the nest and drifting dust (LightCrack). This is the wall the
    /// queen will break. Returns the crack's foot on the wall (y = 2) and the wall's normal (into the nest).</summary>
    static GameObject BuildLightCrack(Transform parent, Color warm, out Vector3 wall, out Vector3 nrm)
    {
        s_Rnd = new System.Random(131);
        var mid = new Vector3(s_Lair.x, 2f, s_Lair.z);
        var entry = new Vector3(L3.p.x, 2f, L3.p.y);
        var inward = mid - entry; inward.y = 0f; inward.Normalize();
        // between the middle clutches of the far half circle (0 and 26 degrees)
        var dir = Quaternion.AngleAxis(13f, Vector3.up) * inward;
        wall = March(mid, dir, 20f);
        nrm = -Grad(wall); nrm.y = 0f; nrm.Normalize();
        var n = nrm;
        var side = Vector3.Cross(Vector3.up, nrm).normalized;
        var foot = new Vector3(wall.x, 0f, wall.z);
        System.Func<float, float, Vector3> onWall = (u, v) =>
        {
            var q = March(foot + side * u + Vector3.up * v + n * 1.5f, -n, 4f);
            return q + n * 0.035f;
        };
        var root = new GameObject("CrackedWall");
        root.transform.SetParent(parent, false);

        // the crack: an angular main line up the wall (straight runs, sharp turns) and many short branches off it
        var lines = new List<List<Vector3>>(); var widths = new List<List<float>>();
        var main = new List<Vector3>(); var mainW = new List<float>();
        var mainUV = new List<Vector2>();
        float u0 = 0f, v0 = 0.05f;
        while (v0 < 4.4f)
        {
            mainUV.Add(new Vector2(u0, v0));
            // a straight run, then a sharp turn
            float a = R(-55f, 55f) * Mathf.Deg2Rad;
            float run = R(0.18f, 0.5f);
            u0 += Mathf.Sin(a) * run;
            v0 += Mathf.Abs(Mathf.Cos(a)) * run + 0.04f;
        }
        for (int i = 0; i < mainUV.Count; i++)
        {
            float k = i / (float)(mainUV.Count - 1);
            main.Add(onWall(mainUV[i].x, mainUV[i].y));
            mainW.Add(0.012f + 0.035f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 0.95f, k)) * R(0.6f, 1.3f));
        }
        lines.Add(main); widths.Add(mainW);
        for (int b = 0; b < 14; b++)
        {
            int at = s_Rnd.Next(1, mainUV.Count - 1);
            float cu = mainUV[at].x, cv = mainUV[at].y;
            float baseAng = (s_Rnd.NextDouble() < 0.5 ? -1f : 1f) * R(40f, 110f);
            int segs = s_Rnd.Next(2, 5);
            var br = new List<Vector3>(); var bw = new List<float>();
            for (int i = 0; i <= segs; i++)
            {
                float k = i / (float)segs;
                br.Add(onWall(cu, cv));
                bw.Add(mainW[at] * 0.55f * (1f - k) + 0.003f);
                float a = (baseAng + R(-40f, 40f)) * Mathf.Deg2Rad;
                float run = R(0.1f, 0.32f);
                cu += Mathf.Sin(a) * run;
                cv += Mathf.Cos(a) * run;
            }
            lines.Add(br); widths.Add(bw);
        }
        var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
        System.Action<List<Vector3>, List<float>, float, float, Color> ribbon = (pts, ws, scale, alpha, core) =>
        {
            for (int i = 0; i < pts.Count; i++)
            {
                var tan = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                var sd = Vector3.Cross(n, tan).normalized * ws[i] * scale;
                int s0 = v.Count;
                v.Add(pts[i] - sd); v.Add(pts[i] + n * 0.005f); v.Add(pts[i] + sd);
                c.Add(new Color(core.r, core.g, core.b, 0f)); c.Add(new Color(core.r, core.g, core.b, alpha)); c.Add(new Color(core.r, core.g, core.b, 0f));
                if (i == 0) continue;
                int p0 = s0 - 3;
                t.Add(p0); t.Add(p0 + 1); t.Add(s0 + 1); t.Add(p0); t.Add(s0 + 1); t.Add(s0);
                t.Add(p0 + 1); t.Add(p0 + 2); t.Add(s0 + 2); t.Add(p0 + 1); t.Add(s0 + 2); t.Add(s0 + 1);
            }
        };
        for (int i = 0; i < lines.Count; i++)
        {
            ribbon(lines[i], widths[i], 6f, 0.18f, new Color(1f, 0.55f, 0.25f));
            ribbon(lines[i], widths[i], 1f, 1f, new Color(1f, 0.9f, 0.7f));
        }
        var crackMesh = new Mesh { name = "SpiderTunnel_LightCrack" };
        crackMesh.SetVertices(v); crackMesh.SetColors(c); crackMesh.SetTriangles(t, 0);
        crackMesh.RecalculateNormals(); crackMesh.RecalculateBounds();
        var glowMat = Mat("M_LightCrack", "Assets/Materials/Dungeon/Props/M_Cobweb.mat", m =>
        {
            m.shader = Shader.Find("EscapeRoom/Glow");
            m.SetTexture("_MainTex", null); // the shader's default white
            m.SetColor("_Color", warm);
        });
        var crack = Part("Crack", root.transform, SaveMesh(crackMesh), glowMat, false);

        // shafts of light from the crack into the nest, a little downwards and fanned out
        var sv2 = new List<Vector3>(); var sn = new List<Vector3>(); var suv = new List<Vector2>(); var st = new List<int>();
        // from the upper part of the crack, nearly level: they fade out in the air above the eggs
        int last = main.Count - 1;
        int[] from = { last * 4 / 10, last * 55 / 100, last * 7 / 10, last * 85 / 100 };
        foreach (int fi in from)
        {
            var o = main[fi] - n * 0.05f;
            var d = (n + side * R(-0.35f, 0.35f) + Vector3.down * R(0.02f, 0.14f)).normalized;
            float len = R(5f, 8f), r0 = R(0.08f, 0.16f), r1 = R(0.6f, 1.1f);
            var ax = Vector3.Cross(d, Vector3.up).normalized;
            var ay = Vector3.Cross(ax, d).normalized;
            const int sides = 12, rings = 6;
            int s0 = sv2.Count;
            for (int r = 0; r <= rings; r++)
            {
                float k = r / (float)rings;
                float rad = Mathf.Lerp(r0, r1, k);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    var radial = ax * Mathf.Cos(a) + ay * Mathf.Sin(a);
                    sv2.Add(o + d * (len * k) + radial * rad);
                    sn.Add(radial);
                    suv.Add(new Vector2(i / (float)sides, k));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = s0 + r * (sides + 1) + i, b = a + 1, e = a + sides + 1, f = e + 1;
                    st.Add(a); st.Add(e); st.Add(f); st.Add(a); st.Add(f); st.Add(b);
                }
        }
        var shaftMesh = new Mesh { name = "SpiderTunnel_LightShafts" };
        shaftMesh.SetVertices(sv2); shaftMesh.SetNormals(sn); shaftMesh.SetUVs(0, suv); shaftMesh.SetTriangles(st, 0);
        shaftMesh.RecalculateBounds();
        var shaftMat = Mat("M_LightShaft", "Assets/Materials/Dungeon/Props/M_Cobweb.mat", m =>
        {
            m.shader = Shader.Find("EscapeRoom/LightShaft");
            m.SetColor("_Color", warm);
            m.SetFloat("_Intensity", 0.09f);
            m.SetFloat("_EdgePower", 4f);
        });
        var shafts = Part("Shafts", root.transform, SaveMesh(shaftMesh), shaftMat, false);

        var lc = root.AddComponent<LightCrack>();
        var dust = new Bounds(foot + Vector3.up * 2f + n * 3.5f, new Vector3(4f, 3.5f, 7f));
        lc.Setup(new[] { crack.GetComponent<Renderer>(), shafts.GetComponent<Renderer>() }, warm, dust, Quaternion.LookRotation(n));
        return root;
    }

    /// <summary>Clusters of glowing fungi (room 2's glowing mushroom materials on Flora's mushrooms) with patches of
    /// glowing moss round them, along both sides of the lair: at the foot of the walls and up on them, none by the
    /// crack or the way in. Their light is baked into a 3D texture over the lair (rgb = square root of the light, as
    /// RoomLighting's glow map wants it); returns it and the box it fills.</summary>
    static Texture3D BuildSideGlow(Transform parent, Material mossMat, out Bounds box)
    {
        s_Rnd = new System.Random(149);
        var rng = new System.Random(150);
        // room 2's glowing mushrooms, twice as bright here (copies: room 2 keeps its own)
        System.Func<string, string, Material> brighter = (name, from) => Mat(name, from, m =>
            m.SetColor("_SelfLight", AssetDatabase.LoadAssetAtPath<Material>(from).GetColor("_SelfLight") * 2f));
        var mats = new[] { brighter("M_NestMushroomTeal", "Assets/Materials/Dungeon/Room2/M_Room2_MushroomTeal.mat"),
            brighter("M_NestMushroomBlue", "Assets/Materials/Dungeon/Room2/M_Room2_MushroomBlue.mat") };
        var tints = new[] { new Color(0.3f, 0.95f, 0.8f), new Color(0.35f, 0.6f, 1f) };
        var builders = new[] { new MeshBuilder(), new MeshBuilder() };
        var mv = new List<Vector3>(); var muv = new List<Vector2>(); var mt = new List<int>();
        var full = new Rect(0f, 0f, 1f, 1f);
        var srcPos = new List<Vector3>(); var srcCol = new List<Color>();
        var mid = new Vector3(s_Lair.x, 2f, s_Lair.z);
        var entry = new Vector3(L3.p.x, 2f, L3.p.y);
        var inward = mid - entry; inward.y = 0f; inward.Normalize();
        Flora.Seat seat = (ref Vector3 foot, ref Vector3 up) =>
        {
            var q = March(foot + up * 0.3f, -up, 0.9f);
            if (Field(q) < -0.05f)
                return false;
            foot = q;
            up = (up - Grad(q).normalized).normalized;
            return true;
        };
        // candidates all round the lair's walls at four heights and round every pillar; then the ones kept are spread
        // evenly (none nearer than spacing to another), so no stretch of wall is left in the dark
        var cand = new List<KeyValuePair<Vector3, Vector3>>();
        float[] heights = { 0.35f, 1.1f, 2.1f, 3.2f };
        for (float ang = -180f; ang < 180f; ang += 5f)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(ang, 13f)) < 13f || Mathf.Abs(Mathf.DeltaAngle(ang, 180f)) < 10f)
                continue; // the crack keeps its own light; the way in stays clear
            var dir = Quaternion.AngleAxis(ang + R(-2f, 2f), Vector3.up) * inward;
            foreach (float h in heights)
            {
                var hit = March(new Vector3(mid.x, h + R(-0.15f, 0.15f), mid.z), dir, 16f);
                var n = -Grad(hit).normalized;
                if (h > 1f && Mathf.Abs(n.y) > 0.7f)
                    continue;
                cand.Add(new KeyValuePair<Vector3, Vector3>(hit, n));
            }
        }
        foreach (var pl in s_Pillars)
            for (float ang = 0f; ang < 360f; ang += 30f)
            {
                var dir = Quaternion.AngleAxis(ang, Vector3.up) * Vector3.forward;
                foreach (float h in new[] { 0.35f, 1.4f, 2.6f })
                {
                    var start = new Vector3(pl.x, h, pl.z) + dir * 3f;
                    if (Field(start) > -0.2f)
                        continue;
                    var hit = March(start, -dir, 3f);
                    cand.Add(new KeyValuePair<Vector3, Vector3>(hit, -Grad(hit).normalized));
                }
            }
        // shuffled, then thinned out evenly
        for (int i = cand.Count - 1; i > 0; i--)
        {
            int j = s_Rnd.Next(i + 1);
            var tmp = cand[i]; cand[i] = cand[j]; cand[j] = tmp;
        }
        const float spacing = 1.7f;
        var kept = new List<Vector3>();
        int clusters = 0;
        foreach (var c in cand)
        {
            var hit = c.Key; var n = c.Value;
            if (Field(hit + n * 0.3f) > 0f)
                continue;
            if (new Vector2(hit.x - entry.x, hit.z - entry.z).magnitude < 1.5f)
                continue;
            if (new Vector2(hit.x - s_Hollow.x, hit.z - s_Hollow.z).magnitude < 1.5f)
                continue;
            bool near = false;
            foreach (var k in kept)
                if ((k - hit).sqrMagnitude < spacing * spacing) { near = true; break; }
            if (near)
                continue;
            kept.Add(hit);
            bool foot = hit.y < 0.7f;
            int pick = s_Rnd.Next(2);
            bool big = s_Rnd.NextDouble() < 0.25;
            float size = big ? R(0.26f, 0.42f) : R(0.11f, 0.2f);
            var up = foot ? (n * 0.45f + Vector3.up).normalized : n;
            Flora.AddMushroomCluster(builders[pick], builders[pick], hit + n * 0.02f, up, size, big ? 0.6f : 0.4f, rng, seat);
            // glowing moss round it
            int patches = s_Rnd.Next(1, 4);
            for (int m = 0; m < patches; m++)
            {
                var off = Vector3.Cross(n, Vector3.up).normalized * R(-1.1f, 1.1f) + Vector3.up * R(-0.4f, 1f);
                var mh = March(hit + n * 0.6f + off, -n, 2f);
                if (Mathf.Abs(Grad(mh).normalized.y) < 0.8f)
                    Carpet(mv, muv, mt, mh, R(0.8f, 1.6f), full);
            }
            srcPos.Add(hit + n * 0.35f + Vector3.up * size);
            srcCol.Add(tints[pick] * (big ? 1.5f : 1f));
            clusters++;
        }
        for (int i = 0; i < 2; i++)
        {
            var mesh = builders[i].ToMesh("SpiderTunnel_NestFungi_" + i);
            Part("NestFungi_" + i, parent, SaveMesh(mesh), mats[i], false);
        }
        var moss = new Mesh { name = "SpiderTunnel_NestSideMoss" };
        moss.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        moss.SetVertices(mv); moss.SetUVs(0, muv); moss.SetTriangles(mt, 0);
        moss.RecalculateNormals(); moss.RecalculateBounds();
        Part("NestSideMoss", parent, SaveMesh(moss), mossMat, false);

        // bake their light over the lair
        box = new Bounds(new Vector3(s_Lair.x, 4f, s_Lair.z), new Vector3(2f * s_LairR.x + 4f, 9f, 2f * s_LairR.z + 4f));
        const int nx = 26, ny = 10, nz = 30;
        var px = new Color[nx * ny * nz];
        for (int z = 0; z < nz; z++)
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    var p = box.min + Vector3.Scale(box.size, new Vector3((x + 0.5f) / nx, (y + 0.5f) / ny, (z + 0.5f) / nz));
                    var light = Color.black;
                    for (int i = 0; i < srcPos.Count; i++)
                    {
                        float d2 = (p - srcPos[i]).sqrMagnitude;
                        float w = Mathf.Clamp01(1f - d2 / 36f);
                        light += srcCol[i] * (0.35f * w * w / (1f + d2 * 1.0f));
                    }
                    px[x + nx * (y + ny * z)] = new Color(Mathf.Sqrt(Mathf.Min(light.r, 1f)), Mathf.Sqrt(Mathf.Min(light.g, 1f)), Mathf.Sqrt(Mathf.Min(light.b, 1f)), 0f);
                }
        var path = MeshDir + "/SpiderTunnel_NestGlow.asset";
        var tex = AssetDatabase.LoadAssetAtPath<Texture3D>(path);
        if (tex == null || tex.width != nx || tex.height != ny || tex.depth != nz)
        {
            if (tex != null)
                AssetDatabase.DeleteAsset(path);
            tex = new Texture3D(nx, ny, nz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "SpiderTunnel_NestGlow" };
            tex.SetPixels(px);
            tex.Apply();
            AssetDatabase.CreateAsset(tex, path);
        }
        else
        {
            tex.SetPixels(px);
            tex.Apply();
            EditorUtility.SetDirty(tex);
        }
        Debug.Log("[SpiderTunnel] nest fungi clusters " + clusters);
        return tex;
    }

    /// <summary>The prey cocoons in the nest: some hang from the vault on a thread (each its own height, length and
    /// turn), some are glued upright onto the walls. Two meshes: the nearer-seen ones a little finer.</summary>
    static void PlaceCorpses(Transform parent, Material mat, Material webMat)
    {
        s_Rnd = new System.Random(88);
        var fine = SaveMesh(BuildCorpseMesh(7));
        var rough = SaveMesh(BuildCorpseMesh(8));
        int made = 0;
        // hanging: spots across the nest, away from the hollow (the queen comes out there) and from each other
        var hang = new[] { new Vector2(-12f, 106f), new Vector2(-4.8f, 108.5f), new Vector2(-9.5f, 116.5f), new Vector2(-15f, 112f),
            new Vector2(-5.5f, 119f), new Vector2(-11.5f, 121.5f), new Vector2(-2.6f, 112.5f), new Vector2(-14.5f, 118f), new Vector2(-8f, 104f) };
        foreach (var h in hang)
        {
            var top = March(new Vector3(h.x, 2.0f, h.y), Vector3.up, 12f);
            float len = R(1.5f, 2.0f);
            // the lowest ones nearly at head height; never lower than 0.8 m from the floor
            float drop = Mathf.Min(R(0.2f, 2.2f), top.y - len - 0.8f);
            if (drop < 0.05f)
                drop = 0.05f;
            var g = Part("Corpse_" + made, parent, made % 2 == 0 ? fine : rough, mat, false);
            g.transform.localPosition = top + Vector3.down * drop;
            g.transform.localRotation = Quaternion.Euler(R(-5f, 5f), R(0f, 360f), R(-5f, 5f));
            g.transform.localScale = new Vector3(len * R(0.9f, 1.1f), len, len * R(0.9f, 1.1f));
            var thr = new List<Vector3>(); var tuv = new List<Vector2>(); var tt = new List<int>();
            Thread(thr, tuv, tt, top + Vector3.up * 0.1f, top + Vector3.down * (drop + 0.08f), 0f, 0.035f);
            Part("CorpseThread_" + made, parent, SaveMesh(TwoSided("SpiderTunnel_CorpseThread_" + made, thr, tuv, tt)), webMat, false);
            g.AddComponent<HangingSway>();
            made++;
        }
        // glued to the walls: marched out from the middle of the nest at chest height
        float[] angles = { 200f, 250f, 305f, 20f };
        for (int i = 0; i < angles.Length; i++)
        {
            var dir = Quaternion.Euler(0f, angles[i] + R(-8f, 8f), 0f) * Vector3.forward;
            var from = new Vector3(s_Lair.x, 2.4f, s_Lair.z);
            var wall = March(from, dir, 16f);
            var nrm = -Grad(wall).normalized;
            nrm.y = 0f;
            nrm.Normalize();
            float len = R(1.6f, 1.9f);
            var g = Part("Corpse_" + made, parent, fine, mat, false);
            // leaning back against the rock, its top a little into it
            var up = (Vector3.up - nrm * R(0.15f, 0.3f)).normalized;
            g.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.Cross(up, nrm), up).normalized * -1f, up) * Quaternion.Euler(0f, R(-25f, 25f), 0f);
            g.transform.localPosition = wall + Vector3.up * (len * 0.5f + R(0.1f, 0.5f)) - nrm * 0.12f;
            g.transform.localScale = new Vector3(len, len, len);
            made++;
        }
    }

    /// <summary>A cocoon: a lumpy spindle of matted silk (a lathe with noise), hanging along -y from its top.</summary>
    static Mesh BuildCocoon(int seed, float length, float radius)
    {
        s_Rnd = new System.Random(seed);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const int rows = 14, cols = 12;
        float ph = R(0f, 10f);
        for (int r = 0; r <= rows; r++)
        {
            float k = r / (float)rows;
            float prof = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(k * 1.02f, 0f, 1f)), 0.75f) * (k < 0.5f ? 0.85f + 0.3f * k : 1f);
            for (int c = 0; c <= cols; c++)
            {
                float a = c / (float)cols * Mathf.PI * 2f;
                float lump = 1f + 0.16f * Noise(new Vector3(Mathf.Cos(a) * 1.5f + ph, k * 5f, Mathf.Sin(a) * 1.5f)) + 0.06f * Mathf.Sin(k * 37f + a * 3f);
                float rr = radius * prof * lump;
                v.Add(new Vector3(Mathf.Cos(a) * rr + 0.05f * Mathf.Sin(k * 6f + ph), -k * length, Mathf.Sin(a) * rr));
                uv.Add(new Vector2(c / (float)cols, k));
            }
        }
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int a = r * (cols + 1) + c, b = a + 1, d = a + cols + 1, e = d + 1;
                t.Add(a); t.Add(b); t.Add(e); t.Add(a); t.Add(e); t.Add(d);
            }
        var m = new Mesh { name = "SpiderTunnel_Cocoon_" + seed };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    /// <summary>A cluster of egg sacs: squashed lumpy spheres sticking out of the rock.</summary>
    static Mesh BuildEggs(int seed, int count)
    {
        s_Rnd = new System.Random(seed);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int e = 0; e < count; e++)
        {
            var c = new Vector3(R(-0.25f, 0.25f), R(-0.2f, 0.2f), R(0f, 0.1f));
            float r = R(0.06f, 0.13f);
            int start = v.Count;
            const int rows = 6, cols = 8;
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= cols; x++)
                {
                    float th = y / (float)rows * Mathf.PI, ph = x / (float)cols * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    float lump = 1f + 0.12f * Noise(n * 2.3f + Vector3.one * e * 3.1f);
                    v.Add(c + Vector3.Scale(n, new Vector3(1f, 1.15f, 0.8f)) * r * lump);
                    uv.Add(new Vector2(x / (float)cols, y / (float)rows));
                }
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    int a = start + y * (cols + 1) + x, b = a + 1, d = a + cols + 1, f2 = d + 1;
                    t.Add(a); t.Add(f2); t.Add(b); t.Add(a); t.Add(d); t.Add(f2);
                }
        }
        var m = new Mesh { name = "SpiderTunnel_Eggs_" + seed };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // ---------------------------------------------------------------- stalactites, moss, eggs

    /// <summary>One stalactite body into v/t: hangs from top (root sunk into the rock) down by length; the
    /// cross-section squashed by squash and turned by turn, taper (fat and stubby to needle-thin), big lumps
    /// (lumpAmp) or drip rings (ringAmp/ringFreq), a bend at the tip, a point or a broken flat stump (tipR).
    /// Optionally a sleeve of glowing moss round its upper part (mv/muv/mt, up to mossTo of its length).</summary>
    static void StalactiteBody(List<Vector3> v, List<int> t, Vector3 top, float length, float radius,
        float squash, float turn, float taper, float lumpAmp, float ringAmp, float ringFreq, float ph,
        bool broken, float tipR, Vector3 bend, int rows, int cols,
        List<Vector3> mv, List<Vector2> muv, List<int> mt, float mossTo)
    {
        int start = v.Count;
        var centres = new Vector3[rows + 1];
        for (int r = 0; r <= rows; r++)
        {
            float k = r / (float)rows;
            float prof = Mathf.Lerp(Mathf.Pow(1f - k, taper), tipR, k * k) * (1f + ringAmp * Mathf.Sin(k * ringFreq + ph));
            var c = top + Vector3.down * (length * k - 0.2f * (1f - k)) + bend * k * k;
            centres[r] = c;
            for (int i = 0; i < cols; i++)
            {
                float a = i / (float)cols * Mathf.PI * 2f + k * 0.6f;
                float lump = 1f + lumpAmp * Noise(new Vector3(Mathf.Cos(a) * 1.3f + ph, k * 4.5f, Mathf.Sin(a) * 1.3f));
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a) * squash;
                var dir = new Vector3(ca * Mathf.Cos(turn) - sa * Mathf.Sin(turn), 0f, ca * Mathf.Sin(turn) + sa * Mathf.Cos(turn));
                v.Add(c + dir * radius * prof * lump);
            }
        }
        v.Add(centres[rows] + Vector3.down * (broken ? 0.01f : length * 0.05f));
        int tip = v.Count - 1;
        for (int r = 0; r < rows; r++)
            for (int i = 0; i < cols; i++)
            {
                int a = start + r * cols + i, b = start + r * cols + (i + 1) % cols, d = a + cols, e = b + cols;
                t.Add(a); t.Add(b); t.Add(e); t.Add(a); t.Add(e); t.Add(d);
            }
        for (int i = 0; i < cols; i++)
        {
            int a = start + rows * cols + i, b = start + rows * cols + (i + 1) % cols;
            t.Add(a); t.Add(b); t.Add(tip);
        }
        if (mossTo <= 0f)
            return;
        const int mr = 4;
        int ms = mv.Count;
        for (int r = 0; r <= mr; r++)
        {
            float f = r / (float)mr;
            int row = Mathf.Min(rows - 1, Mathf.RoundToInt(f * mossTo * rows));
            for (int i = 0; i <= cols; i++)
            {
                var p = v[start + row * cols + i % cols];
                var o = p - centres[row]; o.y = 0f;
                mv.Add(p + o.normalized * 0.018f + o * 0.06f);
                muv.Add(new Vector2(i / (float)cols, f));
            }
        }
        for (int r = 0; r < mr; r++)
            for (int i = 0; i < cols; i++)
            {
                int a = ms + r * (cols + 1) + i, b = a + 1, d = a + cols + 1, e = d + 1;
                mt.Add(a); mt.Add(b); mt.Add(e); mt.Add(a); mt.Add(e); mt.Add(d);
            }
    }

    /// <summary>Base radius of the stalactite models at length 1: an instance's xz scale is its radius over this.</summary>
    const float StalModelRadius = 0.18f;
    public const int StalModelCount = 5;

    /// <summary>The five stalactite models, each 1 m long and hanging straight down from its origin, all sharp
    /// like icicles, each its own shape: 0 a classic cone, 1 a fat wide-rooted cone, 2 a slender needle,
    /// 3 a rippled one with a smaller twin grown onto its side, 4 a flattened oval one.
    /// moss gets the glowing sleeve of the same model.</summary>
    static Mesh BuildStalactiteModel(int style, bool low, out Mesh moss)
    {
        s_Rnd = new System.Random(500 + style * 31);
        var v = new List<Vector3>(); var t = new List<int>();
        var mv = new List<Vector3>(); var muv = new List<Vector2>(); var mt = new List<int>();
        // low: the same shape with fewer rings and sides, for the short ones
        int rows = low ? 2 : 5, cols = low ? 4 : 6;
        float r0 = StalModelRadius;
        var straight = Vector3.zero;
        const float tip = 0.01f;
        switch (style)
        {
            case 0:
                StalactiteBody(v, t, Vector3.zero, 1f, r0, 0.85f, 0.4f, 1.3f, 0.1f, 0.04f, 22f, 3f, false, tip,
                    straight, rows, cols, mv, muv, mt, 0.6f);
                break;
            case 1:
                StalactiteBody(v, t, Vector3.zero, 1f, r0 * 1.4f, 0.8f, 1.2f, 1.0f, 0.12f, 0.06f, 26f, 7f, false, tip,
                    straight, rows, cols, mv, muv, mt, 0.45f);
                break;
            case 2:
                StalactiteBody(v, t, Vector3.zero, 1f, r0 * 0.6f, 0.9f, 2.0f, 1.6f, 0.06f, 0.03f, 14f, 11f, false, tip,
                    straight, rows, cols, mv, muv, mt, 0.7f);
                break;
            case 3:
                StalactiteBody(v, t, Vector3.zero, 1f, r0 * 1.05f, 0.75f, 2.6f, 1.2f, 0.12f, 0.16f, 18f, 15f, false, tip,
                    straight, rows, cols, mv, muv, mt, 0.55f);
                StalactiteBody(v, t, new Vector3(0.11f, 0.02f, 0.06f), 0.5f, r0 * 0.55f, 0.85f, 0.9f, 1.3f, 0.08f, 0.05f, 20f, 4f, false, tip,
                    straight, low ? 2 : 3, low ? 3 : 5, mv, muv, mt, 0f);
                break;
            default:
                StalactiteBody(v, t, Vector3.zero, 1f, r0 * 1.2f, 0.55f, 0.2f, 1.2f, 0.1f, 0.08f, 9f, 2f, false, tip,
                    straight, rows, cols, mv, muv, mt, 0.5f);
                break;
        }
        string suffix = (char)('A' + style) + (low ? "_Low" : "");
        moss = new Mesh { name = "SpiderTunnel_StalactiteMoss_" + suffix };
        moss.SetVertices(mv); moss.SetUVs(0, muv); moss.SetTriangles(mt, 0);
        moss.RecalculateNormals(); moss.RecalculateBounds();
        var m = new Mesh { name = "SpiderTunnel_Stalactite_" + suffix };
        m.SetVertices(v); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    /// <summary>The stalactite model prefabs (rock + a moss sleeve child, "Moss"), rebuilt each time: the five
    /// models, then the same five with fewer polygons.</summary>
    static GameObject[] BuildStalactitePrefabs(Material rockMat, Material mossMat)
    {
        Folder(StalPrefabDir);
        // first the five models, then their low versions
        var res = new GameObject[StalModelCount * 2];
        for (int i = 0; i < res.Length; i++)
        {
            Mesh moss;
            bool low = i >= StalModelCount;
            var body = SaveMesh(BuildStalactiteModel(i % StalModelCount, low, out moss));
            var g = new GameObject("Stalactite_" + (char)('A' + i % StalModelCount) + (low ? "_Low" : ""));
            g.AddComponent<MeshFilter>().sharedMesh = body;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = rockMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Part("Moss", g.transform, SaveMesh(moss), mossMat, false);
            foreach (var tr in g.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(tr.gameObject, StaticEditorFlags.BatchingStatic);
            res[i] = PrefabUtility.SaveAsPrefabAsset(g, StalPrefabDir + "/" + g.name + ".prefab");
            Object.DestroyImmediate(g);
        }
        return res;
    }

    /// <summary>Groups of stalactites from the model prefabs, as they grow in nature: one or two big mother ones,
    /// round them many shorter ones (the farther from the middle the shorter), thin soda straws among them. Each
    /// copy its own: model, turn, length, thickness; all hang straight down; moss on some. Returns the count and tris.</summary>
    static int PlaceStalactites(Transform parent, GameObject[] models, out int tris)
    {
        s_Rnd = new System.Random(41);
        int made = 0, triCount = 0;
        var modelTris = new int[models.Length];
        for (int i = 0; i < models.Length; i++)
            modelTris[i] = models[i].GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
        System.Action<Vector3, float, float> cluster = (p, maxLen, depth) =>
        {
            var top = March(p, Vector3.up, 14f);
            var n = -Grad(top).normalized;
            if (n.y > -0.45f)
                return;
            int k = s_Rnd.Next(10, 18 + Mathf.RoundToInt(depth * 8f));
            // the higher the vault, the longer they grow: the mothers reach well down towards the head
            maxLen = Mathf.Clamp(Mathf.Max(maxLen, (top.y - 2.25f) * R(0.5f, 0.85f)), 0.3f, 3.2f);
            float spread = R(0.6f, 1.25f) * Mathf.Lerp(1f, 1.5f, Mathf.InverseLerp(1f, 3f, maxLen));
            int mothers = s_Rnd.NextDouble() < 0.35 ? 2 : 1;
            float lean = R(0f, 360f);
            int last = -1;
            for (int i = 0; i < k; i++)
            {
                float rr = i < mothers ? R(0f, 0.25f) * spread : Mathf.Pow(R(0.05f, 1f), 0.75f) * spread;
                float aa = R(0f, Mathf.PI * 2f);
                // groups are a little elongated, along a crack
                var off = Quaternion.Euler(0f, lean, 0f) * new Vector3(Mathf.Cos(aa) * rr, 0f, Mathf.Sin(aa) * rr * R(0.45f, 0.8f));
                var q = March(new Vector3(top.x + off.x, p.y, top.z + off.z), Vector3.up, 14f);
                // none at the very mouth: they would poke through the door into room 3
                if (Mathf.Abs(q.y - top.y) > 1.2f || q.z < 72.6f)
                    continue;
                bool straw = i >= mothers && s_Rnd.NextDouble() < 0.28;
                // fewer of the tiny ones: they cost polygons and are hardly seen
                if (straw && s_Rnd.NextDouble() < 0.5)
                    continue;
                float len, rad;
                int model;
                if (straw)
                {
                    len = R(0.15f, 0.45f);
                    rad = R(0.022f, 0.045f);
                    model = s_Rnd.NextDouble() < 0.6 ? 2 : 0;
                }
                else
                {
                    float near = 1f - 0.65f * rr / spread;
                    len = maxLen * (i < mothers ? R(0.85f, 1.2f) : R(0.3f, 0.85f) * near);
                    rad = Mathf.Clamp(len * R(0.09f, 0.26f), 0.035f, 0.36f);
                    // neighbours in a group never repeat the same model
                    do model = s_Rnd.Next(0, StalModelCount); while (model == last);
                }
                last = model;
                // the tip stays above the head where one walks
                len = Mathf.Min(len, q.y - 2.25f);
                if (len < 0.07f)
                    continue;
                // short ones take the low version of the model
                int pick = len < 0.8f ? model + StalModelCount : model;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(models[pick], parent);
                g.name = models[pick].name + "_" + made;
                g.transform.localPosition = q + Vector3.up * 0.05f;
                // all hang straight down, only turned
                g.transform.localRotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                float w = rad / StalModelRadius;
                g.transform.localScale = new Vector3(w * R(0.8f, 1.2f), len, w * R(0.8f, 1.2f));
                bool moss = !straw && s_Rnd.NextDouble() < 0.2 + 0.25 * depth;
                g.transform.Find("Moss").gameObject.SetActive(moss);
                triCount += modelTris[pick];
                made++;
            }
        };
        foreach (var p in PathSamples(1.1f))
        {
            if (p.z < 72.2f)
                continue;
            float depth = Depth(p);
            if (R(0f, 1f) > 0.5f + 0.5f * depth)
                continue;
            var fwd = PathDir(p);
            var right = Vector3.Cross(Vector3.up, fwd).normalized;
            cluster(p + right * R(-0.9f, 0.9f), 1.1f + 0.9f * depth, depth);
        }
        // the lair: high vault, long ones
        for (int i = 0; i < 80; i++)
        {
            var o = s_Lair + new Vector3(R(-9f, 9f), 0f, R(-10.5f, 10.5f));
            o.y = 2f;
            if (Field(o) > -0.4f)
                continue;
            if (new Vector2(o.x - s_Hollow.x, o.z - s_Hollow.z).magnitude < 2.4f)
                continue;
            cluster(o, 2.6f, 1f);
        }
        tris = triCount;
        return made;
    }

    /// <summary>Patches of glowing moss on the lower walls (wall-hugging carpets): more and bigger deep in.</summary>
    static Mesh BuildMoss()
    {
        s_Rnd = new System.Random(57);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        var full = new Rect(0f, 0f, 1f, 1f);
        var plug = PlugCenter;
        foreach (var p in PathSamples(1.3f))
        {
            if (p.z < 72.5f || (p - plug).magnitude < 1.4f)
                continue;
            float depth = Depth(p);
            int n = (s_Rnd.NextDouble() < 0.35 + 0.6 * depth ? 1 : 0) + (s_Rnd.NextDouble() < depth * 0.7 ? 1 : 0);
            var fwd = PathDir(p);
            var right = Vector3.Cross(Vector3.up, fwd).normalized;
            for (int i = 0; i < n; i++)
            {
                // low on the walls, where the damp gathers; sometimes up into a crack
                var from = new Vector3(p.x, R(0.3f, 0.9f), p.z) + fwd * R(-0.6f, 0.6f);
                var dir = (right * (s_Rnd.NextDouble() < 0.5 ? 1f : -1f) + Vector3.up * R(-0.35f, 0.7f) + fwd * R(-0.3f, 0.3f)).normalized;
                var hit = March(from, dir);
                Carpet(v, uv, t, hit, R(0.7f, 1.3f) * (0.8f + 0.5f * depth), full);
            }
        }
        for (int i = 0; i < 80; i++)
        {
            var o = s_Lair + new Vector3(R(-6f, 6f), 0f, R(-7.5f, 7.5f));
            o.y = R(0.4f, 2.2f);
            if (Field(o) > -0.6f) continue;
            var dir = new Vector3(R(-1f, 1f), R(-0.3f, 0.5f), R(-1f, 1f)).normalized;
            var hit = March(o, dir, 16f);
            if (Mathf.Abs(Grad(hit).normalized.y) > 0.7f)
                continue;
            Carpet(v, uv, t, hit, R(1f, 1.9f), full);
        }
        var m = new Mesh { name = "SpiderTunnel_Moss" };
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static float EggRadius(float k, float r, float lump)
    {
        return r * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * (0.14f + 0.86f * k))), 0.68f) * (1.05f - 0.18f * k) * lump;
    }

    /// <summary>A spider egg: a lumpy leathery ovoid standing on its base (pivot at the base, up = +y), height h.</summary>
    static Mesh BuildEgg(int seed, float h, float r)
    {
        s_Rnd = new System.Random(seed);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const int rows = 10, cols = 10;
        float ph = R(0f, 10f);
        for (int y = 0; y <= rows; y++)
        {
            float k = y / (float)rows;
            for (int c = 0; c <= cols; c++)
            {
                float a = c / (float)cols * Mathf.PI * 2f;
                float lump = 1f + 0.1f * Noise(new Vector3(Mathf.Cos(a) * 1.4f + ph, k * 3.5f, Mathf.Sin(a) * 1.4f));
                float rr = EggRadius(k, r, lump);
                v.Add(new Vector3(Mathf.Cos(a) * rr, k * h - 0.03f, Mathf.Sin(a) * rr));
                uv.Add(new Vector2(c / (float)cols, k));
            }
        }
        for (int y = 0; y < rows; y++)
            for (int c = 0; c < cols; c++)
            {
                int a = y * (cols + 1) + c, b = a + 1, d = a + cols + 1, e = d + 1;
                t.Add(a); t.Add(e); t.Add(b); t.Add(a); t.Add(d); t.Add(e);
            }
        var m = new Mesh { name = "SpiderTunnel_Egg_" + seed };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    /// <summary>What is left of an egg once it burst: its lower part with a torn, jagged rim peeled outwards. Both sides.</summary>
    static Mesh BuildEggShell(int seed, float h, float r)
    {
        s_Rnd = new System.Random(seed);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const int rows = 6, cols = 12;
        float ph = R(0f, 10f);
        var cut = new float[cols + 1];
        for (int c = 0; c <= cols; c++)
            cut[c] = c == cols ? cut[0] : 0.42f + 0.16f * Noise(new Vector3(c * 0.7f + ph, 0f, 0f)) + (c % 2 == 0 ? R(0.05f, 0.16f) : -R(0f, 0.06f));
        for (int y = 0; y <= rows; y++)
        {
            float f = y / (float)rows;
            for (int c = 0; c <= cols; c++)
            {
                float a = c / (float)cols * Mathf.PI * 2f;
                float k = cut[c] * f;
                float rr = EggRadius(k, r, 1f + 0.08f * Noise(new Vector3(Mathf.Cos(a) + ph, k * 3f, Mathf.Sin(a))));
                rr *= 1f + 0.18f * f * f * f; // the torn flaps curl outwards a little
                v.Add(new Vector3(Mathf.Cos(a) * rr, k * h - 0.03f - 0.04f * h * f * f * f, Mathf.Sin(a) * rr));
                uv.Add(new Vector2(c / (float)cols, k));
            }
        }
        for (int y = 0; y < rows; y++)
            for (int c = 0; c < cols; c++)
            {
                int a = y * (cols + 1) + c, b = a + 1, d = a + cols + 1, e = d + 1;
                t.Add(a); t.Add(e); t.Add(b); t.Add(a); t.Add(d); t.Add(e);
            }
        return TwoSided("SpiderTunnel_EggShell_" + seed, v, uv, t);
    }

    /// <summary>A flat disc for the slime splat, lying on the floor (pivot in the middle, +y up).</summary>
    static Mesh BuildSplat(float radius)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const int res = 4;
        for (int y = 0; y <= res; y++)
            for (int x = 0; x <= res; x++)
            {
                float u = x / (float)res, w = y / (float)res;
                v.Add(new Vector3((u - 0.5f) * radius * 2f, 0.012f, (w - 0.5f) * radius * 2f));
                uv.Add(new Vector2(u, w));
            }
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                int i0 = y * (res + 1) + x, i1 = i0 + 1, i2 = i0 + res + 1, i3 = i2 + 1;
                t.Add(i0); t.Add(i2); t.Add(i3); t.Add(i0); t.Add(i3); t.Add(i1);
            }
        var m = new Mesh { name = "SpiderTunnel_EggSlime" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    /// <summary>Moves a mesh built in tunnel space into the space of an object placed at 'at' (vertices and normals).</summary>
    static Mesh ToLocal(Mesh m, Matrix4x4 at)
    {
        var inv = at.inverse;
        var v = m.vertices; var n = m.normals;
        for (int i = 0; i < v.Length; i++)
        {
            v[i] = inv.MultiplyPoint3x4(v[i]);
            n[i] = inv.MultiplyVector(n[i]).normalized;
        }
        m.vertices = v; m.normals = n;
        m.RecalculateBounds();
        return m;
    }

    /// <summary>Where the eggs stand: 3 in the loop (a training: they all hatch as he comes near); in the nest most of
    /// them in clutches along the far wall, a half circle facing the way in, so their bursting is seen from afar, and a
    /// few clutches in the middle. hatch = the nest's 10 eggs that burst, in order (pairs from opposite sides, the inner
    /// ones as a surprise in between); far = eggs of the far clutches (made bigger).</summary>
    static List<Vector3> EggSpots(out int loopCount, out List<int> hatch, out HashSet<int> far)
    {
        s_Rnd = new System.Random(63);
        var spots = new List<Vector3>();
        hatch = new List<int>();
        far = new HashSet<int>();
        // the loop: two by the far bend's outer wall, one before it rejoins the main tunnel
        foreach (var spot in new[] { new Vector3(13.25f, 0f, 89.4f), new Vector3(13.1f, 0f, 87.9f), new Vector3(8.6f, 0f, 78.25f) })
        {
            // from the wall towards the middle of the passage until it stands free
            var p = spot;
            var c = NearestOnPath(p);
            for (int i = 0; i < 60 && Field(new Vector3(p.x, 0.35f, p.z)) > -0.3f; i++)
                p = Vector3.MoveTowards(p, c, 0.05f);
            spots.Add(p);
        }
        loopCount = spots.Count;
        // tested 2 m up: lower down the floor's own distance hides how far the walls are
        var mid = new Vector3(s_Lair.x, 2f, s_Lair.z);
        var entry = new Vector3(L3.p.x, 2f, L3.p.y);
        var inward = (mid - entry).normalized;
        var spotList = spots;
        // a clutch of n eggs round c; returns the index of the one nearest the way in (the one that will hatch)
        System.Func<Vector3, int, float, int> clutch = (c, n, spread) =>
        {
            int front = -1; float best = 1e9f;
            for (int i = 0, tries = 0; i < n && tries < 40; tries++)
            {
                var q = c + new Vector3(R(-spread, spread), 0f, R(-spread, spread));
                q.y = 2f;
                if (Field(q) > -0.45f) continue;
                bool clash = false;
                foreach (var o in spotList)
                    if (new Vector2(o.x - q.x, o.z - q.z).magnitude < 0.45f) clash = true;
                if (clash) continue;
                q.y = 0f;
                spotList.Add(q);
                float d = Vector2.Distance(new Vector2(q.x, q.z), new Vector2(entry.x, entry.z));
                if (d < best) { best = d; front = spotList.Count - 1; }
                i++;
            }
            return front;
        };
        // the far half circle: 7 clutches, from left to right as seen from the way in, a metre off the wall
        var farFront = new List<int>();
        for (int k = 0; k < 7; k++)
        {
            float ang = Mathf.Lerp(-78f, 78f, k / 6f) + R(-6f, 6f);
            var dir = Quaternion.AngleAxis(ang, Vector3.up) * inward;
            var c = mid;
            for (int i = 0; i < 200 && Field(c + dir * 0.1f) < -1.3f; i++) c += dir * 0.1f;
            int first = spotList.Count;
            farFront.Add(clutch(c, s_Rnd.Next(3, 5), 0.75f));
            for (int i = first; i < spotList.Count; i++) far.Add(i);
        }
        // the middle: 4 small clutches off the walls and pillars, some right by the way through (the surprise)
        var innerFront = new List<int>();
        int guard = 0;
        while (innerFront.Count < 4 && guard++ < 400)
        {
            var c = mid + new Vector3(R(-0.45f, 0.45f) * s_LairR.x, 0f, R(-0.55f, 0.3f) * s_LairR.z);
            if (Field(c) > -1.6f) continue;
            if (new Vector2(c.x - s_Hollow.x, c.z - s_Hollow.z).magnitude < 1.5f) continue;
            bool near = false;
            foreach (var f in innerFront)
                if (Vector3.Distance(spotList[f], c) < 3.5f) near = true;
            if (near) continue;
            int front = clutch(c, s_Rnd.Next(2, 4), 0.5f);
            if (front >= 0) innerFront.Add(front);
        }
        // hatching: far pairs from opposite ends, the inner ones slipped in between
        int[] F = farFront.ToArray();
        var order = new List<int>();
        System.Action<int> add = i => { if (i >= 0 && !order.Contains(i)) order.Add(i); };
        add(F[0]); add(F[6]);
        add(F[2]); add(F[4]);
        if (innerFront.Count > 0) add(innerFront[0]); add(F[1]);
        add(F[5]); if (innerFront.Count > 1) add(innerFront[1]);
        add(F[3]); if (innerFront.Count > 2) add(innerFront[2]);
        hatch = order;
        return spotList;
    }

    // ---------------------------------------------------------------- assets

    static T SaveAsset<T>(T obj, string path) where T : Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (old != null)
        {
            EditorUtility.CopySerialized(obj, old);
            return old;
        }
        AssetDatabase.CreateAsset(obj, path);
        return obj;
    }

    static Mesh SaveMesh(Mesh m)
    {
        var path = MeshDir + "/" + m.name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null)
        {
            // Clear + Set, not CopySerialized: the editor keeps drawing a stale GPU copy otherwise
            old.Clear();
            old.indexFormat = m.indexFormat;
            old.SetVertices(m.vertices); old.SetNormals(m.normals);
            if (m.uv != null && m.uv.Length == m.vertexCount) old.SetUVs(0, m.uv);
            if (m.tangents != null && m.tangents.Length == m.vertexCount) old.SetTangents(m.tangents);
            if (m.colors != null && m.colors.Length == m.vertexCount) old.SetColors(m.colors);
            old.SetTriangles(m.triangles, 0);
            old.RecalculateBounds();
            EditorUtility.SetDirty(old);
            return old;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    static Texture2D Tex(string name, bool clamp)
    {
        var path = TexDir + "/" + name;
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp != null)
        {
            bool dirty = false;
            if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
            var wrap = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (imp.wrapMode != wrap) { imp.wrapMode = wrap; dirty = true; }
            if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Mat(string name, string from, System.Action<Material> setup)
    {
        var path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(AssetDatabase.LoadAssetAtPath<Material>(from));
            AssetDatabase.CreateAsset(m, path);
        }
        else
            m.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>(from));
        setup(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, bool collider)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (collider)
            g.AddComponent<MeshCollider>().sharedMesh = mesh;
        return g;
    }

    // ---------------------------------------------------------------- review renders

    /// <summary>Renders views of the tunnel as in the game (dungeon ambient, fog, the tunnel's light; "+" = with
    /// Lumos) into dir. Leaves the scene as it was.</summary>
    public static string Shots(string dir, string[] names, Vector3[] from, Vector3[] at, bool[] lumos, int width = 1100, int height = 900)
    {
        Transform zone = null;
        foreach (var g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (g.name == "Dungeon_Zone") zone = g.transform;
        bool was = zone.gameObject.activeSelf, fog = RenderSettings.fog;
        float fd = RenderSettings.fogDensity; var fc = RenderSettings.fogColor; var am = RenderSettings.ambientLight;
        var fm = RenderSettings.fogMode; var mode = RenderSettings.ambientMode; var probe = RenderSettings.ambientProbe;
        Light sun = null;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            if (l.type == LightType.Directional && l.enabled) sun = l;
        var tl = zone.Find("SpiderTunnel").GetComponent<TunnelLight>();
        var so = new SerializedObject(tl);
        var sp = so.FindProperty("pieces");
        var pcs = new Vector3[sp.arraySize];
        for (int i = 0; i < pcs.Length; i++) pcs[i] = sp.GetArrayElementAtIndex(i).vector3Value;
        float range = so.FindProperty("range").floatValue, inten = so.FindProperty("intensity").floatValue, lair = so.FindProperty("lairIntensity").floatValue;
        var col = so.FindProperty("color").colorValue;
        var go = new GameObject("shot") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        var rt = new RenderTexture(width, height, 24);
        try
        {
            zone.gameObject.SetActive(true);
            if (sun != null) sun.enabled = false;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.04f;
            RenderSettings.fogColor = new Color(0.012f, 0.01f, 0.009f);
            DarkForest.SetAmbient(new Color(0.32f, 0.27f, 0.22f));
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.3f, 0f, 0.3f);
            cam.fieldOfView = 85; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80; cam.targetTexture = rt;
            zone.GetComponent<DungeonSpace>().SendMessage("OnEnable");
            Shader.SetGlobalVector("_NextRoomA", Vector4.zero);
            Shader.SetGlobalFloat("_NextGlowLevel", 0f);
            for (int s = 0; s < names.Length; s++)
            {
                var wp = zone.TransformPoint(from[s]); var wa = zone.TransformPoint(at[s]);
                go.transform.position = wp; go.transform.LookAt(wa);
                RoomLighting.NextOff();
                tl.ApplyAt(tl.transform.InverseTransformPoint(zone.TransformPoint(from[s])));
                Shader.SetGlobalVector("_WandLight", Vector4.zero);
                if (lumos[s])
                {
                    var tip = wp + go.transform.right * 0.2f - go.transform.up * 0.25f + go.transform.forward * 0.4f;
                    Shader.SetGlobalVector("_WandLight", new Vector4(tip.x, tip.y, tip.z, 9));
                    Shader.SetGlobalVector("_WandLightColor", (Vector4)(new Color(0.86f, 0.92f, 1f).linear * 1.7f));
                    var b = (wa - tip).normalized;
                    Shader.SetGlobalVector("_WandBeam", new Vector4(b.x, b.y, b.z, 24));
                }
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, names[s] + ".png"), tex.EncodeToPNG());
                RenderTexture.active = null;
                Object.DestroyImmediate(tex);
            }
        }
        finally
        {
            Shader.SetGlobalVector("_WandLight", Vector4.zero);
            RoomLighting.Off();
            Object.DestroyImmediate(go);
            rt.Release();
            zone.gameObject.SetActive(was);
            if (sun != null) sun.enabled = true;
            RenderSettings.fog = fog; RenderSettings.fogDensity = fd; RenderSettings.fogColor = fc; RenderSettings.fogMode = fm;
            RenderSettings.ambientMode = mode; RenderSettings.ambientLight = am; RenderSettings.ambientProbe = probe;
        }
        return "shots " + names.Length;
    }

    /// <summary>The standard set of review views.</summary>
    public static string ReviewShots(string dir)
    {
        var n = new List<string>(); var f = new List<Vector3>(); var a = new List<Vector3>(); var l = new List<bool>();
        System.Action<string, Vector3, Vector3, bool> add = (name, p, q, lum) => { n.Add(name); f.Add(p); a.Add(q); l.Add(lum); };
        add("t01_door", new Vector3(0f, 1.6f, 67.5f), new Vector3(0.3f, 1.6f, 78f), false);
        add("t01b_mouthback", new Vector3(0.4f, 1.6f, 74.5f), new Vector3(0f, 1.4f, 69f), false);
        add("t02_crack", new Vector3(0.3f, 1.6f, 76.2f), new Vector3(1.2f, 2.4f, 84f), false);
        add("t03_main", new Vector3(1.1f, 1.6f, 80.5f), new Vector3(0.8f, 1.9f, 90f), false);
        add("t04_fork", new Vector3(0.9f, 1.6f, 87.5f), new Vector3(0.8f, 1.7f, 95f), false);
        add("t05_plug", new Vector3(-0.6f, 1.6f, 91.6f), new Vector3(-3.65f, 1.7f, 96.75f), false);
        add("t06_pluglum", new Vector3(-1.9f, 1.6f, 93.6f), new Vector3(-3.65f, 1.7f, 96.75f), true);
        add("t07_loopin", new Vector3(1.6f, 1.6f, 90.5f), new Vector3(5.4f, 1.6f, 94.6f), false);
        add("t08_loop", new Vector3(11.9f, 1.6f, 91f), new Vector3(12.3f, 1.6f, 84f), false);
        add("t09_loopout", new Vector3(7.5f, 1.6f, 78.5f), new Vector3(1f, 1.6f, 81f), false);
        add("t10_lair", new Vector3(-5.6f, 1.6f, 101.2f), new Vector3(-7.5f, 2.6f, 110f), false);
        add("t11_lairback", new Vector3(-8f, 1.6f, 113f), new Vector3(-5.5f, 2.2f, 102f), false);
        add("t12_hollow", new Vector3(-5.2f, 1.6f, 104.5f), new Vector3(-6.5f, 8.5f, 108.3f), false);
        add("t13_loopeggs", new Vector3(11.3f, 1.6f, 92.2f), new Vector3(12.8f, 0.3f, 88.4f), false);
        add("t14_nesteggs", new Vector3(-5.6f, 1.6f, 102.3f), new Vector3(-8f, 0.2f, 108f), false);
        add("t15_moss", new Vector3(1.2f, 1.5f, 83.5f), new Vector3(3.6f, 0.7f, 85.5f), false);
        add("t16_eggclose", new Vector3(11.9f, 1.4f, 90.6f), new Vector3(13f, 0.25f, 89.2f), true);
        return Shots(dir, n.ToArray(), f.ToArray(), a.ToArray(), l.ToArray());
    }

    // ---------------------------------------------------------------- build

    public static string Build()
    {
        Layout();
        Folder(MeshDir); Folder(MatDir);
        var log = new System.Text.StringBuilder();

        var rockMat = Mat("M_SpiderRock", "Assets/Materials/Dungeon/Room2/M_Room2Rock.mat", m =>
        {
            m.SetFloat("_UseMeshUV", 0f);
            m.SetFloat("_DungeonSpace", 1f);
            m.SetFloat("_Triplanar", 1f);
            m.SetFloat("_TileSize", 1.35f);
            m.SetFloat("_GrimeTile", 3.1f);
            m.SetFloat("_GrimeStrength", 0.85f);
            m.SetFloat("_MossLevel", 0.08f);
            m.SetFloat("_Dust", 0.6f);
            m.SetFloat("_Abyss", 6.5f);
            m.SetColor("_BaseColor", new Color(0.9f, 0.87f, 0.82f, 1f));
        });
        foreach (var texPath in new[] { "Assets/Art/Dungeon/Textures/T_PlainStone.png" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (ti != null && ti.anisoLevel < 4) { ti.anisoLevel = 4; ti.SaveAndReimport(); }
        }
        var webTex = Tex("T_SpiderWebSheet.png", true);
        var plugTex = Tex("T_SpiderWebWall.png", true);
        var webMat = Mat("M_SpiderWeb", "Assets/Materials/Dungeon/Props/M_Cobweb.mat", m =>
        {
            m.SetTexture("_BaseMap", webTex);
            m.SetColor("_BaseColor", new Color(0.92f, 0.91f, 0.86f, 0.72f));
            m.SetColor("_SelfLight", new Color(0.05f, 0.05f, 0.048f, 1f));
            m.SetFloat("_SelfLightTex", 1f);
        });
        var plugMat = Mat("M_SpiderWebPlug", "Assets/Materials/Dungeon/Props/M_Cobweb.mat", m =>
        {
            m.SetTexture("_BaseMap", plugTex);
            m.SetColor("_BaseColor", new Color(0.86f, 0.84f, 0.78f, 0.97f));
            m.SetColor("_SelfLight", new Color(0.05f, 0.05f, 0.048f, 1f));
            m.SetFloat("_SelfLightTex", 1f);
        });
        var cocoonMat = Mat("M_SpiderCocoon", "Assets/Materials/Dungeon/Room2/M_Room2Rock.mat", m =>
        {
            m.SetTexture("_BaseMap", plugTex);
            m.SetFloat("_UseMeshUV", 1f);
            m.SetTextureScale("_BaseMap", new Vector2(2f, 1.5f));
            m.SetFloat("_GrimeStrength", 0.6f);
            m.SetFloat("_MossLevel", 0f);
            m.SetFloat("_Dust", 0.3f);
            m.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.85f, 1f));
        });
        // the cocoons with a body in them (Meshy AI, CC BY 4.0): its own painted texture and normal map
        foreach (var tex in new[] { "T_CocoonCorpse.png", "T_CocoonCorpse_Normal.png" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(CorpsePath + tex);
            bool normal = tex.Contains("Normal");
            if (ti.maxTextureSize != 1024 || (ti.textureType == TextureImporterType.NormalMap) != normal)
            {
                ti.maxTextureSize = 1024;
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.SaveAndReimport();
            }
        }
        var corpseMat = Mat("M_CocoonCorpse", "Assets/Materials/Dungeon/Room2/M_Room2Rock.mat", m =>
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CorpsePath + "T_CocoonCorpse.png"));
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetFloat("_UseMeshUV", 1f);
            m.SetFloat("_Triplanar", 0f);
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CorpsePath + "T_CocoonCorpse_Normal.png"));
            m.SetFloat("_BumpScale", 1f);
            m.SetFloat("_GrimeStrength", 0.25f);
            m.SetFloat("_WearStrength", 0f);
            m.SetFloat("_MossLevel", 0f);
            m.SetFloat("_Dust", 0.15f);
            m.SetColor("_BaseColor", Color.white);
        });
        var eggMat = Mat("M_SpiderEggs", "Assets/Materials/Dungeon/Room2/M_Room2Rock.mat", m =>
        {
            m.SetTexture("_BaseMap", plugTex);
            m.SetFloat("_UseMeshUV", 1f);
            m.SetFloat("_GrimeStrength", 0.3f);
            m.SetFloat("_MossLevel", 0f);
            m.SetFloat("_Dust", 0f);
            m.SetColor("_BaseColor", new Color(0.82f, 0.95f, 0.78f, 1f));
            m.SetColor("_SelfLight", new Color(0.3f, 0.55f, 0.3f, 1f));
            m.SetFloat("_SelfLightTex", 0.6f);
        });

        var mossTex = Tex("T_GlowMoss.png", true);
        var mossMat = Mat("M_GlowMoss", "Assets/Materials/Dungeon/Props/M_Cobweb.mat", m =>
        {
            m.SetTexture("_BaseMap", mossTex);
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 1f));
            m.SetColor("_SelfLight", new Color(0.24f, 0.62f, 0.48f, 1f));
            m.SetFloat("_SelfLightTex", 1f);
        });
        var eggTex = Tex("T_SpiderEgg.png", false);
        var eggBigMat = Mat("M_SpiderEgg", "Assets/Materials/Dungeon/Room2/M_Room2Rock.mat", m =>
        {
            m.SetTexture("_BaseMap", eggTex);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetFloat("_UseMeshUV", 1f);
            m.SetFloat("_Triplanar", 0f);
            m.SetFloat("_GrimeStrength", 0.25f);
            m.SetFloat("_MossLevel", 0f);
            m.SetFloat("_Dust", 0.1f);
            m.SetColor("_BaseColor", new Color(0.8f, 0.78f, 0.7f, 1f));
            m.SetColor("_SelfLight", new Color(0.06f, 0.1f, 0.04f, 1f));
            m.SetFloat("_SelfLightTex", 0.7f);
        });
        var slimeTex = Tex("T_EggSlime.png", true);
        var slimeMat = Mat("M_EggSlime", "Assets/Materials/Dungeon/Props/M_Cobweb.mat", m =>
        {
            m.SetTexture("_BaseMap", slimeTex);
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.95f));
            m.SetColor("_SelfLight", new Color(0.25f, 0.6f, 0.12f, 1f));
            m.SetFloat("_SelfLightTex", 1f);
        });
        var plugBurnMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_SpiderWebPlugBurn.mat");
        if (plugBurnMat == null)
        {
            plugBurnMat = new Material(Shader.Find("EscapeRoom/BurningSilk"));
            AssetDatabase.CreateAsset(plugBurnMat, MatDir + "/M_SpiderWebPlugBurn.mat");
        }
        plugBurnMat.SetTexture("_BaseMap", plugTex);
        plugBurnMat.SetColor("_BaseColor", new Color(0.86f, 0.84f, 0.78f, 0.97f));
        plugBurnMat.SetColor("_SelfLight", new Color(0.05f, 0.05f, 0.048f, 1f));
        EditorUtility.SetDirty(plugBurnMat);

        // ---- scene: replace the old instance
        Transform zone = null;
        foreach (var g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (g.name == "Dungeon_Zone") zone = g.transform;
        var oldGo = zone.Find("SpiderTunnel");
        if (oldGo != null) Object.DestroyImmediate(oldGo.gameObject);
        var root = new GameObject("SpiderTunnel");
        root.transform.SetParent(zone, false);
        root.AddComponent<LightBarrier>();

        // ---- rock
        int tris;
        var rock = BuildRock(out tris);
        var rockRoot = new GameObject("Rock").transform;
        rockRoot.SetParent(root.transform, false);
        foreach (var m in rock)
            Part(m.name.Replace("SpiderTunnel_", ""), rockRoot, SaveMesh(m), rockMat, true);
        log.AppendLine("rock chunks " + rock.Length + " tris " + tris);

        // ---- webs
        Mesh threadMesh;
        var webs = BuildWebs(out threadMesh);
        var dress = new GameObject("Webs").transform;
        dress.SetParent(root.transform, false);
        Part("Sheets", dress, SaveMesh(webs), webMat, false);
        Part("Threads", dress, SaveMesh(threadMesh), webMat, false);
        var carpets = BuildCarpets();
        Part("Carpets", dress, SaveMesh(carpets), webMat, false);
        log.AppendLine("carpet tris " + carpets.triangles.Length / 3);
        log.AppendLine("web tris " + webs.triangles.Length / 3 + " thread tris " + threadMesh.triangles.Length / 3);

        // ---- cocoons hanging from the ceiling
        s_Rnd = new System.Random(77);
        var cocoonSpots = new[] { new Vector3(2.4f, 0f, 82.5f), new Vector3(-0.6f, 0f, 86.8f), new Vector3(1.9f, 0f, 88.4f), new Vector3(11.8f, 0f, 85.5f),
 };
        var cocoons = new GameObject("Cocoons").transform;
        cocoons.SetParent(root.transform, false);
        for (int i = 0; i < cocoonSpots.Length; i++)
        {
            var spot = cocoonSpots[i];
            var top = March(new Vector3(spot.x, 2.0f, spot.z), Vector3.up, 12f);
            float len = R(1.1f, 1.7f);
            var mesh = SaveMesh(BuildCocoon(100 + i, len, R(0.2f, 0.3f)));
            float hang = R(0.3f, 1.4f);
            var g = Part("Cocoon_" + i, cocoons, mesh, cocoonMat, false);
            g.transform.localPosition = top + Vector3.down * hang;
            g.transform.localRotation = Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f));
            var thr = new List<Vector3>(); var tuv = new List<Vector2>(); var tt = new List<int>();
            Thread(thr, tuv, tt, top + Vector3.up * 0.1f, top + Vector3.down * (hang + 0.05f), 0f, 0.03f);
            Part("Thread_" + i, cocoons, SaveMesh(TwoSided("SpiderTunnel_CocoonThread_" + i, thr, tuv, tt)), webMat, false);
            g.AddComponent<HangingSway>();
        }

        // ---- the nest: cocoons with the spiders' prey in them, hanging from the vault at all heights and glued to
        // the walls
        PlaceCorpses(cocoons, corpseMat, webMat);

        // ---- glowing egg sacs on the walls: they give the tunnel a faint sickly light of their own
        var eggs = new GameObject("EggSacs").transform;
        eggs.SetParent(root.transform, false);
        var eggSpots = new List<Vector3>();
        foreach (var p in PathSamples(3.3f))
            if (p.z > 78f) eggSpots.Add(p);
        for (int i = 0; i < eggSpots.Count; i++)
        {
            var p = eggSpots[i];
            var fwd = PathDir(p);
            var right = Vector3.Cross(Vector3.up, fwd).normalized * (i % 2 == 0 ? 1f : -1f);
            var dir = (right + Vector3.up * R(-0.6f, 0.9f) + fwd * R(-0.4f, 0.4f)).normalized;
            var hit = March(p, dir);
            var n = -Grad(hit).normalized;
            var g = Part("Eggs_" + i, eggs, SaveMesh(BuildEggs(200 + i, s_Rnd.Next(5, 11))), eggMat, false);
            g.transform.localPosition = hit - n * 0.04f;
            g.transform.localRotation = Quaternion.LookRotation(-n, Vector3.up);
        }

        // ---- stalactites (the rock's own material: one mesh)
        int stalTris;
        var stalRoot = new GameObject("Stalactites").transform;
        stalRoot.SetParent(rockRoot, false);
        int stalCount = PlaceStalactites(stalRoot, BuildStalactitePrefabs(rockMat, mossMat), out stalTris);
        log.AppendLine("stalactites " + stalCount + " tris " + stalTris);

        // ---- glowing moss low on the walls
        var moss = BuildMoss();
        Part("GlowMoss", dress, SaveMesh(moss), mossMat, false);
        log.AppendLine("moss tris " + moss.triangles.Length / 3);

        // ---- spider eggs: they burst when the player comes near (SpiderEgg)
        int loopEggs;
        List<int> order;
        HashSet<int> farEggs;
        var spotsE = EggSpots(out loopEggs, out order, out farEggs);
        var eggRoot = new GameObject("SpiderEggs").transform;
        eggRoot.SetParent(root.transform, false);
        var eggMeshes = new Mesh[4]; var shellMeshes = new Mesh[4];
        for (int i = 0; i < 4; i++)
        {
            eggMeshes[i] = SaveMesh(BuildEgg(500 + i, 0.5f, 0.2f));
            shellMeshes[i] = SaveMesh(BuildEggShell(520 + i, 0.5f, 0.2f));
        }
        var splatMesh = SaveMesh(BuildSplat(0.8f));
        s_Rnd = new System.Random(91);
        int spiders = 0;
        var nestEggs = new SpiderEgg[order.Count];
        for (int i = 0; i < spotsE.Count; i++)
        {
            bool inLoop = i < loopEggs;
            var e = new GameObject((inLoop ? "LoopEgg_" : "NestEgg_") + i);
            e.transform.SetParent(eggRoot, false);
            e.transform.localPosition = spotsE[i];
            e.transform.localRotation = Quaternion.Euler(R(-7f, 7f), R(0f, 360f), R(-7f, 7f));
            float sc = farEggs.Contains(i) ? R(1.05f, 1.45f) : R(0.75f, 1.2f);
            var whole = Part("Whole", e.transform, eggMeshes[i % 4], eggBigMat, false);
            whole.transform.localScale = new Vector3(sc * R(0.9f, 1.1f), sc, sc * R(0.9f, 1.1f));
            var shell = Part("Shell", e.transform, shellMeshes[(i + 1) % 4], eggBigMat, false);
            shell.transform.localScale = whole.transform.localScale;
            shell.SetActive(false);
            var splat = Part("Slime", e.transform, splatMesh, slimeMat, false);
            splat.transform.localRotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
            splat.transform.localScale = Vector3.one * sc * R(0.85f, 1.3f);
            splat.SetActive(false);
            var egg = e.AddComponent<SpiderEgg>();
            var eso = new SerializedObject(egg);
            eso.FindProperty("whole").objectReferenceValue = whole.GetComponent<Renderer>();
            eso.FindProperty("shell").objectReferenceValue = shell;
            eso.FindProperty("splat").objectReferenceValue = splat;
            // the loop's eggs burst as the player comes near; the nest's chosen 10 when SpiderNest says, the rest never
            int slot = order.IndexOf(i);
            bool has = inLoop || slot >= 0;
            if (slot >= 0) { spiders++; nestEggs[slot] = egg; }
            eso.FindProperty("hasSpider").boolValue = has;
            eso.FindProperty("proximity").boolValue = inLoop;
            eso.FindProperty("radius").floatValue = 1.6f;
            eso.FindProperty("burstClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Dungeon/SpiderTunnel/SFX_EggBurst.wav");
            eso.FindProperty("popAt").floatValue = 0.93f;
            eso.ApplyModifiedPropertiesWithoutUndo();
        }
        var nestComp = eggRoot.gameObject.AddComponent<SpiderNest>();
        nestComp.Setup(nestEggs, new Vector2(s_Lair.x, s_Lair.z), new Vector2(s_LairR.x, s_LairR.z));
        log.AppendLine("eggs " + spotsE.Count + " (loop " + loopEggs + ", nest spiders " + spiders + ")");

        // ---- the spiders: made when their eggs hatch (SpiderSwarm), web on the player (PlayerWebbed)
        AddSpiders(root, nestComp);

        // ---- the web plug in front of the lair: burns like room 2's roots (Burnable, a spreading front)
        var plugC = PlugCenter;
        var plugFwd = new Vector3(L2.p.x - L1.p.x, 0f, L2.p.y - L1.p.y).normalized;
        var plugRot = Quaternion.LookRotation(plugFwd);
        var plugAt = Matrix4x4.TRS(plugC, plugRot, Vector3.one);
        var plug = new GameObject("WebPlug");
        plug.transform.SetParent(root.transform, false);
        plug.transform.localPosition = plugC;
        plug.transform.localRotation = plugRot;
        var woods = new List<MeshRenderer>();
        for (int i = 0; i < 3; i++)
        {
            var layer = Part("Layer_" + i, plug.transform, SaveMesh(ToLocal(BuildPlugLayer(plugC, plugFwd, -0.28f + i * 0.28f, 0.35f - i * 0.12f, 300 + i), plugAt)), plugBurnMat, false);
            woods.Add(layer.GetComponent<MeshRenderer>());
        }
        var block = new GameObject("Blocker");
        block.transform.SetParent(plug.transform, false);
        var box = block.AddComponent<BoxCollider>();
        box.size = new Vector3(5.2f, 5f, 0.7f);
        // flames stand all over the plug's face: rings out to the rock
        var flames = new List<Vector3>();
        var plugRight = Vector3.Cross(Vector3.up, plugFwd).normalized;
        s_Rnd = new System.Random(311);
        for (int ring = 0; ring < 3; ring++)
        {
            int count = 4 + ring * 5;
            for (int k = 0; k < count; k++)
            {
                float ang = (k + R(-0.3f, 0.3f)) / count * Mathf.PI * 2f;
                var dir = (plugRight * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang)).normalized;
                float reach = (March(plugC, dir, 5f) - plugC).magnitude;
                var w = plugC + dir * reach * (0.22f + ring * 0.3f) * R(0.85f, 1.05f);
                if (w.y < 0.1f) w.y = 0.1f;
                flames.Add(plugAt.inverse.MultiplyPoint3x4(w) + Vector3.forward * R(-0.15f, 0.15f));
            }
        }
        var burn = plug.AddComponent<Burnable>();
        var so = new SerializedObject(burn);
        var wp = so.FindProperty("wood");
        wp.arraySize = woods.Count;
        for (int i = 0; i < woods.Count; i++) wp.GetArrayElementAtIndex(i).objectReferenceValue = woods[i];
        var cp = so.FindProperty("colliders");
        cp.arraySize = 1;
        cp.GetArrayElementAtIndex(0).objectReferenceValue = box;
        var fp = so.FindProperty("flames");
        fp.arraySize = flames.Count;
        for (int i = 0; i < flames.Count; i++) fp.GetArrayElementAtIndex(i).vector3Value = flames[i];
        so.FindProperty("flameMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Dungeon/Room2/M_RootFlame.mat");
        so.FindProperty("spread").floatValue = 0.6f;
        so.FindProperty("last").floatValue = 0.32f;
        so.FindProperty("flameSize").floatValue = 0.7f;
        so.FindProperty("lightIntensity").floatValue = 1.6f;
        so.ApplyModifiedPropertiesWithoutUndo();

        // ---- the tunnel's own light follows the path
        var path = new List<Vector3>();
        foreach (var s in s_Segs)
        {
            path.Add(new Vector3(s.a.p.x, s.a.yc + 0.8f, s.a.p.y));
            path.Add(new Vector3(s.b.p.x, s.b.yc + 0.8f, s.b.p.y));
        }
        path.Add(new Vector3(-6.5f, 3.8f, 102f)); path.Add(new Vector3(-8.5f, 3.8f, 121f));
        var tunnelLight = root.AddComponent<TunnelLight>();
        tunnelLight.Setup(path.ToArray(), new Bounds(new Vector3(-2.2f, 7f, 97.6f), new Vector3(36f, 17f, 55f)), 70.45f);

        // ---- the nest is lit from the cracks of its far wall (room 4's warm light behind it): no Lumos in the fight
        var warm = new Color(1f, 0.62f, 0.32f);
        Vector3 crackAt, crackN;
        BuildLightCrack(root.transform, warm, out crackAt, out crackN);
        // it begins at the lair's mouth and takes over within 5 m, so it never switches on with a jump
        var mouth = new Vector3(L3.p.x, 2f, L3.p.y);
        var into = new Vector3(s_Lair.x - L3.p.x, 0f, s_Lair.z - L3.p.y).normalized;
        tunnelLight.SetLairLight(new Vector3(s_Lair.x, 4.2f, s_Lair.z), crackAt + crackN * 2.5f + Vector3.up * 1.2f,
            new Color(1f, 0.8f, 0.62f), 4f, 18f, mouth - into * 1.0f, into, 5f);
        // ---- fungi and glowing moss along the lair's sides, their light baked for the lair's light
        Bounds glowBox;
        var nestGlow = BuildSideGlow(root.transform, mossMat, out glowBox);
        tunnelLight.SetNestGlow(nestGlow, glowBox, 2f); // the fungi's light on the walls, twice as strong
        log.AppendLine("crack at " + crackAt.ToString("F1"));

        // ---- rooms left behind are switched off (RoomCulling on Dungeon_Zone); boxes in dungeon space, z along the way
        var cull = zone.GetComponent<RoomCulling>();
        if (cull == null) cull = zone.gameObject.AddComponent<RoomCulling>();
        System.Func<float, float, float, float, Bounds> area = (x0, x1, z0, z1) =>
            new Bounds(new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 400f, z1 - z0));
        cull.Setup(new[]
        {
            // room 1: off once deep in room 3 (from its entrance room 1's lit corridor is still in line through room 2)
            new RoomCulling.Rule { room = zone.Find("Room1").gameObject, mode = RoomCulling.Mode.Deactivate, awake = area(-200f, 200f, -100f, 38f) },
            // room 2: off beyond room 3's north door
            new RoomCulling.Rule { room = zone.Find("Room2").gameObject, mode = RoomCulling.Mode.Deactivate, awake = area(-200f, 200f, -100f, 71f) },
            // room 3: hidden from the fork on, in the loop and in the lair (its alcove is seen through the tunnel's mouth before)
            new RoomCulling.Rule { room = zone.Find("Room3").gameObject, mode = RoomCulling.Mode.Hide, awake = area(-200f, 4.5f, -100f, 86f) },
            // the tunnel: off until the player is near room 3's north door
            new RoomCulling.Rule { room = root, mode = RoomCulling.Mode.Deactivate, awake = area(-200f, 200f, 64f, 400f) },
        });
        EditorUtility.SetDirty(cull);

        // ---- room 3's old stub corridor is replaced by the tunnel
        const string room3Path = "Assets/Prefabs/Dungeon/Room3.prefab";
        var r3 = PrefabUtility.LoadPrefabContents(room3Path);
        var stub = r3.transform.Find("ExitCorridor");
        bool r3dirty = false;
        if (stub != null && stub.gameObject.activeSelf)
        {
            stub.gameObject.SetActive(false);
            r3dirty = true;
            log.AppendLine("room 3 ExitCorridor switched off");
        }
        // no brick alcove behind the north door any more: the tunnel's rock begins right at the door
        foreach (var part in new[] { "Architecture/Alcove", "Architecture/Floor/Floor_Alcove" })
        {
            var t = r3.transform.Find(part);
            if (t != null && t.gameObject.activeSelf)
            {
                t.gameObject.SetActive(false);
                r3dirty = true;
                log.AppendLine("room 3 " + part + " switched off");
            }
        }
        // the Aguamenti book is no longer on a lectern in the alcove: the spider queen carries it (stage 3)
        var lectern = r3.transform.Find("SpellBookLectern_Aguamenti");
        if (lectern != null && lectern.gameObject.activeSelf)
        {
            lectern.gameObject.SetActive(false);
            r3dirty = true;
            log.AppendLine("room 3 Aguamenti lectern switched off");
        }
        if (r3dirty)
            PrefabUtility.SaveAsPrefabAsset(r3, room3Path);
        PrefabUtility.UnloadPrefabContents(r3);

        AssetDatabase.SaveAssets();
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        return log.ToString();
    }

    // ---------------------------------------------------------------- spiders (stage 2)

    const string SpiderFbx = "Assets/Art/Dungeon/Spider/AggressiveAnimal_Spider.fbx";
    /// <summary>The model's leg span at scale 1 (m), with the import scale 100 (measured from a baked pose).</summary>
    const float SpiderModelSpan = 0.1775f;

    static void AddSpiders(GameObject root, SpiderNest nest)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(SpiderFbx);
        if (mi.globalScale != 100f || mi.clipAnimations.Length == 0)
        {
            mi.globalScale = 100f;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
                c.loopTime = c.name == "idle" || c.name == "walk" || c.name == "run";
            mi.clipAnimations = clips;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.SaveAndReimport();
        }
        var furTi = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Dungeon/Spider/spider_fur.png");
        if (furTi.maxTextureSize != 512) { furTi.maxTextureSize = 512; furTi.SaveAndReimport(); }
        var mat = Mat("M_Spider", "Assets/Materials/Dungeon/Room2/M_Room2Rock.mat", m =>
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Dungeon/Spider/spider_fur.png"));
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetFloat("_UseMeshUV", 1f);
            m.SetFloat("_Triplanar", 0f);
            m.SetTexture("_BumpMap", null);
            m.SetFloat("_GrimeStrength", 0f);
            m.SetFloat("_WearStrength", 0f);
            m.SetFloat("_MossLevel", 0f);
            m.SetFloat("_Dust", 0f);
            m.SetColor("_BaseColor", new Color(1.15f, 1.1f, 1.05f));
        });
        var spitMat = Mat("M_SpiderSpit", "Assets/Materials/Dungeon/SpiderTunnel/M_LightCrack.mat", m =>
        {
            m.SetColor("_Color", new Color(0.5f, 0.56f, 0.46f));
        });
        // glow over the spiders (acid rim + eyes), the web a spit opens into, web over the player's eyes
        const string sp = "Assets/Art/Dungeon/Spider/";
        foreach (var t in new[] { "T_SpiderEyeMask.png", "T_SpitWeb.png", "T_ScreenWeb.png" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(sp + t);
            bool web = t != "T_SpiderEyeMask.png";
            int max = t == "T_ScreenWeb.png" ? 1024 : 512;
            if (ti.maxTextureSize != max || ti.alphaIsTransparency != web || ti.wrapMode != TextureWrapMode.Clamp)
            {
                ti.maxTextureSize = max;
                ti.alphaIsTransparency = web;
                ti.alphaSource = web ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
        }
        var glowMat = NewMat("M_SpiderGlow", "EscapeRoom/SpiderGlow", m =>
        {
            m.SetTexture("_EyeMask", AssetDatabase.LoadAssetAtPath<Texture2D>(sp + "T_SpiderEyeMask.png"));
            m.SetColor("_RimColor", new Color(0.45f, 1f, 0.08f));
            m.SetFloat("_RimPower", 4f);    // a thin outline, not a green spider
            m.SetFloat("_RimStrength", 0.32f);
            m.SetFloat("_EyeStrength", 3.2f);
        });
        var spitWebMat = NewMat("M_SpitWeb", "EscapeRoom/Glow", m =>
        {
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(sp + "T_SpitWeb.png"));
            m.SetColor("_Color", new Color(0.75f, 0.85f, 0.72f));
        });
        var screenWebMat = NewMat("M_ScreenWeb", "EscapeRoom/ScreenWeb", m =>
        {
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(sp + "T_ScreenWeb.png"));
            m.SetColor("_Color", new Color(0.8f, 0.85f, 0.8f, 1f));
        });
        var barMat = NewMat("M_SpiderHealthBar", "EscapeRoom/WorldBar", m =>
        {
            m.SetColor("_FillColor", new Color(0.55f, 1f, 0.1f, 1f));
            m.SetColor("_LowColor", new Color(1f, 0.25f, 0.05f, 1f));
            m.SetFloat("_Aspect", 6f);
            m.SetColor("_BackColor", new Color(0.1f, 0.11f, 0.08f, 0.85f));
        });
        var controller = SpiderController();
        var big = SpiderPrefab("Spider_Nest", 1.0f, mat, glowMat, barMat, 2, controller, 1.15f, 3.0f, new Vector2(3.5f, 5.5f), new Vector2(2.4f, 9f), new Vector2(3.5f, 6.5f));
        var small = SpiderPrefab("Spider_Loop", 0.5f, mat, glowMat, null, 1, controller, 1.0f, 3.2f, new Vector2(2.2f, 3.6f), new Vector2(1.8f, 7f), new Vector2(3f, 5.5f));

        var webbed = root.AddComponent<PlayerWebbed>();
        var wso = new SerializedObject(webbed);
        wso.FindProperty("screenWebMaterial").objectReferenceValue = screenWebMat;
        wso.FindProperty("vignetteMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Dungeon/Room3/M_ComfortVignette.mat");
        wso.ApplyModifiedPropertiesWithoutUndo();

        var swarm = root.AddComponent<SpiderSwarm>();
        var so = new SerializedObject(swarm);
        so.FindProperty("nestSpider").objectReferenceValue = big;
        so.FindProperty("loopSpider").objectReferenceValue = small;
        so.FindProperty("nest").objectReferenceValue = nest;
        so.FindProperty("webbed").objectReferenceValue = webbed;
        so.FindProperty("spitMaterial").objectReferenceValue = spitMat;
        so.FindProperty("spitWebMaterial").objectReferenceValue = spitWebMat;
        so.FindProperty("nestCenter").vector2Value = new Vector2(s_Lair.x, s_Lair.z);
        so.FindProperty("nestRadii").vector2Value = new Vector2(s_LairR.x, s_LairR.z);
        // they wait at the back of the nest, in front of the egg wall
        var home = new Vector3(s_Lair.x, 0f, s_Lair.z + 4.5f);
        home.y = March(home + Vector3.up * 2f, Vector3.down, 4f).y;
        so.FindProperty("nestHome").vector3Value = home;
        // the player wakes just past the burnt web, looking into the nest's passage
        var wakeXZ = Vector2.Lerp(Vector2.Lerp(L1.p, L2.p, 0.5f), L2.p, 0.6f);
        var wake = new Vector3(wakeXZ.x, 0f, wakeXZ.y);
        wake.y = March(wake + Vector3.up * 1.5f, Vector3.down, 4f).y;
        so.FindProperty("wakePoint").vector3Value = wake;
        // caught in the loop: back at the start of the cave, just inside the mouth, facing in
        var cave = new Vector3(NA.p.x, 0f, NA.p.y);
        cave.y = March(cave + Vector3.up * 1.5f, Vector3.down, 4f).y;
        so.FindProperty("caveStart").vector3Value = cave;
        so.FindProperty("caveStartForward").vector3Value = new Vector3(N1.p.x - NA.p.x, 0f, N1.p.y - NA.p.y).normalized;
        so.FindProperty("wakeForward").vector3Value = new Vector3(L3.p.x - L2.p.x, 0f, L3.p.y - L2.p.y).normalized;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>A material of its own shader (made once, then set up again each build).</summary>
    static Material NewMat(string name, string shader, System.Action<Material> setup)
    {
        var path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        else
            m.shader = Shader.Find(shader);
        setup(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    static UnityEditor.Animations.AnimatorController SpiderController()
    {
        const string path = StalPrefabDir + "/Spider.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;
        var clips = new Dictionary<string, AnimationClip>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(SpiderFbx))
            if (o is AnimationClip && !o.name.StartsWith("__"))
                clips[o.name] = (AnimationClip)o;
        foreach (var name in new[] { "idle", "walk", "run", "attack1", "attack2", "hit", "die" })
        {
            var st = sm.AddState(name);
            st.motion = clips[name];
            if (name == "idle")
                sm.defaultState = st;
        }
        return ctrl;
    }

    static Spider SpiderPrefab(string name, float span, Material mat, Material glow, Material bar, int health, RuntimeAnimatorController ctrl, float walk, float run, Vector2 keep, Vector2 spitRange, Vector2 spitPause)
    {
        var rootGo = new GameObject(name);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SpiderFbx));
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.name = "Model";
        model.transform.SetParent(rootGo.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one * (span / SpiderModelSpan);
        foreach (var junk in new[] { "CFXM2_BloodPuddle", "CFXM2_BloodSimple", "DamageTextPosition", "PerimeterDetection", "StunEffect" })
        {
            var t = model.transform.Find(junk);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        var anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
        smr.sharedMaterials = new[] { mat, glow }; // the glow is drawn over the body, a second pass
        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        smr.receiveShadows = false;
        smr.quality = SkinQuality.Bone2;
        var col = rootGo.AddComponent<SphereCollider>();
        col.center = new Vector3(0f, span * 0.2f, span * 0.05f);
        col.radius = span * 0.3f;
        var rb = rootGo.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        var spider = rootGo.AddComponent<Spider>();
        var so = new SerializedObject(spider);
        so.FindProperty("animator").objectReferenceValue = anim;
        so.FindProperty("body").objectReferenceValue = smr;
        so.FindProperty("size").floatValue = span;
        so.FindProperty("walkSpeed").floatValue = walk;
        so.FindProperty("runSpeed").floatValue = run;
        so.FindProperty("keepDistance").vector2Value = keep;
        so.FindProperty("spitRange").vector2Value = spitRange;
        so.FindProperty("spitPause").vector2Value = spitPause;
        so.FindProperty("maxHealth").intValue = health;
        if (bar != null)
        {
            // a small bar over it: 6 to 1, turned to the player at run time
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "HealthBar";
            q.transform.SetParent(rootGo.transform, false);
            q.transform.localPosition = Vector3.up * (span * 1.0f);
            q.transform.localScale = new Vector3(0.6f, 0.1f, 1f);
            var qr = q.GetComponent<MeshRenderer>();
            qr.sharedMaterial = bar;
            qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            qr.receiveShadows = false;
            so.FindProperty("healthBar").objectReferenceValue = qr;
            so.FindProperty("barHeight").floatValue = span * 1.0f;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(rootGo, StalPrefabDir + "/" + name + ".prefab");
        Object.DestroyImmediate(rootGo);
        return prefab.GetComponent<Spider>();
    }
}
