using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The huge tail of the basilisk (stage 4b: it is a real obstacle, and it looks like part of the same snake).
///   - It comes out of one of the two side holes (the same holes the head uses), tip first, and the thick body follows
///     through the room, wriggling, until it vanishes into the other hole. The route is a smooth curve between the
///     pillars (see "Route"; the points are in the room's own coordinates and can be moved in the Scene view).
///   - It uses the snake's own material and sizes: thin tip, thickening to the body's width.
///   - It blocks the way like a wall of stone while it passes (it has colliders, so the player cannot walk through it).
///   - It never moves into the player. If a part of it would get closer than "clearance" to the player, the whole tail
///     stops where it is. If the player stays in the way for "stallSeconds", the tail slides back out the way it came.
///   - Beams, spells and the head ignore it (it is not cover and it does not block aiming).
/// The tail's parts are the spheres under the "Tail" object (the builder makes 12); the script adds more copies at runtime.
/// </summary>
public class TailPass : MonoBehaviour
{
    public Transform tail;
    [Tooltip("Metres per second (multiplied by Speed Scale).")]
    public float speed = 3f;
    [Tooltip("Not used any more (the tail now keeps 'clearance' from the player's body). Kept so the scene's saved value stays valid.")]
    public float personalSpace = 1.5f;

    [Header("Stage 4b - the body of the same snake")]
    [Tooltip("The tip's path, in the room's own coordinates (metres). The first and last point are outside the walls, in line with the holes.")]
    public Vector3[] route = DefaultRoute();
    public float speedScale = 1.25f;
    [Tooltip("How many round parts the tail has (more = longer tail).")]
    public int partCount = 26;
    [Tooltip("Width (metres) of the tip, and of the thick end. The body of the snake is about 1 metre wide.")]
    public float tipSize = 0.22f;
    public float bodySize = 1.0f;
    public float partSpacing = 0.5f;
    [Tooltip("How far the body wriggles sideways (metres) and how fast.")]
    public float undulation = 0.2f;
    public float waveSpeed = 2.2f;
    [Tooltip("The player cannot walk through the tail.")]
    public bool blockPlayer = true;
    [Tooltip("The tail stops if a part of its skin would come closer than this (metres, measured flat) to the player.")]
    public float clearance = 0.9f;
    [Tooltip("If the player keeps the tail stopped this long, it slides back out.")]
    public float stallSeconds = 2.5f;

    [Header("Stage 4c - the tail is a real danger")]
    [Tooltip("0 = old scene values. Play (or SnakeRoom > Upgrade Room (Stage 4c)) applies the 4c values and sets this to 3.")]
    public int settingsVersion = 0;
    [Tooltip("Off = the tail only blocks the way (the stage 4b behaviour).")]
    public bool harmful = true;
    [Tooltip("The tail pressing against the player for this long (seconds, without a break) petrifies them. A short touch does not.")]
    public float contactSeconds = 1.0f;
    [Tooltip("The warning starts after this many seconds of contact (hiss, buzz, the view darkens).")]
    public float warnAfterSeconds = 0.3f;
    [Tooltip("A part of the tail whose skin is closer than this (metres, measured flat) to the player's head counts as touching.")]
    public float touchDistance = 0.45f;
    [Tooltip("How fast the contact time runs down when the player is free again (1 = as fast as it built up).")]
    public float contactRecovery = 2f;
    [Tooltip("The hint (Hebrew) shown once in a while at the first warning. Empty = no hint.")]
    public string warnHint = "הזנב חוסם אתכם! זוזו הצידה";
    [Tooltip("Seconds the hint stays on screen.")]
    public float hintSeconds = 2.5f;
    [Tooltip("Stage 4d: at least this many seconds between two warning messages. The warning takes the place of the shield's instruction for a moment; the instruction comes back when the player is free of the tail.")]
    public float hintCooldownSeconds = 6f;

    [Header("Stage 4e - the tail is atmosphere only")]
    [Tooltip("On (the default): the tail only moves, rustles and shows in the puddle. It does not petrify, does not warn, does not block the player, and its body bends away from the player so it never passes through the body or the camera. Off: the stage 4d danger and blocking come back (Harmful, Block Player and the contact settings above apply again). Set it before pressing Play.")]
    public bool atmosphereOnly = true;
    [Tooltip("Stage 10: the tail is a SOLID obstacle that never hurts. The player cannot walk through it (it has colliders) and has to wait until it has passed; it never petrifies, never warns, never stops or turns back for the player. On = this behaviour (works together with Atmosphere Only).")]
    public bool solidObstacle = true;
    [Tooltip("In atmosphere mode, parts of the tail stay at least this far (metres, flat) from the player's head, beyond their own skin.")]
    public float visualClearance = 0.6f;

