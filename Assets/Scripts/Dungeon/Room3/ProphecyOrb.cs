using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A stolen glass prophecy orb (room 3). It is silent (no spoken voice) and always glows subtly from within, even from
/// across the room; as the player's head comes close the glow grows brighter and its line appears as text, every time
/// (<see cref="OrbWhisperDirector"/> sets <see cref="Proximity"/>, the same rule for all 8). Only Wingardium Leviosa
/// moves it (it is a <see cref="Levitatable"/>). Released next to a free <see cref="OrbSocket"/> it snaps in silently, right or wrong;
/// only when three orbs send their beams onto the door lock are they judged together (a wrong set: all three scream,
/// flash red and fly home - see <see cref="ProphecyDoorLock"/>). Dropped anywhere else it returns quietly to its shelf.
/// Orbs are never rotated. At rest (shelf or socket) the body is frozen with gravity off, so it never drifts.
/// The core's colour lives in its own material instance: Levitatable's highlight replaces property blocks.
/// </summary>
[RequireComponent(typeof(Levitatable))]
public class ProphecyOrb : MonoBehaviour, IIncendioTarget, IAguamentiTarget
{
    [SerializeField] private bool isCorrect;
    [TextArea(2, 4)]
    [SerializeField] private string line = "";
    [SerializeField] private AudioClip screamClip;

    [Header("Look")]
    [SerializeField] private Renderer core;
    [Tooltip("Subtle inner glow always on, even from across the room (never off while on a shelf or in a socket).")]
    [SerializeField] private Color coreBase = new Color(0.22f, 0.36f, 0.62f);
    [Tooltip("Extra inner glow added at full proximity (head ~0.3 m away), on top of the baseline.")]
    [SerializeField] private Color coreNear = new Color(0.55f, 0.8f, 1.25f);
    [SerializeField] private Color coreShining = new Color(0.75f, 0.9f, 1.15f);
    [SerializeField] private Color coreAngry = new Color(1.6f, 0.1f, 0.05f);
    [Tooltip("Added once the hall's chandeliers are alight (see HallOrbGlow), the same for all.")]
    [SerializeField] private Color coreHall = new Color(0.2f, 0.42f, 0.6f);

    [Header("Placing")]
    [Tooltip("Released this close (m) to a free socket: it snaps in.")]
    [SerializeField] private float snapRadius = 0.22f;
    [Tooltip("Released this close (m) to its own cradle: it goes back quietly.")]
    [SerializeField] private float homeRadius = 0.25f;
    [Tooltip("A dropped orb returns after its first bump, or after this many seconds.")]
    [SerializeField] private float dropTimeout = 1.2f;

    enum State { Home, Carried, Falling, Socketed, Returning }

    static readonly List<ProphecyOrb> s_All = new List<ProphecyOrb>();
    static readonly int s_Color = Shader.PropertyToID("_Color");

    Levitatable m_Lev;
    Rigidbody m_Body;
    Material m_Core;
    AudioSource m_Voice;
    Vector3 m_HomeLocal;
    State m_State = State.Home;
    Coroutine m_Routine;
    bool m_Collided;
    float m_Angry, m_Dark, m_Phase;

    public static IReadOnlyList<ProphecyOrb> All => s_All;
    /// <summary>0..1: every orb glows a little brighter once the hall's chandeliers are alight (set by HallOrbGlow).</summary>
    public static float HallGlow { get; set; }
    public bool IsCorrect => isCorrect;
    public string Line => line;
    public Levitatable Levitatable => m_Lev;
    public OrbSocket Socket { get; private set; }
    public bool Locked { get; private set; }
    public bool IsHome => m_State == State.Home;
    public bool IsCarried => m_State == State.Carried;
    public bool IsReturning => m_State == State.Returning || m_State == State.Falling;
    /// <summary>Set by the socket: fire shines through it.</summary>
    public bool Shining { get; set; }
    /// <summary>Set by the director: 0 = the head is beyond the proximity radius (no glow), 1 = right next to it.</summary>
    public float Proximity { get; set; }
    /// <summary>0..1: the inner mist dims away (its vision is being looked into, see VisionOrb).</summary>
    public float Veil { get; set; }
    /// <summary>Extra inner light (a purified spirit's colour: its three orbs glow with it).</summary>
    public Color Tint { get; set; }
    /// <summary>Moved by a script (the ride's orb picker), not by physics or Leviosa.</summary>
    public bool IsGuided { get; private set; }
    /// <summary>Shattered: gone for good.</summary>
    public bool IsBroken { get; private set; }
    public Vector3 Home => HomePosition;
    /// <summary>Reached only on a spirit's back: Leviosa can't pull it off its shelf (see SpiritRide).</summary>
    public bool RideOnly { get; set; }
    /// <summary>Released this close (m) to a free socket: it snaps in.</summary>
    public float SnapRadius { get => snapRadius; set => snapRadius = value; }
    /// <summary>Screaming or dark after a scream.</summary>
    public bool Silenced => m_Angry > 0f || m_Dark > 0f;

