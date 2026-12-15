using UnityEngine;

/// <summary>
/// Devil's Snare: living vines that hate light. A vine that the Lumos beam touches slides back towards its root;
/// when the light has been gone for a moment it creeps out again. Put several on one object: each vine is a path
/// (local points, root first) and reacts on its own. Other scripts ask <see cref="Coverage"/> ("how much is still
/// covered?"), e.g. <see cref="SpellBook"/>. <see cref="Withdraw"/> sends the vines away for good.
/// The mesh is rebuilt on the CPU only while the player is near and looking; the MeshFilter keeps a saved, fully
/// grown mesh so the vines are visible in the editor too.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(AudioSource))]
public class DevilsSnare : MonoBehaviour
{
    [System.Serializable]
    public class Vine
    {
        [Tooltip("Path in local space, from the root to the tip.")]
        public Vector3[] points;
        public float radius = 0.02f;
        [Tooltip("The part that stays visible when the vine has fled (0..1).")]
        [Range(0f, 1f)] public float rest = 0.15f;
    }

    [SerializeField] private Vine[] vines = new Vine[0];

    [Header("Light")]
    [Tooltip("Beam strength (0..1) a vine cannot stand.")]
    [SerializeField] private float threshold = 0.3f;
    [SerializeField] private float maxDistance = 5f;
    [Tooltip("Vines in front of these: while they hang in the beam's way, the light does not get through.")]
    [SerializeField] private DevilsSnare shield;

    [Header("Movement")]
    [Tooltip("Seconds for a whole vine to flee.")]
    [SerializeField] private float fleeSeconds = 1.3f;
    [Tooltip("Seconds in the dark before it dares to come back.")]
    [SerializeField] private float returnDelay = 3.6f;
    [Tooltip("Seconds for a whole vine to creep back.")]
    [SerializeField] private float returnSeconds = 6f;
    [SerializeField] private float writhe = 0.012f;

    [Tooltip("Optional: stops the player while the vines are closed.")]
    [SerializeField] private Collider blocker;

    const int PathSamples = 40, Rings = 24, Sides = 6, RingVerts = Sides + 1;

    class State
    {
        public Vector3[] path, normal;
        public float length, extension = 1f, dark = 10f, fear, phase;
    }

    static readonly float[] s_Cos = new float[RingVerts], s_Sin = new float[RingVerts];

    State[] m_States;
    Mesh m_Mesh;
    Vector3[] m_Vertices, m_Normals;
    Vector2[] m_UVs;
    MeshRenderer m_Renderer;
    AudioSource m_Audio;
    bool m_Withdrawn, m_WithdrawWhenSeen, m_Moved, m_WasVisible;

    /// <summary>How much the vines are grown out: 1 = all the way, 0 = all have fled.</summary>
    public float Coverage { get; private set; } = 1f;

    /// <summary>The vines flee and never come back (the puzzle is over).</summary>
    public void Withdraw() => m_Withdrawn = true;

    /// <summary>The same, but only once the player looks this way, so they see the vines flee.</summary>
    public void WithdrawWhenSeen() => m_WithdrawWhenSeen = true;

    /// <summary>Fully grown again at once, as at the start (the player was caught and sent back).</summary>
    public void Regrow()
    {
        if (m_Withdrawn)
            return;
        foreach (var s in m_States)
        {
            s.extension = 1f;
            s.fear = 0f;
            s.dark = 10f;
        }
        m_Moved = true;
    }

    void Awake()
    {
        m_Renderer = GetComponent<MeshRenderer>();
        m_Audio = GetComponent<AudioSource>();
        m_Audio.clip = DungeonSounds.VineRustle(3f, 5);
        m_Audio.loop = true;
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 0.8f;
        m_Audio.maxDistance = 10f;
        m_Audio.volume = 0f;
        Prepare();
        GetComponent<MeshFilter>().sharedMesh = m_Mesh;
    }

    void OnDestroy()
    {
        if (m_Mesh != null)
            Destroy(m_Mesh);
    }

