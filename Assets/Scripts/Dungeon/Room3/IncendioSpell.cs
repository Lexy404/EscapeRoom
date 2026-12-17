using UnityEngine;

/// <summary>
/// Incendio: a jet of fire from the wand tip. It lights braziers, burns cobwebs and anything else with an
/// <see cref="IIncendioTarget"/>. Its flash does not reveal hidden ink: only Lumos does.
/// Add it as a child of PlayerWand after Leviosa (menu slot 3); id "incendio".
/// </summary>
public class IncendioSpell : ElementalJetSpell
{
    [Tooltip("Optional: a recorded whoosh; empty = generated.")]
    [SerializeField] private AudioClip castSound;

    void Reset()
    {
        jetColor = new Color(1f, 0.5f, 0.12f);
        flashIntensity = 1.2f;
    }

    protected override AudioClip CastSound() => castSound != null ? castSound : ProphecySounds.FireWhoosh();

    protected override void OnHit(RaycastHit hit, Vector3 direction)
    {
        var target = hit.collider.GetComponentInParent<IIncendioTarget>();
        target?.OnIncendio(hit.point, direction);
    }
}