    /// <summary>Raised when it screams (a wrong orb in a socket, or a dropped orb).</summary>
    public event System.Action<ProphecyOrb> Screamed;

    void Awake()
    {
        m_Lev = GetComponent<Levitatable>();
        m_Body = GetComponent<Rigidbody>();
        m_HomeLocal = transform.localPosition;
        m_Phase = Random.value * 10f;
        if (core != null)
            m_Core = core.material;

        m_Voice = AddSource("Voice", 1f, 16f);
    }

    AudioSource AddSource(string name, float min, float max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = min;
        src.maxDistance = max;
        return src;
    }

    void OnEnable()
    {
        s_All.Add(this);
        m_Lev.Lifted += OnLifted;
        m_Lev.Released += OnReleased;
    }

    void OnDisable()
    {
        s_All.Remove(this);
        m_Lev.Lifted -= OnLifted;
        m_Lev.Released -= OnReleased;
    }

    void Start()
    {
        Rest();
    }

    void OnDestroy()
    {
        if (m_Core != null)
            Destroy(m_Core);
    }

    // ---------------------------------------------------------------- Leviosa

    void OnLifted(Levitatable _)
    {
        StopRoutine();
        m_State = State.Carried;
        // Levitatable has just cleared the constraints: "orbs are never rotated".
        m_Body.constraints = RigidbodyConstraints.FreezeRotation;
        if (Socket != null)
        {
            var socket = Socket;
            Socket = null;
            socket.Release(this);
        }
        Shining = false;
    }

