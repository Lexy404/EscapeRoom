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

    static readonly HashSet<Collider> s_Colliders = new HashSet<Collider>();

    Transform[] m_Parts;
    Renderer[] m_Renderers;
    float[] m_Radius;
    Vector3[] m_Cur, m_Next;
    Vector3[] m_Samples;
    float[] m_Cum;
    float m_Length, m_S, m_Velocity, m_Dir, m_Stall, m_Wave, m_FloorY;
    Vector3 m_StartDir, m_EndDir, m_StartHole, m_EndHole;
    bool m_Playing;

    public bool IsPlaying { get { return m_Playing; } }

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

    static Vector3[] DefaultRoute()
    {
        // Left hole -> between the left pillars -> round the pedestal -> between the right pillars -> right hole.
        // (Played in either direction.)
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

    // ---------------------------------------------------------------- set up

    void Awake()
    {
        BuildParts();
        if (tail != null)
            tail.gameObject.SetActive(false);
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
        int wanted = Mathf.Max(4, partCount);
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
            float u = i / (wanted - 1f);
            float size = Mathf.Lerp(tipSize, bodySize, Mathf.Pow(u, 0.7f));
            Transform part = list[i];
            part.gameObject.SetActive(true);
            part.localScale = Vector3.one * size;          // the parts are spheres of diameter 1 (radius 0.5)
            m_Parts[i] = part;
            m_Radius[i] = size * 0.5f;
            var r = part.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            m_Renderers[i] = r;
            var c = part.GetComponent<SphereCollider>();
            if (c == null)
                c = part.gameObject.AddComponent<SphereCollider>();
            c.radius = 0.5f;
            c.enabled = blockPlayer;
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
        for (int i = 0; i < n; i++)
        {
            Vector3 p = PointAt(sHead - i * partSpacing, out Vector3 tangent);
            Vector3 side = new Vector3(-tangent.z, 0f, tangent.x);
            if (side.sqrMagnitude > 0.0001f)
                p += side.normalized * (Mathf.Sin(wave - i * 0.65f) * undulation * (0.35f + 0.65f * i / (n - 1f)));
            p.y = Mathf.Max(p.y, m_FloorY + m_Radius[i]);       // never sinks into the floor
            result[i] = p;
        }
    }

    void Apply(Vector3[] positions)
    {
        for (int i = 0; i < m_Parts.Length; i++)
            m_Parts[i].position = positions[i];
    }

    // ---------------------------------------------------------------- playing

    /// <summary>Starts a pass (a random direction). False = not now (it is already moving).</summary>
    public bool Play()
    {
        if (m_Playing || m_Parts == null || route == null || route.Length < 4)
            return false;
        BuildPath(Random.value < 0.5f);
        m_S = 0f;
        m_Velocity = 0f;
        m_Dir = 1f;
        m_Stall = 0f;
        m_Wave = Random.value * 6.28f;
        m_Playing = true;
        tail.position = transform.position;
        tail.rotation = Quaternion.identity;
        tail.gameObject.SetActive(true);
        Place(m_S, m_Wave, m_Cur);
        Apply(m_Cur);
        SnakeRoomSound.Play(m_Samples[Mathf.Min(m_Samples.Length - 1, 12)], 0.8f);
        return true;
    }

    void Update()
    {
        if (!m_Playing)
            return;
        float dt = Time.deltaTime;
        float wanted = speed * speedScale * m_Dir;
        m_Velocity = Mathf.MoveTowards(m_Velocity, wanted, speed * 2f * dt);
        float nextS = m_S + m_Velocity * dt;
        float nextWave = m_Wave + waveSpeed * dt;
        Place(nextS, nextWave, m_Next);

        if (WouldTouchPlayer(m_Next, m_Cur))
        {
            // Something is in the way: stand still (the wriggle stops too), and slide back out if it stays that way.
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

        bool leftForwards = m_Dir > 0f && m_S - (m_Parts.Length - 1) * partSpacing >= m_Length + 1f;
        bool leftBackwards = m_Dir < 0f && m_S <= -0.5f;
        if (leftForwards || leftBackwards)
            End();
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
        m_Playing = false;
        if (tail != null)
            tail.gameObject.SetActive(false);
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