    /// <summary>The fully grown vines as a mesh, to save with the prefab (editor tools).</summary>
    public Mesh BuildGrownMesh()
    {
        Prepare();
        return m_Mesh;
    }

    public void SetVines(Vine[] list) => vines = list;

    void Update()
    {
        var cam = Camera.main;
        float cameraDistance = cam != null ? Vector3.Distance(cam.transform.position, m_Renderer.bounds.ClosestPoint(cam.transform.position)) : 0f;
        bool near = cameraDistance < maxDistance + 2f;
        bool visible = m_Renderer.isVisible;
        if (m_WithdrawWhenSeen && visible)
            m_Withdrawn = true;
        bool lightReaches = near && WandLighting.IsOn;
        float fleeing = 0f, creeping = 0f, sum = 0f;
        float dt = Time.deltaTime;

        for (int v = 0; v < m_States.Length; v++)
        {
            var s = m_States[v];
            float rest = vines[v].rest;
            float light = m_Withdrawn ? 1f : lightReaches ? LightOn(s, rest) : 0f;
            if (light >= threshold)
            {
                s.dark = 0f;
                s.fear = Mathf.MoveTowards(s.fear, 1f, dt * 6f);
                if (s.extension > rest)
                    fleeing = Mathf.Max(fleeing, s.fear);
                s.extension = Mathf.MoveTowards(s.extension, rest, dt * s.fear / fleeSeconds);
            }
            else
            {
                s.dark += dt;
                s.fear = Mathf.MoveTowards(s.fear, 0f, dt * 1.5f);
                // A little light where it wants to go is enough to make it wait.
                if (s.dark > returnDelay && s.extension < 1f && light < threshold * 0.3f)
                {
                    s.extension = Mathf.MoveTowards(s.extension, 1f, dt / returnSeconds);
                    creeping = 1f;
                }
            }
            sum += Mathf.InverseLerp(rest, 1f, s.extension);
        }
        Coverage = m_States.Length > 0 ? sum / m_States.Length : 0f;

        UpdateSound(Mathf.Max(fleeing, creeping * 0.3f), fleeing > 0f ? 1.1f : 0.75f);
        UpdateBlocker(cam);
        m_Moved |= fleeing > 0f || creeping > 0f;
        bool appeared = visible && !m_WasVisible;
        m_WasVisible = visible;
        if (!visible)
            return;
        // Slow writhing is fine at half the frame rate (a quarter from a distance); fleeing is not. Far away only what
        // has changed is rebuilt.
        int every = (near && fleeing > 0f) || (appeared && m_Moved) ? 1 : near && (creeping > 0f || cameraDistance < 2.5f) ? 2 : near || m_Moved ? 4 : 0;
        if (every > 0 && (Time.frameCount + (GetEntityId().GetHashCode() & 0xff)) % every == 0)
        {
            Rebuild(Time.time);
            m_Moved = false;
        }
    }

    void UpdateSound(float volume, float pitch)
    {
        m_Audio.volume = Mathf.MoveTowards(m_Audio.volume, volume * 0.8f, Time.deltaTime * 3f);
        if (volume > 0f)
            m_Audio.pitch = Mathf.MoveTowards(m_Audio.pitch, pitch, Time.deltaTime * 2f);
        if (m_Audio.volume > 0.001f && !m_Audio.isPlaying)
            m_Audio.Play();
        else if (m_Audio.volume <= 0.001f && m_Audio.isPlaying)
            m_Audio.Pause();
    }

    void UpdateBlocker(Camera cam)
    {
        if (blocker == null)
            return;
        bool closed = Coverage > 0.45f;
        if (closed == blocker.enabled)
            return;
        // Never close on top of the player: wait until they have stepped away.
        if (closed && cam != null && Physics.CheckBox(blocker.transform.TransformPoint(((BoxCollider)blocker).center),
                Vector3.Scale(((BoxCollider)blocker).size * 0.5f, blocker.transform.lossyScale) + Vector3.one * 0.1f,
                blocker.transform.rotation, 1 << 2))
            return;
        blocker.enabled = closed;
    }