    [Header("Stage 5a - smooth procedural tail")]
    [Tooltip("The smooth skin of the tail (made by SnakeRoom > Upgrade Room (Stage 5a)). While it is shown, the old round parts are hidden (they still move, so nothing else changes).")]
    public SnakeSkin skin;

    // Stage 8: the head's body wriggles with 0.85 rad for every 0.7 m. Here the parts are 0.5 m apart, so about 0.61 rad per part is the same wave:
    // the tail then moves like the continuation of the same body (before: 0.65).
    const float TailWavePerPart = 0.61f;

    static readonly HashSet<Collider> s_Colliders = new HashSet<Collider>();

    // With "Enter Play Mode without domain reload" the static set would keep colliders of the last play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s_Colliders.Clear(); }

    Transform[] m_Parts;
    Renderer[] m_Renderers;
    float[] m_Radius;
    Vector3[] m_Cur, m_Next;
    Vector3[] m_Samples;
    float[] m_Cum;
    float m_StartS, m_EndS;
    SnakeHatch m_StartHatch, m_EndHatch;
    float m_Length, m_S, m_Velocity, m_Dir, m_Stall, m_Wave, m_FloorY;
    Vector3 m_StartDir, m_EndDir, m_StartHole, m_EndHole;
    bool m_Playing;
    SnakeRoomController m_Room;
    float m_Contact, m_NextPulse, m_NextHint = -100f, m_HintShownAt = -100f;
    bool m_Warned, m_HintPending;

    public bool IsPlaying { get { return m_Playing; } }

    /// <summary>The tail's round parts (positions) and their radii: the procedural skin is drawn through them.</summary>
    public Transform[] Parts { get { return m_Parts; } }

    int m_EffectiveParts;

    /// <summary>
    /// Stage 5b: how many round parts the tail really has. It is at least "Part Count", and long enough that the body always fills the way
    /// from one hole to the other: while the tip is still inside the room the other end is still behind the wall, so you never see a short
    /// worm with two rounded ends in the middle of the room. Worked out from the route (so it follows it if someone moves the route).
    /// </summary>
    public int EffectivePartCount
    {
        get
        {
            if (m_EffectiveParts == 0)
                m_EffectiveParts = ComputeEffectivePartCount();
            return m_EffectiveParts;
        }
    }

    int ComputeEffectivePartCount()
    {
        int wanted = Mathf.Max(4, partCount);
        if (route == null || route.Length < 4)
            return wanted;
        // length of the route between the two holes (the second and the second-to-last point), straight lines between the points
        // plus 5% for the bends (the curve is a little longer than the straight lines)
        float inside = 0f;
        for (int i = 1; i < route.Length - 2; i++)
            inside += Vector3.Distance(route[i], route[i + 1]);
        inside *= 1.05f;
        float needed = inside + 2.0f;                       // plus the thick end's own width and a margin behind the wall
        int byLength = Mathf.CeilToInt(needed / Mathf.Max(0.1f, partSpacing)) + 1;
        return Mathf.Max(wanted, byLength);
    }
    public float[] Radii { get { return m_Radius; } }

    // The procedural skin is used unless the Basilisk's "Use Procedural Body" is off.
    bool SkinOn
    {
        get { return skin != null && (m_Room == null || m_Room.basilisk == null || m_Room.basilisk.useProceduralBody); }
    }

    /// <summary>The player is being warned (the tail has been pressing against them). Other messages of the room wait while this is true.</summary>
    public bool WarningActive { get { return m_Warned; } }

    /// <summary>Stage 4d: no danger at all, at once (the snake started to turn to stone). The tail itself keeps moving and leaves.</summary>
    public void ClearDanger()
    {
        m_Contact = 0f;
        Danger = 0f;
        m_Warned = false;
        EndWarning(false);
    }

    /// <summary>0..1: how close the player is to being petrified by the tail (the room darkens the view with it).</summary>
    public float Danger { get; private set; }

    /// <summary>All the tail's round parts (the reflections draw them too).</summary>
    public Renderer[] Renderers { get { return m_Renderers; } }

