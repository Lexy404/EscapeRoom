using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gives a posed hand's thumb the shape of a real one, measured on photographs: a wide knuckle with a narrower waist
/// behind it, the back falling from the knuckle to the nail, a full pad with a crease under the joint, and a broad,
/// nearly square nail. Only the skin around the bones changes; the bones (the thumb's length and pose) stay.
/// All measures are millimetres in the thumb's own terms: s along its bones from the tip joint (0) towards the fingertip,
/// x across, h up out of its back.
/// </summary>
public class ThumbShape
{
    const float Mm = 0.001f;
    const float End = 26.4f;                       // the fingertip
    const float CapFrom = 17f;                     // from here on the fingertip closes
    const float BendFrom = 7f;                     // the bones' corner at the joint is rounded within this
    const float BlendFrom = -29f, BlendTo = -15f;  // the model's own skin turns into the new shape between these
    const float Reach = 13f, FarReach = 17f;       // skin further from the bone than this belongs to the hand, not the thumb
    const float LongestEdge = 2f, NailEdge = 0.7f; // of the finer mesh's triangles: anywhere, round the nail

    // Half the width, and how far the back and the palm side are from the bone. The last values hold for the fingertip,
    // where Cap rounds them off.
    static readonly AnimationCurve Width = Curve(-30, 10.8f, -20, 9.9f, -15, 9.1f, -9.5f, 8.7f, -5, 9.1f, -1, 10f, 4, 10.2f,
        8, 9.8f, 11, 9.3f, 17, 8.1f, 21, 7.6f, 27, 7.5f);
    static readonly AnimationCurve Back = Curve(-30, 9.6f, -20, 8.9f, -12, 8.5f, -6, 8.8f, -0.5f, 9.8f, 3, 9f, 7, 7.2f,
        11, 5.8f, 14, 5.3f, 17, 5.2f, 27, 5f);
    static readonly AnimationCurve Palm = Curve(-30, 9.6f, -20, 8.9f, -12, 8.2f, -5, 8f, -1, 8.3f, 4.5f, 9.4f, 8, 9.3f,
        12.5f, 8.8f, 17, 8.1f, 21, 7.1f, 27, 6.3f);

    // The nail: its middle, half its width and length.
    const float NailMiddle = 20.1f, NailHalfWidth = 6.3f, NailHalfLength = 6.4f;
    static readonly float[] NailCurve = { 5.25f, 0f, -0.55f, -1.85f, -0.5f };
    static readonly NailMeshes.Style NailStyle = new NailMeshes.Style
    {
        baseRoundness = 4f, endRoundness = 3.2f, uv = new Rect(0.5f, 0f, 0.5f, 1f),
    };

    readonly Vector3 m_Knuckle, m_Joint, m_Lower, m_Upper, m_Up;

    /// <summary>The thumb's joints (first knuckle, tip joint, tip) and the direction its nail faces, in the mesh's space.</summary>
    public ThumbShape(Vector3 knuckle, Vector3 joint, Vector3 tip, Vector3 nailFacing)
    {
        m_Knuckle = knuckle;
        m_Joint = joint;
        m_Lower = (joint - knuckle).normalized;
        m_Upper = (tip - joint).normalized;
        m_Up = nailFacing.normalized;
    }

    static AnimationCurve Curve(params float[] timesAndValues)
    {
        var curve = new AnimationCurve();
        for (int i = 0; i < timesAndValues.Length; i += 2)
            curve.AddKey(timesAndValues[i], timesAndValues[i + 1]);
        for (int i = 0; i < curve.length; i++)
            curve.SmoothTangents(i, 0f);
        return curve;
    }

    // ---------------------------------------------------------------- the shape

    /// <summary>The thumb's axis at s: its point and directions.</summary>
    void Frame(float s, out Vector3 centre, out Vector3 along, out Vector3 up, out Vector3 across)
    {
        float t = Mathf.Clamp01((s + BendFrom) / (2f * BendFrom));
        along = Vector3.Slerp(m_Lower, m_Upper, t).normalized;
        if (s <= -BendFrom)
            centre = m_Joint + m_Lower * (s * Mm);
        else if (s >= BendFrom)
            centre = m_Joint + m_Upper * (s * Mm);
        else
            centre = m_Joint - m_Lower * (BendFrom * Mm * (1f - t) * (1f - t)) + m_Upper * (BendFrom * Mm * t * t);
        up = Vector3.ProjectOnPlane(m_Up, along).normalized;
        across = Vector3.Cross(up, along);
    }

