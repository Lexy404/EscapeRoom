using UnityEngine;

/// <summary>
/// Procedural plant meshes appended to a <see cref="MeshBuilder"/>: tall grass clumps, ferns and mushrooms.
/// Thin parts are two-sided (each triangle is added in both windings, sharing vertices) and their normals lean
/// upward so both sides are lit like the ground. UV.x carries a per-plant colour variation (see T_Plant),
/// UV.y runs from base (0) to tip (1).
/// </summary>
public static class Flora
{
    /// <summary>A clump of tall grass blades rooted around <paramref name="basePos"/>.</summary>
    public static void AddGrassClump(MeshBuilder mb, Vector3 basePos, float height, System.Random rng)
    {
        int blades = 9 + rng.Next(7);
        float variation = (float)rng.NextDouble();
        for (int b = 0; b < blades; b++)
        {
            float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
            var outward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var root = basePos + outward * (float)rng.NextDouble() * 0.2f;
            float h = height * Mathf.Lerp(0.55f, 1.1f, (float)rng.NextDouble());
            float lean = Mathf.Lerp(0.05f, 0.35f, (float)rng.NextDouble());
            float curl = Mathf.Lerp(0.05f, 0.4f, (float)rng.NextDouble());
            float width = Mathf.Lerp(0.018f, 0.035f, (float)rng.NextDouble());
            // Blade faces roughly sideways to its lean, with a random twist.
            float twist = ((float)rng.NextDouble() - 0.5f) * 1.2f;
            var side = Quaternion.AngleAxis(twist * Mathf.Rad2Deg, Vector3.up) * Vector3.Cross(Vector3.up, outward);
            float u = Mathf.Clamp01(variation + ((float)rng.NextDouble() - 0.5f) * 0.2f);

            int start = mb.VertexCount;
            float[] ts = { 0f, 0.45f, 0.8f };
            foreach (float t in ts)
            {
                var p = root + Vector3.up * h * t + outward * h * (lean * t + curl * t * t);
                float w = width * (1f - 0.75f * t);
                AddVertex(mb, p - side * w, outward, u, t);
                AddVertex(mb, p + side * w, outward, u, t);
            }
            var tip = root + Vector3.up * h + outward * h * (lean + curl);
            AddVertex(mb, tip, outward, u, 1f);

            for (int s = 0; s < 2; s++)
            {
                int a = start + s * 2;
                DoubleQuad(mb, a, a + 1, a + 2, a + 3);
            }
            DoubleTri(mb, start + 4, start + 5, start + 6);
        }
    }

