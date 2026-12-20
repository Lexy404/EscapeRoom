using UnityEngine;

/// <summary>
/// One of the three stone pillars of room 3's hall, each under the chandelier its spirit was born in, with an iron
/// bowl on top. The bowl is empty and cold: Incendio finds nothing to burn (<see cref="FoundEmpty"/>). Once the
/// spirit's own ash has been carried into it with Leviosa (<see cref="SpiritAsh"/>, <see cref="TakeAsh"/>), Incendio
/// lights it in the spirit's colour (<see cref="flameColor"/>) and the spirit's words circle the flame
/// (<see cref="FlameWords"/>). Aguamenti or a wrong set of orbs at the door puts it out; the ash stays.
/// While it burns, the fire shines through a prophecy orb sitting in its <see cref="OrbSocket"/> and a beam goes on
/// from the orb. The fire is layered particles (flame core, flames, embers), the bowl's glow and a local light
/// (<see cref="Room3LocalLight"/>), all tinted with the flame colour.
/// </summary>
public class Brazier : MonoBehaviour, IIncendioTarget, IAguamentiTarget
{
    [SerializeField] private Transform firePoint;
    [SerializeField] private ParticleSystem[] fireFx;
    [SerializeField] private OrbSocket[] sockets;
    [SerializeField] private AudioSource fireLoop;
    [Tooltip("Optional: a recorded fire loop; empty = generated.")]
    [SerializeField] private AudioClip fireSound;
    [Tooltip("The bowl glows while it burns (_SelfLight).")]
    [SerializeField] private Renderer bowl;
    [SerializeField] private bool startLit;
    [Tooltip("The fire's light on the room around it (fades in when lit, out when put out).")]
    [SerializeField] private Room3LocalLight fireLight;

    [Header("The spirit's fire")]
    [Tooltip("The fire's colour once its spirit's ash burns in it (alpha 0 = the plain orange fire).")]
    [SerializeField] private Color flameColor = new Color(0f, 0f, 0f, 0f);
    [Tooltip("The ash bed in the bowl: shown once the ash has been poured in.")]
    [SerializeField] private GameObject ashBed;
    [Tooltip("Crystals of the spirit's colour set into the pillar: nearly dark until their spirit burns (Awaken), then they flare up and keep glowing; brightest while the bowl burns.")]
    [SerializeField] private Renderer gems;
    [Tooltip("Played when the crystals flare up (their spirit has just burnt).")]
    [SerializeField] private AudioClip awakenClip;
    [SerializeField] private FlameWords words;
    [Tooltip("Without ash Incendio only sputters: this many seconds of smoke and a hiss.")]
    [SerializeField] private ParticleSystem sputterFx;
    [Tooltip("A colourless flame (the plain fire's texture is orange): the tinted fire uses it.")]
    [SerializeField] private Texture2D whiteFlame;
    [SerializeField] private AudioClip igniteClip;
    [SerializeField] private AudioClip ashClip;
    [SerializeField] private AudioClip sputterClip;

    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");
    static readonly int s_Color = Shader.PropertyToID("_Color");
    static readonly System.Collections.Generic.List<Brazier> s_All = new System.Collections.Generic.List<Brazier>();

    Material m_BowlMaterial, m_Gems;
    Color m_BowlBase, m_GemBase;
    AudioSource m_Sfx;
    float m_Heat, m_Wake, m_Flash;

    public static System.Collections.Generic.IReadOnlyList<Brazier> All => s_All;
    public bool IsLit { get; private set; }
    public bool HasAsh { get; private set; }
    /// <summary>Its spirit has burnt: the crystals glow.</summary>
    public bool IsAwake { get; private set; }
    public Color FlameColor => flameColor.a > 0f ? flameColor : new Color(1f, 0.55f, 0.2f);
    public Vector3 FirePosition => firePoint != null ? firePoint.position : transform.position + Vector3.up * 1.1f;
    public OrbSocket[] Sockets => sockets;
    public FlameWords Words => words;
    public event System.Action<Brazier> LitChanged;
    /// <summary>Incendio on the empty bowl.</summary>
    public event System.Action<Brazier> FoundEmpty;

    void Awake()
    {
        if (bowl != null)
        {
            m_BowlMaterial = bowl.material;
            m_BowlBase = m_BowlMaterial.HasProperty(s_SelfLight) ? m_BowlMaterial.GetColor(s_SelfLight) : Color.black;
        }
        if (gems != null)
        {
            m_Gems = gems.material;
            m_GemBase = m_Gems.HasProperty(s_Color) ? m_Gems.GetColor(s_Color) : Color.white;
        }
        if (fireLoop != null)
        {
            fireLoop.playOnAwake = false;
            fireLoop.loop = true;
            fireLoop.spatialBlend = 1f;
            fireLoop.rolloffMode = AudioRolloffMode.Linear;
            fireLoop.minDistance = 0.6f;
            fireLoop.maxDistance = 9f;
            fireLoop.volume = 0.45f;
        }
        m_Sfx = gameObject.AddComponent<AudioSource>();
        m_Sfx.playOnAwake = false;
        m_Sfx.spatialBlend = 1f;
        m_Sfx.rolloffMode = AudioRolloffMode.Linear;
        m_Sfx.minDistance = 0.8f;
        m_Sfx.maxDistance = 14f;
        Tint();
        if (ashBed != null)
            ashBed.SetActive(false);
        Apply(false);
    }

    void OnEnable() => s_All.Add(this);

    void OnDisable() => s_All.Remove(this);

    void Start()
    {
        if (startLit)
        {
            HasAsh = true;
            SetLit(true);
        }
    }

