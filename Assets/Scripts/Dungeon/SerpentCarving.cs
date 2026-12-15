using UnityEngine;

/// <summary>
/// One serpent carved on a door: glowing eyes, a lower jaw that opens, and a forked tongue that flicks out.
/// <see cref="SerpentDoor"/> drives one or more of these together.
/// </summary>
public class SerpentCarving : MonoBehaviour
{
    [Tooltip("Hinge of the lower jaw (rotates about its local X).")]
    [SerializeField] private Transform jaw;
    [SerializeField] private float jawOpenAngle = -38f;
    [SerializeField] private Renderer[] eyes;
    [Tooltip("Tongue root (points along local -Z out of the mouth, rotates about local X); hidden when not in use.")]
    [SerializeField] private Transform tongue;
    [Tooltip("Forked tip of the tongue, a child of the root: follows the root's wave a little later.")]
    [SerializeField] private Transform tongueTip;
    [Tooltip("Shifts this serpent's tongue rhythm, so a pair does not move in perfect lockstep.")]
    [SerializeField] private float tonguePhase;

    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");
    static readonly Color s_EyesDark = new Color(0.01f, 0.02f, 0.01f);

    MaterialPropertyBlock m_Block;
    Quaternion m_JawClosed;
    Quaternion m_TipRest;
    Vector3 m_TongueScale = Vector3.one;
    bool m_Ready;

    void Awake() => Init();

    void Init()
    {
        if (m_Ready)
            return;
        m_Ready = true;
        m_Block = new MaterialPropertyBlock();
        if (jaw != null)
            m_JawClosed = jaw.localRotation;
        if (tongueTip != null)
            m_TipRest = tongueTip.localRotation;
        if (tongue != null)
        {
            m_TongueScale = tongue.localScale;
            tongue.gameObject.SetActive(false);
        }
        SetEyes(0f, Color.black);
    }

    /// <summary>Eye glow: k = 0 dark .. 1 full colour.</summary>
    public void SetEyes(float k, Color color)
    {
        Init();
        if (eyes == null)
            return;
        foreach (var r in eyes)
        {
            if (r == null)
                continue;
            r.GetPropertyBlock(m_Block);
            m_Block.SetColor(s_SelfLight, Color.Lerp(s_EyesDark, color, k));
            r.SetPropertyBlock(m_Block);
        }
    }

    /// <summary>Jaw: k = 0 shut .. 1 wide open.</summary>
    public void SetJaw(float k)
    {
        Init();
        if (jaw != null)
            jaw.localRotation = m_JawClosed * Quaternion.Euler(jawOpenAngle * k, 0f, 0f);
    }

    // A real snake's flick: the tongue shoots out, waves up and down a few times quickly (tasting the air), slips
    // back in, and does it again. The tip lags behind the root, so the tongue bends like something soft.
    public void AnimateTongue(float t, float duration)
    {
        Init();
        if (tongue == null)
            return;
        tongue.gameObject.SetActive(true);
        const float flickLength = 0.7f;
        const float flickGap = 0.15f;
        const float cycle = flickLength + flickGap;
        float local = (t + tonguePhase) % cycle;
        bool lastFlick = t + cycle > duration;
        float outK = local < flickLength && !lastFlick && t > tonguePhase * 0.5f
            ? Mathf.Clamp01(local / 0.08f) * Mathf.Clamp01((flickLength - local) / 0.08f)
            : 0f;
        float wave = Mathf.Sin(local * Mathf.PI * 2f * 7f);
        float waveLate = Mathf.Sin((local - 0.035f) * Mathf.PI * 2f * 7f);
        tongue.localScale = Vector3.Scale(m_TongueScale, new Vector3(1f, 1f, Mathf.Max(0.001f, outK)));
        tongue.localRotation = Quaternion.Euler(-6f + wave * 16f * outK, Mathf.Sin(t * 3.1f) * 6f, 0f);
        if (tongueTip != null)
            tongueTip.localRotation = m_TipRest * Quaternion.Euler(waveLate * 28f * outK, 0f, 0f);
    }

    public void HideTongue()
    {
        Init();
        if (tongue == null)
            return;
        tongue.localScale = Vector3.Scale(m_TongueScale, new Vector3(1f, 1f, 0.001f));
        tongue.gameObject.SetActive(false);
    }
}
