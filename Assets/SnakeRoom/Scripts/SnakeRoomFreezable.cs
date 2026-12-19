using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A surface of water that Glacius can freeze (the design document: "Glacius freezes water: ice bridges, ice blocks"). Put it on an object with a Renderer
/// (the water). Aim at the water and cast Glacius: an ice sheet grows from the spot you hit until it covers the whole water, the water is hidden, a barrier
/// that kept the way shut is removed, and the ice can be walked on (it has a collider). Used for the water channel in the corridor.
/// </summary>
public class SnakeRoomFreezable : MonoBehaviour
{
    public static readonly List<SnakeRoomFreezable> All = new List<SnakeRoomFreezable>();

    [Tooltip("The water's renderer (its size and height give the ice sheet its size).")]
    public Renderer water;
    public Material iceMaterial;
    [Tooltip("Optional invisible collider that blocks the way until the water is frozen.")]
    public Collider barrier;
    [Tooltip("Height of the ice's top surface, LOCAL to this object (0 = its own height). NaN = just above the water.")]
    public float iceTopY = float.NaN;
    public float iceThickness = 0.18f;
    public float growSeconds = 2.4f;
    public float reach = 14f;
    [Tooltip("Message when the player first comes to the barrier. It names no spell.")]
    public string blockedMessage = "אוי לא! תעלת מים חוסמת את המעבר!";
    [Tooltip("If the player has been at the barrier this long (seconds) without freezing it, the hint appears.")]
    public float hintAfterSeconds = SnakeRoomQuests.HintSeconds;
    [Tooltip("The task that appears big in the middle of the view after the message, then flies into the list (empty = none).")]
    public string taskText = "מצאו דרך לעבור את התעלה";
    public string hintMessage = "אולי אנסה להשתמש בלחש הגלאסיוס";
    [Tooltip("Make the water move (a slow drift of its texture).")]
    public bool animateWater = true;

    public bool IsFrozen { get; private set; }
    public event System.Action Frozen;

    Transform m_Ice;
    Vector3 m_Full, m_Center, m_Hit;
    float m_T = -1f, m_Near, m_FailsafeAt;
    bool m_Told, m_Hinted, m_TaskShown;
    float m_TaskAt = -1f;
    const string TaskId = "sr6e_17_1";
    Material m_WaterInstance;
    Vector2 m_BaseScale = Vector2.one;

    bool m_Ignore;      // never on the room's puddle (it is driven by SnakeReflections)

    void Awake()
    {
        // the texts are decided here (a copy saved in the scene by an older menu run must not win)
        blockedMessage = "אוי לא! תעלת מים חוסמת את המעבר!";
        taskText = "מצאו דרך לעבור את התעלה";
        hintMessage = "אולי אנסה להשתמש בלחש הגלאסיוס";
        growSeconds = 2.4f;
        hintAfterSeconds = SnakeRoomQuests.HintSeconds;
        m_Ignore = water != null && water.sharedMaterial != null && water.sharedMaterial.shader != null && water.sharedMaterial.shader.name.Contains("Puddle");
    }