    void OnDestroy()
    {
        if (m_BowlMaterial != null)
            Destroy(m_BowlMaterial);
        if (m_Gems != null)
            Destroy(m_Gems);
    }

    /// <summary>The fire takes the spirit's colour (its particle materials; the light's colour is set in the prefab).</summary>
    void Tint()
    {
        if (flameColor.a <= 0f)
            return;
        var c = flameColor;
        if (fireFx != null)
            foreach (var fx in fireFx)
            {
                if (fx == null)
                    continue;
                var r = fx.GetComponent<ParticleSystemRenderer>();
                if (r != null && r.sharedMaterial != null)
                {
                    var m = new Material(r.sharedMaterial);
                    if (whiteFlame != null && m.mainTexture != null && m.mainTexture.name.Contains("Flame"))
                        m.mainTexture = whiteFlame;
                    // The core burns paler (towards white), the flames and the embers in the full colour.
                    bool core = fx.name.Contains("Core");
                    var tint = core ? Color.Lerp(c, Color.white, 0.45f) : c;
                    m.SetColor(s_Color, new Color(tint.r * 2.2f, tint.g * 2.2f, tint.b * 2.2f, 1f));
                    r.sharedMaterial = m;
                }
                var main = fx.main;
                main.startColor = Color.white;
            }
    }

    public void OnIncendio(Vector3 point, Vector3 direction)
    {
        if (IsLit)
            return;
        if (!HasAsh)
        {
            Sputter();
            FoundEmpty?.Invoke(this);
            return;
        }
        SetLit(true);
    }

    public void OnAguamenti(Vector3 point, Vector3 direction) => SetLit(false);

    /// <summary>Its spirit has just burnt (called by its <see cref="SpiritAsh"/> as it settles): the crystals flare up
    /// and keep glowing, and a faint light of the spirit's colour lies on the stone.</summary>
    public void Awaken()
    {
        if (IsAwake)
            return;
        IsAwake = true;
        m_Flash = 1f;
        if (fireLight != null && !IsLit)
            fireLight.Target = 0.35f;
        var clip = awakenClip != null ? awakenClip : igniteClip;
        if (clip != null)
            m_Sfx.PlayOneShot(clip, 0.55f);
    }

    /// <summary>The spirit's ash is poured into the bowl (by <see cref="SpiritAsh"/>).</summary>
    public void TakeAsh()
    {
        if (HasAsh)
            return;
        HasAsh = true;
        if (ashBed != null)
            ashBed.SetActive(true);
        if (ashClip != null)
            m_Sfx.PlayOneShot(ashClip, 0.8f);
    }

    /// <summary>The fight starts over: the bowl is empty and cold again.</summary>
    public void ClearAsh()
    {
        SetLit(false);
        HasAsh = false;
        IsAwake = false;
        m_Flash = 0f;
        if (fireLight != null)
            fireLight.SetOn(false);
        if (ashBed != null)
            ashBed.SetActive(false);
    }

    public void SetLit(bool lit)
    {
        if (lit == IsLit)
            return;
        IsLit = lit;
        Apply(lit);
        if (words != null)
            words.Show(lit, flameColor.a > 0f ? flameColor : FlameColor);
        if (sockets != null)
            foreach (var s in sockets)
                if (s != null)
                    s.Refresh();
        LitChanged?.Invoke(this);
    }

    void Sputter()
    {
        if (sputterFx != null)
            sputterFx.Play(true);
        if (sputterClip != null)
            m_Sfx.PlayOneShot(sputterClip, 0.6f);
    }

    void Apply(bool lit)
    {
        if (fireLight != null)
        {
            fireLight.SetOn(lit);
            if (!lit && IsAwake)
                fireLight.Target = 0.35f;
        }
        if (fireFx != null)
            foreach (var fx in fireFx)
            {
                if (fx == null)
                    continue;
                if (lit)
                    fx.Play(true);
                else
                    fx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        if (fireLoop != null)
        {
            if (lit)
            {
                if (fireLoop.clip == null)
                    fireLoop.clip = fireSound != null ? fireSound : ProphecySounds.FireLoop();
                fireLoop.time = Random.Range(0f, Mathf.Max(0f, fireLoop.clip.length - 0.1f));
                fireLoop.Play();
            }
            else
                fireLoop.Stop();
        }
        if (lit && igniteClip != null)
            m_Sfx.PlayOneShot(igniteClip, 1f);
    }

    void Update()
    {
        m_Heat = Mathf.MoveTowards(m_Heat, IsLit ? 1f : 0f, Time.deltaTime * (IsLit ? 0.8f : 0.4f));
        float flicker = 0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 6f, transform.position.x);
        if (m_BowlMaterial != null)
        {
            var glow = Color.Lerp(new Color(0.55f, 0.18f, 0.03f), FlameColor * 0.5f, 0.6f);
            m_BowlMaterial.SetColor(s_SelfLight, m_BowlBase + glow * (m_Heat * flicker * 0.3f));
        }
        if (m_Gems != null)
        {
            // Nearly dark until the spirit burns; then a flare that settles into a slow breathing glow; brightest
            // (and flickering with the fire) while the bowl burns.
            m_Wake = Mathf.MoveTowards(m_Wake, IsAwake ? 1f : 0f, Time.deltaTime * 2f);
            m_Flash = Mathf.MoveTowards(m_Flash, 0f, Time.deltaTime / 2.5f);
            float breathe = 0.85f + 0.15f * Mathf.Sin(Time.time * 2.1f + transform.position.z);
            float k = 0.12f + m_Wake * 0.9f * breathe + m_Flash * m_Flash * 4f + m_Heat * 0.6f * flicker;
            m_Gems.SetColor(s_Color, m_GemBase * k);
        }
    }
}
