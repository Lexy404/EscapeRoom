using UnityEngine;

/// <summary>
/// What a prophecy orb of a spirit's three holds (room 3's orb picker, <see cref="SpiritRide"/>): a vision that
/// clears out of the mist as <see cref="Reveal"/> rises (EscapeRoom/OrbVision on a quad inside the glass, always facing
/// the eye). A mirror orb shows instead what it sees, live: the player's own hands and wand (a small camera inside it
/// renders into a texture, only while it is being looked into).
/// </summary>
[RequireComponent(typeof(ProphecyOrb))]
public class VisionOrb : MonoBehaviour
{
    [SerializeField] private Texture2D vision;
    [Tooltip("Shows the player himself, live, instead of a picture.")]
    [SerializeField] private bool mirror;
    [SerializeField] private Material visionMaterial;
    [Tooltip("The picture's size inside the glass (the orb's own scale, m).")]
    [SerializeField] private float pictureSize = 0.17f;
    [SerializeField] private int mirrorResolution = 256;

    static readonly int s_Reveal = Shader.PropertyToID("_Reveal");
    static readonly int s_Main = Shader.PropertyToID("_MainTex");
    static readonly int s_Mirror = Shader.PropertyToID("_Mirror");
    static readonly int s_Body = Shader.PropertyToID("_Body");
    static readonly int s_Hole = Shader.PropertyToID("_Hole");
    bool m_Aimed;

    ProphecyOrb m_Orb;
    Transform m_Picture;
    MeshRenderer m_Renderer;
    Material m_Material;
    Camera m_Camera;
    RenderTexture m_Texture;
    Renderer m_Shell;
    MaterialPropertyBlock m_ShellBlock;
    Color m_ShellColor;
    static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");

    public ProphecyOrb Orb => m_Orb != null ? m_Orb : (m_Orb = GetComponent<ProphecyOrb>());
    public bool IsMirror => mirror;
    /// <summary>0 = only mist, 1 = the vision clear.</summary>
    public float Reveal { get; set; }

    void Awake()
    {
        m_Orb = GetComponent<ProphecyOrb>();
        if (visionMaterial == null)
            return;
        var go = new GameObject("Vision");
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * pictureSize;
        go.AddComponent<MeshFilter>().sharedMesh = Quad();
        m_Renderer = go.AddComponent<MeshRenderer>();
        m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Renderer.receiveShadows = false;
        m_Material = new Material(visionMaterial);
        if (vision != null)
            m_Material.SetTexture(s_Main, vision);
        m_Material.SetFloat(s_Mirror, mirror ? 1f : 0f);
        if (mirror)
            m_Material.SetColor("_Mist", new Color(0.16f, 0.16f, 0.17f)); // dark grey, not the visions' blue
        m_Renderer.sharedMaterial = m_Material;
        m_Renderer.enabled = false;
        m_Picture = go.transform;
    }

    void Start()
    {
        var shell = transform.Find("Shell");
        if (shell != null)
        {
            m_Shell = shell.GetComponent<Renderer>();
            if (m_Shell != null && m_Shell.sharedMaterial != null && m_Shell.sharedMaterial.HasProperty(s_BaseColor))
            {
                m_ShellColor = m_Shell.sharedMaterial.GetColor(s_BaseColor);
                m_ShellBlock = new MaterialPropertyBlock();
            }
        }
        if (Orb != null && Orb.Levitatable != null)
        {
            // Reached only from a spirit's back; once taken it hangs on Leviosa and the player sets it in the fire
            // himself (a generous snap: the bowls stand high).
            Orb.Levitatable.CanLift = false;
            Orb.RideOnly = true;
            Orb.SnapRadius = 0.7f;
            Orb.MagnetRadius = 0.35f; // brought close to a holder it seats by itself
        }
    }

    void OnDestroy()
    {
        if (m_Material != null)
            Destroy(m_Material);
        if (m_Texture != null)
            m_Texture.Release();
    }

    static Mesh s_Quad;

    static Mesh Quad()
    {
        if (s_Quad != null)
            return s_Quad;
        s_Quad = new Mesh { name = "VisionQuad" };
        s_Quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        s_Quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        s_Quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        s_Quad.RecalculateBounds();
        return s_Quad;
    }

    void EnsureMirror()
    {
        if (m_Camera != null)
            return;
        m_Texture = new RenderTexture(mirrorResolution, mirrorResolution, 16) { name = "OrbMirror" };
        var go = new GameObject("MirrorCamera");
        go.transform.SetParent(transform, false);
        m_Camera = go.AddComponent<Camera>();
        m_Camera.targetTexture = m_Texture;
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = Color.black;
        m_Camera.fieldOfView = 100f; // wide: the player small in the middle of the glass
        m_Camera.nearClipPlane = 0.25f; // past its own glass
        m_Camera.farClipPlane = 6f;
        m_Camera.stereoTargetEye = StereoTargetEyeMask.None;
        m_Camera.cullingMask = ~(1 << ComfortVignette.Layer); // not the dark screen before the eyes, not the HUD
        m_Camera.enabled = false;
        m_Material.SetTexture(s_Main, m_Texture);
    }

    void LateUpdate()
    {
        if (m_Renderer == null)
            return;
        bool show = Reveal > 0.01f && !Orb.IsBroken;
        Orb.Veil = Reveal;
        if (m_ShellBlock != null)
        {
            // The glass clears too, so the vision isn't seen through a grey veil.
            if (Reveal > 0.001f)
            {
                var c = m_ShellColor;
                c.a *= 1f - 0.8f * Reveal;
                m_ShellBlock.SetColor(s_BaseColor, c);
                m_Shell.SetPropertyBlock(m_ShellBlock);
            }
            else if (m_Shell.HasPropertyBlock())
                m_Shell.SetPropertyBlock(null);
        }
        m_Renderer.enabled = show;
        if (mirror)
        {
            if (show)
                EnsureMirror();
            if (m_Camera != null)
                m_Camera.enabled = show;
        }
        if (!show)
            return;
        m_Material.SetFloat(s_Reveal, Reveal);
        var cam = Camera.main;
        if (cam == null)
            return;
        var eye = cam.transform.position;
        var away = m_Picture.position - eye;
        if (away.sqrMagnitude > 1e-6f)
            m_Picture.rotation = Quaternion.LookRotation(away, cam.transform.up);
        if (m_Camera != null)
        {
            // From inside the glass at the player's wand hand, close up: it follows the hand and the wand as they move;
            // all round them mist.
            var target = eye + Vector3.down * 0.3f;
            float span = 0.5f;
            if (Wand.Instance != null)
            {
                var grip = Wand.Instance.transform.position;
                var tip = Wand.Instance.Tip != null ? Wand.Instance.Tip.position : grip;
                target = Vector3.Lerp(grip, tip, 0.35f);
                span = 0.2f + 0.5f * Vector3.Distance(grip, tip);
            }
            var look = target - transform.position;
            float dist = Mathf.Max(0.3f, look.magnitude);
            var aim = Quaternion.LookRotation(look, Vector3.up);
            m_Camera.transform.SetPositionAndRotation(transform.position,
                m_Aimed ? Quaternion.Slerp(m_Camera.transform.rotation, aim, Mathf.Clamp01(Time.deltaTime * 12f)) : aim);
            m_Aimed = true;
            m_Camera.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(span / dist) * Mathf.Rad2Deg, 12f, 70f);
            m_Material.SetVector(s_Body, new Vector4(0.5f, 2f, -2f, 0f));
            m_Material.SetFloat(s_Hole, 0.28f);
        }
    }
}