    void OnEnable() { if (!m_Ignore && !All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void Start()
    {
        if (m_Ignore) return;
        m_FailsafeAt = Time.time + 4f;
        if (water != null && animateWater)
        {
            m_WaterInstance = water.material;
            m_BaseScale = m_WaterInstance.GetTextureScale("_BaseMap");
        }
    }

    Bounds WaterBounds => water != null ? water.bounds : new Bounds(transform.position, new Vector3(2f, 0.1f, 2f));

    void Update()
    {
        if (m_Ignore) return;
        if (m_WaterInstance != null && !IsFrozen)
        {
            // moving water: the picture drifts in two directions and "breathes" a little, so it ripples
            float t = Time.time;
            m_WaterInstance.SetTextureOffset("_BaseMap", new Vector2(t * 0.045f + Mathf.Sin(t * 0.7f) * 0.02f, t * 0.03f + Mathf.Cos(t * 0.55f) * 0.02f));
            m_WaterInstance.SetTextureScale("_BaseMap", m_BaseScale * (1f + 0.035f * Mathf.Sin(t * 0.9f)));
        }

        // never lock the player in: if the wand has no Glacius spell at all, the barrier is removed
        if (barrier != null && barrier.enabled && Time.time >= m_FailsafeAt && Wand.Instance != null && Wand.Instance.FindSpell("glacius") == null)
        {
            barrier.enabled = false;
            Debug.LogWarning("[SnakeRoom 17] The wand has no Glacius spell, so the water barrier was removed (run SnakeRoom > Add Glacius spell to the wand).");
        }

        if (IsFrozen)
        {
            if (m_SheenInstance != null)
                m_SheenInstance.SetTextureOffset("_BaseMap", new Vector2(Time.time * 0.02f, Time.time * 0.013f));
            if (m_T >= 0f)
                Grow();
            return;
        }
        var cam = Camera.main;
        if (cam != null && barrier != null && barrier.enabled)
        {
            Bounds b = WaterBounds;
            float d = Vector3.Distance(new Vector3(cam.transform.position.x, b.center.y, cam.transform.position.z), b.ClosestPoint(new Vector3(cam.transform.position.x, b.center.y, cam.transform.position.z)));
            if (d < 2.2f)
            {
                if (!m_Told)
                {
                    m_Told = true;
                    m_TaskAt = Time.time + 4.5f;
                    if (!string.IsNullOrEmpty(blockedMessage)) SnakeRoomUtil.Say(blockedMessage, 4f);
                }
                if (m_TaskAt > 0f && Time.time >= m_TaskAt && GameHUD.Instance != null)
                {
                    m_TaskAt = -1f;
                    m_TaskShown = true;
                    if (!string.IsNullOrEmpty(taskText))
                        GameHUD.Instance.AddObjective(TaskId, taskText, GameHUD.PriorityRoom);
                }
                if (m_TaskShown)
                    m_Near += Time.deltaTime;
                if (!m_Hinted && m_Near >= hintAfterSeconds)
                {
                    m_Hinted = true;
                    if (!string.IsNullOrEmpty(hintMessage)) SnakeRoomUtil.Say(hintMessage, 6f);
                }
            }
        }
    }

    /// <summary>
    /// The water Glacius should freeze, and where. Very forgiving: (1) the aim line passes near the water (the water's box made bigger by 1.2 m on the
    /// sides and 3 m up and down, nothing in between is checked, the invisible barrier included); (2) otherwise any water whose edge is within
    /// 3.5 m of the player (flat distance), whatever the wand points at.
    /// </summary>
    public static SnakeRoomFreezable Find(Vector3 origin, Vector3 dir, out Vector3 hit)
    {
        hit = Vector3.zero;
        SnakeRoomFreezable best = null;
        float bestScore = float.MaxValue;
        var cam = Camera.main;
        Vector3 head = cam != null ? cam.transform.position : origin;
        foreach (var f in All)
        {
            if (f == null || f.IsFrozen || f.water == null) continue;
            Bounds b = f.WaterBounds;
            Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z);
            // (1) the aim line
            var big = new Bounds(b.center, b.size + new Vector3(2.4f, 6f, 2.4f));
            if (big.IntersectRay(new Ray(origin, dir), out float t) && t <= Mathf.Max(f.reach, 20f))
            {
                Vector3 p = origin + dir * t;
                Vector3 q = new Vector3(Mathf.Clamp(p.x, b.min.x, b.max.x), b.max.y, Mathf.Clamp(p.z, b.min.z, b.max.z));
                if (t < bestScore) { best = f; bestScore = t; hit = q; }
                continue;
            }
            if (big.Contains(origin))
            {
                Vector3 q = new Vector3(Mathf.Clamp(origin.x, b.min.x, b.max.x), b.max.y, Mathf.Clamp(origin.z, b.min.z, b.max.z));
                if (0.1f < bestScore) { best = f; bestScore = 0.1f; hit = q; }
                continue;
            }
            // (2) the player is close to the water
            Vector3 flat = new Vector3(head.x, b.max.y, head.z);
            float d = Vector3.Distance(flat, b.ClosestPoint(flat));
            if (d <= 3.5f)
            {
                Vector3 q = new Vector3(Mathf.Clamp(head.x, b.min.x, b.max.x), b.max.y, Mathf.Clamp(head.z, b.min.z, b.max.z));
                float score = 50f + d;
                if (score < bestScore) { best = f; bestScore = score; hit = q; }
            }
        }
        return best;
    }

    public void Freeze(Vector3 hitPoint)
    {
        if (IsFrozen) return;
        IsFrozen = true;
        Bounds b = WaterBounds;
        // iceTopY is LOCAL (0 = the floor of the corridor, where this object stands). The room stands 100 m below the world's zero, so a world value of 0 put the ice
        // 100 m up in the air, invisible (this was the real reason the water seemed to turn into the stone basin).
        float top = float.IsNaN(iceTopY) ? b.max.y + 0.02f : transform.position.y + iceTopY;
        top = Mathf.Max(top, transform.position.y + 0.005f);
        m_Full = new Vector3(b.size.x, iceThickness, b.size.z);
        m_Center = new Vector3(b.center.x, top - iceThickness * 0.5f, b.center.z);
        m_Hit = new Vector3(Mathf.Clamp(hitPoint.x, b.min.x, b.max.x), m_Center.y, Mathf.Clamp(hitPoint.z, b.min.z, b.max.z));
        // 1) the solid part (what the player stands on): a cube with a collider only, switched on when the ice has spread everywhere
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = "Ice";
        g.transform.SetParent(transform, true);
        m_Ice = g.transform;
        Destroy(g.GetComponent<MeshRenderer>());
        Destroy(g.GetComponent<MeshFilter>());
        g.GetComponent<Collider>().enabled = false;
        m_Ice.position = m_Center;
        m_Ice.localScale = m_Full;
        // 2) what the player SEES: a flat sheet on top, a round wave of ice that spreads from the spot that was hit
        var waveShader = Shader.Find("SnakeRoom/IceReveal");
        m_SurfaceMat = new Material(waveShader != null ? waveShader : Shader.Find("SnakeRoom/Baked"));
        m_SurfaceMat.name = "IceWave";
        if (m_SurfaceMat.HasProperty("_BaseMap"))
        {
            m_SurfaceMat.SetTexture("_BaseMap", IceTexture());
            m_SurfaceMat.SetTextureScale("_BaseMap", new Vector2(Mathf.Max(1f, m_Full.x / 1.8f), Mathf.Max(1f, m_Full.z / 1.8f)));
        }
        m_SurfaceMat.SetVector("_Center", new Vector4(m_Hit.x, top, m_Hit.z, 0f));
        m_SurfaceMat.SetFloat("_Radius", 0f);
        m_SurfaceMat.SetFloat("_Soft", 0.55f);
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "IceSurface";
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(transform, true);
        q.transform.position = new Vector3(m_Center.x, top + 0.004f, m_Center.z);
        q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        q.transform.localScale = new Vector3(m_Full.x, m_Full.z, 1f);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m_SurfaceMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        m_Surface = q.transform;
        // how far the wave must go to cover every corner
        m_MaxRadius = 0f;
        foreach (var cx in new[] { b.min.x, b.max.x })
            foreach (var cz in new[] { b.min.z, b.max.z })
                m_MaxRadius = Mathf.Max(m_MaxRadius, Vector2.Distance(new Vector2(m_Hit.x, m_Hit.z), new Vector2(cx, cz)));
        m_MaxRadius += 1.2f;
        Debug.Log("[SnakeRoom 17] Ice wave: shader '" + m_SurfaceMat.shader.name + "', top y " + top.ToString("0.000") + ", size " + m_Full.ToString("0.00") + ", max radius " + m_MaxRadius.ToString("0.0"));
        m_T = 0f;
        if (Wand.Instance != null)
        {
            Wand.Instance.Sparkle(new Color(0.6f, 0.88f, 1f), 36);
            Wand.Instance.Haptic(0.5f, 0.2f);
        }
        AudioSource.PlayClipAtPoint(SnakeRoomSynth.GlaciusChime(), m_Hit + Vector3.up * 0.3f, 0.9f);
    }

    Material m_SurfaceMat;
    Transform m_Surface;
    float m_MaxRadius;

    void Grow()
    {
        m_T += Time.deltaTime / Mathf.Max(0.2f, growSeconds);
        float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_T));
        if (m_SurfaceMat != null)
            m_SurfaceMat.SetFloat("_Radius", s * m_MaxRadius);
        if (m_T >= 1f)
        {
            m_T = -1f;
            m_Ice.GetComponent<Collider>().enabled = true;
            if (water != null) water.enabled = false;
            if (barrier != null) barrier.enabled = false;
            AddSheen();
            if (m_TaskShown && GameHUD.Instance != null)
                GameHUD.Instance.CompleteObjective(TaskId);
            Frozen?.Invoke();
            Debug.Log("[SnakeRoom 17] The water froze: an ice bridge.");
        }
    }

    // ---------------------------------------------------------------- the look of the ice (all made in code, nothing to download)

    static Texture2D s_IceTex;
    static Material s_IceMat, s_SheenMat;
    Material m_SheenInstance;

    static Texture2D IceTexture()
    {
        if (s_IceTex != null) return s_IceTex;
        var file = Resources.Load<Texture2D>("IceTexture");        // Assets/SnakeRoom/Resources/IceTexture.png (made by us with code, tileable, no licence)
        if (file != null)
        {
            file.wrapMode = TextureWrapMode.Repeat;
            s_IceTex = file;
            return s_IceTex;
        }
        Debug.LogWarning("[SnakeRoom 17] Resources/IceTexture.png was not found: a simpler ice picture is made in code.");
        const int N = 128;
        var px = new Color32[N * N];
        float ox = 13.7f, oy = 41.3f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float n1 = Mathf.PerlinNoise(ox + u * 4f, oy + v * 4f);
                float n2 = Mathf.PerlinNoise(ox + u * 11f, oy + v * 11f);
                float cloud = n1 * 0.65f + n2 * 0.35f;                                       // soft clouds inside the ice
                float vein = 1f - Mathf.SmoothStep(0f, 0.045f, Mathf.Abs(Mathf.PerlinNoise(ox + u * 5.5f, oy + 9f + v * 5.5f) - 0.5f));     // white veins
                float crack = 1f - Mathf.SmoothStep(0f, 0.018f, Mathf.Abs(Mathf.PerlinNoise(ox + 30f + u * 9f, oy + v * 9f) - 0.5f));        // thin cracks
                Color deep = new Color(0.18f, 0.46f, 0.80f), pale = new Color(0.55f, 0.82f, 0.97f);        // not too bright: bright unlit surfaces burn out to white (bloom)
                Color c = Color.Lerp(deep, pale, Mathf.SmoothStep(0.25f, 0.8f, cloud));
                c = Color.Lerp(c, new Color(0.85f, 0.95f, 1f), Mathf.Clamp01(vein * 0.6f + crack * 0.8f));
                px[y * N + x] = c;
            }
        s_IceTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "IceCode", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        s_IceTex.SetPixels32(px);
        s_IceTex.Apply(true);
        return s_IceTex;
    }

    static Material IceMaterial()
    {
        if (s_IceMat != null) return s_IceMat;
        var sh = Shader.Find("SnakeRoom/Baked");                              // our own: kept in the build (see SnakeRoomBuildPrep)
        if (sh == null || !sh.isSupported) sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        s_IceMat = new Material(sh) { name = "IceCode" };
        Color tint = new Color(1f, 1f, 1f, 1f);                       // light blue-turquoise; the picture (veins) is multiplied with it
        // URP shaders use _BaseMap/_BaseColor, old ones _MainTex/_Color: set whichever the shader really has
        if (s_IceMat.HasProperty("_BaseMap")) { s_IceMat.SetTexture("_BaseMap", IceTexture());  }
        if (s_IceMat.HasProperty("_MainTex")) s_IceMat.SetTexture("_MainTex", IceTexture());
        if (s_IceMat.HasProperty("_BaseColor")) s_IceMat.SetColor("_BaseColor", tint);
        if (s_IceMat.HasProperty("_Color")) s_IceMat.SetColor("_Color", tint);
        if (s_IceMat.HasProperty("_Surface")) s_IceMat.SetFloat("_Surface", 0f);            // opaque
        if (s_IceMat.HasProperty("_Ambient")) s_IceMat.SetFloat("_Ambient", 0.9f);
        if (s_IceMat.HasProperty("_Diffuse")) s_IceMat.SetFloat("_Diffuse", 0.1f);
        Debug.Log("[SnakeRoom 17] Ice material: shader '" + sh.name + "', has _BaseMap=" + s_IceMat.HasProperty("_BaseMap") + ", _BaseColor=" + s_IceMat.HasProperty("_BaseColor")
            + ", texture set=" + (s_IceMat.HasProperty("_BaseMap") ? (s_IceMat.GetTexture("_BaseMap") != null).ToString() : "n/a"));
        return s_IceMat;
    }

    // a faint moving shine over the finished ice (an additive quad, one cheap draw)
    void AddSheen()
    {
        var sh = Shader.Find("SnakeRoom/BakedAdd");
        if (sh == null || m_Ice == null) return;
        if (s_SheenMat == null)
        {
            s_SheenMat = new Material(sh) { name = "IceSheen" };
            s_SheenMat.SetTexture("_BaseMap", IceTexture());
            s_SheenMat.SetColor("_BaseColor", new Color(0.35f, 0.6f, 0.9f));
            s_SheenMat.SetFloat("_Intensity", 0.12f);
        }
        m_SheenInstance = new Material(s_SheenMat);
        m_SheenInstance.SetTextureScale("_BaseMap", new Vector2(Mathf.Max(1f, m_Full.x / 1.3f), Mathf.Max(1f, m_Full.z / 1.3f)));
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "IceSheen";
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(transform, true);
        q.transform.position = new Vector3(m_Center.x, m_Center.y + m_Full.y * 0.5f + 0.009f, m_Center.z);
        q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        q.transform.localScale = new Vector3(m_Full.x, m_Full.z, 1f);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m_SheenInstance;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }
}