    /// <summary>The strongest beam on the part of the vine that is out, and just ahead of its tip.</summary>
    float LightOn(State s, float rest)
    {
        float best = 0f;
        float end = Mathf.Min(1f, s.extension + 0.08f);
        for (int i = 0; i <= 8; i++)
        {
            var p = transform.TransformPoint(PathPoint(s, Mathf.Lerp(rest, end, i / 8f)));
            if ((p - WandLighting.Position).sqrMagnitude > maxDistance * maxDistance)
                continue;
            float light = WandLighting.BeamIllumination(p);
            if (light > best && (shield == null || !shield.Blocks(WandLighting.Position, p)) && !LightBarrier.Hides(p))
                best = light;
        }
        return best;
    }

    /// <summary>Is there a vine between two points (world space)?</summary>
    public bool Blocks(Vector3 from, Vector3 to)
    {
        from = transform.InverseTransformPoint(from);
        to = transform.InverseTransformPoint(to);
        var line = to - from;
        float length2 = Mathf.Max(line.sqrMagnitude, 1e-6f);
        for (int v = 0; v < m_States.Length; v++)
        {
            var s = m_States[v];
            float reach = vines[v].radius + 0.035f;
            for (int i = 0; i <= 16; i++)
            {
                var p = PathPoint(s, s.extension * i / 16f);
                float k = Vector3.Dot(p - from, line) / length2;
                if (k > 0f && k < 1f && (from + line * k - p).sqrMagnitude < reach * reach)
                    return true;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- mesh

    void Prepare()
    {
        for (int i = 0; i < RingVerts; i++)
        {
            float a = i * Mathf.PI * 2f / Sides;
            s_Cos[i] = Mathf.Cos(a);
            s_Sin[i] = Mathf.Sin(a);
        }

        m_States = new State[vines.Length];
        int vineVerts = Rings * RingVerts;
        m_Vertices = new Vector3[vines.Length * vineVerts];
        m_Normals = new Vector3[m_Vertices.Length];
        m_UVs = new Vector2[m_Vertices.Length];
        var triangles = new int[vines.Length * (Rings - 1) * Sides * 6];
        int t = 0;
        for (int v = 0; v < vines.Length; v++)
        {
            m_States[v] = BuildPath(vines[v].points, v);
            for (int r = 0; r < Rings - 1; r++)
                for (int k = 0; k < Sides; k++)
                {
                    int a = v * vineVerts + r * RingVerts + k;
                    int c = a + RingVerts;
                    triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = c;
                    triangles[t++] = a + 1; triangles[t++] = c + 1; triangles[t++] = c;
                }
        }

        Fill(0f);
        m_Mesh = new Mesh { name = "DevilsSnare" };
        m_Mesh.MarkDynamic();
        m_Mesh.vertices = m_Vertices;
        m_Mesh.normals = m_Normals;
        m_Mesh.uv = m_UVs;
        m_Mesh.triangles = triangles;
        m_Mesh.RecalculateBounds();
        var bounds = m_Mesh.bounds;
        bounds.Expand(0.15f);
        m_Mesh.bounds = bounds;
    }

    /// <summary>A smooth curve through the points, resampled at equal distances, with a frame that does not twist.</summary>
    static State BuildPath(Vector3[] points, int seed)
    {
        const int fine = 12;
        int n = (points.Length - 1) * fine + 1;
        var dense = new Vector3[n];
        var distance = new float[n];
        for (int i = 0; i < n; i++)
        {
            int k = Mathf.Min(i / fine, points.Length - 2);
            float u = (i - k * fine) / (float)fine;
            var p0 = points[Mathf.Max(k - 1, 0)];
            var p1 = points[k];
            var p2 = points[k + 1];
            var p3 = points[Mathf.Min(k + 2, points.Length - 1)];
            dense[i] = 0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u
                + (3f * p1 - p0 - 3f * p2 + p3) * u * u * u);
            distance[i] = i == 0 ? 0f : distance[i - 1] + Vector3.Distance(dense[i], dense[i - 1]);
        }

        var s = new State
        {
            path = new Vector3[PathSamples],
            normal = new Vector3[PathSamples],
            length = distance[n - 1],
            phase = seed * 2.399f,
        };
        int at = 0;
        for (int i = 0; i < PathSamples; i++)
        {
            float d = s.length * i / (PathSamples - 1);
            while (at < n - 2 && distance[at + 1] < d)
                at++;
            s.path[i] = Vector3.Lerp(dense[at], dense[at + 1], Mathf.InverseLerp(distance[at], distance[at + 1], d));
        }
        var tangent = (s.path[1] - s.path[0]).normalized;
        var normal = MeshBuilder.AnyPerpendicular(tangent);
        for (int i = 0; i < PathSamples; i++)
        {
            var next = (s.path[Mathf.Min(i + 1, PathSamples - 1)] - s.path[Mathf.Max(i - 1, 0)]).normalized;
            normal = Vector3.ProjectOnPlane(Quaternion.FromToRotation(tangent, next) * normal, next).normalized;
            tangent = next;
            s.normal[i] = normal;
        }
        return s;
    }

    static Vector3 PathPoint(State s, float k)
    {
        float f = Mathf.Clamp01(k) * (PathSamples - 1);
        int i = Mathf.Min((int)f, PathSamples - 2);
        return Vector3.LerpUnclamped(s.path[i], s.path[i + 1], f - i);
    }

    void Rebuild(float time)
    {
        Fill(time);
        m_Mesh.vertices = m_Vertices;
        m_Mesh.normals = m_Normals;
        m_Mesh.uv = m_UVs;
    }

    void Fill(float time)
    {
        int at = 0;
        for (int v = 0; v < m_States.Length; v++)
        {
            var s = m_States[v];
            float radius = vines[v].radius;
            float sway = writhe * (1f + s.fear * 1.6f);
            float speed = 1f + s.fear * 2.5f;
            // A fleeing vine bunches up: shorter, so a little thicker.
            float swell = 1f + (1f - s.extension) * 0.25f;
            for (int r = 0; r < Rings; r++)
            {
                float u = r / (float)(Rings - 1);
                float k = u * s.extension;
                float f = k * (PathSamples - 1);
                int i = Mathf.Min((int)f, PathSamples - 2);
                float w = f - i;
                var centre = Vector3.LerpUnclamped(s.path[i], s.path[i + 1], w);
                var tangent = (s.path[i + 1] - s.path[i]).normalized;
                var n = Vector3.LerpUnclamped(s.normal[i], s.normal[i + 1], w).normalized;
                var b = Vector3.Cross(tangent, n);
                float amount = sway * u * Mathf.Sqrt(u);
                centre += n * (Mathf.Sin(time * 1.3f * speed + u * 5f + s.phase) * amount)
                    + b * (Mathf.Sin(time * 0.9f * speed + u * 4f + s.phase * 1.7f) * amount);
                // The tip of a vine that has pulled back curls up instead of standing out like a spike.
                float curl = (1f - s.extension) * u * u * 5f;
                float curlSize = (1f - s.extension) * u * u * 0.07f;
                centre += (n * Mathf.Sin(curl) + b * (1f - Mathf.Cos(curl))) * curlSize - tangent * (curlSize * 0.6f);
                float along = k * s.length;
                float knots = 1f + 0.16f * Mathf.Sin(along * 46f + s.phase) + 0.08f * Mathf.Sin(along * 97f);
                float rad = r == Rings - 1 ? 0.0005f : radius * swell * knots * (0.12f + 0.88f * Mathf.Pow(1f - u, 0.6f));
                float uvY = (along - s.extension * s.length) * 2.2f;
                for (int q = 0; q < RingVerts; q++)
                {
                    var dir = n * s_Cos[q] + b * s_Sin[q];
                    m_Vertices[at] = centre + dir * rad;
                    m_Normals[at] = dir;
                    m_UVs[at] = new Vector2(q / (float)Sides, uvY);
                    at++;
                }
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.3f, 0.9f, 0.3f);
        foreach (var vine in vines)
            if (vine.points != null)
                for (int i = 1; i < vine.points.Length; i++)
                    Gizmos.DrawLine(vine.points[i - 1], vine.points[i]);
    }
}
