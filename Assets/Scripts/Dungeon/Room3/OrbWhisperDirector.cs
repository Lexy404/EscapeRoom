using UnityEngine;

/// <summary>
/// Room 3's prophecy orbs up close - silent, text only (no spoken voice). For each of the 8 prophecy orbs it measures
/// the distance from the player's head (the camera) and sets <see cref="ProphecyOrb.Proximity"/>: 0 beyond
/// <see cref="glowRadius"/> (the orb keeps only its subtle baseline glow), rising smoothly (Mathf.InverseLerp) to 1
/// at <see cref="fullAt"/>, and back down to the baseline as the player steps away. The same rule for all 8.
/// The closest orb within <see cref="textRadius"/> shows its Hebrew line in the HUD as a thought; stepping back hides
/// it. There is no "already shown" memory: every approach, also to the same orb again, shows the line again. One soft local light (<see cref="Room3LocalLight"/>) sits inside the closest orb and follows its glow.
/// Bringing an orb close with Leviosa works the same way, since only the distance to the head counts.
/// The Lumos beam held on an orb does the same from across the aisle: it glows and shows its line, which stays a moment
/// after the beam has moved on. From afar, unlit, the orbs do not glow (see <see cref="ProphecyOrb"/>'s coreBase).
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
    [Header("Lumos")]
    [Tooltip("The Lumos beam held on an orb from up to this far (m) makes it answer: it glows and shows its line.")]
    [SerializeField] private float beamDistance = 4.5f;
    [Tooltip("How much of the beam (0..1) must fall on the orb.")]
    [SerializeField] private float beamThreshold = 0.35f;
    [Tooltip("Seconds the beam rests on an orb before it answers (sweeping past does nothing).")]
    [SerializeField] private float beamDwell = 0.3f;
    [Tooltip("Seconds its line stays after the beam has left it, to finish reading.")]
    [SerializeField] private float beamLinger = 3f;
    [Tooltip("Optional soft light inside the glowing orb (warms the shelf around it).")]
    [SerializeField] private Room3LocalLight orbLight;

    ProphecyOrb m_Closest, m_Beamed, m_Candidate;
    float m_CandidateFor, m_BeamLeft;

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
        UpdateBeam(inside);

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
            if (orb == m_Beamed && !orb.Silenced)
                target = 1f;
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
        if (best == null && m_Beamed != null)
            best = m_Beamed;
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

    /// <summary>
    /// The orb the Lumos beam rests on (the one nearest the beam's middle), after a short dwell; it keeps answering
    /// for a moment after the beam has moved off, so its line can be read to the end.
    /// </summary>
    void UpdateBeam(bool inside)
    {
        ProphecyOrb lit = null;
        if (inside && WandLighting.IsOn && WandLighting.BeamReach > 0f)
        {
            float bestLight = beamThreshold;
            foreach (var orb in orbs)
            {
                if (orb == null || orb.Locked || orb.IsCarried || orb.Silenced)
                    continue;
                var p = orb.transform.position;
                if ((p - WandLighting.Position).sqrMagnitude > beamDistance * beamDistance)
                    continue;
                float light = WandLighting.BeamIllumination(p);
                // Several orbs sit in the cone: the one closest to its middle wins.
                light *= Mathf.Max(0f, Vector3.Dot((p - WandLighting.Position).normalized, WandLighting.BeamDirection));
                if (light > bestLight)
                {
                    bestLight = light;
                    lit = orb;
                }
            }
        }
        if (lit != m_Candidate)
        {
            m_Candidate = lit;
            m_CandidateFor = 0f;
        }
        m_CandidateFor += Time.deltaTime;
        if (lit != null && m_CandidateFor >= beamDwell)
        {
            m_Beamed = lit;
            m_BeamLeft = 0f;
        }
        else if (m_Beamed != null && lit != m_Beamed)
        {
            m_BeamLeft += Time.deltaTime;
            if (m_BeamLeft >= beamLinger || m_Beamed.Locked || m_Beamed.IsCarried || m_Beamed.Silenced || !inside)
                m_Beamed = null;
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
