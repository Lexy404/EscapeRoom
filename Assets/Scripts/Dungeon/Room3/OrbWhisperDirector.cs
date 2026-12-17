using UnityEngine;

/// <summary>
/// Room 3's prophecy orbs up close - silent, text only (no spoken voice). For each of the 8 prophecy orbs it measures
/// the distance from the player's head (the camera) and sets <see cref="ProphecyOrb.Proximity"/>: 0 beyond
/// <see cref="glowRadius"/> (the orb keeps only its subtle baseline glow), rising smoothly (Mathf.InverseLerp) to 1
/// at <see cref="fullAt"/>, and back down to the baseline as the player steps away. The same rule for all 8.
/// The closest orb within <see cref="textRadius"/> shows its Hebrew line in the HUD as a thought; stepping back hides
/// it. There is no "already shown" memory: every approach, also to the same orb again, shows the line again. One soft local light (<see cref="Room3LocalLight"/>) sits inside the closest orb and follows its glow.
/// Bringing an orb close with Leviosa works the same way, since only the distance to the head counts.
/// </summary>
public class OrbWhisperDirector : MonoBehaviour
{
    [SerializeField] private ProphecyOrb[] orbs;
    [SerializeField] private Room3Bounds bounds;
    [Tooltip("Glow starts at this head distance (m); beyond it the orb is fully off.")]
    [SerializeField] private float glowRadius = 1.3f;
    [Tooltip("Full inner glow at this head distance (m).")]
    [SerializeField] private float fullAt = 0.3f;
    [Tooltip("The closest orb within this distance (m) shows its line.")]
    [SerializeField] private float textRadius = 1.2f;
    [Tooltip("The orb whose line is shown keeps it until another is this much closer, or the head leaves by this much (m).")]
    [SerializeField] private float hysteresis = 0.12f;
    [Tooltip("Per second: how fast the glow follows the distance (smooth fade in / out).")]
    [SerializeField] private float glowFollow = 2.5f;
    [Tooltip("Optional soft light inside the glowing orb (warms the shelf around it).")]
    [SerializeField] private Room3LocalLight orbLight;

    ProphecyOrb m_Closest;

    /// <summary>The orb whose line is shown, or null.</summary>
    public ProphecyOrb Closest => m_Closest;
    public float GlowRadius => glowRadius;
    public float TextRadius => textRadius;
    public event System.Action<ProphecyOrb> ListeningTo;

    void Update()
    {
        var cam = Camera.main;
        if (cam == null || orbs == null)
            return;
        var head = cam.transform.position;
        bool inside = bounds == null || bounds.Contains(head);

        ProphecyOrb best = null;
        float bestD = float.MaxValue;
        ProphecyOrb brightest = null;
        foreach (var orb in orbs)
        {
            if (orb == null)
                continue;
            float d = Vector3.Distance(orb.transform.position, head);
            // 0 beyond the radius, 1 right next to it: the same curve for every orb.
            float target = inside && !orb.Locked && !orb.Silenced ? Mathf.InverseLerp(glowRadius, fullAt, d) : 0f;
            orb.Proximity = Mathf.MoveTowards(orb.Proximity, target, Time.deltaTime * glowFollow);
            if (brightest == null || orb.Proximity > brightest.Proximity)
                brightest = orb;

            if (!inside || orb.Locked || orb.IsCarried)
                continue;
            float score = orb == m_Closest ? d - hysteresis : d;
            if (score < bestD)
            {
                bestD = score;
                best = orb;
            }
        }
        float limit = best == m_Closest ? textRadius + hysteresis : textRadius;
        if (best != null && bestD > limit)
            best = null;
        if (best != m_Closest)
            Switch(best);

        if (orbLight != null)
        {
            float p = brightest != null ? brightest.Proximity : 0f;
            if (brightest != null && p > 0.001f)
                orbLight.transform.position = brightest.transform.position;
            orbLight.Target = p * p * (3f - 2f * p);
        }
    }

    void Switch(ProphecyOrb next)
    {
        var hud = GameHUD.Instance;
        if (m_Closest != null && hud != null)
            hud.DismissMessage(m_Closest.Line);
        m_Closest = next;
        if (next == null)
            return;
        if (hud != null && !string.IsNullOrEmpty(next.Line))
        {
            hud.DismissMessage(next.Line);
            // Urgent: on screen at once, never queued. It stays while the player stays close (dismissed on leaving).
            hud.ShowUrgent(next.Line, 600f, GameHUD.MessageStyle.Thought);
        }
        ListeningTo?.Invoke(next);
    }
}
