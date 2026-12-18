using UnityEngine;

/// <summary>
/// Aguamenti: a jet of water from the wand tip. Puts out braziers and burning things (<see cref="IAguamentiTarget"/>).
/// The reward of room 3 (the book in the alcove); used for real from room 4 on.
/// Add it as a child of PlayerWand after Incendio (menu slot 4); id "aguamenti".
/// </summary>
public class AguamentiSpell : ElementalJetSpell
{
    [Tooltip("Optional: a recorded splash; empty = generated.")]
    [SerializeField] private AudioClip castSound;

    void Reset()
    {
        jetColor = new Color(0.35f, 0.7f, 1f);
        flashIntensity = 0.4f;
        range = 6f;
    }

    protected override AudioClip CastSound() => castSound != null ? castSound : ProphecySounds.Water();

    protected override void OnHit(RaycastHit hit, Vector3 direction)
    {
        var target = hit.collider.GetComponentInParent<IAguamentiTarget>();
        target?.OnAguamenti(hit.point, direction);
    }
}
