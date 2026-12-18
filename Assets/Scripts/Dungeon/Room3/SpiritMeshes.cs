using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the bodies of room 3's dark spirits at run time (a few thousand triangles each): a raven, a winged hound and
/// a serpent, made of uneven blobs, tapering tubes, torn feathers and ragged membranes. +z is forward, +y up, the
/// origin is the middle of the body. Vertex colour A says how wispy a part is (see EscapeRoom/ShadowSpirit): 0 the
/// solid core, 1 a frayed edge. Nothing is symmetric to the millimetre: every part is jittered by its own seed.
/// </summary>
public static class SpiritMeshes
{
    /// <summary>Gathers vertices and triangles of one mesh.</summary>
    public class Kit
    {
        readonly List<Vector3> m_V = new List<Vector3>();
        readonly List<Color> m_C = new List<Color>();
        readonly List<int> m_T = new List<int>();
        System.Random m_Rng;

        public Kit(int seed) { m_Rng = new System.Random(seed); }

        float Rand(float a, float b) => a + (float)m_Rng.NextDouble() * (b - a);

        int Add(Vector3 p, float wisp)
        {
            m_V.Add(p);
            m_C.Add(new Color(0f, 0f, 0f, Mathf.Clamp01(wisp)));
            return m_V.Count - 1;
        }

        void Tri(int a, int b, int c)
        {
            m_T.Add(a);
            m_T.Add(b);
            m_T.Add(c);
        }

