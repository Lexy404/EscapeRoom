using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Once the chandeliers of room 3's hall are alight, every orb on the shelves wakes with a faint cold glow (about as
/// bright as room 2's mushrooms): a wave runs along the hall from the entrance, each orb lights from inside
/// (the shelf orbs' material gets a self light, the prophecy orbs' cores brighten, see <see cref="ProphecyOrb.HallGlow"/>)
/// and a soft halo opens round it (EscapeRoom/OrbHalo, all halos in one mesh built here). The room's ambient light
/// lifts with it (<see cref="Room3Atmosphere.Lit"/>), so the walls and shelves come out of the dark.
/// </summary>
public class HallOrbGlow : MonoBehaviour
{
    [Tooltip("The shelf orbs (every renderer under it, sharing one material).")]
    [SerializeField] private Transform plainOrbs;
    [SerializeField] private Material haloMaterial;
    [SerializeField] private Room3Atmosphere atmosphere;
    [Tooltip("The shelf orbs' glow from inside (EscapeRoom room stone shader, _SelfLight).")]
    [SerializeField] private Color selfLight = new Color(0.16f, 0.42f, 0.55f);
    [SerializeField] private float haloSize = 0.32f;
    [Tooltip("Orbs baked into the shelf walls' meshes (local to this object): a halo each, a little smaller.")]
    [SerializeField] private Vector3[] extraHalos = new Vector3[0];
    [SerializeField] private float extraHaloScale = 0.7f;
    [Tooltip("How long the wave takes to run along the hall (s).")]
    [SerializeField] private float waveSeconds = 3.2f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip wakeClip;

    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");
    static readonly int s_Wake = Shader.PropertyToID("_Wake");

    Material m_Orbs, m_Halo;
    float m_Wake, m_Target;
    readonly List<Renderer> m_Renderers = new List<Renderer>();

    public bool IsAwake => m_Target > 0f;

    void Start()
    {
        if (plainOrbs != null)
        {
            plainOrbs.GetComponentsInChildren(true, m_Renderers);
            if (m_Renderers.Count > 0 && m_Renderers[0].sharedMaterial != null)
            {
                m_Orbs = new Material(m_Renderers[0].sharedMaterial);
                foreach (var r in m_Renderers)
                    r.sharedMaterial = m_Orbs;
            }
        }
        BuildHalos();
        Apply();
    }

    /// <summary>The wave of light runs along the hall.</summary>
    public void Wake()
    {
        if (m_Target > 0f)
            return;
        m_Target = 1.2f;
        if (audioSource != null && wakeClip != null)
            audioSource.PlayOneShot(wakeClip, 0.8f);
    }

    /// <summary>All dark at once (the fight starts over).</summary>
    public void Sleep()
    {
        m_Target = 0f;
        m_Wake = 0f;
        Apply();
    }

    void Update()
    {
        if (Mathf.Approximately(m_Wake, m_Target))
            return;
        m_Wake = Mathf.MoveTowards(m_Wake, m_Target, Time.deltaTime * 1.2f / Mathf.Max(0.1f, waveSeconds));
        Apply();
    }

    void Apply()
    {
        float k = Mathf.Clamp01(m_Wake / 1.2f);
        float smooth = k * k * (3f - 2f * k);
        if (m_Orbs != null)
            m_Orbs.SetColor(s_SelfLight, selfLight * smooth);
        if (m_Halo != null)
            m_Halo.SetFloat(s_Wake, m_Wake);
        ProphecyOrb.HallGlow = smooth;
        if (atmosphere != null)
            atmosphere.Lit = smooth;
    }

    /// <summary>One mesh: a quad per shelf orb (corners at its centre; the shader opens it to the eye).</summary>
    void BuildHalos()
    {
        if (haloMaterial == null)
            return;
        var single = new List<Renderer>();
        foreach (var r in m_Renderers)
            if (!r.name.StartsWith("ShelfOrbs"))
                single.Add(r);
        var room = transform.parent != null ? transform.parent : transform;
        float zMin = float.MaxValue, zMax = float.MinValue;
        foreach (var r in single)
        {
            float z = room.InverseTransformPoint(r.bounds.center).z;
            zMin = Mathf.Min(zMin, z);
            zMax = Mathf.Max(zMax, z);
        }
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colors = new List<Color>();
        var tris = new List<int>();
        var rnd = new System.Random(5);
        foreach (var p in extraHalos)
        {
            var z = room.InverseTransformPoint(transform.TransformPoint(p)).z;
            zMin = Mathf.Min(zMin, z);
            zMax = Mathf.Max(zMax, z);
        }
        int count = single.Count + extraHalos.Length;
        for (int h = 0; h < count; h++)
        {
            Vector3 c;
            float size;
            if (h < single.Count)
            {
                var r = single[h];
                c = transform.InverseTransformPoint(r.bounds.center);
                size = Mathf.Clamp(r.bounds.extents.magnitude / 0.16f, 0.6f, 1.6f) * (0.85f + 0.3f * (float)rnd.NextDouble());
            }
            else
            {
                c = extraHalos[h - single.Count];
                size = extraHaloScale * (0.85f + 0.3f * (float)rnd.NextDouble());
            }
            float z = room.InverseTransformPoint(transform.TransformPoint(c)).z;
            // Along the hall from the entrance, and up the shelves a little later.
            float delay = Mathf.InverseLerp(zMin, zMax, z) * 0.75f + Mathf.Clamp01(c.y / 13f) * 0.15f + (float)rnd.NextDouble() * 0.12f;
            var col = new Color(size, delay, (float)rnd.NextDouble(), 1f);
            int b = verts.Count;
            for (int i = 0; i < 4; i++)
            {
                verts.Add(c);
                uvs.Add(new Vector2(i & 1, i >> 1));
                colors.Add(col);
            }
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
        }
        if (verts.Count == 0)
            return;
        var mesh = new Mesh { name = "OrbHalos", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        var bounds = mesh.bounds;
        bounds.Expand(haloSize * 4f);
        mesh.bounds = bounds;

        var go = new GameObject("OrbHalos");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        m_Halo = new Material(haloMaterial);
        m_Halo.SetFloat("_Size", haloSize);
        mr.sharedMaterial = m_Halo;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }
}