    /// <summary>A fern: drooping fronds with alternating leaflets.</summary>
    public static void AddFern(MeshBuilder mb, Vector3 basePos, float size, System.Random rng)
    {
        int fronds = 6 + rng.Next(3);
        float variation = (float)rng.NextDouble();
        float yaw0 = (float)rng.NextDouble() * Mathf.PI * 2f;
        for (int f = 0; f < fronds; f++)
        {
            float yaw = yaw0 + (f + ((float)rng.NextDouble() - 0.5f) * 0.5f) / fronds * Mathf.PI * 2f;
            var outward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var side = Vector3.Cross(Vector3.up, outward);
            float length = size * Mathf.Lerp(0.6f, 1f, (float)rng.NextDouble());
            float pitch0 = Mathf.Lerp(72f, 86f, (float)rng.NextDouble());
            float u = Mathf.Clamp01(variation + ((float)rng.NextDouble() - 0.5f) * 0.25f);

            const int steps = 7;
            var p = basePos;
            float seg = length / steps;
            for (int i = 0; i < steps; i++)
            {
                float s = (float)i / steps;
                // The frond rises and then arches over.
                float pitch = Mathf.Lerp(pitch0, -15f, s * s) * Mathf.Deg2Rad;
                var dir = outward * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
                var next = p + dir * seg;
                // Stalk (rachis): a thin ribbon so the frond visibly grows out of the ground.
                {
                    float w0 = Mathf.Lerp(0.018f, 0.006f, s) * size, w1 = Mathf.Lerp(0.018f, 0.006f, s + 1f / steps) * size;
                    int a = mb.VertexCount;
                    AddVertex(mb, p - side * w0, outward, u, s * 0.5f);
                    AddVertex(mb, p + side * w0, outward, u, s * 0.5f);
                    AddVertex(mb, next - side * w1, outward, u, (s + 1f / steps) * 0.5f);
                    AddVertex(mb, next + side * w1, outward, u, (s + 1f / steps) * 0.5f);
                    DoubleQuad(mb, a, a + 1, a + 2, a + 3);
                }
                if (i > 0)
                {
                    float leaf = length * 0.32f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.15f, 1f, s)) * Mathf.Lerp(1f, 0.5f, s);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        var tipPos = p + side * k * leaf + dir * seg * 0.9f + Vector3.down * leaf * 0.15f;
                        int a = mb.VertexCount;
                        AddVertex(mb, p, outward, u, s);
                        AddVertex(mb, next, outward, u, s + 1f / steps);
                        AddVertex(mb, tipPos, outward, u, s + 0.5f / steps);
                        DoubleTri(mb, a, a + 1, a + 2);
                    }
                }
                p = next;
            }
        }
    }

    /// <summary>
    /// A mushroom growing along <paramref name="up"/> (use the wall normal for mushrooms on tunnel walls).
    /// Stem and cap go to separate builders so they can use different materials (or the same one).
    /// The UVs fit the gradient textures T_Mushroom and T_MushroomGlow: x = variation from mushroom to mushroom,
    /// y = 0..0.45 from the foot to the top of the stem, 0.52..1 from the top of the cap over its rim to the gills.
    /// </summary>
    public static void AddMushroom(MeshBuilder caps, MeshBuilder stems, Vector3 basePos, Vector3 up, float size, System.Random rng)
    {
        up = up.normalized;
        var tilt = Quaternion.AngleAxis(((float)rng.NextDouble() - 0.5f) * 30f, MeshBuilder.AnyPerpendicular(up));
        var axis = tilt * up;
        float height = size * Mathf.Lerp(1.1f, 2f, (float)rng.NextDouble());
        float stemRadius = size * Mathf.Lerp(0.12f, 0.2f, (float)rng.NextDouble());
        var bend = MeshBuilder.AnyPerpendicular(axis) * height * 0.15f * ((float)rng.NextDouble() - 0.5f);

        var p0 = basePos - axis * size * 0.1f;
        var p1 = basePos + axis * height * 0.5f + bend;
        var p2 = basePos + axis * height;
        float shade = Mathf.Repeat(basePos.x * 7.3f + basePos.y * 5.1f + basePos.z * 3.7f, 1f) * 0.9f + 0.05f;
        int firstStem = stems.VertexCount;
        stems.AddTube(new[] { p0, p1, p2 }, new[] { stemRadius * 1.15f, stemRadius, stemRadius * 0.85f }, 6, 1f);
        for (int i = firstStem; i < stems.VertexCount; i++)
            stems.uvs[i] = new Vector2(shade, (i - firstStem) / 7 * 0.22f + 0.005f);

        var capRot = Quaternion.FromToRotation(Vector3.up, axis) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
        float capR = size * Mathf.Lerp(0.45f, 0.7f, (float)rng.NextDouble());
        int firstCap = caps.VertexCount;
        caps.AddBlob(p2 + axis * capR * 0.12f, new Vector3(capR, capR * Mathf.Lerp(0.35f, 0.6f, (float)rng.NextDouble()), capR),
            capRot, 0.12f, rng.Next(1000), CapRings, 8);
        for (int i = firstCap; i < caps.VertexCount; i++)
            caps.uvs[i] = new Vector2(shade, Mathf.Lerp(0.52f, 0.98f, caps.uvs[i].y));
    }

    const int CapRings = 4;

    /// <summary>Moves a mushroom's foot onto the surface it grows from and gives the direction it grows in; false = nothing to stand on.</summary>
    public delegate bool Seat(ref Vector3 foot, ref Vector3 up);

    /// <summary>A cluster of 3..7 mushrooms of similar size around a point; <paramref name="seat"/> puts each one on the surface.</summary>
    public static void AddMushroomCluster(MeshBuilder caps, MeshBuilder stems, Vector3 center, Vector3 up, float size, float spread, System.Random rng, Seat seat = null)
    {
        int count = 3 + rng.Next(5);
        var t1 = MeshBuilder.AnyPerpendicular(up);
        var t2 = Vector3.Cross(up, t1);
        for (int i = 0; i < count; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = spread * Mathf.Sqrt((float)rng.NextDouble());
            var p = center + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * r;
            float own = size * Mathf.Lerp(0.5f, 1.2f, (float)rng.NextDouble());
            var growth = up;
            if (seat == null || seat(ref p, ref growth))
                AddMushroom(caps, stems, p, growth, own, rng);
        }
    }

    /// <summary>A low leafy shrub: thin twigs fanning out of the ground, covered in small pointed leaves.</summary>
    public static void AddBush(MeshBuilder leaves, MeshBuilder twigs, Vector3 basePos, float size, System.Random rng)
    {
        int count = 5 + rng.Next(4);
        float variation = (float)rng.NextDouble();
        for (int k = 0; k < count; k++)
        {
            float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
            var outward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            float rise = Mathf.Lerp(0.9f, 2.2f, (float)rng.NextDouble());
            var dir = (outward + Vector3.up * rise).normalized;
            float length = size * Mathf.Lerp(0.6f, 1f, (float)rng.NextDouble());

            var pts = new Vector3[4];
            var p = basePos;
            for (int i = 0; i < 4; i++)
            {
                pts[i] = p;
                dir = (dir + new Vector3((float)rng.NextDouble() - 0.5f, -0.15f, (float)rng.NextDouble() - 0.5f) * 0.4f).normalized;
                p += dir * length / 3f;
            }
            twigs.AddTube(pts, new[] { 0.012f * size + 0.006f, 0.009f, 0.006f, 0.003f }, 4, 1f);

            // Leaves along the upper two thirds of the twig.
            int leafCount = 7 + rng.Next(5);
            for (int l = 0; l < leafCount; l++)
            {
                float t = Mathf.Lerp(0.3f, 1f, (float)rng.NextDouble());
                int seg = Mathf.Min(2, (int)(t * 3f));
                var at = Vector3.Lerp(pts[seg], pts[seg + 1], t * 3f - seg);
                var leafDir = (Random3(rng) + outward * 0.6f + Vector3.up * 0.3f).normalized;
                float leafLen = size * Mathf.Lerp(0.09f, 0.15f, (float)rng.NextDouble());
                AddLeaf(leaves, at, leafDir, leafLen, leafLen * 0.45f, outward, Mathf.Clamp01(variation + ((float)rng.NextDouble() - 0.5f) * 0.3f), rng);
            }
        }
    }

    /// <summary>Broad-leaved plant (burdock-like): a rosette of large leaves on arching stalks.</summary>
    public static void AddBroadleaf(MeshBuilder mb, Vector3 basePos, float size, System.Random rng)
    {
        int count = 5 + rng.Next(4);
        float variation = (float)rng.NextDouble();
        float yaw0 = (float)rng.NextDouble() * Mathf.PI * 2f;
        for (int k = 0; k < count; k++)
        {
            float yaw = yaw0 + (k + ((float)rng.NextDouble() - 0.5f) * 0.6f) / count * Mathf.PI * 2f;
            var outward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var side = Vector3.Cross(Vector3.up, outward);
            float stalk = size * Mathf.Lerp(0.3f, 0.55f, (float)rng.NextDouble());
            var top = basePos + Vector3.up * stalk + outward * stalk * 0.45f;
            float u = Mathf.Clamp01(variation + ((float)rng.NextDouble() - 0.5f) * 0.2f);

            // Stalk ribbon.
            int a = mb.VertexCount;
            float w = 0.012f * size;
            AddVertex(mb, basePos - side * w, outward, u, 0f);
            AddVertex(mb, basePos + side * w, outward, u, 0f);
            AddVertex(mb, top - side * w * 0.7f, outward, u, 0.3f);
            AddVertex(mb, top + side * w * 0.7f, outward, u, 0.3f);
            DoubleQuad(mb, a, a + 1, a + 2, a + 3);

            // Leaf blade: an oval drooping outward from the top of the stalk, folded along the midrib.
            float len = size * Mathf.Lerp(0.4f, 0.6f, (float)rng.NextDouble());
            float width = len * Mathf.Lerp(0.55f, 0.75f, (float)rng.NextDouble());
            var leafDir = (outward + Vector3.down * Mathf.Lerp(0.1f, 0.5f, (float)rng.NextDouble())).normalized;
            var leafSide = Vector3.Cross(Vector3.up, leafDir).normalized;
            var leafUp = Vector3.Cross(leafDir, leafSide).normalized;
            const int rows = 5;
            int start = mb.VertexCount;
            for (int r = 0; r <= rows; r++)
            {
                float t = (float)r / rows;
                float halfW = width * 0.5f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.08f, 1f, t)) * (1f - 0.25f * t);
                var mid = top + leafDir * len * t + Vector3.down * len * 0.25f * t * t;
                var lift = leafUp * halfW * 0.35f; // edges curl up, the midrib stays low
                AddVertex(mb, mid - leafSide * halfW + lift, outward, u, 0.3f + 0.7f * t);
                AddVertex(mb, mid, outward, u, 0.3f + 0.7f * t);
                AddVertex(mb, mid + leafSide * halfW + lift, outward, u, 0.3f + 0.7f * t);
            }
            for (int r = 0; r < rows; r++)
            {
                int b = start + r * 3;
                DoubleQuad(mb, b, b + 1, b + 3, b + 4);
                DoubleQuad(mb, b + 1, b + 2, b + 4, b + 5);
            }
        }
    }

    /// <summary>
    /// A cluster of small glowing flowers: thin stems (to <paramref name="stems"/>) with cup-shaped heads of
    /// pointed petals (to <paramref name="petals"/>, an unlit glowing material).
    /// </summary>
    public static void AddFlowerCluster(MeshBuilder petals, MeshBuilder stems, Vector3 center, float size, System.Random rng)
    {
        int count = 4 + rng.Next(6);
        for (int k = 0; k < count; k++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = 0.25f * size / 0.35f * Mathf.Sqrt((float)rng.NextDouble());
            var basePos = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            float height = size * Mathf.Lerp(0.6f, 1.2f, (float)rng.NextDouble());
            var lean = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.3f * height;
            var top = basePos + Vector3.up * height + lean;
            var mid = basePos + Vector3.up * height * 0.5f + lean * 0.3f;
            stems.AddTube(new[] { basePos - Vector3.up * 0.02f, mid, top }, new[] { 0.006f, 0.005f, 0.004f }, 4, 1f);

            // Head nods slightly to one side.
            var axis = (Vector3.up + lean.normalized * 0.5f + Random3(rng) * 0.3f).normalized;
            var t1 = MeshBuilder.AnyPerpendicular(axis);
            var t2 = Vector3.Cross(axis, t1);
            int petalCount = 5 + rng.Next(2);
            float petalLen = size * Mathf.Lerp(0.13f, 0.2f, (float)rng.NextDouble());
            int c = petals.VertexCount;
            AddVertex(petals, top + axis * petalLen * 0.1f, axis, 0.5f, 0f);
            for (int p = 0; p < petalCount; p++)
            {
                float ang = (p + 0.5f) / petalCount * Mathf.PI * 2f;
                float ang0 = (float)p / petalCount * Mathf.PI * 2f, ang1 = (p + 1f) / petalCount * Mathf.PI * 2f;
                var dir = t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang);
                // Cup: petals open at ~45 degrees.
                var tip = top + (dir + axis) * petalLen * 0.72f;
                var e0 = top + (t1 * Mathf.Cos(ang0) + t2 * Mathf.Sin(ang0)) * petalLen * 0.3f + axis * petalLen * 0.15f;
                var e1 = top + (t1 * Mathf.Cos(ang1) + t2 * Mathf.Sin(ang1)) * petalLen * 0.3f + axis * petalLen * 0.15f;
                int v = petals.VertexCount;
                AddVertex(petals, e0, axis, 0.5f, 0.5f);
                AddVertex(petals, tip, axis, 0.5f, 1f);
                AddVertex(petals, e1, axis, 0.5f, 0.5f);
                DoubleTri(petals, c, v, v + 1);
                DoubleTri(petals, c, v + 1, v + 2);
            }
        }
    }

    static Vector3 Random3(System.Random rng) =>
        new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 2f;

    static void AddLeaf(MeshBuilder mb, Vector3 at, Vector3 dir, float length, float width, Vector3 outward, float u, System.Random rng)
    {
        var side = Vector3.Cross(dir, Vector3.up);
        if (side.sqrMagnitude < 1e-4f)
            side = MeshBuilder.AnyPerpendicular(dir);
        side = (side.normalized + Random3(rng) * 0.3f).normalized;
        int a = mb.VertexCount;
        AddVertex(mb, at, outward, u, 0.2f);
        AddVertex(mb, at + dir * length * 0.45f - side * width * 0.5f, outward, u, 0.6f);
        AddVertex(mb, at + dir * length, outward, u, 1f);
        AddVertex(mb, at + dir * length * 0.45f + side * width * 0.5f, outward, u, 0.6f);
        DoubleTri(mb, a, a + 1, a + 2);
        DoubleTri(mb, a, a + 2, a + 3);
    }

    static void AddVertex(MeshBuilder mb, Vector3 p, Vector3 outward, float u, float v)
    {
        mb.vertices.Add(p);
        mb.normals.Add((Vector3.up * 0.85f + outward * 0.3f).normalized);
        mb.uvs.Add(new Vector2(u, v));
    }

    static void DoubleTri(MeshBuilder mb, int a, int b, int c)
    {
        mb.triangles.Add(a); mb.triangles.Add(b); mb.triangles.Add(c);
        mb.triangles.Add(a); mb.triangles.Add(c); mb.triangles.Add(b);
    }

    // a,b = lower edge; c,d = upper edge
    static void DoubleQuad(MeshBuilder mb, int a, int b, int c, int d)
    {
        DoubleTri(mb, a, c, b);
        DoubleTri(mb, b, c, d);
    }
}
