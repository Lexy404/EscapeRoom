using System.Collections.Generic;
using UnityEngine;

/// <summary>Procedural meshes for the player's wand and robe sleeves.</summary>
public static class WandMeshes
{
    /// <summary>
    /// A wooden wand along +Z from 0 (end of the handle) to length (tip): a carved handle with rings and a
    /// knob, then a slender tapering shaft with a slight natural bend.
    /// </summary>
    public static Mesh Wand(float length)
    {
        var profile = Smooth(Profile(length), 4);
        const int sides = 20;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int i = 0; i < profile.Count; i++)
        {
            float z = profile[i].x, r = profile[i].y;
            // A gentle bend in the shaft (wands are never quite straight).
            float bend = z > 0.118f ? Mathf.Sin((z - 0.118f) / (length - 0.118f) * Mathf.PI) * 0.0035f : 0f;
            // Normal slope from the neighbouring profile points.
            var prev = profile[Mathf.Max(0, i - 1)];
            var next = profile[Mathf.Min(profile.Count - 1, i + 1)];
            float dr = next.y - prev.y, dz = Mathf.Max(1e-4f, next.x - prev.x);
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                vertices.Add(radial * r + new Vector3(0f, bend, z));
                normals.Add((radial * dz - new Vector3(0f, 0f, dr)).normalized);
                uvs.Add(new Vector2((float)s / sides, z / length));
            }
        }
        int ring = sides + 1;
        for (int i = 0; i < profile.Count - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * ring + s, b = a + ring;
                triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        var mesh = new Mesh { name = "Wand" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// A rounder version of a profile, with the given number of steps between its points. It runs through the same
    /// points and never swells past them (monotone cubic), so a hand fitted to Radius still fits.
    /// </summary>
    static List<Vector2> Smooth(List<Vector2> points, int steps)
    {
        int n = points.Count;
        var slope = new float[n - 1]; // of each piece
        for (int i = 0; i < n - 1; i++)
            slope[i] = (points[i + 1].y - points[i].y) / Mathf.Max(1e-5f, points[i + 1].x - points[i].x);
        var tangent = new float[n];
        for (int i = 1; i < n - 1; i++)
            tangent[i] = slope[i - 1] * slope[i] <= 0f ? 0f : 2f * slope[i - 1] * slope[i] / (slope[i - 1] + slope[i]);
        var result = new List<Vector2> { points[0] };
        for (int i = 0; i < n - 1; i++)
        {
            float dx = points[i + 1].x - points[i].x;
            if (dx < 1e-5f || i == n - 2)
            {
                result.Add(points[i + 1]); // the flat end and the very tip
                continue;
            }
            for (int s = 1; s <= steps; s++)
            {
                float t = s / (float)steps, t2 = t * t, t3 = t2 * t;
                float y = (2f * t3 - 3f * t2 + 1f) * points[i].y + (t3 - 2f * t2 + t) * dx * tangent[i]
                          + (3f * t2 - 2f * t3) * points[i + 1].y + (t3 - t2) * dx * tangent[i + 1];
                result.Add(new Vector2(points[i].x + dx * t, y));
            }
        }
        return result;
    }

    static List<Vector2> s_RadiusProfile;
    static float s_RadiusLength;

    /// <summary>The wand's radius at a distance z from the end of its handle (m).</summary>
    public static float Radius(float z, float length)
    {
        if (s_RadiusProfile == null || s_RadiusLength != length)
        {
            s_RadiusProfile = Profile(length);
            s_RadiusLength = length;
        }
        var profile = s_RadiusProfile;
        if (z <= profile[1].x)
            return profile[1].y;
        for (int i = 2; i < profile.Count; i++)
            if (z <= profile[i].x)
                return Mathf.Lerp(profile[i - 1].y, profile[i].y,
                    (z - profile[i - 1].x) / Mathf.Max(1e-6f, profile[i].x - profile[i - 1].x));
        return 0f;
    }

    /// <summary>The wand's profile: (distance from the end of the handle, radius), both in meters.</summary>
    static List<Vector2> Profile(float length)
    {
        return new List<Vector2>
        {
            new Vector2(0f, 0.0f),
            new Vector2(0.0f, 0.0075f),
            new Vector2(0.004f, 0.0105f),     // knob
            new Vector2(0.011f, 0.0112f),
            new Vector2(0.017f, 0.0098f),
            new Vector2(0.022f, 0.0088f),
            new Vector2(0.026f, 0.0106f),     // ring
            new Vector2(0.031f, 0.0106f),
            new Vector2(0.035f, 0.0090f),
            new Vector2(0.060f, 0.0094f),     // grip
            new Vector2(0.085f, 0.0091f),
            new Vector2(0.098f, 0.0089f),
            new Vector2(0.102f, 0.0104f),     // ring
            new Vector2(0.108f, 0.0104f),
            new Vector2(0.113f, 0.0084f),
            new Vector2(0.118f, 0.0072f),     // shaft starts
            new Vector2(0.20f, 0.0058f),
            new Vector2(0.28f, 0.0044f),
            new Vector2(length - 0.006f, 0.0030f),
            new Vector2(length, 0.0018f),
            new Vector2(length + 0.003f, 0f),
        };
    }

    /// <summary>
    /// A loose robe sleeve: a tube from the cuff (z = 0, slightly flared) back along -Z, a bit wider towards the
    /// elbow and gently folded. inside: faces point inwards (the lining seen through the cuff).
    /// </summary>
    public const int ArmSleeveSides = 14, ArmSleeveRings = 24;
    const int PathPieces = 16; // samples per piece of the centre line (forearm, elbow bend, upper arm)
    static readonly Vector3[] s_Path = new Vector3[3 * PathPieces + 1];
    static readonly float[] s_PathLength = new float[3 * PathPieces + 1];

    /// <summary>
    /// A sleeve over an arm: from the origin (the cuff) straight to <paramref name="elbow"/>, round it in a soft bend
    /// of radius about <paramref name="bend"/>, and straight on to <paramref name="end"/> (towards the shoulder),
    /// widening by <paramref name="widen"/> along the way. Rebuilds <paramref name="mesh"/> in place (call every frame
    /// as the arm moves). Index buffer is set once.
    /// </summary>
    public static void ArmSleeve(Mesh mesh, Vector3 elbow, Vector3 end, float bend, float cuffRadius, float widen,
        bool inside, List<Vector3> vertices, List<Vector3> normals)
    {
        const int sides = ArmSleeveSides, rings = ArmSleeveRings;
        vertices.Clear();
        normals.Clear();

        // The centre line, densely sampled: straight forearm, a quadratic bend at the elbow (it meets both straight
        // parts tangentially), straight upper arm.
        Vector3 forearm = elbow, upperArm = end - elbow;
        Vector3 inDir = forearm.sqrMagnitude > 1e-8f ? forearm.normalized : Vector3.back;
        Vector3 outDir = upperArm.sqrMagnitude > 1e-8f ? upperArm.normalized : inDir;
        float bendLength = Mathf.Min(bend, 0.5f * forearm.magnitude, 0.5f * upperArm.magnitude);
        Vector3 bendIn = elbow - inDir * bendLength, bendOut = elbow + outDir * bendLength;
        for (int j = 0; j <= 3 * PathPieces; j++)
        {
            int piece = Mathf.Min(j / PathPieces, 2);
            float t = (j - piece * PathPieces) / (float)PathPieces;
            s_Path[j] = piece == 0 ? Vector3.Lerp(Vector3.zero, bendIn, t)
                : piece == 1 ? (1f - t) * (1f - t) * bendIn + 2f * (1f - t) * t * elbow + t * t * bendOut
                : Vector3.Lerp(bendOut, end, t);
            s_PathLength[j] = j == 0 ? 0f : s_PathLength[j - 1] + Vector3.Distance(s_Path[j - 1], s_Path[j]);
        }
        float total = Mathf.Max(s_PathLength[3 * PathPieces], 1e-4f);

        // Parallel-transported frame, starting with the cuff's own X/Y so the folds don't twist at the cuff.
        Vector3 right = Vector3.right, up = Vector3.up, prevTangent = Vector3.back;
        int segment = 0;
        for (int i = 0; i <= rings; i++)
        {
            float k = (float)i / rings;
            // Rings evenly spaced along the sleeve.
            float at = k * total;
            while (segment < 3 * PathPieces - 1 && s_PathLength[segment + 1] < at)
                segment++;
            float span = s_PathLength[segment + 1] - s_PathLength[segment];
            float f = span > 1e-6f ? Mathf.Clamp01((at - s_PathLength[segment]) / span) : 0f;
            Vector3 centre = Vector3.Lerp(s_Path[segment], s_Path[segment + 1], f);
            Vector3 tangent = (s_Path[segment + 1] - s_Path[segment]).normalized;
            if (tangent.sqrMagnitude < 1e-6f)
                tangent = prevTangent;
            var turn = Quaternion.FromToRotation(prevTangent, tangent);
            right = turn * right;
            up = turn * up;
            prevTangent = tangent;
            float r = cuffRadius * Mathf.Lerp(1f, widen, k) * (i == 0 ? 1.06f : 1f);
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                float fold = 1f + 0.06f * Mathf.Sin(a * 5f + k * 2.3f) * (0.4f + k);
                Vector3 radial = (right * Mathf.Cos(a) * 1.08f + up * Mathf.Sin(a) * 0.92f);
                vertices.Add(centre + radial * r * fold);
                normals.Add(inside ? -radial.normalized : radial.normalized);
            }
        }
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        if (mesh.GetIndexCount(0) == 0)
        {
            var triangles = new List<int>();
            int ring = sides + 1;
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = i * ring + s, b = a + ring;
                    if (inside)
                        triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                    else
                        triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            mesh.SetTriangles(triangles, 0);
            mesh.MarkDynamic();
        }
        mesh.RecalculateBounds();
    }

    public static Mesh Sleeve(float length, float cuffRadius, bool inside)
    {
        const int sides = 14, rings = 7;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i <= rings; i++)
        {
            float k = (float)i / rings;
            float z = -k * length;
            float r = cuffRadius * (1f + 0.12f * k) * (i == 0 ? 1.06f : 1f);
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                // Soft folds of cloth, and a slightly flattened (elliptical) cross-section.
                float fold = 1f + 0.06f * Mathf.Sin(a * 5f + k * 2.3f) * (0.4f + k);
                var radial = new Vector3(Mathf.Cos(a) * 1.08f, Mathf.Sin(a) * 0.92f, 0f);
                vertices.Add(radial * r * fold + new Vector3(0f, 0f, z));
                normals.Add(inside ? -radial.normalized : radial.normalized);
            }
        }
        int ring = sides + 1;
        for (int i = 0; i < rings; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * ring + s, b = a + ring;
                if (inside)
                    triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                else
                    triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        var mesh = new Mesh { name = inside ? "SleeveLining" : "Sleeve" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
