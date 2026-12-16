using UnityEngine;

/// <summary>The fire bowl. Incendio lights it for a while; the basilisk's eyes are drawn to the flame.</summary>
public class FireBowl : SpellTarget
{
    public GameObject flame;
    [Tooltip("The point the basilisk looks at when the fire burns.")]
    public Transform lookPoint;
    [Tooltip("How long the fire burns after Incendio (seconds). Casting again starts the time over.")]
    public float burnSeconds = 60f;

    float m_TimeLeft;
    Vector3 m_FlameBase = Vector3.one;     // the flame's own size in the scene (a replaced flame model keeps its size)
    bool m_FlameBaseSet;

    public bool IsLit => m_TimeLeft > 0f;

    /// <summary>Where the spell aims at: the flame (not the middle of the stone base, which is lower and made the aim too strict).</summary>
    public Vector3 AimPoint => lookPoint != null ? lookPoint.position : transform.position + Vector3.up * 1.2f;

    /// <summary>Was the fire lit at least once in this attempt? (The green flames can only be put out after that.)</summary>
    public bool WasLit { get; private set; }

    public override void OnSpell(string spellId)
    {
        if (spellId == "incendio")
        {
            m_TimeLeft = burnSeconds;   // casting again renews the time
            WasLit = true;
        }
    }

    void Update()
    {
        if (m_TimeLeft > 0f)
        {
            m_TimeLeft -= Time.deltaTime;
            if (!flame.activeSelf)
                flame.SetActive(true);
            if (!m_FlameBaseSet)
            {
                m_FlameBase = flame.transform.localScale;
                m_FlameBaseSet = true;
            }
            float flicker = (0.55f + 0.15f * Mathf.PerlinNoise(Time.time * 6f, 0f)) / 0.6f;   // 0.92 .. 1.17 of its own size
            flame.transform.localScale = m_FlameBase * flicker;
        }
        else if (flame.activeSelf)
        {
            flame.SetActive(false);
        }
    }

    public void ResetState()
    {
        m_TimeLeft = 0f;
        WasLit = false;
        flame.SetActive(false);
    }
}