    void OnReleased(Levitatable _)
    {
        if (m_State != State.Carried)
            return;
        var center = m_Lev.Bounds.center;
        if (m_Forced != null)
        {
            var forced = m_Forced;
            m_Forced = null;
            if (forced.IsFree)
            {
                forced.Accept(this);
                return;
            }
        }
        OrbSocket best = null;
        float bestDistance = snapRadius;
        foreach (var socket in OrbSocket.All)
        {
            if (!socket.IsFree)
                continue;
            float d = Vector3.Distance(socket.Position, center);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = socket;
            }
        }
        if (best != null)
        {
            best.Accept(this);
            return;
        }
        if (Vector3.Distance(HomePosition, center) < homeRadius)
        {
            GoHome();
            return;
        }
        m_Routine = StartCoroutine(DropWatch());
    }

    Vector3 HomePosition => transform.parent != null ? transform.parent.TransformPoint(m_HomeLocal) : m_HomeLocal;

    IEnumerator DropWatch()
    {
        m_State = State.Falling;
        m_Collided = false;
        for (float t = 0f; t < dropTimeout && !m_Collided; t += Time.deltaTime)
            yield return null;
        m_Routine = null;
        SendHome(false);
    }

    void OnCollisionEnter(Collision _)
    {
        if (m_State == State.Falling)
            m_Collided = true;
    }

    // ---------------------------------------------------------------- used by sockets and the lock

    /// <summary>Puts it at a point and holds it there (socket or shelf).</summary>
    public void PlaceAt(Vector3 position)
    {
        transform.position = position;
        m_Body.position = position;
        Rest();
    }

    internal void SetSocket(OrbSocket socket)
    {
        Socket = socket;
        m_State = State.Socketed;
    }

    /// <summary>Judged wrong by the lock (with the two others): screams, flashes red and flies home from where it is.</summary>
    public void Reject() => SendHome(true);

    /// <summary>Back to its cradle on the shelf; scream = with the angry flash and the scream.</summary>
    public void SendHome(bool scream)
    {
        StopRoutine();
        if (Socket != null)
        {
            var socket = Socket;
            Socket = null;
            socket.Release(this);
        }
        Shining = false;
        m_Routine = StartCoroutine(ReturnRoutine(scream));
    }

    /// <summary>A script moves it from now on (set transform.position): no physics, no Leviosa.</summary>
    public void BeginGuide()
    {
        StopRoutine();
        if (Socket != null)
        {
            var socket = Socket;
            Socket = null;
            socket.Release(this);
        }
        Shining = false;
        IsGuided = true;
        m_State = State.Carried;
        m_Lev.CanLift = false;
        Rest();
        m_Body.isKinematic = true;
    }

    /// <summary>The script lets go: it rests where it is (or in a socket, which then calls PlaceAt).</summary>
    public void EndGuide()
    {
        IsGuided = false;
        m_Body.isKinematic = false;
        m_Body.position = transform.position;
        Rest();
        m_State = State.Home;
    }

    /// <summary>Not the orb the riddle meant: it cracks in the fire and bursts into glass and mist, gone for good.</summary>
    public void Shatter(Color color)
    {
        StopRoutine();
        if (Socket != null)
        {
            var socket = Socket;
            Socket = null;
            socket.Release(this);
        }
        IsBroken = true;
        IsGuided = false;
        m_Lev.CanLift = false;
        m_Voice.pitch = Random.Range(0.9f, 1.05f);
        m_Voice.PlayOneShot(ProphecySounds.Shatter(), 1f);
        m_Voice.PlayOneShot(screamClip != null ? screamClip : ProphecySounds.Scream(), 0.5f);
        if (Wand.Instance != null)
            Wand.Instance.Haptic(0.5f, 0.2f);
        Shards(color);
        foreach (var r in GetComponentsInChildren<Renderer>())
            r.enabled = false;
        foreach (var c in GetComponentsInChildren<Collider>())
            c.enabled = false;
        m_Body.isKinematic = true;
    }

    void Shards(Color color)
    {
        var go = new GameObject("Shards");
        go.transform.position = transform.position;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.05f);
        main.gravityModifier = 0.9f;
        main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(color, Color.white, 0.6f), color);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.06f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        var shell = transform.Find("Core");
        var src = shell != null ? shell.GetComponent<Renderer>() : null;
        if (src != null)
            r.sharedMaterial = src.sharedMaterial;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Emit(60);
    }

    /// <summary>The puzzle is solved: it stays where it is for good.</summary>
    public void Lock()
    {
        Locked = true;
        m_Lev.CanLift = false;
    }

    IEnumerator ReturnRoutine(bool scream)
    {
        m_State = State.Returning;
        m_Lev.CanLift = false;
        if (scream)
        {
            Rest();
            m_Voice.pitch = Random.Range(0.92f, 1.1f);
            m_Voice.PlayOneShot(screamClip != null ? screamClip : ProphecySounds.Scream(), 1f);
            m_Voice.PlayOneShot(ProphecySounds.Shatter(), 0.35f);
            if (Wand.Instance != null)
                Wand.Instance.Haptic(0.6f, 0.25f);
            Screamed?.Invoke(this);
            m_Angry = 1f;
            yield return new WaitForSeconds(0.45f);
            m_Angry = 0f;
            m_Dark = 1f;
        }
        GoHome();
        m_State = State.Returning;
        if (scream)
        {
            yield return new WaitForSeconds(0.9f);
            m_Dark = 0f;
        }
        m_State = State.Home;
        m_Lev.CanLift = !Locked && !RideOnly;
        m_Routine = null;
    }

    void GoHome()
    {
        if (RideOnly)
            m_Lev.CanLift = false;
        m_Lev.ReturnHome();
        Rest();
        m_State = State.Home;
    }

    void Rest()
    {
        m_Body.useGravity = false;
        m_Body.linearVelocity = Vector3.zero;
        m_Body.angularVelocity = Vector3.zero;
        m_Body.constraints = RigidbodyConstraints.FreezeAll;
    }

    void StopRoutine()
    {
        if (m_Routine != null)
            StopCoroutine(m_Routine);
        m_Routine = null;
        m_Angry = 0f;
        m_Dark = 0f;
    }

    // ---------------------------------------------------------------- spells

    // An orb sitting in a brazier's claw is in the way of a jet aimed at that brazier: pass the fire / water on.
    public void OnIncendio(Vector3 point, Vector3 direction)
    {
        if (Socket != null && Socket.Brazier != null)
            Socket.Brazier.OnIncendio(point, direction);
    }

    public void OnAguamenti(Vector3 point, Vector3 direction)
    {
        if (Socket != null && Socket.Brazier != null)
            Socket.Brazier.OnAguamenti(point, direction);
    }

    // ---------------------------------------------------------------- the holders' pull

    /// <summary>Within this distance of a free holder a ridden orb lets go of the wand by itself and seats (m).</summary>
    public float MagnetRadius { get; set; }

    OrbSocket m_Forced;
    float m_NextLog;

    void Magnet()
    {
        if (MagnetRadius <= 0f || m_State != State.Carried || m_Lev == null)
            return;
        var center = m_Lev.Bounds.center;
        OrbSocket pick = null;
        float bestSocket = float.MaxValue, bestFire = float.MaxValue;
        foreach (var socket in OrbSocket.All)
        {
            if (!socket.IsFree)
                continue;
            float d = Vector3.Distance(socket.Position, center);
            float f = socket.Brazier != null ? Vector3.Distance(socket.Brazier.FirePosition, center) : float.MaxValue;
            bestSocket = Mathf.Min(bestSocket, d);
            bestFire = Mathf.Min(bestFire, f);
            // Its own pillar takes the right orb by itself: in the flame on top, or anywhere near the holder.
            bool mine = socket.Admits != null && socket.Admits(this);
            if (mine ? (d < 0.75f || f < 0.8f) : d < MagnetRadius)
            {
                pick = socket;
                break;
            }
        }
        if (Time.time >= m_NextLog)
        {
            m_NextLog = Time.time + 1f;
            Debug.Log("[Orb] " + name + " carried at " + center + " nearest holder " + bestSocket.ToString("F2") + " m, nearest flame " + bestFire.ToString("F2") + " m");
        }
        if (pick == null)
            return;
        Debug.Log("[Orb] " + name + " seats itself in " + pick.name);
        m_Forced = pick;
        var leviosa = Wand.Instance != null ? Wand.Instance.FindSpell<LeviosaSpell>() : null;
        if (leviosa != null && leviosa.Carried == m_Lev)
            leviosa.Release(); // OnReleased puts it into m_Forced
        if (m_State == State.Carried) // nothing released it: do it here
            OnReleased(m_Lev);
    }

    // ---------------------------------------------------------------- look

    void Update()
    {
        Magnet();
        if (m_Core == null)
            return;
        float t = Time.time + m_Phase;
        // A subtle baseline glow always on (seen from across the room), growing smoothly with the head's proximity and
        // back down to the baseline (never off). The same for all 8 - nothing differs between right and wrong.
        // A slow drifting inner mist.
        float mist = 0.85f + 0.1f * Mathf.Sin(t * 0.9f) + 0.05f * Mathf.Sin(t * 2.3f + 1.7f);
        float near = Proximity * Proximity * (3f - 2f * Proximity); // smoothstep
        var color = (coreBase + coreHall * HallGlow + coreNear * near) * mist + Tint * (0.85f + 0.15f * Mathf.Sin(t * 2.6f));
        if (Shining)
            color += coreShining * (0.75f + 0.25f * Mathf.Sin(t * 2.1f) * Mathf.Sin(t * 0.7f));
        if (m_Angry > 0f)
            color = coreAngry * (0.7f + 0.3f * Mathf.Sin(t * 40f));
        else if (m_Dark > 0f)
            color *= 0.05f;
        m_Core.SetColor(s_Color, color * (1f - 0.94f * Veil));
    }
}
