using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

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
    [SerializeField] private int mirrorResolution = 512;
    [Header("The mirror's view of the wand hand")]
    [Tooltip("Round the hand from where the player looks: 0 = in front of it, facing the player; 90 = at its right; 180 = behind it, over the shoulder.")]
    [SerializeField] private float mirrorAngle = 0f;
    [SerializeField] private float mirrorDistance = 0.45f;
    [SerializeField] private float mirrorHeight = 0.15f;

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

    // While the mirror camera draws: the spirit the player rides and the orbs (this one too) stay out of its view;
    // between the camera and the hand they would hide it.
    readonly List<Renderer> m_Hidden = new List<Renderer>();

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        RenderPipelineManager.endCameraRendering += OnEndCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        RenderPipelineManager.endCameraRendering -= OnEndCamera;
        if (m_Camera != null)
            m_Camera.enabled = false;
    }

    void CollectHidden()
    {
        m_Hidden.Clear();
        foreach (var spirit in FindObjectsByType<ShadowSpirit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            m_Hidden.AddRange(spirit.GetComponentsInChildren<Renderer>());
        foreach (var orb in FindObjectsByType<ProphecyOrb>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            m_Hidden.AddRange(orb.GetComponentsInChildren<Renderer>());
    }

    void OnBeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != m_Camera)
            return;
        foreach (var r in m_Hidden)
            if (r != null)
                r.forceRenderingOff = true;
    }

    void OnEndCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != m_Camera)
            return;
        foreach (var r in m_Hidden)
            if (r != null)
                r.forceRenderingOff = false;
    }

    void OnDestroy()
    {
        if (m_Camera != null)
            Destroy(m_Camera.gameObject);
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
        // Sharp enough up close (the orb nearly fills the view): at least 512 px, smoothed edges.
        int size = Mathf.Max(mirrorResolution, 512);
        m_Texture = new RenderTexture(size, size, 16) { name = "OrbMirror", antiAliasing = 4 };
        m_Texture.filterMode = FilterMode.Trilinear;
        m_Texture.useMipMap = false;
        var go = new GameObject("MirrorCamera");
        m_Camera = go.AddComponent<Camera>(); // not in the orb: it stands before the hand (see LateUpdate)
        m_Camera.targetTexture = m_Texture;
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = Color.black;
        m_Camera.fieldOfView = 100f; // wide: the player small in the middle of the glass
        m_Camera.nearClipPlane = 0.04f;
        m_Camera.farClipPlane = 1.1f; // the hand and the wand; behind them only mist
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
            {
                EnsureMirror();
                if (!m_Camera.enabled)
                {
                    CollectHidden();
                    m_Aimed = false;
                }
            }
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
            // A mirror held before the wand hand: the camera stands in front of it, a little above, on the side the
            // player looks from, and sees the hand and the wand close up; all round them mist (nothing past them is
            // drawn: the spirit and the orbs are left out, the far plane is just behind the hand).
            var target = eye + cam.transform.forward * 0.35f + Vector3.down * 0.35f;
            float span = 0.22f;
            var tip = Wand.Instance != null ? Wand.Instance.Tip : null;
            if (tip != null && tip.parent != null)
            {
                // The wand's own transform stays at the rig: the handle is where the tip's wand is held.
                var grip = tip.parent.position + tip.parent.forward * 0.04f;
                target = Vector3.Lerp(grip, tip.position, 0.3f);
                span = 0.07f + 0.28f * Vector3.Distance(grip, tip.position); // close: the hand and the wand fill the glass
            }
            var toward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (toward.sqrMagnitude < 1e-4f)
                toward = Vector3.forward;
            toward = Quaternion.AngleAxis(mirrorAngle, Vector3.up) * toward.normalized;
            var from = target + toward * mirrorDistance + Vector3.up * mirrorHeight;
            var look = target - from;
            float dist = look.magnitude;
            var aim = Quaternion.LookRotation(look, Vector3.up);
            float follow = Mathf.Clamp01(Time.deltaTime * 10f);
            if (m_Aimed)
                m_Camera.transform.SetPositionAndRotation(Vector3.Lerp(m_Camera.transform.position, from, follow),
                    Quaternion.Slerp(m_Camera.transform.rotation, aim, follow));
            else
                m_Camera.transform.SetPositionAndRotation(from, aim);
            m_Aimed = true;
            m_Camera.farClipPlane = dist + 0.35f;
            m_Camera.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(span / dist) * Mathf.Rad2Deg, 20f, 70f);
            m_Material.SetVector(s_Body, new Vector4(0.5f, 2f, -2f, 0f));
            m_Material.SetFloat(s_Hole, 0.28f);
        }
    }
}
