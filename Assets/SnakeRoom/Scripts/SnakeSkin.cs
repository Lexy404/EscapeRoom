using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Stage 5a: the smooth, continuous skin of the basilisk's body (Kind = Body) or of the tail that passes through the room (Kind = Tail).
/// It is ONE round mesh that follows a chain of points, instead of a chain of spheres:
///   - Body: from the back of the head, through the chain of segments (the Basilisk moves them, exactly as before).
///   - Tail: through the tail's round parts (TailPass moves them, exactly as before).
/// The old spheres still exist and still move (the mechanics, distances and the player's safety do not change), but they are not drawn
/// while this skin is on. The skin has no collider.
/// Cheap for Quest 2: the mesh is made once; each time the chain has moved the same vertex array is refilled and uploaded (no new Mesh,
/// no allocation per frame), and nothing is done when nothing moved (the room is asleep, the snake is hidden behind its hole, it is stone).
/// The geometry itself is in SnakeTubeBuilder. The material is made by SnakeRoom > Upgrade Room (Stage 5a - Basilisk Visuals).
/// </summary>
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class SnakeSkin : MonoBehaviour
{
    public enum Kind { Body, Tail }

    public Kind kind = Kind.Body;
    [Tooltip("Body: the snake whose head and chain of segments this skin follows.")]
    public Basilisk basilisk;
    [Tooltip("Tail: the tail whose round parts this skin follows.")]
    public TailPass tail;

    [Header("Mesh")]
    [Range(6, 24)] public int sides = 12;
    [Tooltip("Rings of the tube between two points of the chain (more = smoother in the bends, more vertices).")]
    [Range(1, 5)] public int ringsPerSegment = 3;
    [Tooltip("Metres of snake that one picture of scales covers (2 pi times the reference radius).")]
    public float textureLength = 3.46f;
    public float referenceRadius = 0.55f;

    [Header("Body shape")]
    [Tooltip("Width (radius, metres) at the back of the head, a little further down where the muscles are thickest, and at the far end.")]
    public float neckRadius = 0.54f;
    public float bulkRadius = 0.60f;
    public float endRadius = 0.26f;
    [Tooltip("The body starts this far behind the middle of the head (inside the skull).")]
    public float neckInset = 0.85f;
    [Tooltip("A slow wave of muscle (fraction of the radius) that runs down the body while it moves.")]
    [Range(0f, 0.08f)] public float ripple = 0.03f;
    public float rippleSpeed = 1.6f;

    [Header("Tail shape")]
    [Tooltip("The tail is this much thicker than its round parts (1 = the same).")]
    public float tailThickness = 1.0f;

    Mesh m_Mesh;
    MeshFilter m_Filter;
    MeshRenderer m_Renderer;
    SnakeTubeBuilder m_Builder;
    Vector3[] m_Points, m_Last;
    float[] m_Radii;
    int m_Count;
    bool m_HaveLast;

    const MeshUpdateFlags Flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

    /// <summary>The mesh (the puddle's and the shield's reflections draw it too).</summary>
    public Mesh SkinMesh { get { return m_Mesh; } }

    void Awake()
    {
        m_Filter = GetComponent<MeshFilter>();
        m_Renderer = GetComponent<MeshRenderer>();
        m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
        m_Renderer.receiveShadows = false;
        CreateMesh();
    }

    void OnDestroy()
    {
        if (m_Mesh != null)
            Destroy(m_Mesh);
    }

    void OnEnable()
    {
        m_HaveLast = false;
    }

    void CreateMesh()
    {
        int controls;
        if (kind == Kind.Body)
            controls = basilisk != null && basilisk.segments != null && basilisk.segments.Length > 2 ? basilisk.segments.Length : 14;
        else
            controls = tail != null ? Mathf.Max(4, tail.EffectivePartCount) : 26;        // (stage 5b: the tail is longer than "Part Count" so that it fills the way from hole to hole)
        m_Count = controls;
        m_Builder = new SnakeTubeBuilder(controls, ringsPerSegment, sides);
        m_Points = new Vector3[controls + 2];
        m_Last = new Vector3[controls];
        m_Radii = new float[controls];

        m_Mesh = new Mesh { name = "SnakeSkin_" + kind };
        m_Mesh.MarkDynamic();
        var layout = new[]
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2),
        };
        m_Mesh.SetVertexBufferParams(m_Builder.VertexCount, layout);
        m_Mesh.SetVertexBufferData(m_Builder.vertices, 0, 0, m_Builder.VertexCount, 0, Flags);
        m_Mesh.SetIndexBufferParams(m_Builder.IndexCount, IndexFormat.UInt16);
        m_Mesh.SetIndexBufferData(m_Builder.indices, 0, 0, m_Builder.IndexCount, Flags);
        m_Mesh.subMeshCount = 1;
        m_Mesh.SetSubMesh(0, new SubMeshDescriptor(0, m_Builder.IndexCount), Flags);
        m_Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 40f);        // until the first rebuild
        m_Filter.sharedMesh = m_Mesh;
    }

    /// <summary>Show or hide the skin (the tail hides it while it is not passing).</summary>
    public void SetVisible(bool visible)
    {
        if (m_Renderer == null)
            m_Renderer = GetComponent<MeshRenderer>();
        if (m_Renderer != null)
            m_Renderer.enabled = visible;
        if (visible)
            m_HaveLast = false;
    }

    /// <summary>Refills the mesh from the chain (called by the Basilisk / TailPass after the chain has moved). Does nothing if nothing moved.</summary>
    public void Rebuild()
    {
        if (m_Builder == null || !isActiveAndEnabled)
            return;
        Vector3 up;
        bool ok = kind == Kind.Body ? GatherBody(out up) : GatherTail(out up);
        if (!ok)
            return;
        if (m_HaveLast && !Moved())
            return;

        Vector3 mn, mx;
        bool tailKind = kind == Kind.Tail;
        // second UV x: where along the snake this is (the head 0 .. the tip of the tail 1), for the grey that spreads from the head
        m_Builder.Build(m_Points, m_Radii, up, textureLength, referenceRadius,
                        tailKind ? 0.75f : 0f, tailKind ? 1f : 0.72f, transform.worldToLocalMatrix, out mn, out mx);
        m_Mesh.SetVertexBufferData(m_Builder.vertices, 0, 0, m_Builder.VertexCount, 0, Flags);
        m_Mesh.bounds = new Bounds((mn + mx) * 0.5f, mx - mn + Vector3.one * 0.1f);
    }

    bool Moved()
    {
        bool moved = false;
        for (int i = 0; i < m_Count; i++)
        {
            Vector3 p = m_Points[i + 1];
            if (!moved && (p - m_Last[i]).sqrMagnitude > 1e-8f)
                moved = true;
            m_Last[i] = p;
        }
        bool was = m_HaveLast;
        m_HaveLast = true;
        return moved || !was;
    }

    // ---------------------------------------------------------------- the chain

    bool GatherBody(out Vector3 up)
    {
        up = Vector3.up;
        if (basilisk == null || basilisk.head == null || basilisk.segments == null || basilisk.segments.Length < m_Count)
            return false;
        Transform head = basilisk.head;
        Vector3 forward = head.forward;
        up = head.up;
        int n = m_Count;
        m_Points[1] = head.position - forward * neckInset;                 // the back of the skull
        for (int i = 1; i < n; i++)                                         // (segment 0 is inside the skull)
        {
            Transform s = basilisk.segments[i];
            if (s == null)
                return false;
            m_Points[i + 1] = s.position;
        }
        m_Points[0] = head.position + forward * 0.7f;                       // before the start: in front, so the neck leaves the skull straight back
        m_Points[n + 1] = 2f * m_Points[n] - m_Points[n - 1];
        float time = Time.time * rippleSpeed;
        for (int c = 0; c < n; c++)
        {
            float f = c / (n - 1f);
            float swell = Mathf.SmoothStep(0f, 1f, f / 0.15f);               // the muscles thicken just behind the neck
            float r = Mathf.Lerp(neckRadius, bulkRadius, swell);
            r = Mathf.Lerp(r, endRadius, Mathf.SmoothStep(0f, 1f, (f - 0.15f) / 0.85f));
            r *= 1f + ripple * Mathf.Sin(c * 1.15f - time);
            m_Radii[c] = r;
        }
        return true;
    }

    bool GatherTail(out Vector3 up)
    {
        up = Vector3.up;
        if (tail == null)
            return false;
        Transform[] parts = tail.Parts;
        float[] radius = tail.Radii;
        if (parts == null || radius == null || parts.Length < m_Count || radius.Length < m_Count)
            return false;
        int n = m_Count;
        // the mesh runs from the thick end (the body side) to the tip, so the scales' free ends point to the tip like on a real snake
        for (int c = 0; c < n; c++)
        {
            int src = n - 1 - c;                                            // (part 0 is the tip)
            if (parts[src] == null)
                return false;
            m_Points[c + 1] = parts[src].position;
            float taper = src == 0 ? 0.3f : (src == 1 ? 0.6f : (src == 2 ? 0.85f : 1f));        // a pointed tip
            m_Radii[c] = radius[src] * taper * tailThickness;
        }
        m_Points[0] = 2f * m_Points[1] - m_Points[2];
        m_Points[n + 1] = 2f * m_Points[n] - m_Points[n - 1];
        return true;
    }
}
