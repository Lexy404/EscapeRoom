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
            float size = 0.55f + 0.15f * Mathf.PerlinNoise(Time.time * 6f, 0f);   // flicker
            flame.transform.localScale = Vector3.one * size;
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
