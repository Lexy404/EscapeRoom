using UnityEngine;

/// <summary>
/// The player's view being overgrown by Devil's Snare: vines creep in from all sides around the head, the edges first
/// and the middle last, until nothing is left to see. <see cref="SnareGrabber"/> creates it and drives
/// <see cref="Growth"/> while it drags the player off.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SnareShroud : MonoBehaviour
{
    const int Vines = 46, Rings = 22, Sides = 5, RingVerts = Sides + 1;
    // Where the vines start, in degrees from the middle of the view: outside what the headset shows.
    const float Edge = 80f;
    // Behind the blackout quad (0.15 m), in front of nearly everything else.
    const float Near = 0.27f, Far = 0.46f;

    Transform m_Head;
    Mesh m_Mesh;
    MeshRenderer m_Renderer;
    Material m_Material;
    Vector3[] m_Vertices, m_Normals;
    Vector2[] m_UVs;
    readonly Vector3[][] m_Paths = new Vector3[Vines][];
    readonly float[] m_Delay = new float[Vines], m_Radius = new float[Vines];

    /// <summary>0 = nothing, 1 = overgrown.</summary>
    public float Growth { get; set; }

    /// <summary>1 = the vines are black too. At the sides they are closer than the blackout quad, which cannot hide them there.</summary>
    public float Darkness { get; set; }

    public static SnareShroud Create(Material vineMaterial)
    {
        var go = new GameObject("SnareShroud");
        go.SetActive(false);
        var shroud = go.AddComponent<SnareShroud>();
        shroud.Build(vineMaterial);
        return shroud;
    }

    public void Show(Transform head)
    {
        m_Head = head;
        Growth = Darkness = 0f;
        transform.SetParent(head, false);
        transform.localPosition = Vector3.zero;
        transform.rotation = head.rotation;
        gameObject.SetActive(true);
        Fill();
    }

    public void Hide()
    {
        Growth = Darkness = 0f;
        gameObject.SetActive(false);
        transform.SetParent(null, false);
    }

    void OnDestroy()
    {
        Destroy(m_Mesh);
        Destroy(m_Material);
    }

    void LateUpdate()
    {
        // Trails a little behind when the head turns, so it feels like something around the player, not on the lens.
        m_Trail = Quaternion.Slerp(m_Trail, m_Head.rotation, 1f - Mathf.Exp(-9f * Time.deltaTime));
        transform.rotation = m_Trail;
        Fill();
    }

    Quaternion m_Trail;
    Color m_Color;
    float m_Gloss;

    void OnEnable() => m_Trail = transform.rotation;

    void Build(Material vineMaterial)
    {
        var rng = new System.Random(77);
        System.Func<float, float, float> range = (a, b) => a + (b - a) * (float)rng.NextDouble();
        for (int v = 0; v < Vines; v++)
        {
            // A chord across the view, in degrees: spread evenly sideways, in every direction, mostly from above.
            float offset = Mathf.Repeat(v * 0.618034f, 1f) * 2f - 1f;
            offset *= Edge * 0.85f;
            float angle = (v % 3 == 0 ? range(0f, 360f) : range(200f, 340f)) * Mathf.Deg2Rad;
            var along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var across = new Vector2(-along.y, along.x);
            float half = Mathf.Sqrt(Edge * Edge - offset * offset) + 12f;
            float bow = range(-14f, 14f), wave = range(3f, 8f), phase = range(0f, 6f);
            float depth = Mathf.Lerp(Near, Far, (float)rng.NextDouble());
            var path = new Vector3[Rings];
            for (int r = 0; r < Rings; r++)
            {
                float u = r / (float)(Rings - 1);
                var p = along * Mathf.Lerp(-half, half, u)
                    + across * (offset + bow * Mathf.Sin(u * Mathf.PI) + wave * Mathf.Sin(u * 9f + phase));
                float off = p.magnitude * Mathf.Deg2Rad;
                var side = p.normalized * Mathf.Sin(off);
                path[r] = new Vector3(side.x, side.y, Mathf.Cos(off)) * (depth + 0.02f * Mathf.Sin(u * 7f + phase * 2f));
            }
            m_Paths[v] = path;
            m_Radius[v] = range(0.011f, 0.02f) * depth / Near;
            // The edges close first.
            m_Delay[v] = Mathf.Clamp01(1f - Mathf.Abs(offset) / Edge + range(-0.15f, 0.15f)) * 0.5f;
        }

        int vineVerts = Rings * RingVerts;
        m_Vertices = new Vector3[Vines * vineVerts];
        m_Normals = new Vector3[m_Vertices.Length];
        m_UVs = new Vector2[m_Vertices.Length];
        var triangles = new int[Vines * (Rings - 1) * Sides * 6];
        int t = 0;
        for (int v = 0; v < Vines; v++)
            for (int r = 0; r < Rings - 1; r++)
                for (int k = 0; k < Sides; k++)
                {
                    int a = v * vineVerts + r * RingVerts + k, c = a + RingVerts;
                    triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = c;
                    triangles[t++] = a + 1; triangles[t++] = c + 1; triangles[t++] = c;
                }
        m_Mesh = new Mesh { name = "SnareShroud" };
        m_Mesh.MarkDynamic();
        m_Mesh.vertices = m_Vertices;
        m_Mesh.normals = m_Normals;
        m_Mesh.uv = m_UVs;
        m_Mesh.triangles = triangles;
        m_Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1.4f);
        GetComponent<MeshFilter>().sharedMesh = m_Mesh;

        // A trace of light of its own: without Lumos the vines would be black on black.
        m_Material = new Material(vineMaterial);
        m_Material.SetTexture("_EmissionMap", vineMaterial.GetTexture("_BaseMap"));
        m_Color = vineMaterial.GetColor("_BaseColor");
        m_Gloss = vineMaterial.GetFloat("_Gloss");
        m_Renderer = GetComponent<MeshRenderer>();
        m_Renderer.sharedMaterial = m_Material;
        m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Renderer.receiveShadows = false;
    }

    void Fill()
    {
        m_Material.SetFloat("_EmissionStrength", 0.22f * (1f - 0.7f * Growth) * (1f - Darkness));
        m_Material.SetColor("_BaseColor", m_Color * (1f - Darkness));
        m_Material.SetFloat("_Gloss", m_Gloss * (1f - Darkness));
        float time = Time.time;
        int at = 0;
        for (int v = 0; v < Vines; v++)
        {
            var path = m_Paths[v];
            float grown = Mathf.Clamp01((Growth - m_Delay[v]) / 0.45f);
            grown = grown * (2f - grown);
            // They thicken as they go on growing.
            float radius = m_Radius[v] * (0.45f + 0.55f * grown + 0.5f * Mathf.Clamp01((Growth - 0.6f) / 0.4f));
            float length = 0f;
            var last = path[0];
            for (int r = 0; r < Rings; r++)
            {
                float u = r / (float)(Rings - 1);
                float f = u * grown * (Rings - 1);
                int i = Mathf.Min((int)f, Rings - 2);
                var centre = Vector3.LerpUnclamped(path[i], path[i + 1], f - i);
                var tangent = path[i + 1] - path[i];
                // Outwards from the head is never along the vine: a ready-made frame.
                var b = Vector3.Cross(tangent, centre).normalized;
                var n = Vector3.Cross(b, tangent).normalized;
                centre += b * (Mathf.Sin(time * 5f + u * 8f + v * 2.4f) * 0.006f * u);
                length += Vector3.Distance(centre, last);
                last = centre;
                float rad = grown <= 0f || r == Rings - 1 ? 0f
                    : radius * (0.3f + 0.7f * Mathf.Pow(1f - u, 0.5f)) * (1f + 0.15f * Mathf.Sin(length * 60f + v));
                for (int k = 0; k < RingVerts; k++)
                {
                    float a = k * Mathf.PI * 2f / Sides;
                    var dir = n * Mathf.Cos(a) + b * Mathf.Sin(a);
                    m_Vertices[at] = centre + dir * rad;
                    m_Normals[at] = dir;
                    m_UVs[at] = new Vector2(k / (float)Sides, length * 4f);
                    at++;
                }
            }
        }
        m_Mesh.vertices = m_Vertices;
        m_Mesh.normals = m_Normals;
        m_Mesh.uv = m_UVs;
    }
}