        /// <summary>A lumpy ellipsoid.</summary>
        public void Blob(Vector3 center, Vector3 radii, Quaternion rot, float wisp, float lumps = 0.12f, int lat = 8, int lon = 12)
        {
            int start = m_V.Count;
            float p1 = Rand(0f, 6.28f), p2 = Rand(0f, 6.28f);
            for (int i = 0; i <= lat; i++)
            {
                float v = Mathf.PI * i / lat;
                for (int j = 0; j < lon; j++)
                {
                    float u = 2f * Mathf.PI * j / lon;
                    var dir = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    float bump = 1f + lumps * (Mathf.Sin(u * 3f + p1) * Mathf.Sin(v * 2f + p2) + Rand(-0.5f, 0.5f));
                    Add(center + rot * Vector3.Scale(dir, radii) * bump, wisp);
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = start + i * lon + j, b = start + i * lon + (j + 1) % lon;
                    int c = a + lon, d = b + lon;
                    Tri(a, c, b);
                    Tri(b, c, d);
                }
        }

        /// <summary>A tube through the points, its radius and wispiness per point (radius 0 = a point).</summary>
        public void Tube(Vector3[] pts, float[] radii, float[] wisp, int sides = 7, float jitter = 0.15f)
        {
            int start = m_V.Count;
            var up = Vector3.up;
            for (int i = 0; i < pts.Length; i++)
            {
                var fwd = (i < pts.Length - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                if (Mathf.Abs(Vector3.Dot(fwd, up)) > 0.95f)
                    up = Vector3.right;
                var side = Vector3.Cross(up, fwd).normalized;
                var top = Vector3.Cross(fwd, side);
                up = top;
                for (int j = 0; j < sides; j++)
                {
                    float a = 2f * Mathf.PI * j / sides;
                    float r = radii[i] * (1f + Rand(-jitter, jitter));
                    Add(pts[i] + (side * Mathf.Cos(a) + top * Mathf.Sin(a)) * r, wisp[i]);
                }
            }
            for (int i = 0; i < pts.Length - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * sides + j, b = start + i * sides + (j + 1) % sides;
                    int c = a + sides, d = b + sides;
                    Tri(a, b, c);
                    Tri(b, d, c);
                }
            // Cap the first ring.
            int cap = Add(pts[0] - (pts[1] - pts[0]).normalized * radii[0] * 0.4f, wisp[0]);
            for (int j = 0; j < sides; j++)
                Tri(cap, start + (j + 1) % sides, start + j);
        }

        public void Tube(Vector3 a, Vector3 b, float ra, float rb, float wa, float wb, int sides = 6)
        {
            var mid = Vector3.Lerp(a, b, 0.5f) + new Vector3(Rand(-1f, 1f), Rand(-1f, 1f), Rand(-1f, 1f)) * (a - b).magnitude * 0.04f;
            Tube(new[] { a, mid, b }, new[] { ra, (ra + rb) * 0.5f, rb }, new[] { wa, (wa + wb) * 0.5f, wb }, sides);
        }

        /// <summary>A feather or a torn strip: flat, along <paramref name="dir"/>, widest a third of the way, its end
        /// split into ragged points.</summary>
        public void Blade(Vector3 root, Vector3 dir, Vector3 normal, float length, float width, float wispRoot, float wispTip, float curl = 0.1f)
        {
            dir = dir.normalized;
            var side = Vector3.Cross(normal, dir).normalized;
            normal = Vector3.Cross(dir, side);
            const int Rows = 5;
            int start = m_V.Count;
            for (int i = 0; i <= Rows; i++)
            {
                float k = (float)i / Rows;
                float w = width * Mathf.Sin(Mathf.Lerp(0.25f, 1f, k) * Mathf.PI * 0.95f + 0.15f) * (i == Rows ? 0.6f : 1f);
                var c = root + dir * (length * k) + normal * (curl * length * k * k) + side * (Rand(-0.04f, 0.04f) * width);
                float wisp = Mathf.Lerp(wispRoot, wispTip, k);
                Add(c - side * (w * 0.5f), wisp);
                Add(c + side * (w * 0.5f), wisp);
            }
            for (int i = 0; i < Rows; i++)
            {
                int a = start + i * 2;
                Tri(a, a + 2, a + 1);
                Tri(a + 1, a + 2, a + 3);
            }
            // Ragged points at the end.
            int last = start + Rows * 2;
            var endC = root + dir * length + normal * (curl * length);
            int p1 = Add(endC + dir * (length * Rand(0.08f, 0.2f)) - side * (width * 0.2f), wispTip);
            int p2 = Add(endC + dir * (length * Rand(0.12f, 0.28f)) + side * (width * 0.15f), wispTip);
            Tri(last, p1, last + 1);
            Tri(p1, p2, last + 1);
        }

        /// <summary>A bat's wing between finger bones, all starting at <paramref name="root"/>: the skin between two
        /// fingers sags inward at its edge, and it is torn here and there.</summary>
        public void Membrane(Vector3 root, Vector3[] tips, float wispRoot, float wispEdge)
        {
            const int Rows = 5;
            for (int f = 0; f < tips.Length - 1; f++)
            {
                var a = tips[f];
                var b = tips[f + 1];
                int start = m_V.Count;
                for (int i = 0; i <= Rows; i++)
                {
                    float k = (float)i / Rows;
                    var pa = Vector3.Lerp(root, a, k);
                    var pb = Vector3.Lerp(root, b, k);
                    // The skin between: a few points across, the last row sagging towards the root.
                    for (int j = 0; j <= 3; j++)
                    {
                        float s = j / 3f;
                        var p = Vector3.Lerp(pa, pb, s);
                        float sag = (i == Rows ? 0.32f : 0.08f * k) * Mathf.Sin(s * Mathf.PI);
                        p = Vector3.Lerp(p, root, sag) + new Vector3(0f, Rand(-0.02f, 0.02f), 0f);
                        Add(p, Mathf.Lerp(wispRoot, wispEdge, k * k + (i == Rows ? Mathf.Sin(s * Mathf.PI) * 0.3f : 0f)));
                    }
                }
                for (int i = 0; i < Rows; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        if (i > 1 && Rand(0f, 1f) < 0.12f)
                            continue; // a tear
                        int p = start + i * 4 + j;
                        Tri(p, p + 4, p + 1);
                        Tri(p + 1, p + 4, p + 5);
                    }
            }
        }

        /// <summary>A cone: a tooth, a claw, a spike.</summary>
        public void Spike(Vector3 root, Vector3 tip, float radius, float wispRoot, float wispTip)
        {
            Tube(new[] { root, Vector3.Lerp(root, tip, 0.5f), tip }, new[] { radius, radius * 0.55f, 0.002f },
                new[] { wispRoot, (wispRoot + wispTip) * 0.5f, wispTip }, 5, 0.1f);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(m_V);
            mesh.SetColors(m_C);
            mesh.SetTriangles(m_T, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>The parts of one spirit: the body and its moving pieces, each with where it hangs (local to the body).</summary>
    public class Parts
    {
        public Mesh body;
        public Mesh wingL, wingR, wingOuterL, wingOuterR, jaw, segment, tailTip;
        public Vector3 shoulderL, shoulderR, elbowL, elbowR, jawPivot;
        public Vector3 eyeL, eyeR;
        public float eyeSize = 0.13f;
        public int segments;
        public float segmentGap;
        /// <summary>Radius of the sphere the fire must hit, and where it sits.</summary>
        public float hitRadius;
        public Vector3 hitCenter;
    }

    static Vector3 X(Vector3 v, float s) => new Vector3(v.x * s, v.y, v.z);

    // ---------------------------------------------------------------- Raven

    public static Parts Raven()
    {
        var p = new Parts();
        var k = new Kit(101);
        k.Blob(new Vector3(0f, 0f, -0.05f), new Vector3(0.3f, 0.29f, 0.62f), Quaternion.Euler(-6f, 0f, 2f), 0.05f, 0.14f);
        k.Blob(new Vector3(0.02f, -0.06f, 0.32f), new Vector3(0.27f, 0.3f, 0.34f), Quaternion.identity, 0.03f);
        k.Blob(new Vector3(-0.01f, 0.13f, 0.76f), new Vector3(0.19f, 0.18f, 0.24f), Quaternion.Euler(10f, 4f, 0f), 0.02f, 0.08f);
        // A long hooked beak, a little crooked.
        k.Tube(new[] { new Vector3(0f, 0.1f, 0.92f), new Vector3(0.01f, 0.07f, 1.16f), new Vector3(0.025f, 0f, 1.34f), new Vector3(0.03f, -0.1f, 1.42f) },
            new[] { 0.085f, 0.06f, 0.032f, 0.004f }, new[] { 0f, 0f, 0f, 0.1f }, 6, 0.08f);
        // A ruff of torn feathers round the neck.
        for (int i = 0; i < 11; i++)
        {
            float a = Mathf.Lerp(-150f, 150f, i / 10f) + (i * 37 % 11) - 5f;
            var dir = Quaternion.Euler(0f, 0f, a) * Vector3.up;
            var root = new Vector3(0f, 0.08f, 0.56f) + dir * 0.18f;
            k.Spike(root, root + (dir * 0.26f + Vector3.back * 0.3f) * (0.8f + (i % 3) * 0.2f), 0.05f, 0.15f, 0.85f);
        }
        // The tail: a fan of long ragged feathers.
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Lerp(-34f, 34f, i / 6f) + ((i * 13) % 7 - 3);
            var dir = Quaternion.Euler(8f, a, 0f) * Vector3.back;
            k.Blade(new Vector3(a * 0.002f, 0.02f, -0.55f), dir, Vector3.up, 0.85f + (i % 3) * 0.12f, 0.17f, 0.2f, 0.95f, 0.08f);
        }
        // Talons hanging under the body.
        for (int s = -1; s <= 1; s += 2)
        {
            var hip = new Vector3(0.12f * s, -0.24f, -0.08f);
            var foot = new Vector3(0.15f * s, -0.6f, -0.3f);
            k.Tube(hip, foot, 0.045f, 0.03f, 0.2f, 0.35f);
            for (int c = 0; c < 3; c++)
                k.Spike(foot, foot + new Vector3((c - 1) * 0.07f, -0.14f, 0.1f - Mathf.Abs(c - 1) * 0.05f), 0.02f, 0.35f, 0.5f);
        }
        p.body = k.Build("Raven_Body");

        // Wings: an inner part along the arm (secondaries) and an outer part (long primaries), each flaps on its own.
        for (int s = -1; s <= 1; s += 2)
        {
            var inner = new Kit(200 + s);
            var elbow = new Vector3(0.95f * s, 0.06f, -0.08f);
            inner.Tube(Vector3.zero, elbow, 0.08f, 0.05f, 0.1f, 0.2f);
            for (int i = 0; i < 6; i++)
            {
                float k01 = i / 5f;
                var root = Vector3.Lerp(new Vector3(0.05f * s, 0f, 0f), elbow, k01);
                inner.Blade(root, new Vector3(0.12f * s * k01, -0.02f, -1f), Vector3.up, 0.62f + 0.22f * Mathf.Sin(k01 * 3f), 0.2f, 0.1f, 0.85f, 0.05f);
            }
            var outer = new Kit(300 + s);
            var tip = new Vector3(0.85f * s, -0.02f, -0.12f);
            outer.Tube(Vector3.zero, tip, 0.05f, 0.02f, 0.2f, 0.4f);
            for (int i = 0; i < 7; i++)
            {
                float k01 = i / 6f;
                var root = Vector3.Lerp(Vector3.zero, tip, k01);
                var dir = Vector3.Slerp(new Vector3(0.25f * s, 0f, -1f), new Vector3(1f * s, 0f, -0.12f), k01);
                outer.Blade(root, dir, Vector3.up, 0.8f + 0.35f * k01 + (i % 2) * 0.1f, 0.16f, 0.15f, 1f, -0.06f);
            }
            if (s < 0)
            {
                p.wingL = inner.Build("Raven_WingL");
                p.wingOuterL = outer.Build("Raven_WingOuterL");
            }
            else
            {
                p.wingR = inner.Build("Raven_WingR");
                p.wingOuterR = outer.Build("Raven_WingOuterR");
            }
        }
        p.shoulderL = new Vector3(-0.24f, 0.12f, 0.12f);
        p.shoulderR = new Vector3(0.24f, 0.12f, 0.12f);
        p.elbowL = new Vector3(-0.95f, 0.06f, -0.08f);
        p.elbowR = new Vector3(0.95f, 0.06f, -0.08f);
        p.eyeL = new Vector3(-0.115f, 0.18f, 0.88f);
        p.eyeR = new Vector3(0.12f, 0.17f, 0.87f);
        p.hitRadius = 0.85f;
        p.hitCenter = new Vector3(0f, 0f, 0.15f);
        return p;
    }

    // ---------------------------------------------------------------- Winged hound

    public static Parts Hound()
    {
        var p = new Parts();
        var k = new Kit(401);
        k.Blob(new Vector3(0f, 0f, -0.1f), new Vector3(0.33f, 0.36f, 0.72f), Quaternion.Euler(-4f, 0f, -2f), 0.08f, 0.16f);
        k.Blob(new Vector3(0f, 0.03f, 0.42f), new Vector3(0.36f, 0.43f, 0.4f), Quaternion.identity, 0.03f, 0.1f);
        // Ribs showing through: thin bars along the flanks.
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 4; i++)
            {
                float z = 0.3f - i * 0.17f;
                k.Tube(new[] { new Vector3(0.05f * s, 0.34f, z), new Vector3(0.36f * s, 0.05f, z - 0.03f), new Vector3(0.22f * s, -0.32f, z + 0.02f) },
                    new[] { 0.035f, 0.04f, 0.02f }, new[] { 0f, 0.05f, 0.2f }, 5, 0.1f);
            }
        // Neck and head: a long wolf's skull, ears laid back, the snout wrinkled.
        k.Tube(new[] { new Vector3(0f, 0.15f, 0.62f), new Vector3(0f, 0.3f, 0.88f), new Vector3(0.01f, 0.4f, 1.04f) },
            new[] { 0.24f, 0.19f, 0.16f }, new[] { 0.05f, 0.03f, 0f }, 8);
        k.Blob(new Vector3(0f, 0.44f, 1.1f), new Vector3(0.2f, 0.19f, 0.24f), Quaternion.Euler(8f, 0f, 0f), 0f, 0.1f);
        k.Tube(new[] { new Vector3(0f, 0.41f, 1.22f), new Vector3(0f, 0.38f, 1.42f), new Vector3(0f, 0.34f, 1.6f) },
            new[] { 0.13f, 0.1f, 0.07f }, new[] { 0f, 0f, 0f }, 7, 0.1f);
        for (int s = -1; s <= 1; s += 2)
        {
            k.Spike(new Vector3(0.1f * s, 0.58f, 1.03f), new Vector3(0.17f * s, 0.84f, 0.88f), 0.07f, 0f, 0.4f);
            for (int t = 0; t < 4; t++) // upper fangs
                k.Spike(new Vector3(0.055f * s, 0.3f, 1.56f - t * 0.09f), new Vector3(0.05f * s, 0.2f - (t == 0 ? 0.06f : 0f), 1.57f - t * 0.09f), 0.018f, 0f, 0f);
        }
        // A ridge of spines along the back.
        for (int i = 0; i < 7; i++)
        {
            var root = new Vector3(0f, 0.36f - i * 0.02f, 0.45f - i * 0.16f);
            k.Spike(root, root + new Vector3(((i * 7) % 3 - 1) * 0.03f, 0.18f + (i % 2) * 0.08f, -0.12f), 0.04f, 0.05f, 0.6f);
        }
        // Forelegs that end in claws; no hind legs: the body thins into smoke.
        for (int s = -1; s <= 1; s += 2)
        {
            var shoulder = new Vector3(0.2f * s, -0.22f, 0.45f);
            var knee = new Vector3(0.23f * s, -0.68f, 0.62f + 0.05f * s);
            var paw = new Vector3(0.2f * s, -0.98f, 0.76f);
            k.Tube(new[] { shoulder, knee, paw }, new[] { 0.11f, 0.075f, 0.055f }, new[] { 0.05f, 0.25f, 0.45f }, 6);
            for (int c = 0; c < 4; c++)
                k.Spike(paw, paw + new Vector3((c - 1.5f) * 0.045f, -0.1f, 0.12f), 0.018f, 0.45f, 0.6f);
        }
        k.Tube(new[] { new Vector3(0f, 0f, -0.6f), new Vector3(0.05f, -0.1f, -1.15f), new Vector3(-0.04f, 0.05f, -1.7f), new Vector3(0.06f, -0.08f, -2.25f) },
            new[] { 0.3f, 0.22f, 0.12f, 0.02f }, new[] { 0.3f, 0.6f, 0.85f, 1f }, 8, 0.2f);
        p.body = k.Build("Hound_Body");

        var jaw = new Kit(450);
        jaw.Tube(new[] { Vector3.zero, new Vector3(0f, -0.03f, 0.2f), new Vector3(0f, -0.04f, 0.36f) }, new[] { 0.08f, 0.065f, 0.04f }, new[] { 0f, 0f, 0.05f }, 6, 0.1f);
        for (int s = -1; s <= 1; s += 2)
            for (int t = 0; t < 3; t++)
                jaw.Spike(new Vector3(0.04f * s, 0.02f, 0.32f - t * 0.09f), new Vector3(0.035f * s, 0.12f, 0.33f - t * 0.09f), 0.015f, 0f, 0f);
        p.jaw = jaw.Build("Hound_Jaw");
        p.jawPivot = new Vector3(0f, 0.3f, 1.24f);

        // Bat wings: the arm, and the hand with four long fingers and torn skin between them.
        for (int s = -1; s <= 1; s += 2)
        {
            var inner = new Kit(500 + s);
            var elbow = new Vector3(0.72f * s, 0.18f, -0.1f);
            inner.Tube(Vector3.zero, elbow, 0.07f, 0.05f, 0.05f, 0.15f);
            inner.Membrane(Vector3.zero, new[] { elbow, new Vector3(0.35f * s, -0.05f, -0.55f), new Vector3(0.05f * s, -0.15f, -0.75f) }, 0.15f, 0.8f);
            var outer = new Kit(600 + s);
            var tips = new[]
            {
                new Vector3(0.95f * s, 0.32f, 0.12f),
                new Vector3(1.2f * s, 0.05f, -0.22f),
                new Vector3(1.0f * s, -0.2f, -0.55f),
                new Vector3(0.6f * s, -0.28f, -0.72f),
                new Vector3(-0.3f * s, -0.2f, -0.5f),
            };
            for (int f = 0; f < tips.Length - 1; f++)
            {
                outer.Tube(Vector3.zero, tips[f], 0.04f, 0.012f, 0.1f, 0.3f, 5);
                outer.Spike(tips[f], tips[f] * 1.08f + Vector3.down * 0.04f, 0.015f, 0.3f, 0.5f);
            }
            outer.Membrane(Vector3.zero, tips, 0.15f, 0.95f);
            if (s < 0)
            {
                p.wingL = inner.Build("Hound_WingL");
                p.wingOuterL = outer.Build("Hound_WingOuterL");
            }
            else
            {
                p.wingR = inner.Build("Hound_WingR");
                p.wingOuterR = outer.Build("Hound_WingOuterR");
            }
        }
        p.shoulderL = new Vector3(-0.27f, 0.3f, 0.32f);
        p.shoulderR = new Vector3(0.27f, 0.3f, 0.32f);
        p.elbowL = new Vector3(-0.72f, 0.18f, -0.1f);
        p.elbowR = new Vector3(0.72f, 0.18f, -0.1f);
        p.eyeL = new Vector3(-0.1f, 0.5f, 1.27f);
        p.eyeR = new Vector3(0.105f, 0.49f, 1.28f);
        p.eyeSize = 0.15f;
        p.hitRadius = 0.95f;
        p.hitCenter = new Vector3(0f, 0.1f, 0.35f);
        return p;
    }

    // ---------------------------------------------------------------- Serpent

    public static Parts Serpent()
    {
        var p = new Parts();
        var k = new Kit(701);
        k.Blob(new Vector3(0f, 0.02f, 0f), new Vector3(0.24f, 0.19f, 0.36f), Quaternion.Euler(4f, 0f, 0f), 0f, 0.12f);
        k.Tube(new[] { new Vector3(0f, 0.02f, 0.22f), new Vector3(0f, 0f, 0.42f), new Vector3(0f, -0.03f, 0.62f) },
            new[] { 0.16f, 0.12f, 0.08f }, new[] { 0f, 0f, 0f }, 7, 0.1f);
        for (int s = -1; s <= 1; s += 2)
        {
            // Swept-back horns, one longer than the other.
            float len = s < 0 ? 1f : 0.85f;
            k.Tube(new[] { new Vector3(0.12f * s, 0.12f, -0.02f), new Vector3(0.24f * s, 0.26f, -0.3f * len), new Vector3(0.3f * s, 0.24f, -0.6f * len), new Vector3(0.27f * s, 0.12f, -0.82f * len) },
                new[] { 0.065f, 0.045f, 0.025f, 0.003f }, new[] { 0f, 0.05f, 0.2f, 0.4f }, 6, 0.08f);
            for (int t = 0; t < 4; t++)
                k.Spike(new Vector3(0.06f * s, -0.07f, 0.6f - t * 0.1f), new Vector3(0.055f * s, -0.18f, 0.61f - t * 0.1f), 0.016f, 0f, 0f);
            // Ragged fins behind the jaw.
            k.Blade(new Vector3(0.18f * s, 0f, -0.12f), new Vector3(0.8f * s, 0.1f, -1f), Vector3.up, 0.5f, 0.3f, 0.2f, 1f, 0.1f);
        }
        for (int i = 0; i < 4; i++)
            k.Spike(new Vector3(0f, 0.17f, 0.12f - i * 0.12f), new Vector3(0f, 0.36f - i * 0.04f, -0.02f - i * 0.12f), 0.035f, 0.05f, 0.6f);
        p.body = k.Build("Serpent_Head");

        var jaw = new Kit(750);
        jaw.Tube(new[] { Vector3.zero, new Vector3(0f, -0.02f, 0.22f), new Vector3(0f, -0.03f, 0.42f) }, new[] { 0.1f, 0.07f, 0.04f }, new[] { 0f, 0f, 0.05f }, 6, 0.1f);
        for (int s = -1; s <= 1; s += 2)
            for (int t = 0; t < 3; t++)
                jaw.Spike(new Vector3(0.05f * s, 0.02f, 0.38f - t * 0.1f), new Vector3(0.045f * s, 0.13f, 0.39f - t * 0.1f), 0.015f, 0f, 0f);
        p.jaw = jaw.Build("Serpent_Jaw");
        p.jawPivot = new Vector3(0f, -0.1f, 0.18f);

        // One body segment (scaled down along the tail by the spirit), with a spine on top and a frayed underside.
        var seg = new Kit(780);
        seg.Blob(Vector3.zero, new Vector3(0.24f, 0.21f, 0.3f), Quaternion.identity, 0.12f, 0.14f, 6, 10);
        seg.Spike(new Vector3(0f, 0.17f, 0.05f), new Vector3(0f, 0.36f, -0.12f), 0.04f, 0.1f, 0.7f);
        seg.Blade(new Vector3(0f, -0.15f, 0.05f), new Vector3(0f, -0.4f, -1f), Vector3.right, 0.35f, 0.22f, 0.4f, 1f, 0.05f);
        p.segment = seg.Build("Serpent_Segment");
        var tail = new Kit(790);
        tail.Tube(new[] { Vector3.zero, new Vector3(0.03f, 0.02f, -0.35f), new Vector3(-0.02f, -0.02f, -0.75f), new Vector3(0.04f, 0.03f, -1.1f) },
            new[] { 0.12f, 0.08f, 0.04f, 0.005f }, new[] { 0.5f, 0.75f, 0.95f, 1f }, 6, 0.2f);
        p.tailTip = tail.Build("Serpent_Tail");
        p.segments = 12;
        p.segmentGap = 0.36f;
        p.eyeL = new Vector3(-0.135f, 0.09f, 0.2f);
        p.eyeR = new Vector3(0.13f, 0.085f, 0.21f);
        p.eyeSize = 0.12f;
        p.hitRadius = 0.85f;
        p.hitCenter = new Vector3(0f, 0f, -0.2f);
        return p;
    }
}
