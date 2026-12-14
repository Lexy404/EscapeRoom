using UnityEngine;

/// <summary>The green flames around the shield. Aguamenti (water) puts them out.</summary>
public class GreenFlames : SpellTarget
{
    [Tooltip("The glowing flames (hidden when they are put out).")]
    public GameObject visuals;
    [Tooltip("The collider that catches the spell (turned off when the flames are out, so spells reach the shield).")]
    public Collider hitCollider;

    public bool Extinguished { get; private set; }

    public override void OnSpell(string spellId)
    {
        if (Extinguished || spellId != "aguamenti")
            return;
        Extinguished = true;
        visuals.SetActive(false);
        hitCollider.enabled = false;
    }

    void Update()
    {
        if (!Extinguished)
        {
            float size = 1f + 0.1f * Mathf.PerlinNoise(Time.time * 5f, 3f);   // flicker
            visuals.transform.localScale = Vector3.one * size;
        }
    }

    public void ResetState()
    {
        Extinguished = false;
        visuals.SetActive(true);
        hitCollider.enabled = true;
    }
}
