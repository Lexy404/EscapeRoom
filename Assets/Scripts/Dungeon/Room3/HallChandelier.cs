using UnityEngine;

/// <summary>
/// One of the three great chandeliers of room 3's hall. Dark until <see cref="Ignite"/>: then a cold sea-green fire
/// runs through its crystals from the middle out (EscapeRoom/HallChandelier, _Glow), its light reaches the hall
/// (<see cref="Room3LocalLight"/>) and a faint haze glows round it. The object itself hangs at the ceiling mount, so
/// <see cref="Shake"/> swings the whole thing like a pendulum (when a spirit tears itself out of it).
/// </summary>
public class HallChandelier : MonoBehaviour
{
    [SerializeField] private Renderer body;
    [SerializeField] private Room3LocalLight pool;
    [Tooltip("A soft additive glow round the crystals (EscapeRoom/Glow), optional.")]
    [SerializeField] private Renderer haze;
    [SerializeField] private Color hazeColor = new Color(0.06f, 0.3f, 0.28f);
    [Tooltip("The heart of the chandelier, local: where a spirit gathers.")]
    [SerializeField] private Vector3 heart = new Vector3(0f, -4.3f, 0f);
    [SerializeField] private float igniteSeconds = 1.8f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip igniteClip;

    static readonly int s_Glow = Shader.PropertyToID("_Glow");
    static readonly int s_Color = Shader.PropertyToID("_Color");

    Material m_Body, m_Haze;
    float m_Glow, m_Shake, m_ShakeTime;
    bool m_Lit;
    Quaternion m_Rest;

    public bool IsLit => m_Lit;
    public Vector3 Heart => transform.TransformPoint(heart);

    void Awake()
    {
        m_Rest = transform.localRotation;
        if (body != null)
            m_Body = body.material;
        if (haze != null)
        {
            m_Haze = haze.material;
            m_Haze.SetColor(s_Color, Color.black);
        }
        Apply();
    }

    public void Ignite()
    {
        if (m_Lit)
            return;
        m_Lit = true;
        if (pool != null)
            pool.Target = 1f;
        if (audioSource != null && igniteClip != null)
            audioSource.PlayOneShot(igniteClip, 1f);
        Shake(0.6f);
    }

    /// <summary>Dark again at once (the fight starts over).</summary>
    public void Extinguish()
    {
        m_Lit = false;
        m_Glow = 0f;
        m_Shake = 0f;
        transform.localRotation = m_Rest;
        if (pool != null)
            pool.Target = 0f;
        Apply();
    }

    /// <summary>A jolt: the chandelier swings on its chains and settles (0..1).</summary>
    public void Shake(float amount)
    {
        m_Shake = Mathf.Max(m_Shake, amount);
        m_ShakeTime = 0f;
    }

    void Update()
    {
        float target = m_Lit ? 1f : 0f;
        if (m_Glow != target)
        {
            m_Glow = Mathf.MoveTowards(m_Glow, target, Time.deltaTime / igniteSeconds);
            Apply();
        }
        else if (m_Haze != null && m_Lit)
            m_Haze.SetColor(s_Color, hazeColor * (0.9f + 0.1f * Mathf.Sin(Time.time * 1.7f)));
        if (m_Shake > 0.001f)
        {
            m_ShakeTime += Time.deltaTime;
            m_Shake = Mathf.MoveTowards(m_Shake, 0f, Time.deltaTime * 0.25f);
            float a = m_Shake * 2.2f * Mathf.Sin(m_ShakeTime * 2.4f);
            float b = m_Shake * 1.6f * Mathf.Sin(m_ShakeTime * 1.9f + 1.3f);
            transform.localRotation = m_Rest * Quaternion.Euler(a, 0f, b);
        }
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (haze != null && m_Glow > 0f && cam != null)
            haze.transform.rotation = cam.transform.rotation;
    }

    void Apply()
    {
        float k = Mathf.SmoothStep(0f, 1f, m_Glow);
        if (m_Body != null)
            m_Body.SetFloat(s_Glow, k);
        if (m_Haze != null)
            m_Haze.SetColor(s_Color, hazeColor * k);
    }
}
