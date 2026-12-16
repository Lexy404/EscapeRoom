using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fingernails for the player's hands: for every fingertip a smooth, arched nail plate with a thin free edge, laid over
/// the flat patch the hand model has in the nail's place. The plate's size, direction and curve come from the patch.
/// </summary>
public static class NailMeshes
{
    const int Segments = 28, Rings = 5;
    // The outline is a superellipse: a round base and sides that run nearly straight up to a gently rounded end.
    const float BaseRoundness = 2.3f, EndRoundness = 2.7f;
    // The plate is a little bigger than its patch, so its sides and base tuck under the skin around it ...
    const float Wider = 1.04f;
    // ... and its end stands out over the fingertip (share of the nail's length).
    const float FreeEdge = 0.05f;
    const float Lift = 0.00025f, Thickness = 0.0005f; // m

    /// <summary>
    /// Adds one nail. The patch is its triangles' corners, three by three (hand space); along points from the last joint
    /// to the fingertip. UV: u across the nail, v from its base (0) to its end (1).
    /// </summary>
    public static void Add(List<Vector3> patch, Vector3 along, List<Vector3> vertices, List<Vector3> normals,
        List<Vector2> uvs, List<int> triangles)
    {
        if (patch.Count < 12)
            return;

        // The nail's own axes: x across, y towards the fingertip, up out of the finger.
        Vector3 up = Vector3.zero, centre = Vector3.zero;
        for (int i = 0; i + 2 < patch.Count; i += 3)
            up += Vector3.Cross(patch[i + 1] - patch[i], patch[i + 2] - patch[i]);
        up.Normalize();
        Vector3 y = Vector3.ProjectOnPlane(along, up).normalized;
        Vector3 x = Vector3.Cross(up, y);
        foreach (var p in patch)
            centre += p / patch.Count;
        float left = float.MaxValue, right = float.MinValue, back = float.MaxValue, front = float.MinValue;
        var points = new List<Vector3>(); // across, along, height
        foreach (var p in patch)
        {
            var q = new Vector3(Vector3.Dot(p - centre, x), Vector3.Dot(p - centre, y), Vector3.Dot(p - centre, up));
            points.Add(q);
            left = Mathf.Min(left, q.x);
            right = Mathf.Max(right, q.x);
            back = Mathf.Min(back, q.y);
            front = Mathf.Max(front, q.y);
        }
        float halfWidth = 0.5f * (right - left) * Wider, length = (front - back) * (1f + FreeEdge);
        float middleX = 0.5f * (left + right), middleY = back + 0.5f * length;

        // Its curve: the smooth surface closest to the patch, raised until none of the patch shows through.
        float[] curve = FitCurve(points, middleX, middleY, halfWidth, 0.5f * length);
        float raise = 0f;
        foreach (var q in points)
            raise = Mathf.Max(raise, q.z - Height(curve, (q.x - middleX) / halfWidth, (q.y - middleY) / (0.5f * length)));
        raise += Lift;

        Vector3 At(Vector2 n) => centre + x * (middleX + n.x * halfWidth) + y * (middleY + n.y * 0.5f * length)
                                 + up * (Height(curve, n.x, n.y) + raise);
        Vector3 NormalAt(Vector2 n)
        {
            const float E = 0.02f;
            Vector3 across = At(n + new Vector2(E, 0f)) - At(n - new Vector2(E, 0f));
            Vector3 forward = At(n + new Vector2(0f, E)) - At(n - new Vector2(0f, E));
            // Millimetres across: normalized first, or their product is too short for Unity to normalize.
            return Vector3.Cross(forward.normalized, across.normalized).normalized;
        }
        void Vertex(Vector3 position, Vector3 normal, Vector2 n)
        {
            vertices.Add(position);
            normals.Add(normal);
            uvs.Add(new Vector2(0.5f + 0.5f * n.x, 0.5f + 0.5f * n.y));
        }
        void Strip(int inner, int outer)
        {
            for (int s = 0; s < Segments; s++)
            {
                int t = (s + 1) % Segments;
                triangles.AddRange(new[] { inner + s, outer + t, outer + s, inner + s, inner + t, outer + t });
            }
        }

        // The plate: rings round its middle.
        int first = vertices.Count;
        Vertex(At(Vector2.zero), NormalAt(Vector2.zero), Vector2.zero);
        for (int r = 1; r <= Rings; r++)
            for (int s = 0; s < Segments; s++)
            {
                Vector2 n = Outline(s) * Mathf.Sqrt((float)r / Rings); // closer together towards the edge
                Vertex(At(n), NormalAt(n), n);
            }
        for (int s = 0; s < Segments; s++)
            triangles.AddRange(new[] { first, first + 1 + (s + 1) % Segments, first + 1 + s });
        for (int r = 1; r < Rings; r++)
            Strip(first + 1 + (r - 1) * Segments, first + 1 + r * Segments);

        // Its thickness, seen at the free edge.
        int edge = vertices.Count;
        for (int under = 0; under < 2; under++)
            for (int s = 0; s < Segments; s++)
            {
                Vector2 n = Outline(s);
                Vector3 outward = (x * n.x + y * n.y).normalized;
                Vertex(At(n) - (up + outward * 0.3f) * (under * Thickness), (outward + up * 0.5f).normalized, n);
            }
        Strip(edge, edge + Segments);
    }

    /// <summary>The nail's outline in its own measures (-1..1 across and along).</summary>
    static Vector2 Outline(int segment)
    {
        float angle = 2f * Mathf.PI * segment / Segments;
        float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
        float power = 2f / (s < 0f ? BaseRoundness : EndRoundness);
        return new Vector2(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), power), Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), power));
    }

    static float Height(float[] k, float x, float y) => k[0] + k[1] * x + k[2] * y + k[3] * x * x + k[4] * y * y;

    /// <summary>Least squares fit of Height to the points.</summary>
    static float[] FitCurve(List<Vector3> points, float middleX, float middleY, float halfWidth, float halfLength)
    {
        const int N = 5;
        var m = new double[N, N + 1];
        foreach (var p in points)
        {
            double x = (p.x - middleX) / halfWidth, y = (p.y - middleY) / halfLength;
            double[] row = { 1.0, x, y, x * x, y * y };
            for (int i = 0; i < N; i++)
            {
                for (int j = 0; j < N; j++)
                    m[i, j] += row[i] * row[j];
                m[i, N] += row[i] * p.z;
            }
        }
        for (int i = 0; i < N; i++)
            m[i, i] += 1e-6;
        // The matrix is symmetric and positive, so plain elimination is safe.
        for (int i = 0; i < N; i++)
            for (int r = 0; r < N; r++)
            {
                if (r == i)
                    continue;
                double f = m[r, i] / m[i, i];
                for (int c = i; c <= N; c++)
                    m[r, c] -= f * m[i, c];
            }
        var k = new float[N];
        for (int i = 0; i < N; i++)
            k[i] = (float)(m[i, N] / m[i, i]);
        return k;
    }
}
