using UnityEngine;

/// <summary>
/// A faint glow on the wand's tip while this spell is the chosen one, so the player always sees their hand once
/// Lumos is out. Put it next to a <see cref="Spell"/>. It has no beam: crystals, hidden ink and vines ignore it.
/// </summary>
[RequireComponent(typeof(Spell))]
public class TipGlow : MonoBehaviour
{
    [SerializeField] private Color color = new Color(1f, 0.72f, 0.36f);
    [Tooltip("How far it lights (m).")]
    [SerializeField] private float range = 1.5f;
    [SerializeField] private float intensity = 0.7f;
    [SerializeField] private float rampSeconds = 0.35f;
    [SerializeField] private float size = 0.06f;
    [SerializeField] private Material glowMaterial;

    Spell m_Spell;
    LumosSpell m_Lumos;
    float m_Level;
    MeshRenderer m_Glow;

    void Awake() => m_Spell = GetComponent<Spell>();

    void LateUpdate()
    {
        var wand = m_Spell.Wand;
        if (wand == null || wand.Tip == null)
            return;
        if (m_Lumos == null)
            m_Lumos = wand.FindSpell<LumosSpell>();
        // There is only one wand light: Lumos has it until it has faded out.
        if (m_Lumos != null && m_Lumos.IsShining)
        {
            m_Level = 0f;
            ShowGlow(wand.Tip);
            return;
        }
        if (m_Level <= 0f && wand.ActiveSpell != m_Spell)
            return;
        m_Level = Mathf.MoveTowards(m_Level, wand.ActiveSpell == m_Spell ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, rampSeconds));
        if (m_Level > 0f)
        {
            WandLighting.Set(wand.Tip.position, range, color, intensity * m_Level, reveals: false);
            WandLighting.SetBeam(wand.Tip.forward, 0f);
        }
        else
        {
            WandLighting.Off();
        }
        ShowGlow(wand.Tip);
    }

    void OnDisable()
    {
        if (m_Level <= 0f)
            return;
        m_Level = 0f;
        WandLighting.Off();
        if (m_Glow != null)
            m_Glow.enabled = false;
    }

    void ShowGlow(Transform tip)
    {
        if (m_Glow == null)
        {
            if (m_Level <= 0f)
                return;
            m_Glow = Wand.CreateQuad("TipGlow", tip, new Material(glowMaterial) { mainTexture = Wand.GlowTexture(), color = color });
        }
        m_Glow.enabled = m_Level > 0f;
        var cam = Camera.main;
        if (!m_Glow.enabled || cam == null)
            return;
        m_Glow.transform.rotation = Quaternion.LookRotation(m_Glow.transform.position - cam.transform.position, cam.transform.up);
        m_Glow.transform.localScale = Vector3.one * (size * m_Level * (1f + 0.08f * Mathf.Sin(Time.time * 3.3f)));
    }
}
