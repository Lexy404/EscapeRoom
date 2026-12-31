using UnityEngine;

/// <summary>Something that reacts to Glacius (the jet of frost freezes it).</summary>
public interface IGlaciusTarget
{
    void OnGlacius(Vector3 point, Vector3 direction);
}

/// <summary>
/// Glacius: a jet of biting frost from the wand tip (as Aguamenti's water, but white-blue and misty). Where it lands
/// ice crystals burst off the surface and a rime of glinting frost stays on it for a few seconds; what it hits is told
/// (<see cref="IGlaciusTarget"/>). The spider queen's book; meant for room 4 (the basilisk).
/// A child of PlayerWand after Aguamenti; id "glacius".
/// </summary>
public class GlaciusSpell : ElementalJetSpell
{
    [Tooltip("The cast's sound (a recording). Empty = Aguamenti's water sound until one is chosen.")]
    [SerializeField] private AudioClip castSound;
    [SerializeField] private Color frostColor = new Color(0.78f, 0.93f, 1f);
    [Tooltip("How long the rime stays where the jet landed (s).")]
    [SerializeField] private float rimeSeconds = 5f;

    static ParticleSystem s_Frost, s_Rime;

    void Reset()
    {
        jetColor = new Color(0.72f, 0.92f, 1f);
        flashIntensity = 0.35f;
        range = 6f;
    }

    protected override AudioClip CastSound() => castSound != null ? castSound : ProphecySounds.Water();

    protected override void OnHit(RaycastHit hit, Vector3 direction)
    {
        Frost(hit.point, hit.normal, direction);
        var target = hit.collider.GetComponentInParent<IGlaciusTarget>();
        target?.OnGlacius(hit.point, direction);
    }

    /// <summary>Crystals bursting off the surface, then a patch of rime glinting on it.</summary>
    void Frost(Vector3 point, Vector3 normal, Vector3 direction)
    {
        if (s_Frost == null)
        {
            s_Frost = Wand.CreateSparks("GlaciusFrost", jetMaterial, 600);
            s_Frost.transform.SetParent(null, true);
            var main = s_Frost.main;
            main.gravityModifier = 0.25f;
            s_Rime = Wand.CreateSparks("GlaciusRime", jetMaterial, 900);
            s_Rime.transform.SetParent(null, true);
            var rime = s_Rime.main;
            rime.gravityModifier = 0f;
        }
        var side = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        var up = Vector3.Cross(side, normal);
        // the burst: shards flying off, falling
        for (int i = 0; i < 45; i++)
        {
            var out1 = (normal + Random.insideUnitSphere * 0.9f - direction * 0.2f).normalized;
            s_Frost.Emit(new ParticleSystem.EmitParams
            {
                position = point + normal * 0.02f,
                velocity = out1 * Random.Range(0.6f, 2.4f),
                startSize = Random.Range(0.015f, 0.05f),
                startLifetime = Random.Range(0.4f, 0.9f),
                startColor = Color.Lerp(frostColor, Color.white, Random.value * 0.6f)
            }, 1);
        }
        // the rime: still glints on the surface, thicker in the middle, a few lingering longer
        for (int i = 0; i < 70; i++)
        {
            var d = Random.insideUnitCircle;
            d *= Mathf.Lerp(0.05f, 0.32f, d.magnitude);
            s_Rime.Emit(new ParticleSystem.EmitParams
            {
                position = point + normal * 0.012f + side * d.x + up * d.y,
                velocity = Vector3.zero,
                startSize = Random.Range(0.012f, 0.035f),
                startLifetime = rimeSeconds * Random.Range(0.6f, 1.2f),
                startColor = Color.Lerp(frostColor, Color.white, Random.value * 0.4f) * 0.8f
            }, 1);
        }
    }
}
