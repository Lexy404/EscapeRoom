using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An iron holder bolted to the side of a <see cref="Brazier"/>'s pillar that holds one prophecy orb. Any prophecy orb is accepted silently - right or
/// wrong, nothing tells them apart here (no scream, no different chime, the same beam): the door lock judges the
/// three orbs only when all three of its beams arrive (see <see cref="ProphecyDoorLock"/>), so the puzzle cannot be
/// brute-forced one orb at a time. When the brazier burns and an orb sits here, a straight beam goes from the fire
/// through the orb along this socket's forward axis: onto the door lock (<see cref="aimsAtLock"/>) or into the first
/// wall (a collider under a <see cref="LightBarrier"/>).
/// The beam is a LineRenderer with the EscapeRoom/Glow shader; it is recomputed only when something changes.
/// </summary>
public class OrbSocket : MonoBehaviour
{
    [SerializeField] private Brazier brazier;
    [Tooltip("This socket's beam ends on the door lock (it is turned towards it).")]
    [SerializeField] private bool aimsAtLock;
    [SerializeField] private ProphecyDoorLock doorLock;
    [SerializeField] private LineRenderer beam;
    [SerializeField] private float beamWidth = 0.035f;
    [SerializeField] private Color beamColor = new Color(0.65f, 0.85f, 1f);
    [Tooltip("Optional strict mode: only this orb counts here. Empty = any correct orb.")]
    [SerializeField] private ProphecyOrb requiredOrb;
    [SerializeField] private float maxBeamLength = 15f;

    static readonly List<OrbSocket> s_All = new List<OrbSocket>();
    static readonly RaycastHit[] s_Hits = new RaycastHit[24];

    AudioSource m_Audio;
    float m_Phase;

    public static IReadOnlyList<OrbSocket> All => s_All;
    public ProphecyOrb Occupant { get; private set; }
    public bool IsFree => Occupant == null;
    public bool HasOrb => Occupant != null;
    public Vector3 Position => transform.position;
    public bool AimsAtLock => aimsAtLock;
    public Brazier Brazier => brazier;
    public bool IsBeamOn { get; private set; }
    /// <summary>
    /// Set by a spirit's pillar (<see cref="SpiritRide"/>): an orb taken in shines only once the spirit has flowed into
    /// it as fire (<see cref="Kindle"/>).
    /// </summary>
    public bool NeedsKindle { get; set; }
    public bool IsKindled { get; private set; }
    public bool IsBeamOnLock => IsBeamOn && aimsAtLock && (requiredOrb == null || requiredOrb == Occupant);
    public Vector3 BeamEnd { get; private set; }

    public event System.Action<OrbSocket> BeamChanged;
    /// <summary>Optional judge (a spirit's pillar): an orb it refuses is held in the flame but never taken in.</summary>
    public System.Func<ProphecyOrb, bool> Admits;
    /// <summary>An orb was released here and refused by <see cref="Admits"/>.</summary>
    public event System.Action<OrbSocket, ProphecyOrb> Refused;
    /// <summary>An orb was taken in.</summary>
    public event System.Action<OrbSocket, ProphecyOrb> Accepted;

    void Awake()
    {
        m_Phase = Random.value * 10f;
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 0.8f;
        m_Audio.maxDistance = 12f;
        if (beam != null)
        {
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.startColor = beamColor;
            beam.endColor = beamColor;
            beam.widthMultiplier = beamWidth;
            beam.enabled = false;
        }
    }

    void OnEnable() => s_All.Add(this);

    void OnDisable() => s_All.Remove(this);

    /// <summary>An orb was released here: it is held, right or wrong (the lock judges all three together).</summary>
    public void Accept(ProphecyOrb orb)
    {
        if (orb == null || (Occupant != null && Occupant != orb))
            return;
        if (Admits != null && !Admits(orb))
        {
            orb.PlaceAt(Position);
            Refused?.Invoke(this, orb);
            return;
        }
        Occupant = orb;
        orb.PlaceAt(Position);
        orb.SetSocket(this);
        // The same chime everywhere: only the beam (fire lit) tells whether this claw aims at the lock.
        m_Audio.PlayOneShot(DungeonSounds.CrystalChime(1), 0.5f);
        Refresh();
        Accepted?.Invoke(this, orb);
    }

    /// <summary>The orb was lifted away (or sent home).</summary>
    public void Release(ProphecyOrb orb)
    {
        if (Occupant != orb)
            return;
        if (orb != null)
            orb.Shining = false;
        Occupant = null;
        IsKindled = false;
        Refresh();
    }

    /// <summary>
    /// The one rule, the same for every socket (lock-aimed or not): the beam shines only while BOTH its brazier burns
    /// AND a prophecy orb sits in it (right or wrong: the beam gives nothing away). Empty, or the fire out
    /// (Aguamenti), or the orb lifted away: off at once.
    /// </summary>
    bool ShouldShine => brazier != null && brazier.IsLit && Occupant != null && (!NeedsKindle || IsKindled);

    /// <summary>The spirit has flowed into the orb as fire: it lights up and sends its beam.</summary>
    public void Kindle()
    {
        if (Occupant == null)
            return;
        IsKindled = true;
        Refresh();
    }

    void Start() => Refresh(); // every socket starts empty and dark

    /// <summary>Recomputes the beam (brazier lit / orb in or out).</summary>
    public void Refresh()
    {
        bool on = ShouldShine;
        if (Occupant != null)
            Occupant.Shining = on;
        IsBeamOn = on;
        if (beam != null)
        {
            if (on)
            {
                // Out of the burning orb in its holder, on to the lock.
                var from = Occupant.transform.position;
                BeamEnd = FindEnd(from);
                beam.positionCount = 2;
                beam.SetPosition(0, from);
                beam.SetPosition(1, BeamEnd);
            }
            beam.enabled = on;
        }
        BeamChanged?.Invoke(this);
    }

    Vector3 FindEnd(Vector3 from)
    {
        if (aimsAtLock && doorLock != null)
            return doorLock.BeamTarget.position;
        var direction = transform.forward;
        // The player (layer 2) never stops it; only stone, iron and doors (LightBarrier) do.
        int count = Physics.RaycastNonAlloc(from, direction, s_Hits, maxBeamLength, ~(1 << 2), QueryTriggerInteraction.Ignore);
        float best = maxBeamLength;
        for (int i = 0; i < count; i++)
        {
            var hit = s_Hits[i];
            if (hit.distance < best && hit.collider.GetComponentInParent<LightBarrier>() != null)
                best = hit.distance;
        }
        return from + direction * best;
    }

    void Update()
    {
        // Safety net: whatever happened (a lost event, an orb destroyed), the beam always follows the rule.
        if (IsBeamOn != ShouldShine || (beam != null && beam.enabled != IsBeamOn))
            Refresh();
        if (beam == null || !IsBeamOn)
            return;
        float t = Time.time + m_Phase;
        beam.widthMultiplier = beamWidth * (0.85f + 0.15f * Mathf.Sin(t * 9f) * Mathf.Sin(t * 2.3f));
    }

    // Every socket draws the same gizmo, so not even the editor view gives the answer away; the aim shows only when
    // the socket is selected.
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.6f, 0.6f, 0.6f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, 0.09f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = aimsAtLock ? new Color(1f, 0.85f, 0.3f) : new Color(0.4f, 0.7f, 1f);
        Gizmos.DrawRay(transform.position, transform.forward * 0.5f);
    }
}