    /// <summary>True for the tail's own colliders (aiming and beams ignore them).</summary>
    public static bool IsTailCollider(Collider c)
    {
        return c != null && s_Colliders.Contains(c);
    }

    /// <summary>The tail is sliding through the hole near this point right now.</summary>
    public bool UsesHole(Vector3 world)
    {
        if (!m_Playing)
            return false;
        return Vector3.Distance(world, m_StartHole) < 4.5f || Vector3.Distance(world, m_EndHole) < 4.5f;
    }

    /// <summary>
    /// While the tail is passing: is this point within "radius" metres of its route (flat or in height)? Used by the head,
    /// so the two never overlap. False when the tail is not moving.
    /// </summary>
    public bool PathNear(Vector3 world, float radius)
    {
        if (!m_Playing || m_Samples == null)
            return false;
        float r2 = radius * radius;
        for (int i = 0; i < m_Samples.Length; i += 2)
            if ((m_Samples[i] - world).sqrMagnitude < r2)
                return true;
        return false;
    }

    static Vector3[] DefaultRoute()
    {
        // Left hole -> between the left pillars -> round the pedestal -> between the right pillars -> right hole.
        // (Played in either direction.) Stage 4c: the right side was moved so the thick body clears the pillar at (4, 3)
        // and the book stand at (6.2, 4): it now passes at head height beside the pillar and above the stand.
        return new Vector3[]
        {
            new Vector3(-13.0f, 2.6f, 5.9f),
            new Vector3(-8.0f, 2.5f, 6.0f),
            new Vector3(-6.6f, 1.6f, 5.2f),
            new Vector3(-5.9f, 0.9f, 3.4f),
            new Vector3(-5.6f, 0.6f, 1.6f),
            new Vector3(-3.0f, 0.5f, 0.8f),
            new Vector3(0.0f, 0.5f, -1.3f),
            new Vector3(3.0f, 0.5f, 0.8f),
            new Vector3(5.4f, 0.8f, 1.8f),
            new Vector3(5.6f, 1.9f, 3.3f),
            new Vector3(5.6f, 2.1f, 5.0f),
            new Vector3(6.9f, 2.2f, 6.5f),
            new Vector3(8.0f, 2.5f, 7.0f),
            new Vector3(13.0f, 2.6f, 7.2f),
        };
    }

    // The route that stage 4b saved into the scene (only replaced if the scene still has exactly this one).
    static Vector3[] Stage4bRoute()
    {
        return new Vector3[]
        {
            new Vector3(-13.0f, 2.6f, 5.9f),
            new Vector3(-8.0f, 2.5f, 6.0f),
            new Vector3(-6.6f, 1.6f, 5.2f),
            new Vector3(-5.9f, 0.9f, 3.4f),
            new Vector3(-5.6f, 0.6f, 1.6f),
            new Vector3(-3.0f, 0.5f, 0.8f),
            new Vector3(0.0f, 0.5f, -1.3f),
            new Vector3(3.0f, 0.5f, 0.8f),
            new Vector3(5.2f, 0.7f, 1.7f),
            new Vector3(5.3f, 0.9f, 3.5f),
            new Vector3(5.5f, 1.3f, 5.2f),
            new Vector3(6.8f, 2.0f, 6.5f),
            new Vector3(8.0f, 2.5f, 7.0f),
            new Vector3(13.0f, 2.6f, 7.2f),
        };
    }

    static bool SameRoute(Vector3[] a, Vector3[] b)
    {
        if (a == null || b == null || a.Length != b.Length)
            return false;
        for (int i = 0; i < a.Length; i++)
            if ((a[i] - b[i]).sqrMagnitude > 0.0004f)
                return false;
        return true;
    }

    /// <summary>
    /// The stage 4c values (called by Play when the scene still has the old ones, and by the upgrade menu).
    /// A route that someone moved by hand is left alone. Returns true if the route was replaced.
    /// </summary>
    public bool ApplyStage4cDefaults()
    {
        bool routeChanged = false;
        if (SameRoute(route, Stage4bRoute()))
        {
            route = DefaultRoute();
            routeChanged = true;
        }
        if (Mathf.Abs(speedScale - 1.25f) < 0.001f)
            speedScale = 1.0f;                 // slower now that touching it can petrify (it was 1.25)
        if (Mathf.Abs(undulation - 0.2f) < 0.001f)
            undulation = 0.15f;                // a smaller wriggle: the thick body stays clear of the pillars
        settingsVersion = 3;
        return routeChanged;
    }

