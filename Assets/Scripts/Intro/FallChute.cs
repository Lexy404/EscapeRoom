using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds, at runtime, the underground path the player tumbles down:
/// a short crooked shaft right under the player's feet, then a winding, bumpy earth chute
/// that ends in an opening in the dungeon ceiling above the landing point.
/// Provides arc-length sampling of the centerline for the rider.
/// </summary>
public class FallChute : MonoBehaviour
{
    public struct Sample
    {
        public Vector3 position;   // centerline
        public Vector3 tangent;    // direction of travel
        public float radius;       // tunnel radius here
        public float seat;         // 0 = free fall in the shaft, 1 = sliding on the chute floor
    }

    readonly List<Vector3> m_Points = new List<Vector3>();
    readonly List<float> m_Radii = new List<float>();
    readonly List<float> m_Seat = new List<float>();
    readonly List<float> m_Cumulative = new List<float>();

    public float Length => m_Cumulative.Count > 0 ? m_Cumulative[m_Cumulative.Count - 1] : 0f;
    public float ShaftLength { get; private set; }
    public Vector3 ExitPoint => m_Points[m_Points.Count - 1];

    /// <summary>Creates the chute GameObject (not parented to any zone).</summary>
    public static FallChute Create(Vector3 holeCenter, Vector3 forward, Vector3 landingPoint, float holeRadius,
        Material earthMaterial, Material rootMaterial, Material glowMaterial, Material ceilingMaterial, int seed,
        Material[] glowMushroomMaterials = null, Material rockMaterial = null, float exitHeight = 4.2f)
    {
        var go = new GameObject("FallChute");
        var chute = go.AddComponent<FallChute>();
        chute.m_GlowMushrooms = glowMushroomMaterials;
        chute.m_RockMaterial = rockMaterial;
        chute.Build(holeCenter, forward, landingPoint, holeRadius, earthMaterial, rootMaterial, glowMaterial, ceilingMaterial, seed, exitHeight);
        return chute;
    }

    Material[] m_GlowMushrooms;
    Material m_RockMaterial;

    void Build(Vector3 hole, Vector3 forward, Vector3 landing, float holeRadius,
        Material earth, Material rootMat, Material glow, Material ceilingMat, int seed, float exitHeight)
    {
        var rng = new System.Random(seed);
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 1e-4f)
            forward = Vector3.forward;
        var right = Vector3.Cross(Vector3.up, forward);

