using System.Collections.Generic;
using UnityEngine;

/// <summary>The symbols of the room 1 puzzle (same order as in the glyph atlas T_RuneGlyphs).</summary>
public enum RuneGlyph { Eye = 0, Serpent = 1, Lightning = 2, Moon = 3 }

/// <summary>
/// A crystal that lights up when the player holds the Lumos beam on it. While the beam is on it, it slowly
/// brightens (so the player sees something is happening); after <see cref="secondsToLight"/> it flares up, chimes
/// and raises <see cref="Lit"/>. Of several crystals in the beam only the most brightly lit one charges, so
/// neighbours are not lit by accident. A lock (e.g. <see cref="CrystalSequenceLock"/>) decides what lighting means.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class LightCrystal : MonoBehaviour
{
    [SerializeField] private RuneGlyph glyph;
    [Tooltip("The crystal's renderer (glows through _SelfLight).")]
    [SerializeField] private Renderer crystalRenderer;
    [Tooltip("The plaque's symbol (EscapeRoom/CarvedGlyph, glows through _Glow).")]
    [SerializeField] private Renderer glyphRenderer;

    [Header("Beam")]
    [Range(0f, 1f)]
    [SerializeField] private float threshold = 0.5f;
    [SerializeField] private float secondsToLight = 1.2f;
    [SerializeField] private float maxDistance = 6f;
    [Tooltip("The light has to come from within this angle of the plaque's front: a crystal in the cauldron must not be lit through its side.")]
    [Range(10f, 90f)]
    [SerializeField] private float openAngle = 90f;
    [Tooltip("Optional: the furniture it is hidden behind; the beam does not go through it.")]
    [SerializeField] private Collider hiddenBehind;

    [Header("Look")]
    [SerializeField] private Color darkGlow = new Color(0.01f, 0.025f, 0.015f);
    [SerializeField] private Color chargeGlow = new Color(0.12f, 0.35f, 0.2f);
    [SerializeField] private Color litGlow = new Color(0.45f, 1.1f, 0.65f);
    [SerializeField] private Color glyphLitGlow = new Color(0.25f, 0.7f, 0.4f);

    static readonly List<LightCrystal> s_All = new List<LightCrystal>();
    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");
    static readonly int s_Glow = Shader.PropertyToID("_Glow");
    static readonly int s_GlyphIndex = Shader.PropertyToID("_GlyphIndex");

    AudioSource m_Audio;
    AudioClip m_Chime;
    MaterialPropertyBlock m_Block;
    float m_Charge;   // seconds of beam so far
    float m_Light;    // 0 dark .. 1 lit, shown (eased)
    float m_Flash;    // extra brightness right after lighting
    float m_Beam;     // this frame's beam strength

    public RuneGlyph Glyph => glyph;
    public bool IsLit { get; private set; }
    /// <summary>When locked the crystal ignores the beam (after the puzzle is solved, or while it resets).</summary>
    public bool Locked { get; set; }

    /// <summary>Raised when the beam has lit this crystal.</summary>
    public event System.Action<LightCrystal> Lit;

    /// <summary>The point the beam has to hit (the middle of the crystal).</summary>
    public Vector3 Target => crystalRenderer != null ? crystalRenderer.bounds.center : transform.position;

    void Awake()
    {
        m_Audio = GetComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 1f;
        m_Audio.maxDistance = 15f;
        m_Chime = DungeonSounds.CrystalChime((int)glyph);
        m_Block = new MaterialPropertyBlock();
        Apply();
    }

    void OnEnable() => s_All.Add(this);
    void OnDisable() => s_All.Remove(this);

    void OnValidate()
    {
        // Show the right symbol in the editor too.
        if (glyphRenderer == null)
            return;
        if (m_Block == null)
            m_Block = new MaterialPropertyBlock();
        Apply();
    }

    void Update()
    {
        m_Beam = Locked || IsLit ? 0f : BeamOnMe();
        if (!Locked && !IsLit)
        {
            bool charging = m_Beam >= threshold && IAmBrightest();
            m_Charge = charging ? m_Charge + Time.deltaTime : Mathf.Max(0f, m_Charge - Time.deltaTime * 1.5f);
            if (m_Charge >= secondsToLight)
                Light();
        }
        float target = IsLit ? 1f : Mathf.Clamp01(m_Charge / secondsToLight) * 0.45f;
        m_Light = Mathf.MoveTowards(m_Light, target, Time.deltaTime * (IsLit ? 4f : 2f));
        m_Flash = Mathf.MoveTowards(m_Flash, 0f, Time.deltaTime * 1.5f);
        Apply();
    }

    float BeamOnMe()
    {
        if (!WandLighting.IsOn)
            return 0f;
        var p = Target;
        if ((WandLighting.Position - p).sqrMagnitude > maxDistance * maxDistance)
            return 0f;
        if (Vector3.Angle(WandLighting.Position - p, -transform.forward) > openAngle)
            return 0f;
        if (hiddenBehind != null && hiddenBehind.Raycast(new Ray(WandLighting.Position, p - WandLighting.Position), out _, Vector3.Distance(p, WandLighting.Position)))
            return 0f;
        return WandLighting.BeamIllumination(p);
    }

    bool IAmBrightest()
    {
        foreach (var other in s_All)
            if (other != this && !other.Locked && !other.IsLit && other.m_Beam > m_Beam)
                return false;
        return true;
    }

    /// <summary>Lights the crystal now (as if the beam had done it).</summary>
    public void Light()
    {
        if (IsLit)
            return;
        IsLit = true;
        m_Charge = 0f;
        m_Flash = 1f;
        if (m_Chime != null)
            m_Audio.PlayOneShot(m_Chime, 0.8f);
        Lit?.Invoke(this);
    }

    /// <summary>Puts the crystal out (it fades).</summary>
    public void Extinguish()
    {
        IsLit = false;
        m_Charge = 0f;
    }

    void Apply()
    {
        float pulse = IsLit ? 0.9f + 0.1f * Mathf.Sin(Time.time * 2.2f + (int)glyph) : 1f;
        float k = m_Light;
        Color glow = k <= 0.45f
            ? Color.Lerp(darkGlow, chargeGlow, k / 0.45f)
            : Color.Lerp(chargeGlow, litGlow, (k - 0.45f) / 0.55f);
        glow = glow * pulse + litGlow * (m_Flash * 0.8f);
        if (crystalRenderer != null)
        {
            crystalRenderer.GetPropertyBlock(m_Block);
            m_Block.SetColor(s_SelfLight, glow);
            crystalRenderer.SetPropertyBlock(m_Block);
        }
        if (glyphRenderer != null)
        {
            glyphRenderer.GetPropertyBlock(m_Block);
            m_Block.SetFloat(s_GlyphIndex, (int)glyph);
            m_Block.SetColor(s_Glow, glyphLitGlow * k * pulse);
            glyphRenderer.SetPropertyBlock(m_Block);
        }
    }
}
