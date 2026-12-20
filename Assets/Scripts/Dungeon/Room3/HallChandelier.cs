using UnityEngine;

/// <summary>
/// One of the three great summoning circles under the vault of room 3's hall (the crow's, the owl's, the dragon's; the
/// class keeps its old name so the hall's wiring stays). Faint until <see cref="Ignite"/>: then the circle draws itself
/// in round its centre in its beast's colour (EscapeRoom/SummonCircle, _Draw / _Glow), its light floods the hall below
/// (<see cref="Room3LocalLight"/>), and its spirit gathers just beneath it (<see cref="Heart"/>). <see cref="Shake"/>
/// makes it flare and its rings race. When the night sky opens over the hall it swallows the circles
/// (<see cref="SetSky"/>).
/// </summary>
public class HallChandelier : MonoBehaviour
{
    [SerializeField] private Renderer body;
    [SerializeField] private Room3LocalLight pool;
    [Tooltip("Unused since the circles replaced the chandeliers (kept for the wiring).")]
    [SerializeField] private Renderer haze;
    [SerializeField] private Color hazeColor = new Color(0.06f, 0.3f, 0.28f);
    [Tooltip("The heart of the circle, local: where a spirit gathers.")]
    [SerializeField] private Vector3 heart = new Vector3(0f, -1.3f, 0f);
    [SerializeField] private float igniteSeconds = 2.4f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip igniteClip;
    [Tooltip("Slow turn of the whole disc (deg/s).")]
    [SerializeField] private float turn = 1.5f;
    [Tooltip("How fast the rune rings turn against each other (rad/s).")]
    [SerializeField] private float ringSpin = 0.05f;

    static readonly int s_Glow = Shader.PropertyToID("_Glow");
    static readonly int s_Draw = Shader.PropertyToID("_Draw");
    static readonly int s_Fade = Shader.PropertyToID("_Fade");
    static readonly int s_Phase = Shader.PropertyToID("_Phase");

    Material m_Body;
    float m_Draw, m_Flare, m_Sky, m_Phase;
    bool m_Lit;

    public bool IsLit => m_Lit;
    public Vector3 Heart => transform.TransformPoint(heart);

    void Awake()
    {
        if (body != null)
            m_Body = body.material;
        Apply();
    }

    public void Ignite()
    {
        if (m_Lit)
            return;
        m_Lit = true;
        if (audioSource != null && igniteClip != null)
            audioSource.PlayOneShot(igniteClip, 1f);
        Shake(0.5f);
    }

    /// <summary>Dark again at once (the fight starts over).</summary>
    public void Extinguish()
    {
        m_Lit = false;
        m_Draw = 0f;
        m_Flare = 0f;
        Apply();
    }

    /// <summary>A flare: the circle blazes up and its rings race, then settle (0..1).</summary>
    public void Shake(float amount)
    {
        m_Flare = Mathf.Max(m_Flare, amount);
    }

    /// <summary>How far the night sky has opened (0..1): it swallows the circle and its light.</summary>
    public void SetSky(float k)
    {
        m_Sky = Mathf.Clamp01(k);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        m_Draw = Mathf.MoveTowards(m_Draw, m_Lit ? 1f : 0f, dt / Mathf.Max(0.1f, igniteSeconds));
        m_Flare = Mathf.MoveTowards(m_Flare, 0f, dt * 0.6f);
        float race = 1f + 6f * m_Flare;
        m_Phase += ringSpin * race * dt;
        if (m_Phase > 628.31853f) // 100 full turns: the rings land where they were
            m_Phase -= 628.31853f;
        if (body != null && turn != 0f)
            body.transform.Rotate(transform.up, turn * race * dt, Space.World);
        Apply();
    }

    void Apply()
    {
        float drawn = Mathf.SmoothStep(0f, 1f, m_Draw);
        float breathe = 0.9f + 0.1f * Mathf.Sin(Time.time * 1.3f + transform.position.z);
        float fade = 1f - m_Sky;
        if (body != null)
            body.enabled = (m_Lit || m_Draw > 0f) && fade > 0.001f; // not there at all before the player steps in
        if (m_Body != null)
        {
            m_Body.SetFloat(s_Draw, drawn);
            m_Body.SetFloat(s_Glow, (m_Lit || m_Draw > 0f ? 1f : 0f) * (breathe + 1.6f * m_Flare));
            m_Body.SetFloat(s_Fade, fade);
            m_Body.SetFloat(s_Phase, m_Phase);
        }
        if (pool != null)
            pool.Target = m_Lit ? Mathf.Lerp(0.15f, 1f, drawn) * fade : 0f;
    }
}