        // --- 1. Crooked shaft: drops ~4.5 m, leaning forward and a bit sideways (not symmetric).
        float side = rng.NextDouble() < 0.5 ? -1f : 1f;
        var shaftBottom = hole + forward * 1.6f + right * side * 0.6f + Vector3.down * 4.5f;
        var c1 = hole + Vector3.down * 2.2f + right * side * 0.35f;
        var c2 = shaftBottom - forward * 1.2f + Vector3.up * 0.6f;
        const int shaftSamples = 14;
        for (int i = 0; i < shaftSamples; i++)
        {
            float t = (float)i / (shaftSamples - 1);
            AddPoint(Bezier(hole + Vector3.up * 0.3f, c1, c2, shaftBottom, t),
                Mathf.Lerp(holeRadius * 1.05f, 1.25f, Mathf.SmoothStep(0f, 1f, t)),
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, t)));
        }
        ShaftLength = Length;

        // --- 2. Winding chute from the shaft bottom to the exit above the landing point.
        // The path goes a -> detour point W -> exit b, with W chosen on the side the player faces so that
        // |aW| + |Wb| is about the target length. This never folds back on itself, wherever the hole opens.
        const float targetHorizontalLength = 30f;
        var a = new Vector2(shaftBottom.x, shaftBottom.z);
        var landing2 = new Vector2(landing.x, landing.z);
        var ta = new Vector2(forward.x, forward.z);
        var w = DetourPoint(a, landing2, ta, targetHorizontalLength);
        var tb = (landing2 - w).sqrMagnitude > 1e-4f ? (landing2 - w).normalized : ta;
        var b = landing2 - tb * 2.2f;                 // the arc out of the chute carries the player forward
        var exit = new Vector3(b.x, landing.y + exitHeight, b.y);
        var exitDir = new Vector3(tb.x, 0f, tb.y);

        // Two Hermite segments a->W->b with matching tangent at W.
        var tw = (b - a).sqrMagnitude > 1e-4f ? (b - a).normalized : new Vector2(-ta.y, ta.x);
        float lenAW = (w - a).magnitude, lenWB = (b - w).magnitude;
        float split = lenAW / Mathf.Max(lenAW + lenWB, 1e-3f);

        const int chuteSamples = 110;
        float wiggleSeed = (float)rng.NextDouble() * 50f;
        float drop = shaftBottom.y - exit.y;
        for (int i = 1; i <= chuteSamples; i++)
        {
            float u = (float)i / chuteSamples;
            Vector2 h, tangent2;
            if (u <= split)
            {
                float s = u / Mathf.Max(split, 1e-3f);
                h = Hermite(a, w, ta * lenAW * 1.2f, tw * lenAW, s);
                tangent2 = HermiteTangent(a, w, ta * lenAW * 1.2f, tw * lenAW, s).normalized;
            }
            else
            {
                float s = (u - split) / Mathf.Max(1f - split, 1e-3f);
                h = Hermite(w, b, tw * lenWB, tb * lenWB, s);
                tangent2 = HermiteTangent(w, b, tw * lenWB, tb * lenWB, s).normalized;
            }
            // Small extra lateral wiggle so it never feels like a straight pipe.
            var lateral = new Vector2(tangent2.y, -tangent2.x);
            h += lateral * (Mathf.PerlinNoise(wiggleSeed, u * 4f) - 0.5f) * 1.4f * Mathf.Sin(u * Mathf.PI);

            // Descends steeper in the middle, eases out before the exit, with a few bumps.
            float descent = Mathf.Lerp(u, Mathf.SmoothStep(0f, 1f, u), 0.6f);
            float bumps = Mathf.Sin(u * Mathf.PI * 9f) * 0.18f * Mathf.Sin(u * Mathf.PI);
            float y = shaftBottom.y - drop * descent + bumps;

            float radius = 1.15f + (Mathf.PerlinNoise(wiggleSeed + 3f, u * 6f) - 0.5f) * 0.35f;
            if (u > 0.93f)
                radius += (u - 0.93f) / 0.07f * 0.6f; // flare at the exit
            AddPoint(new Vector3(h.x, y, h.y), radius, 1f);
        }

        BuildMeshes(earth, rootMat, glow, ceilingMat, rng, landing.y, exitDir);
    }

    void AddPoint(Vector3 p, float radius, float seat)
    {
        if (m_Points.Count > 0)
            m_Cumulative.Add(m_Cumulative[m_Cumulative.Count - 1] + Vector3.Distance(m_Points[m_Points.Count - 1], p));
        else
            m_Cumulative.Add(0f);
        m_Points.Add(p);
        m_Radii.Add(radius);
        m_Seat.Add(seat);
    }

    public Sample Evaluate(float distance)
    {
        distance = Mathf.Clamp(distance, 0f, Length);
        int hi = m_Cumulative.BinarySearch(distance);
        if (hi < 0) hi = ~hi;
        hi = Mathf.Clamp(hi, 1, m_Points.Count - 1);
        int lo = hi - 1;
        float span = m_Cumulative[hi] - m_Cumulative[lo];
        float t = span > 1e-5f ? (distance - m_Cumulative[lo]) / span : 0f;
        return new Sample
        {
            position = Vector3.Lerp(m_Points[lo], m_Points[hi], t),
            tangent = (m_Points[hi] - m_Points[lo]).normalized,
            radius = Mathf.Lerp(m_Radii[lo], m_Radii[hi], t),
            seat = Mathf.Lerp(m_Seat[lo], m_Seat[hi], t),
        };
    }

    // ------------------------------------------------------------------ meshes

    void BuildMeshes(Material earth, Material rootMat, Material glow, Material ceilingMat, System.Random rng, float floorY, Vector3 exitDir)
    {
        float noiseSeed = (float)rng.NextDouble() * 100f;

        // Tunnel walls (faces inward). Starts with a wide flare hidden under the forest floor.
        var points = new List<Vector3>(m_Points);
        var radii = new List<float>(m_Radii);
        points.Insert(0, m_Points[0] + Vector3.up * 0.25f);
        radii.Insert(0, m_Radii[0] * 1.6f);
        var tunnel = new MeshBuilder();
        tunnel.AddTube(points, radii, 16, 0.3f, inward: true,
            radiusNoise: (i, a01) =>
            {
                float n = Mathf.PerlinNoise(a01 * 5f + noiseSeed, i * 0.35f) - 0.5f;
                return n * 0.55f;
            },
            initialNormal: Vector3.forward);
        var tunnelGo = AddPart("Tunnel", tunnel, earth);

        // Temporary collider on the tunnel so decorations can be placed exactly on the (noisy) wall surface.
        MeshCollider wall = null;
        if (tunnelGo != null)
        {
            wall = tunnelGo.AddComponent<MeshCollider>();
            wall.sharedMesh = tunnelGo.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
        }
        BuildWallDecor(wall, rng);
        if (wall != null)
            Destroy(wall);

        // Roots poking through the walls, mostly in the shaft.
        var roots = new MeshBuilder();
        for (int i = 0; i < 26; i++)
        {
            float d = i < 12 ? Mathf.Lerp(0.2f, ShaftLength, (float)rng.NextDouble()) : Mathf.Lerp(ShaftLength, Length * 0.9f, (float)rng.NextDouble());
            var s = Evaluate(d);
            var perp = Vector3.ProjectOnPlane(Random.onUnitSphere, s.tangent).normalized;
            if (s.seat > 0.5f && Vector3.Dot(perp, Vector3.down) > 0.3f)
                perp = Vector3.Reflect(perp, Vector3.up); // keep the chute floor clear
            var start = s.position + perp * (s.radius + 0.2f);
            var mid = s.position + perp * (s.radius * 0.55f) + s.tangent * 0.4f + Vector3.down * 0.3f;
            var end = s.position + perp * (s.radius * 0.75f) + s.tangent * 0.9f + Vector3.down * 0.7f;
            roots.AddTube(new List<Vector3> { start, mid, end }, new List<float> { 0.07f, 0.045f, 0.015f }, 5, 0.6f, capEnd: true);
        }
        AddPart("Roots", roots, rootMat);

        // Faintly glowing fungi along the walls: the only light down here (no point lights on Quest).
        if (glow != null)
        {
            var fungi = new MeshBuilder();
            for (float d = 1.5f; d < Length - 1f; d += Mathf.Lerp(0.8f, 1.8f, (float)rng.NextDouble()))
            {
                var s = Evaluate(d);
                int cluster = 2 + rng.Next(4);
                var perp = Vector3.ProjectOnPlane(Random.onUnitSphere, s.tangent).normalized;
                if (s.seat > 0.5f && Vector3.Dot(perp, Vector3.down) > 0.2f)
                    perp = Vector3.Reflect(perp, Vector3.up);
                for (int c = 0; c < cluster; c++)
                {
                    var p = s.position + perp * (s.radius * 0.92f) + Random.insideUnitSphere * 0.15f + s.tangent * (c * 0.1f);
                    float size = Mathf.Lerp(0.015f, 0.035f, (float)rng.NextDouble());
                    fungi.AddBlob(p, new Vector3(size, size * 0.5f, size), Quaternion.LookRotation(perp), 0.2f, rng.Next(100), 3, 5);
                }
            }
            AddPart("GlowFungi", fungi, glow);
        }

        // A rough rock ceiling around the exit so the player drops out of the dungeon ceiling.
        if (ceilingMat != null)
        {
            var ceiling = new MeshBuilder();
            var exit = ExitPoint;
            var center = new Vector3(exit.x, exit.y + 0.35f, exit.z);
            const int seg = 24;
            int start = ceiling.VertexCount;
            for (int r = 0; r <= 4; r++)
            {
                float radius = Mathf.Lerp(1.6f, 9f, r / 4f);
                for (int s = 0; s <= seg; s++)
                {
                    float a = (float)s / seg * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float bump = (Mathf.PerlinNoise(dir.x * 2f + r, dir.z * 2f + noiseSeed) - 0.5f) * 0.5f;
                    ceiling.vertices.Add(center + dir * radius + Vector3.up * (bump + r * 0.15f));
                    ceiling.normals.Add(Vector3.down);
                    ceiling.uvs.Add(new Vector2(dir.x * radius, dir.z * radius) * 0.3f);
                }
            }
            for (int r = 0; r < 4; r++)
            {
                for (int s = 0; s < seg; s++)
                {
                    int a = start + r * (seg + 1) + s;
                    int b = a + 1;
                    int c = a + seg + 1;
                    int d = c + 1;
                    // Faces downward: seen from the dungeon below.
                    ceiling.triangles.Add(a); ceiling.triangles.Add(c); ceiling.triangles.Add(b);
                    ceiling.triangles.Add(b); ceiling.triangles.Add(c); ceiling.triangles.Add(d);
                }
            }
            AddPart("DungeonCeilingHole", ceiling, ceilingMat);
        }
    }

    GameObject AddPart(string name, MeshBuilder mb, Material material)
    {
        if (mb.VertexCount == 0 || material == null)
            return null;
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name);
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    /// <summary>
    /// Clusters of glowing mushrooms and rocks sticking out of the tunnel walls. Placed by casting rays from
    /// the path outwards against the tunnel mesh. The floor the player slides on is kept clear.
    /// </summary>
    void BuildWallDecor(MeshCollider wall, System.Random rng)
    {
        if (wall == null)
            return;

        int glowCount = m_GlowMushrooms != null ? m_GlowMushrooms.Length : 0;
        var glow = new MeshBuilder[glowCount];
        for (int i = 0; i < glowCount; i++)
            glow[i] = new MeshBuilder();
        var rocks = new MeshBuilder();

        bool WallPoint(float d, bool allowFloor, out RaycastHit hit, out Sample s)
        {
            s = Evaluate(d);
            var axisUp = Vector3.ProjectOnPlane(Vector3.up, s.tangent).normalized;
            var axisSide = Vector3.Cross(s.tangent, axisUp);
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            var dir = axisUp * Mathf.Cos(angle) + axisSide * Mathf.Sin(angle);
            // Keep the sliding floor clear (the bottom ~100 degrees of the tube) once the player is seated.
            if (!allowFloor && s.seat > 0.3f && Vector3.Dot(dir, -axisUp) > 0.64f)
                dir = Vector3.Reflect(dir, axisUp);
            var origin = s.position - dir * 0.05f;
            return wall.Raycast(new Ray(origin, dir), out hit, s.radius * 3f);
        }

        // The wall bends away between the mushrooms of a cluster: each one is put on it by itself.
        bool OnWall(ref Vector3 foot, ref Vector3 up)
        {
            if (!wall.Raycast(new Ray(foot + up * 0.25f, -up), out var hit, 0.6f))
                return false;
            foot = hit.point;
            up = (up + hit.normal).normalized;
            return true;
        }

        if (glowCount > 0)
        {
            for (float d = 0.8f; d < Length - 0.8f; d += Mathf.Lerp(0.35f, 0.9f, (float)rng.NextDouble()))
            {
                if (!WallPoint(d, false, out var hit, out _))
                    continue;
                var mb = glow[rng.Next(glowCount)];
                bool big = rng.NextDouble() < 0.15;
                float size = big ? Mathf.Lerp(0.12f, 0.18f, (float)rng.NextDouble()) : Mathf.Lerp(0.05f, 0.1f, (float)rng.NextDouble());
                Flora.AddMushroomCluster(mb, mb, hit.point, hit.normal, size, big ? 0.3f : 0.2f, rng, OnWall);
            }
        }

        if (m_RockMaterial != null)
        {
            for (float d = 0.6f; d < Length - 1.5f; d += Mathf.Lerp(0.6f, 1.6f, (float)rng.NextDouble()))
            {
                if (!WallPoint(d, false, out var hit, out _))
                    continue;
                float size = Mathf.Lerp(0.12f, 0.42f, Mathf.Pow((float)rng.NextDouble(), 1.5f));
                var rot = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                var scale = new Vector3(size * Mathf.Lerp(1f, 1.5f, (float)rng.NextDouble()), size * 0.7f, size);
                // Half buried in the wall.
                rocks.AddBlob(hit.point - hit.normal * size * 0.25f, scale, rot, 0.4f, rng.Next(1000), 4, 7);
            }
        }

        for (int i = 0; i < glowCount; i++)
            AddPart("GlowMushrooms_" + i, glow[i], m_GlowMushrooms[i]);
        AddPart("WallRocks", rocks, m_RockMaterial);
    }

    // ------------------------------------------------------------------ curves

    static Vector3 Bezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float u = 1f - t;
        return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
    }

    static Vector2 Hermite(Vector2 p0, Vector2 p1, Vector2 m0, Vector2 m1, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return (2f * t3 - 3f * t2 + 1f) * p0 + (t3 - 2f * t2 + t) * m0 + (-2f * t3 + 3f * t2) * p1 + (t3 - t2) * m1;
    }

    static Vector2 HermiteTangent(Vector2 p0, Vector2 p1, Vector2 m0, Vector2 m1, float t)
    {
        float t2 = t * t;
        return (6f * t2 - 6f * t) * p0 + (3f * t2 - 4f * t + 1f) * m0 + (-6f * t2 + 6f * t) * p1 + (3f * t2 - 2f * t) * m1;
    }

    /// <summary>
    /// Point W on the perpendicular bisector of a-b such that |aW| + |Wb| = length,
    /// on the side the player is facing (so the slide starts roughly where they look).
    /// </summary>
    static Vector2 DetourPoint(Vector2 a, Vector2 b, Vector2 facing, float length)
    {
        var ab = b - a;
        float d = ab.magnitude;
        var mid = (a + b) * 0.5f;
        Vector2 perp;
        if (d < 1e-3f)
        {
            perp = facing;
        }
        else
        {
            perp = new Vector2(-ab.y, ab.x) / d;
            if (Vector2.Dot(perp, facing) < 0f)
                perp = -perp;
        }
        float half = Mathf.Max(length * 0.5f, d * 0.5f + 0.5f);
        float h = Mathf.Sqrt(Mathf.Max(half * half - d * d * 0.25f, 0f));
        return mid + perp * h;
    }
}
