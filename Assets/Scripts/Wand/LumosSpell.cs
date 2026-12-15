using UnityEngine;

/// <summary>
/// Lumos: lights the wand's tip as soon as it is chosen. Cast again (Nox) to put it out. Choosing another spell also
/// puts it out: the wand does one thing at a time.
/// </summary>
public class LumosSpell : Spell
{
    [Tooltip("How far the light reaches (m).")]
    [SerializeField] private float range = 9f;
    [SerializeField] private float intensity = 1.7f;
    [Tooltip("How far the narrow beam along the wand reaches (the glow around the tip keeps its range).")]
    [SerializeField] private float beamReach = 24f;
    [SerializeField] private Color lightColor = new Color(0.86f, 0.92f, 1f);
    [Tooltip("Seconds to brighten / fade.")]
    [SerializeField] private float rampSeconds = 0.4f;
    [Tooltip("Gentle living flicker of the light (fraction of its brightness).")]
    [Range(0f, 0.2f)]
    [SerializeField] private float flicker = 0.05f;
    [SerializeField] private Material glowMaterial;

    bool m_On;
    float m_Level;
    Transform m_Glow;
    MeshRenderer m_Core, m_Halo;
    Material m_CoreMaterial, m_HaloMaterial;
    AudioClip m_LumosClip, m_NoxClip;

    public bool IsLit => m_On;
    /// <summary>It still gives light (also while fading out).</summary>
    public bool IsShining => m_Level > 0f;

    void Start()
    {
        m_LumosClip = SpellSounds.Lumos();
        m_NoxClip = SpellSounds.Nox();
    }

    public override void Cast()
    {
        SetLit(!m_On);
    }

    public override void OnSelected() => SetLit(true);
    public override void OnDeselected() => SetLit(false);

    public void SetLit(bool on, bool withSound = true)
    {
        if (on == m_On)
            return;
        m_On = on;
        if (withSound && Wand != null)
        {
            Wand.PlaySound(on ? m_LumosClip : m_NoxClip, on ? 0.9f : 0.7f);
            if (on)
                Wand.Sparkle(lightColor, 18);
            Wand.Haptic(on ? 0.35f : 0.2f, 0.08f);
        }
    }

    void LateUpdate()
    {
        float target = m_On ? 1f : 0f;
        bool wasShining = m_Level > 0f;
        m_Level = Mathf.MoveTowards(m_Level, target, Time.deltaTime / Mathf.Max(0.01f, rampSeconds));
        var tip = Wand != null ? Wand.Tip : null;
        if (tip == null || m_Level <= 0f)
        {
            if (m_Level <= 0f && wasShining)
                WandLighting.Off();
            if (m_Glow != null && m_Glow.gameObject.activeSelf)
                m_Glow.gameObject.SetActive(false);
            return;
        }

        float t = Time.time;
        float wobble = 1f + flicker * (Mathf.PerlinNoise(t * 3.1f, 0.37f) - 0.5f) * 2f;
        float level = Mathf.SmoothStep(0f, 1f, m_Level);
        WandLighting.Set(tip.position, range * Mathf.Lerp(0.5f, 1f, level), lightColor, intensity * level * wobble);
        WandLighting.SetBeam(tip.forward, beamReach * level);
        UpdateGlow(tip, level, wobble);
    }

    void OnDisable()
    {
        if (m_Level <= 0f)
            return;
        m_Level = 0f;
        WandLighting.Off();
    }

    void UpdateGlow(Transform tip, float level, float wobble)
    {
        if (m_Glow == null)
            BuildGlow(tip);
        if (!m_Glow.gameObject.activeSelf)
            m_Glow.gameObject.SetActive(true);
        var cam = Camera.main;
        if (cam != null)
            m_Glow.rotation = Quaternion.LookRotation(m_Glow.position - cam.transform.position, cam.transform.up);
        m_Core.transform.localScale = Vector3.one * 0.035f * level * wobble;
        m_Halo.transform.localScale = Vector3.one * 0.16f * level * (0.9f + 0.1f * wobble);
        m_CoreMaterial.color = Color.white * level;
        var halo = lightColor * 0.55f;
        halo.a = level;
        m_HaloMaterial.color = halo;
    }

    void BuildGlow(Transform tip)
    {
        m_Glow = new GameObject("LumosGlow").transform;
        m_Glow.SetParent(tip, false);
        var texture = Wand.GlowTexture();
        var template = glowMaterial != null ? glowMaterial : new Material(Shader.Find("EscapeRoom/Glow"));
        m_CoreMaterial = new Material(template) { mainTexture = texture };
        m_HaloMaterial = new Material(template) { mainTexture = texture };
        m_Core = Wand.CreateQuad("Core", m_Glow, m_CoreMaterial);
        m_Halo = Wand.CreateQuad("Halo", m_Glow, m_HaloMaterial);
    }
}