    float Along(Vector3 p)
    {
        float s = Vector3.Dot(p - m_Joint, m_Upper) / Mm;
        if (s < BendFrom)
            s = Mathf.Min(s, Vector3.Dot(p - m_Joint, m_Lower) / Mm);
        for (int i = 0; i < 5; i++)
        {
            Frame(s, out var centre, out var along, out _, out _);
            s += Vector3.Dot(p - centre, along) / Mm;
        }
        return s;
    }

    /// <summary>How much of the new shape the skin takes on there: none on the hand, all of it on the free thumb.</summary>
    float Weight(Vector3 p, out float s)
    {
        s = Along(p);
        Frame(Mathf.Min(s, CapFrom), out var centre, out _, out _, out _);
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BlendFrom, BlendTo, s))
               * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(Reach, FarReach, (p - centre).magnitude / Mm));
    }

    /// <summary>How long the finer mesh's edges may be there.</summary>
    float EdgeLimit(Vector3 p)
    {
        Frame(NailMiddle, out var centre, out var along, out var up, out var across);
        Vector3 d = (p - centre) / Mm;
        float edge = NailMeshes.Norm(Vector3.Dot(d, across) / NailHalfWidth, Vector3.Dot(d, along) / NailHalfLength, NailStyle);
        return (Vector3.Dot(d, up) > 0f && edge > 0.75f && edge < 1.4f ? NailEdge : LongestEdge) * Mm;
    }

    static float Gauss(float x) => Mathf.Exp(-x * x);

    static bool Inside(float x, float h, float s)
    {
        if (s >= End)
            return false;
        float bluntness = h > 0f ? 3.4f : 2.4f; // the flesh fills the space under the nail's end
        float cap = s <= CapFrom ? 1f
            : Mathf.Pow(1f - Mathf.Pow((s - CapFrom) / (End - CapFrom), bluntness), 1f / bluntness);
        float width = Width.Evaluate(s) * (s <= CapFrom ? 1f
            : Mathf.Pow(1f - Mathf.Pow((s - CapFrom) / (End - CapFrom), 2.6f), 1f / 2.6f));
        float across = Mathf.Abs(x) / width;
        if (across >= 1f)
            return false;
        if (h < 0f)
        {
            float palm = (Palm.Evaluate(s) - 0.8f * Gauss((s + 0.8f) / 1.2f)) * cap; // the crease under the joint
            return -h < palm * Mathf.Pow(1f - Mathf.Pow(across, 2.15f), 1f / 2.15f);
        }
        float roundness = Mathf.Lerp(2.15f, 2.6f, Mathf.InverseLerp(4f, 14f, s)); // flatter under the nail
        float back = Back.Evaluate(s) * cap * Mathf.Pow(1f - Mathf.Pow(across, roundness), 1f / roundness);
        float u = x / NailHalfWidth, v = (s - NailMiddle) / NailHalfLength;
        float edge = NailMeshes.Norm(u, v, NailStyle);
        if (edge < 1.6f)
        {
            // The skin swells round the nail's sides and base, and makes a bed for it.
            float fold = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.7f, v));
            fold *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.7f, across)); // the sides are too steep for one
            back += 0.5f * fold * Gauss((edge - 1.17f) / 0.15f);
            float bed = NailMeshes.Height(NailCurve, u, v) - 0.35f;
            back = Mathf.Lerp(Mathf.Min(back, bed), back, Mathf.InverseLerp(0.98f, 1.1f, edge));
        }
        return h < back;
    }

    /// <summary>Where the new skin is, for a point of the old one: straight out from the bone through it.</summary>
    Vector3 OnSkin(Vector3 p, float s)
    {
        Frame(Mathf.Min(s, CapFrom), out var centre, out var along, out var up, out var across);
        Vector3 d = (p - centre).normalized;
        float x = Vector3.Dot(d, across), h = Vector3.Dot(d, up), ds = s > CapFrom ? Vector3.Dot(d, along) : 0f;
        float at = Mathf.Min(s, CapFrom);
        float near = 0f, far = 25f;
        for (int i = 0; i < 22; i++)
        {
            float r = 0.5f * (near + far);
            if (Inside(x * r, h * r, at + ds * r))
                near = r;
            else
                far = r;
        }
        return centre + d * (near * Mm);
    }

    // ---------------------------------------------------------------- the mesh

    /// <summary>Reshapes the thumb in a hand's mesh. Start is a point on the thumb's skin, e.g. in its nail.</summary>
    public void Apply(Mesh mesh, Vector3 start)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector4>();
        mesh.GetVertices(vertices);
        mesh.GetNormals(normals);
        mesh.GetUVs(0, uvs);
        var triangles = mesh.GetTriangles(0);

        // One vertex per place (the model splits them along its texture's seams, the skin has no texture).
        const float Cell = 0.0001f, Touching = 0.00003f;
        var cells = new Dictionary<Vector3Int, List<int>>();
        var same = new int[vertices.Count];
        for (int i = 0; i < vertices.Count; i++)
        {
            same[i] = i;
            var cell = Vector3Int.RoundToInt(vertices[i] / Cell);
            for (int k = 0; k < 27 && same[i] == i; k++)
                if (cells.TryGetValue(cell + new Vector3Int(k % 3 - 1, k / 3 % 3 - 1, k / 9 - 1), out var others))
                    foreach (int o in others)
                        if ((vertices[o] - vertices[i]).magnitude < Touching)
                        {
                            same[i] = o;
                            break;
                        }
            if (same[i] != i)
                continue;
            if (!cells.TryGetValue(cell, out var list))
                cells[cell] = list = new List<int>();
            list.Add(i);
        }

        // The thumb: everything connected to its nail, down to its first knuckle.
        var neighbours = new Dictionary<int, List<int>>();
        for (int i = 0; i < triangles.Length; i += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = same[triangles[i + k]];
                if (!neighbours.TryGetValue(a, out var list))
                    neighbours[a] = list = new List<int>();
                list.Add(same[triangles[i + (k + 1) % 3]]);
                list.Add(same[triangles[i + (k + 2) % 3]]);
            }
        int first = -1;
        foreach (int i in neighbours.Keys)
            if (first < 0 || (vertices[i] - start).sqrMagnitude < (vertices[first] - start).sqrMagnitude)
                first = i;
        var thumb = new HashSet<int> { first };
        var queue = new Queue<int>();
        queue.Enqueue(first);
        while (queue.Count > 0)
            foreach (int n in neighbours[queue.Dequeue()])
                if (!thumb.Contains(n) && Weight(vertices[n], out _) > 0f)
                {
                    thumb.Add(n);
                    queue.Enqueue(n);
                }
        for (int i = 0; i < triangles.Length; i++)
            if (thumb.Contains(same[triangles[i]]))
                triangles[i] = same[triangles[i]];

        // A finer mesh, so it can hold the shape. Every triangle splits along the same edges as its neighbours.
        var faces = new List<int>(triangles);
        for (int pass = 0; pass < 5; pass++)
        {
            var middles = new Dictionary<long, int>();
            var finer = new List<int>();
            int Middle(int a, int b)
            {
                if (!thumb.Contains(a) || !thumb.Contains(b)
                    || (vertices[a] - vertices[b]).magnitude < EdgeLimit(0.5f * (vertices[a] + vertices[b])))
                    return -1;
                long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                if (middles.TryGetValue(key, out int m))
                    return m;
                m = vertices.Count;
                vertices.Add(0.5f * (vertices[a] + vertices[b]));
                normals.Add((normals[a] + normals[b]).normalized);
                uvs.Add(0.5f * (uvs[a] + uvs[b]));
                thumb.Add(m);
                middles[key] = m;
                return m;
            }
            for (int i = 0; i < faces.Count; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                int split = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                // Turn the triangle so that the odd edge out is always in the same place.
                while ((split == 1 && ab < 0) || (split == 2 && ca >= 0))
                {
                    (a, b, c) = (b, c, a);
                    (ab, bc, ca) = (bc, ca, ab);
                }
                if (split == 3)
                    finer.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
                else if (split == 2)
                {
                    finer.AddRange(new[] { ab, b, bc });
                    if ((vertices[a] - vertices[bc]).sqrMagnitude < (vertices[ab] - vertices[c]).sqrMagnitude)
                        finer.AddRange(new[] { a, ab, bc, a, bc, c });
                    else
                        finer.AddRange(new[] { a, ab, c, ab, bc, c });
                }
                else if (split == 1)
                    finer.AddRange(new[] { a, ab, c, ab, b, c });
                else
                    finer.AddRange(new[] { a, b, c });
            }
            faces = finer;
        }

        // Even the triangles out along the skin: thin ones would show as ripples.
        var around = new Dictionary<int, HashSet<int>>();
        foreach (int i in thumb)
            around[i] = new HashSet<int>();
        for (int i = 0; i < faces.Count; i++)
            if (around.TryGetValue(faces[i], out var set))
            {
                int corner = i % 3, face = i - corner;
                set.Add(faces[face + (corner + 1) % 3]);
                set.Add(faces[face + (corner + 2) % 3]);
            }
        var ease = new Dictionary<int, float>();
        foreach (int i in thumb)
        {
            float w = Weight(vertices[i], out float s);
            ease[i] = s > CapFrom + 5f ? 0f : 0.6f * w; // the fingertip would shrink
        }
        for (int pass = 0; pass < 8; pass++)
        {
            var moved = new Dictionary<int, Vector3>();
            foreach (var pair in around)
            {
                Vector3 mean = Vector3.zero;
                foreach (int n in pair.Value)
                    mean += vertices[n] / pair.Value.Count;
                moved[pair.Key] = Vector3.Lerp(vertices[pair.Key], mean, ease[pair.Key]);
            }
            foreach (var pair in moved)
                vertices[pair.Key] = pair.Value;
        }

        var blend = new Dictionary<int, float>();
        foreach (int i in thumb)
        {
            float w = Weight(vertices[i], out float s);
            blend[i] = w;
            vertices[i] = Vector3.Lerp(vertices[i], OnSkin(vertices[i], s), w);
        }
        var sums = new Dictionary<int, Vector3>();
        for (int i = 0; i < faces.Count; i += 3)
        {
            // In millimetres, or the products get too small.
            Vector3 p = vertices[faces[i]] / Mm, q = vertices[faces[i + 1]] / Mm, r = vertices[faces[i + 2]] / Mm;
            Vector3 n = Vector3.Cross(q - p, r - p);
            for (int k = 0; k < 3; k++)
                if (blend.ContainsKey(faces[i + k]))
                {
                    sums.TryGetValue(faces[i + k], out var sum);
                    sums[faces[i + k]] = sum + n;
                }
        }
        foreach (var pair in sums)
            normals[pair.Key] = Vector3.Slerp(normals[pair.Key], pair.Value.normalized, Mathf.Clamp01(blend[pair.Key] * 2f)).normalized;

        // The thumb has a skin map of its own (Skin.shader): along it, across it (m), how much the skin faces up out of its
        // back, and how far that map holds there.
        var places = new Vector4[vertices.Count];
        foreach (int i in thumb)
        {
            float s = Along(vertices[i]);
            Frame(s, out var centre, out _, out var up, out var across);
            places[i] = new Vector4(Vector3.Dot(vertices[i] - centre, across), s * Mm, Vector3.Dot(normals[i], up), blend[i]);
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, places);
        mesh.SetTriangles(faces, 0);
        mesh.RecalculateBounds();
    }

    public void AddNail(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
    {
        Frame(NailMiddle, out var centre, out var along, out var up, out var across);
        var curve = new float[NailCurve.Length];
        for (int i = 0; i < curve.Length; i++)
            curve[i] = NailCurve[i] * Mm;
        NailMeshes.AddPlate(centre, across, along, up, NailHalfWidth * Mm, NailHalfLength * Mm, curve, NailStyle,
            vertices, normals, uvs, triangles);
    }
}
