using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Stage 5a: builds the smooth, continuous skin of the snake's body and tail (a round tube that follows a chain of points).
/// Pure maths on arrays (no Unity objects), so it can be tested alone. Nothing is allocated after the constructor.
///   - The path is a Catmull-Rom curve through the control points; rings are placed along it.
///   - The rings are turned with "parallel transport" (each ring keeps the previous ring's orientation as far as the bend allows),
///     so the texture never twists, even in sharp bends or when the snake hangs from the ceiling.
///   - In a sharp bend the radius is limited by the bend (the inside of the bend can not fold over itself), then smoothed.
///   - Both ends are closed with a rounded cap.
///   - Normals come straight from the rings (no RecalculateNormals), so they are right in the bends too.
/// UV: u goes once round the body (0 = the back, 0.5 = the belly), v follows the length (the row height follows the radius,
/// so the scales keep their shape where the body gets thinner). Second UV: x = distance along the snake (0..1, for the petrify
/// that spreads from the head to the tail), y = 0 (scales).
/// </summary>
public sealed class SnakeTubeBuilder
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Vertex
    {
        public Vector3 position;
        public Vector3 normal;
        public Vector4 tangent;
        public Vector2 uv;
        public Vector2 uv2;
    }

    public const int CapRings = 3;                        // rounded cap: this many rings + the pole

    public readonly int controlCount, subdivisions, sides, ringCount, mainRings;
    public int VertexCount { get { return ringCount * (sides + 1); } }
    public int IndexCount { get { return (ringCount - 1) * sides * 6; } }
    public Vertex[] vertices;
    public ushort[] indices;

    // per ring
    readonly Vector3[] m_Center, m_T, m_N, m_B;
    readonly float[] m_Radius, m_TiltSin, m_TiltCos, m_Arc, m_V, m_Order;
    readonly Vector3[] m_Samples;
    readonly float[] m_SampleRadius;
    readonly float[] m_CosTable, m_SinTable;
    readonly float[] m_Smooth;

    /// <param name="controlCount">how many control points (the first and the last are real points; the caller gives one extra phantom point before and after).</param>
    public SnakeTubeBuilder(int controlCount, int subdivisions, int sides)
    {
        this.controlCount = Mathf.Max(2, controlCount);
        this.subdivisions = Mathf.Max(1, subdivisions);
        this.sides = Mathf.Max(5, sides);
        mainRings = (this.controlCount - 1) * this.subdivisions + 1;
        ringCount = mainRings + 2 * (CapRings + 1);
        int r = ringCount;
        m_Center = new Vector3[r]; m_T = new Vector3[r]; m_N = new Vector3[r]; m_B = new Vector3[r];
        m_Radius = new float[r]; m_TiltSin = new float[r]; m_TiltCos = new float[r]; m_Arc = new float[r]; m_V = new float[r]; m_Order = new float[r];
        m_Smooth = new float[r];
        m_Samples = new Vector3[mainRings];
        m_SampleRadius = new float[mainRings];
        m_CosTable = new float[this.sides + 1];
        m_SinTable = new float[this.sides + 1];
        for (int j = 0; j <= this.sides; j++)
        {
            float a = (float)j / this.sides * Mathf.PI * 2f;
            m_CosTable[j] = Mathf.Cos(a);
            m_SinTable[j] = Mathf.Sin(a);
        }
        vertices = new Vertex[VertexCount];
        indices = new ushort[IndexCount];
        BuildIndices();
    }

    // Quad (ring r, ring r+1) x (side j, side j+1). Counter-clockwise seen from outside in Unity's left-handed space = front face.
    void BuildIndices()
    {
        int stride = sides + 1;
        int k = 0;
        for (int r = 0; r < ringCount - 1; r++)
            for (int j = 0; j < sides; j++)
            {
                int a = r * stride + j;
                int b = a + 1;
                int c = a + stride;
                int d = c + 1;
                indices[k++] = (ushort)a; indices[k++] = (ushort)b; indices[k++] = (ushort)c;
                indices[k++] = (ushort)b; indices[k++] = (ushort)d; indices[k++] = (ushort)c;
            }
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    static float CatmullRom(float p0, float p1, float p2, float p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    /// <summary>
    /// Builds the vertices. points: controlCount + 2 entries (index 0 = a phantom point before the start, 1..controlCount = the real points,
    /// controlCount + 1 = a phantom point after the end). radii: controlCount entries. up: the "back" direction of the snake at its start.
    /// toLocal: world to the mesh object's space. orderStart / orderEnd: the value of the second UV at the two ends.
    /// Returns the bounds of the vertices (local space) in boundsMin / boundsMax.
    /// </summary>
    public void Build(Vector3[] points, float[] radii, Vector3 up, float textureLength, float referenceRadius,
                      float orderStart, float orderEnd, Matrix4x4 toLocal, out Vector3 boundsMin, out Vector3 boundsMax)
    {
        int n = controlCount;
        int sub = subdivisions;
        int main = mainRings;
        int first = CapRings + 1;                       // index of the first main ring

        // 1. the curve
        for (int i = 0; i < n - 1; i++)
        {
            Vector3 p0 = points[i], p1 = points[i + 1], p2 = points[i + 2], p3 = points[i + 3];
            float r0 = radii[Mathf.Max(0, i - 1)], r1 = radii[i], r2 = radii[i + 1], r3 = radii[Mathf.Min(n - 1, i + 2)];
            for (int k = 0; k < sub; k++)
            {
                float t = (float)k / sub;
                int s = i * sub + k;
                m_Samples[s] = CatmullRom(p0, p1, p2, p3, t);
                m_SampleRadius[s] = Mathf.Max(0.005f, CatmullRom(r0, r1, r2, r3, t));
            }
        }
        m_Samples[main - 1] = points[n];
        m_SampleRadius[main - 1] = Mathf.Max(0.005f, radii[n - 1]);

        // 2. arc length, tangents
        float arc = 0f;
        for (int r = 0; r < main; r++)
        {
            int ri = first + r;
            m_Center[ri] = m_Samples[r];
            m_Radius[ri] = m_SampleRadius[r];
            if (r > 0)
                arc += Vector3.Distance(m_Samples[r], m_Samples[r - 1]);
            m_Arc[ri] = arc;
        }
        for (int r = 0; r < main; r++)
        {
            Vector3 a = m_Samples[Mathf.Max(0, r - 1)];
            Vector3 b = m_Samples[Mathf.Min(main - 1, r + 1)];
            Vector3 t = b - a;
            if (t.sqrMagnitude < 1e-10f)
                t = r > 0 ? m_T[first + r - 1] : Vector3.forward;
            m_T[first + r] = t.normalized;
        }

        // 3. frames by parallel transport
        Vector3 n0 = up - m_T[first] * Vector3.Dot(up, m_T[first]);
        if (n0.sqrMagnitude < 1e-6f)
        {
            n0 = Vector3.right - m_T[first] * Vector3.Dot(Vector3.right, m_T[first]);
            if (n0.sqrMagnitude < 1e-6f)
                n0 = Vector3.forward - m_T[first] * Vector3.Dot(Vector3.forward, m_T[first]);
        }
        m_N[first] = n0.normalized;
        m_B[first] = Vector3.Cross(m_T[first], m_N[first]);
        for (int r = 1; r < main; r++)
        {
            int ri = first + r;
            Vector3 t = m_T[ri];
            Vector3 nn = m_N[ri - 1] - t * Vector3.Dot(m_N[ri - 1], t);
            if (nn.sqrMagnitude < 1e-8f)
                nn = Vector3.Cross(m_B[ri - 1], t);                 // the bend is a U-turn: use the other axis
            nn.Normalize();
            m_N[ri] = nn;
            m_B[ri] = Vector3.Cross(t, nn);
        }

        // 4. the radius in sharp bends: the inside of the bend must not fold over itself
        for (int r = 1; r < main - 1; r++)
        {
            int ri = first + r;
            float ds = m_Arc[ri + 1] - m_Arc[ri - 1];
            if (ds < 1e-5f)
                continue;
            float cosA = Mathf.Clamp(Vector3.Dot(m_T[ri - 1], m_T[ri + 1]), -1f, 1f);
            float kappa = Mathf.Acos(cosA) / ds;
            if (kappa < 1e-4f)
                continue;
            float limit = 0.7f / kappa;
            float original = m_Radius[ri];
            m_Radius[ri] = Mathf.Min(original, Mathf.Max(limit, original * 0.45f));
        }
        for (int pass = 0; pass < 2; pass++)
        {
            for (int r = 1; r < main - 1; r++)
            {
                int ri = first + r;
                m_Smooth[ri] = 0.25f * m_Radius[ri - 1] + 0.5f * m_Radius[ri] + 0.25f * m_Radius[ri + 1];
            }
            for (int r = 1; r < main - 1; r++)
                m_Radius[first + r] = m_Smooth[first + r];
        }

        // 5. tilt of the normals (the radius changes along the body) and the texture's v
        float v = 0f;
        float invLength = 1f / Mathf.Max(0.01f, textureLength);
        for (int r = 0; r < main; r++)
        {
            int ri = first + r;
            float slope = 0f;
            if (r > 0 && r < main - 1)
            {
                float ds = m_Arc[ri + 1] - m_Arc[ri - 1];
                if (ds > 1e-5f)
                    slope = (m_Radius[ri + 1] - m_Radius[ri - 1]) / ds;
            }
            float inv = 1f / Mathf.Sqrt(1f + slope * slope);
            m_TiltCos[ri] = inv;
            m_TiltSin[ri] = -slope * inv;
            if (r > 0)
            {
                float ratio = Mathf.Max(0.15f, 0.5f * (m_Radius[ri] + m_Radius[ri - 1]) / Mathf.Max(0.01f, referenceRadius));
                v += (m_Arc[ri] - m_Arc[ri - 1]) * invLength / ratio;
            }
            m_V[ri] = v;
        }

        // 6. the two rounded caps
        float firstRadius = m_Radius[first], lastRadius = m_Radius[first + main - 1];
        float vStart = m_V[first], vEnd = m_V[first + main - 1];
        for (int c = 1; c <= CapRings + 1; c++)
        {
            float phi = (float)c / (CapRings + 1) * (Mathf.PI * 0.5f);
            float cs = Mathf.Cos(phi), sn = Mathf.Sin(phi);
            // start
            int a = first - c;
            m_Center[a] = m_Center[first] - m_T[first] * (firstRadius * sn);
            m_T[a] = m_T[first]; m_N[a] = m_N[first]; m_B[a] = m_B[first];
            m_Radius[a] = c == CapRings + 1 ? 0f : firstRadius * cs;
            m_TiltCos[a] = c == CapRings + 1 ? 0f : cs;
            m_TiltSin[a] = -sn;
            m_Arc[a] = m_Arc[first] - firstRadius * phi;
            m_V[a] = vStart - firstRadius * phi * invLength / Mathf.Max(0.15f, firstRadius / Mathf.Max(0.01f, referenceRadius));
            // end
            int b = first + main - 1 + c;
            int e = first + main - 1;
            m_Center[b] = m_Center[e] + m_T[e] * (lastRadius * sn);
            m_T[b] = m_T[e]; m_N[b] = m_N[e]; m_B[b] = m_B[e];
            m_Radius[b] = c == CapRings + 1 ? 0f : lastRadius * cs;
            m_TiltCos[b] = c == CapRings + 1 ? 0f : cs;
            m_TiltSin[b] = sn;
            m_Arc[b] = m_Arc[e] + lastRadius * phi;
            m_V[b] = vEnd + lastRadius * phi * invLength / Mathf.Max(0.15f, lastRadius / Mathf.Max(0.01f, referenceRadius));
        }
        // the ring next to a cap must meet it smoothly: its normals are not tilted
        m_TiltCos[first] = 1f; m_TiltSin[first] = 0f;
        m_TiltCos[first + main - 1] = 1f; m_TiltSin[first + main - 1] = 0f;

        // 7. the vertices
        float total = Mathf.Max(0.01f, m_Arc[ringCount - 1] - m_Arc[0]);
        int stride = sides + 1;
        Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), mx = -mn;
        for (int r = 0; r < ringCount; r++)
        {
            Vector3 c = m_Center[r], t = m_T[r], nn = m_N[r], bb = m_B[r];
            float rad = m_Radius[r], tc = m_TiltCos[r], ts = m_TiltSin[r];
            float order = Mathf.Lerp(orderStart, orderEnd, (m_Arc[r] - m_Arc[0]) / total);
            for (int j = 0; j <= sides; j++)
            {
                float cj = m_CosTable[j], sj = m_SinTable[j];
                Vector3 radial = nn * cj + bb * sj;
                Vector3 pos = c + radial * rad;
                Vector3 normal = radial * tc + t * ts;
                Vector3 tangent = bb * cj - nn * sj;                  // d(radial)/d(angle): the direction of increasing u
                Vertex vert;
                vert.position = toLocal.MultiplyPoint3x4(pos);
                vert.normal = toLocal.MultiplyVector(normal).normalized;
                Vector3 tl = toLocal.MultiplyVector(tangent);
                vert.tangent = new Vector4(tl.x, tl.y, tl.z, 1f);
                vert.uv = new Vector2((float)j / sides, m_V[r]);
                vert.uv2 = new Vector2(order, 0f);
                vertices[r * stride + j] = vert;
                Vector3 pl = vert.position;
                if (pl.x < mn.x) mn.x = pl.x; if (pl.y < mn.y) mn.y = pl.y; if (pl.z < mn.z) mn.z = pl.z;
                if (pl.x > mx.x) mx.x = pl.x; if (pl.y > mx.y) mx.y = pl.y; if (pl.z > mx.z) mx.z = pl.z;
            }
        }
        boundsMin = mn;
        boundsMax = mx;
    }
}