    // ---------------------------------------------------------------- set up

    void Awake()
    {
        if (settingsVersion < 3)
            ApplyStage4cDefaults();
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room == null)
            m_Room = GetComponentInParent<SnakeRoomController>();
        BuildParts();
        if (tail != null)
            tail.gameObject.SetActive(false);
        if (skin != null)
            skin.SetVisible(false);
    }

    bool m_StoneFrozen;

    // Stage 11: switches the tail's colliders (the same rule as when the parts are built).
    void SetPartColliders(bool on)
    {
        if (m_Parts == null)
            return;
        foreach (var part in m_Parts)
        {
            var c = part != null ? part.GetComponent<Collider>() : null;
            if (c != null)
                c.enabled = on && blockPlayer && (!atmosphereOnly || solidObstacle);
        }
    }

    void OnDestroy()
    {
        if (m_Parts == null)
            return;
        foreach (var part in m_Parts)
            if (part != null)
            {
                var c = part.GetComponent<Collider>();
                if (c != null)
                    s_Colliders.Remove(c);
            }
    }

    void BuildParts()
    {
        if (tail == null)
        {
            enabled = false;
            return;
        }
        var list = new List<Transform>();
        foreach (Transform child in tail)
            if (child.GetComponent<Renderer>() != null)
                list.Add(child);
        if (list.Count == 0)
        {
            Debug.LogWarning("[SnakeRoom] TailPass: the Tail object has no parts, so the tail is off.");
            enabled = false;
            return;
        }
        int wanted = EffectivePartCount;
        GameObject template = list[0].gameObject;
        while (list.Count < wanted)
        {
            var copy = Instantiate(template, tail);
            copy.name = "TailPart_" + list.Count;
            list.Add(copy.transform);
        }
        for (int i = wanted; i < list.Count; i++)
            list[i].gameObject.SetActive(false);          // extra parts of an older, longer tail stay off

        m_Parts = new Transform[wanted];
        m_Renderers = new Renderer[wanted];
        m_Radius = new float[wanted];
        m_Cur = new Vector3[wanted];
        m_Next = new Vector3[wanted];
        for (int i = 0; i < wanted; i++)
        {
            // stage 5b: the thin tip thickens over the first "Part Count" parts only (as before); the extra parts that make the tail
            // long enough to fill the room from hole to hole all have the full body width
            float u = Mathf.Min(1f, i / (Mathf.Max(4, partCount) - 1f));
            float size = Mathf.Lerp(tipSize, bodySize, Mathf.Pow(u, 0.7f));
            Transform part = list[i];
            part.gameObject.SetActive(true);
            part.localScale = Vector3.one * size;          // the parts are spheres of diameter 1 (radius 0.5)
            m_Parts[i] = part;
            m_Radius[i] = size * 0.5f;
            var r = part.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = !SkinOn;                          // stage 5a: the smooth skin is drawn instead of the round parts
            m_Renderers[i] = r;
            var c = part.GetComponent<SphereCollider>();
            if (c == null)
                c = part.gameObject.AddComponent<SphereCollider>();
            c.radius = 0.5f;
            c.enabled = blockPlayer && (!atmosphereOnly || solidObstacle);
            s_Colliders.Add(c);
        }
    }

    // ---------------------------------------------------------------- the path

    void BuildPath(bool reverse)
    {
        int n = route.Length;
        var pts = new Vector3[n];
        for (int i = 0; i < n; i++)
            pts[i] = transform.TransformPoint(route[reverse ? n - 1 - i : i]);
        m_StartHole = pts[1];
        m_EndHole = pts[n - 2];
        m_StartHatch = FindHatch(m_StartHole);          // stage 4e: the hatches at the two holes open for the tail
        m_EndHatch = FindHatch(m_EndHole);
        m_FloorY = transform.position.y;          // the floor's top is at the room's own height

        const int Sub = 10;
        var samples = new List<Vector3>();
        for (int i = 0; i < n - 1; i++)
        {
            Vector3 p0 = i > 0 ? pts[i - 1] : 2f * pts[0] - pts[1];
            Vector3 p1 = pts[i];
            Vector3 p2 = pts[i + 1];
            Vector3 p3 = i + 2 < n ? pts[i + 2] : 2f * pts[n - 1] - pts[n - 2];
            for (int k = 0; k < Sub; k++)
                samples.Add(CatmullRom(p0, p1, p2, p3, k / (float)Sub));
        }
        samples.Add(pts[n - 1]);
        m_Samples = samples.ToArray();
        m_Cum = new float[m_Samples.Length];
        for (int i = 1; i < m_Samples.Length; i++)
            m_Cum[i] = m_Cum[i - 1] + Vector3.Distance(m_Samples[i], m_Samples[i - 1]);
        m_Length = m_Cum[m_Cum.Length - 1];
        m_StartS = m_Cum[Mathf.Min(Sub, m_Cum.Length - 1)];
        m_EndS = m_Cum[Mathf.Min(Sub * (n - 2), m_Cum.Length - 1)];
        m_StartDir = (m_Samples[1] - m_Samples[0]).normalized;
        m_EndDir = (m_Samples[m_Samples.Length - 1] - m_Samples[m_Samples.Length - 2]).normalized;
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    Vector3 PointAt(float s, out Vector3 tangent)
    {
        int n = m_Samples.Length;
        if (s <= 0f)
        {
            tangent = m_StartDir;
            return m_Samples[0] + m_StartDir * s;           // behind the start: on the line through the hole, outside the room
        }
        if (s >= m_Length)
        {
            tangent = m_EndDir;
            return m_Samples[n - 1] + m_EndDir * (s - m_Length);
        }
        int lo = 0, hi = n - 1;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (m_Cum[mid] <= s)
                lo = mid;
            else
                hi = mid;
        }
        float seg = m_Cum[hi] - m_Cum[lo];
        float t = seg > 0.00001f ? (s - m_Cum[lo]) / seg : 0f;
        tangent = m_Samples[hi] - m_Samples[lo];
        tangent = tangent.sqrMagnitude > 0.000001f ? tangent.normalized : m_StartDir;
        return Vector3.Lerp(m_Samples[lo], m_Samples[hi], t);
    }

    /// <summary>Where every part is when the tip is at distance sHead along the path (parts follow along the same path).</summary>
    void Place(float sHead, float wave, Vector3[] result)
    {
        int n = m_Parts.Length;
        var cam = Camera.main;
        bool avoid = atmosphereOnly && !solidObstacle && cam != null;
        Vector3 viewer = avoid ? cam.transform.position : Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = PointAt(sHead - i * partSpacing, out Vector3 tangent);
            Vector3 side = new Vector3(-tangent.z, 0f, tangent.x);
            if (side.sqrMagnitude > 0.0001f)
                p += side.normalized * (Mathf.Sin(wave - i * TailWavePerPart) * undulation * (0.35f + 0.65f * i / (n - 1f)));
            if (avoid)
                p = PushAwayFromViewer(p, m_Radius[i], viewer);
            p.y = Mathf.Max(p.y, m_FloorY + m_Radius[i]);       // never sinks into the floor
            result[i] = p;
        }
    }

    // Stage 4e (atmosphere mode): a part that would come closer than its own skin plus visualClearance to the player's head is moved
    // sideways, away from the player, so the body bends round them and never passes through the body or the camera. Parts that pass
    // overhead (above the head) are left alone. It only moves what is drawn: nothing here touches the player.
    Vector3 PushAwayFromViewer(Vector3 p, float radius, Vector3 viewer)
    {
        if (p.y - radius > viewer.y + 0.1f)
            return p;
        Vector3 flat = p - viewer;
        flat.y = 0f;
        float need = radius + Mathf.Max(0.2f, visualClearance);
        float d = flat.magnitude;
        if (d >= need)
            return p;
        Vector3 away = d > 0.01f ? flat / d : Vector3.right;
        return new Vector3(viewer.x + away.x * need, p.y, viewer.z + away.z * need);
    }

    SnakeHatch FindHatch(Vector3 world)
    {
        return m_Room != null && m_Room.basilisk != null ? m_Room.basilisk.HatchNear(world, 3f) : null;
    }

    // The hatch at a hole is open while the tail is passing through it (a little before, and until the last part is through).
    void UpdateHatches()
    {
        if (m_StartHatch == null && m_EndHatch == null)
            return;
        float last = m_S - (m_Parts.Length - 1) * partSpacing;          // where the last part is along the route
        Drive(m_StartHatch, m_S > m_StartS - 5f && last < m_StartS + 1.2f);
        Drive(m_EndHatch, m_S > m_EndS - 6f && last < m_EndS + 1.5f);
    }

    static void Drive(SnakeHatch hatch, bool open)
    {
        if (hatch == null)
            return;
        if (open)
            hatch.Open();
        else
            hatch.Close();
    }

    void Apply(Vector3[] positions)
    {
        for (int i = 0; i < m_Parts.Length; i++)
            m_Parts[i].position = positions[i];
    }

    // ---------------------------------------------------------------- playing

    /// <summary>Starts a pass (a random direction). False = not now (it is already moving).</summary>
    // ---------------------------------------------------------------- stage 7: leaving quickly instead of vanishing

    [Header("Stage 7 - leaving quickly")]
    [Tooltip("When the tail has to get out of the way (the snake wakes up, or the shield was placed) it slides into the nearest hole this many times faster instead of disappearing on the spot.")]
    public float withdrawSpeedMultiplier = 3.2f;
    bool m_Withdrawing;

    /// <summary>True while the tail is hurrying out of the room (stage 7).</summary>
    public bool IsWithdrawing => m_Playing && m_Withdrawing;

    /// <summary>
    /// Stage 7: instead of Stop() (the tail vanished in the middle of the room), the tail picks the way out that is shorter (on along the route, or back
    /// the way it came) and slides there much faster. The normal end of a pass then closes the hatch and switches it off, inside the wall.
    /// </summary>
    public void Withdraw()
    {
        if (!m_Playing)
            return;
        if (m_Withdrawing)
            return;
        if (m_Parts == null || m_Parts.Length == 0)
        {
            End();
            return;
        }
        float lastPart = m_S - (m_Parts.Length - 1) * partSpacing;
        float toEnd = Mathf.Max(0f, Mathf.Min(m_Length + 1f, m_EndS + 2.2f) - lastPart);       // metres until the whole tail is inside the exit hole
        float toStart = Mathf.Max(0f, m_S + 0.5f);                                          // metres until the tip is back inside the entry hole
        m_Dir = (m_Dir > 0f ? toEnd <= toStart * 1.6f : toEnd * 1.6f <= toStart) ? 1f : -1f;
        m_Stall = 0f;
        m_Withdrawing = true;
    }

    public bool Play()
    {
        return PlayTowards(Vector3.zero, false);
    }

    /// <summary>
    /// Stage 8: the same as Play(), but the tail leaves the room through the hole that is nearest to "exitNear" (a world point). The controller passes the hole
    /// the head just went into: the body follows the head, so the tail slides across the room and into the same side, as one snake.
    /// </summary>
    public bool PlayTowards(Vector3 exitNear, bool useExit)
    {
        m_Withdrawing = false;
        if (m_Playing || m_Parts == null || route == null || route.Length < 4)
            return false;
        bool reverse = Random.value < 0.5f;
        if (useExit)
        {
            int last = route.Length - 2;
            float forwardExit = Vector3.Distance(transform.TransformPoint(route[last]), exitNear);     // the exit when played from the first point
            float reverseExit = Vector3.Distance(transform.TransformPoint(route[1]), exitNear);       // the exit when played backwards
            reverse = reverseExit < forwardExit;
        }
        BuildPath(reverse);
        // The head is out near the tail's route (or its holes): wait, the head and the tail must never overlap.
        m_Playing = true;                    // (PathNear only answers while "playing")
        bool headInTheWay = m_Room != null && m_Room.basilisk != null && m_Room.basilisk.HeadInTheWayOf(this);
        m_Playing = false;
        if (headInTheWay)
            return false;
        m_S = 0f;
        m_Velocity = 0f;
        m_Dir = 1f;
        m_Stall = 0f;
        m_Contact = 0f;
        m_Warned = false;
        Danger = 0f;
        m_Wave = Random.value * 6.28f;
        m_Playing = true;
        if (m_StoneFrozen)
        {
            m_StoneFrozen = false;
            SetPartColliders(true);
        }
        tail.position = transform.position;
        tail.rotation = Quaternion.identity;
        tail.gameObject.SetActive(true);
        Place(m_S, m_Wave, m_Cur);
        Apply(m_Cur);
        if (skin != null)
        {
            skin.SetVisible(SkinOn);
            if (SkinOn)
                skin.Rebuild();
        }
        UpdateHatches();
        SnakeRoomSound.Play(m_Samples[Mathf.Min(m_Samples.Length - 1, 12)], 0.8f);
        return true;
    }

    // Stage 5a: the smooth skin follows the parts (after they have moved this frame).
    void LateUpdate()
    {
        if (m_Playing && skin != null && SkinOn)
            skin.Rebuild();
    }

    void Update()
    {
        if (!m_Playing)
            return;
        // Stage 11: the snake is stone, so its tail is stone too: it stays exactly where it is and does not move at all.
        // (Its colliders are switched off, so a stone tail can never block the way to the gate. They come back with the next pass.)
        if (m_Room != null && m_Room.basilisk != null && m_Room.basilisk.IsStone)
        {
            if (!m_StoneFrozen)
            {
                m_StoneFrozen = true;
                SetPartColliders(false);
            }
            return;
        }
        // The player left the room (e.g. through the open gate): the tail simply vanishes, the next one comes later.
        if (m_Room != null && !m_Room.PlayerInside)
        {
            End();
            return;
        }
        float dt = Time.deltaTime;
        float boost = m_Withdrawing ? Mathf.Max(1f, withdrawSpeedMultiplier) : 1f;      // stage 7: a withdrawing tail slides quickly into the nearest hole
        float wanted = speed * speedScale * m_Dir * boost;
        m_Velocity = Mathf.MoveTowards(m_Velocity, wanted, speed * 2f * boost * dt);
        float nextS = m_S + m_Velocity * dt;
        float nextWave = m_Wave + waveSpeed * dt;
        Place(nextS, nextWave, m_Next);

        bool pressing = !atmosphereOnly && !solidObstacle && WouldTouchPlayer(m_Next, m_Cur);      // (atmosphere mode: the body bends round the player instead of stopping)
        if (pressing)
        {
            // Something is in the way: stand still (the wriggle stops too), and slide back out if it stays that way.
            // (If the player is in danger the contact timer below decides first; the slide back is for the safe places.)
            m_Velocity = 0f;
            m_Stall += dt;
            if (m_Stall >= stallSeconds)
            {
                m_Dir = -m_Dir;
                m_Stall = 0f;
            }
        }
        else
        {
            m_Stall = Mathf.Max(0f, m_Stall - dt);
            m_S = nextS;
            m_Wave = nextWave;
            var swap = m_Cur;
            m_Cur = m_Next;
            m_Next = swap;
            Apply(m_Cur);
        }

        // Stage 4c: pressing against the player (the tail had to stop in front of them) or touching them counts as contact.
        UpdateContact(pressing || PlayerTouching(m_Cur), dt);

        UpdateHatches();
        // (stage 5b: it is over when the last part is a couple of metres inside the exit hole, behind the wall; the rest of the route is outside)
        float lastPart = m_S - (m_Parts.Length - 1) * partSpacing;
        bool leftForwards = m_Dir > 0f && (lastPart >= m_Length + 1f || lastPart >= m_EndS + 2.2f);
        bool leftBackwards = m_Dir < 0f && m_S <= -0.5f;
        if (leftForwards || leftBackwards)
            End();
    }

    // ---------------------------------------------------------------- danger (stage 4c)

    /// <summary>Can the tail hurt the player right now? Not in the safe start area, in the ending, after the win, or during a reset.</summary>
    bool CanHurt()
    {
        if (atmosphereOnly || solidObstacle || !harmful || m_Room == null || !m_Room.TailMayHurt)
            return false;
        return !m_Room.InSpawnSafeArea(SnakeRoomUtil.PlayerHead());
    }

    // Is the skin of any part closer than touchDistance to the player's head (flat)? Parts passing overhead do not count.
    bool PlayerTouching(Vector3[] current)
    {
        Vector3 head = SnakeRoomUtil.PlayerHead();
        for (int i = 0; i < current.Length; i++)
        {
            if (current[i].y - m_Radius[i] > head.y + 0.1f)
                continue;
            if (FlatDistance(current[i], head) - m_Radius[i] < touchDistance)
                return true;
        }
        return false;
    }

    void UpdateContact(bool touching, float dt)
    {
        if (m_Room != null && m_Room.basilisk != null && m_Room.basilisk.IsEnding)
        {
            if (m_Contact > 0f || m_Warned || Danger > 0f)
                ClearDanger();                 // the final petrification: the player is safe, at once
            return;
        }
        if (touching && CanHurt())
            m_Contact += dt;
        else
            m_Contact = Mathf.Max(0f, m_Contact - dt * Mathf.Max(0.1f, contactRecovery));

        float kill = Mathf.Max(0.2f, contactSeconds);
        float warn = Mathf.Clamp(warnAfterSeconds, 0.05f, kill * 0.9f);
        Danger = m_Contact > warn ? Mathf.Clamp01((m_Contact - warn) / (kill - warn)) * 0.85f : 0f;

        if (m_Contact >= warn && !m_Warned)
        {
            m_Warned = true;
            SnakeRoomSound.Play(NearestPartToPlayer(), 0.8f);       // a hiss right next to the player
            SnakeRoomUtil.Buzz(0.4f, 0.12f);
            ShowWarning();
        }
        else if (m_Contact < warn * 0.5f)
        {
            m_Warned = false;
            EndWarning(true);                  // free of the tail: the warning goes, the shield's instruction comes back
        }
        if (m_Contact >= warn && Time.time >= m_NextPulse)
        {
            m_NextPulse = Time.time + Mathf.Lerp(0.35f, 0.12f, Danger);     // the buzzing speeds up
            SnakeRoomUtil.Buzz(Mathf.Lerp(0.15f, 0.45f, Danger), 0.05f);
        }

        if (m_Contact >= kill)
        {
            m_Contact = 0f;
            Danger = 0f;
            m_Warned = false;
            m_Room.PlayerPetrified("TAIL (held by the tail " + kill.ToString("0.0") + " s)");         // the same petrify + reset as the snake's beams
        }
    }

    // The warning message has priority over the shield's instruction (which gives way and comes back later).
    // Any other message on screen is left alone.
    void ShowWarning()
    {
        if (string.IsNullOrEmpty(warnHint) || Time.time < m_NextHint)
            return;
        bool busy = GameHUD.Instance != null && GameHUD.Instance.IsShowingMessage;
        if (busy)
        {
            var shield = m_Room != null ? m_Room.shield : null;
            if (shield == null || !shield.InterruptInstruction())
                return;
        }
        m_NextHint = Time.time + Mathf.Max(1f, hintCooldownSeconds);
        m_HintShownAt = Time.time;
        m_HintPending = true;
        SnakeRoomUtil.Say(warnHint, hintSeconds);
    }

    // The player is free (or the tail left / the ending began): remove our message if it is still up, bring the instruction back.
    void EndWarning(bool resumeInstruction)
    {
        if (!m_HintPending)
            return;
        m_HintPending = false;
        if (GameHUD.Instance != null && GameHUD.Instance.IsShowingMessage && Time.time - m_HintShownAt < hintSeconds + 0.5f)
            GameHUD.Instance.DismissMessage();
        var shield = m_Room != null ? m_Room.shield : null;
        if (shield != null && resumeInstruction && !m_Room.IsDead)
            shield.ResumeInstruction();
    }

    Vector3 NearestPartToPlayer()
    {
        Vector3 head = SnakeRoomUtil.PlayerHead();
        Vector3 best = m_Cur != null && m_Cur.Length > 0 ? m_Cur[0] : head;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < m_Cur.Length; i++)
        {
            float d = (m_Cur[i] - head).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = m_Cur[i];
            }
        }
        return best;
    }

    // A part that would get closer to the player than "clearance" (and closer than it is now) stops the whole tail.
    bool WouldTouchPlayer(Vector3[] next, Vector3[] current)
    {
        Vector3 head = SnakeRoomUtil.PlayerHead();
        for (int i = 0; i < next.Length; i++)
        {
            if (next[i].y - m_Radius[i] > head.y + 0.1f)
                continue;                                           // passing overhead (the arch near a hole)
            float after = FlatDistance(next[i], head) - m_Radius[i];
            float before = FlatDistance(current[i], head) - m_Radius[i];
            if (after < clearance && after < before - 0.001f)
                return true;
        }
        return false;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void End()
    {
        m_Withdrawing = false;
        m_Playing = false;
        m_Contact = 0f;
        m_Warned = false;
        Danger = 0f;
        EndWarning(true);
        if (m_StartHatch != null)
            m_StartHatch.Close();
        if (m_EndHatch != null)
            m_EndHatch.Close();
        m_StartHatch = m_EndHatch = null;
        if (tail != null)
            tail.gameObject.SetActive(false);
        if (skin != null)
            skin.SetVisible(false);
    }

    public void Stop()
    {
        End();
    }

    void OnDrawGizmosSelected()
    {
        if (route == null)
            return;
        Gizmos.color = Color.cyan;
        for (int i = 0; i < route.Length; i++)
        {
            Vector3 p = transform.TransformPoint(route[i]);
            Gizmos.DrawWireSphere(p, 0.25f);
            if (i > 0)
                Gizmos.DrawLine(transform.TransformPoint(route[i - 1]), p);
        }
    }
}
