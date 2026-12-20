using UnityEngine;

/// <summary>
/// Room 3's hall, once the last dark spirit has burnt (<see cref="HallSpirits.Cleared"/>): the stone vault melts away
/// from the middle outwards and the night sky opens over the hall (EscapeRoom/EnchantedSky on a surface just under the
/// vault; the summoning circles fade into it). Hidden until <see cref="Reveal"/>.
/// </summary>
public class EnchantedCeiling : MonoBehaviour
{
    [SerializeField] private Renderer sky;
    [SerializeField] private HallSpirits spirits;
    [SerializeField] private float revealSeconds = 7f;
    [Tooltip("After the last spirit burns (s).")]
    [SerializeField] private float delay = 2.5f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip revealClip;
    [SerializeField] private string thought = "התקרה נעלמה... השמיים נפתחו מעליי!";
    [Tooltip("The sky lights the whole hall as it opens (Room3Atmosphere.SkyOpen).")]
    [SerializeField] private Room3Atmosphere atmosphere;
    [Tooltip("The summoning circles under the vault: the sky swallows them as it opens.")]
    [SerializeField] private HallChandelier[] circles;

    static readonly int s_Reveal = Shader.PropertyToID("_Reveal");
    static readonly int s_Center = Shader.PropertyToID("_Center");

    Material m_Sky;
    float m_Reveal, m_Wait = -1f;

    public bool Revealed => m_Reveal > 0f;

    void Awake()
    {
        if (sky != null)
        {
            m_Sky = sky.material;
            m_Sky.SetFloat(s_Reveal, 0f);
            sky.enabled = false;
        }
        if (spirits != null)
            spirits.Cleared += () => m_Wait = delay;
    }

    /// <summary>The vault melts away and the sky opens.</summary>
    public void Reveal()
    {
        if (m_Reveal > 0f || m_Sky == null)
            return;
        m_Reveal = 0.0001f;
        sky.enabled = true;
        m_Sky.SetVector(s_Center, sky.bounds.center);
        if (audioSource != null && revealClip != null)
            audioSource.PlayOneShot(revealClip, 1f);
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(thought))
            GameHUD.Instance.ShowMessage(thought, 5f, GameHUD.MessageStyle.Thought);
    }

    void Update()
    {
        if (m_Wait >= 0f)
        {
            m_Wait -= Time.deltaTime;
            if (m_Wait < 0f)
                Reveal();
        }
        if (m_Reveal <= 0f || m_Reveal >= 1f)
            return;
        m_Reveal = Mathf.Min(1f, m_Reveal + Time.deltaTime / Mathf.Max(0.1f, revealSeconds));
        float k = m_Reveal * m_Reveal * (3f - 2f * m_Reveal);
        m_Sky.SetFloat(s_Reveal, k);
        // The hall brightens with the sky it sees: the sky opens from the middle outwards, little at first and most of
        // it late (a patch by a third of the way, all of it near the end), and the eye reads a dim light growing much
        // faster than it does - so the light follows the opened sky, eased in.
        if (atmosphere != null)
        {
            float seen = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.95f, m_Reveal));
            atmosphere.SkyOpen = m_Reveal >= 1f ? 1f : Mathf.Pow(seen, 1.4f);
        }
        if (circles != null)
            foreach (var c in circles)
                if (c != null)
                    c.SetSky(k);
    }
}
