using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

/// <summary>
/// The Devil's Snare fights back: one vine waits right behind the first curtain, and in the zone further in one after another reaches out of the walls
/// for their left hand (the right one holds the wand). Light does not stop it on its way; once it has coiled round the
/// wrist it holds the player, and then the Lumos beam on it within <see cref="escapeSeconds"/> makes it let
/// go; otherwise it jerks them up against the ceiling, vines overgrow their view, and they come to at <see cref="sendBackTo"/> with all
/// <see cref="regrown"/> vines back in place.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SnareGrabber : MonoBehaviour
{
    [Header("Where (local)")]
    [Tooltip("The player's head is inside this box = the vines attack.")]
    [SerializeField] private Bounds zone;
    [Tooltip("Where vines can come out: position = the spot on the wall, normal = away from it.")]
    [SerializeField] private Vector3[] roots;
    [SerializeField] private Vector3[] rootNormals;

    [Tooltip("The stretch right behind the first curtain (head inside this box): here one vine attacks, once per run.")]
    [SerializeField] private Bounds firstZone;

    [Header("Timing (s)")]
    [Tooltip("How long the very first vine takes to reach the hand: a little slower, so the player sees it coming.")]
    [SerializeField] private float firstReachSeconds = 0.45f;
    [SerializeField] private float reachSeconds = 0.35f;
    [SerializeField] private float firstDelay = 0.2f;
    [SerializeField] private Vector2 pause = new Vector2(1f, 2.2f);
    [Tooltip("Nobody runs past: however fast the player goes, the vine has the hand by the time they get this far (local x).")]
    [SerializeField] private float runLimit = -5.9f;
    [Tooltip("The beam has to rest on it this long.")]
    [SerializeField] private float litSeconds = 0.2f;

    [Header("The vine")]
    [SerializeField] private float threshold = 0.3f;
    [SerializeField] private float maxLength = 3.2f;
    [SerializeField] private float radius = 0.022f;

    [Header("Caught")]
    [SerializeField] private Transform sendBackTo;
    [SerializeField] private float coilSeconds = 0.22f;
    [Tooltip("From the moment it has the hand: the last chance to light it.")]
    [SerializeField] private float escapeSeconds = 3f;
    [Tooltip("Where the player ends up pinned under the stone: x, y = from..to along x, z = height of the ceiling (local).")]
    [SerializeField] private Vector3[] vaults;
    [SerializeField] private IntroSequence.Snatch snatch = new IntroSequence.Snatch { lift = 0.3f, pinned = 0.45f, dark = 2f };
    [SerializeField] private DevilsSnare[] regrown;

    const int Rings = 56, Sides = 7, RingVerts = Sides + 1, Strands = 2;
    const float PinnedGap = 0.24f; // from the eyes to the stone, the back of the body between them
    const float CoilTurns = 2.6f, CoilRadius = 0.052f, CoilLength = 0.1f;

    enum Phase { Waiting, Reaching, Fleeing, Holding }

    Phase m_Phase;
    PlayerHands m_Hands;
    IntroSequence m_Sequence;
    HapticImpulsePlayer m_Haptics;
    MeshRenderer m_Renderer;
    Mesh m_Mesh;
    Vector3[] m_Vertices, m_Normals, m_Centres;
    Vector2[] m_UVs;
    AudioSource m_Audio, m_Voice;
    SnareShroud m_Shroud;
    AudioClip m_Hiss, m_Thud, m_Slam;
    int m_Root;
    float m_Reach, m_Coil, m_Fear, m_Lit, m_Time, m_Wait, m_NextHaptic, m_Seed;
    bool m_HasAttacked, m_Withdrawn;
    bool m_FirstDone; // the attack behind the first curtain is over
    float m_Ceiling; // above the player it is dragging off
    float m_StartX, m_RunTo;
    Vector3 m_Wrist, m_WristAxis;
    Transform m_Pulled; // the head of the player it is dragging off
    Vector3 m_From, m_FromNormal; // where the vine comes out

    public bool IsAttacking => m_Phase == Phase.Reaching;
    public bool IsHolding => m_Phase == Phase.Holding;
    /// <summary>Times the vine had the hand and was made to let go.</summary>
    public int Freed { get; private set; }
    /// <summary>Times the player was dragged off.</summary>
    public int Caught { get; private set; }

    /// <summary>No more attacks (the puzzle is over).</summary>
    public void Withdraw()
    {
        m_Withdrawn = true;
        if (m_Phase == Phase.Reaching)
            Flee();
    }

    void Awake()
    {
        m_Renderer = GetComponent<MeshRenderer>();
        m_Renderer.enabled = false;
        m_Wait = firstDelay;
        m_Audio = AddSource(8f);
        m_Audio.clip = DungeonSounds.VineRustle(3f, 9);
        m_Audio.loop = true;
        m_Voice = AddSource(10f);
        m_Hiss = DungeonSounds.Hiss(23);
        m_Thud = DungeonSounds.Thud(true, 31);
        m_Slam = DungeonSounds.Thud(false, 32);
        BuildMesh();
        // Now, not when it is needed: building it costs a frame.
        m_Shroud = SnareShroud.Create(m_Renderer.sharedMaterial);
    }

    AudioSource AddSource(float maxDistance)
    {
        // On its own object: it travels with the vine.
        var go = new GameObject("VineSound");
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 0.6f;
        source.maxDistance = maxDistance;
        return source;
    }

    void OnDestroy()
    {
        if (m_Mesh != null)
            Destroy(m_Mesh);
        if (m_Shroud != null)
            Destroy(m_Shroud.gameObject);
    }

    void Update()
    {
        if (!FindPlayer(out var head))
            return;
        FindWrist();
        switch (m_Phase)
        {
            case Phase.Waiting: Wait(head); break;
            case Phase.Reaching: Reach(head); break;
            case Phase.Fleeing:
                m_Fear = 1f;
                // Off the wrist first, then back into the wall.
                if (m_Coil > 0f)
                    m_Coil = Mathf.MoveTowards(m_Coil, 0f, Time.deltaTime / 0.3f);
                else
                    m_Reach -= Time.deltaTime / 0.55f;
                if (m_Reach <= 0f)
                {
                    m_Phase = Phase.Waiting;
                    // After the one behind the first curtain the next stretch starts afresh.
                    m_Wait = InFirstZone(head) ? firstDelay : Random.Range(pause.x, pause.y);
                }
                break;
        }
    }

    void LateUpdate()
    {
        // Near the eyes it would show through the blackout.
        bool visible = m_Phase != Phase.Waiting && m_Reach > 0f && m_Shroud.Darkness < 0.8f;
        m_Renderer.enabled = visible;
        if (visible)
        {
            // After the hands have moved.
            FindWrist();
            Rebuild();
            m_Audio.transform.position = m_Voice.transform.position = transform.TransformPoint(m_Centres[Rings - 1]);
        }
        float volume = !visible ? 0f : m_Phase == Phase.Reaching ? 0.45f + 0.55f * m_Reach : 1f;
        m_Audio.volume = Mathf.MoveTowards(m_Audio.volume, volume, Time.deltaTime * 4f);
        m_Audio.pitch = m_Phase == Phase.Fleeing ? 1.35f : 0.85f + 0.2f * m_Reach;
        if (visible && !m_Audio.isPlaying)
            m_Audio.Play();
        else if (!visible && m_Audio.volume <= 0.001f && m_Audio.isPlaying)
            m_Audio.Stop();
    }

    bool FindPlayer(out Transform head)
    {
        var cam = Camera.main;
        head = cam != null ? cam.transform : null;
        if (m_Hands == null)
        {
            m_Hands = FindAnyObjectByType<PlayerHands>();
            m_Sequence = FindAnyObjectByType<IntroSequence>();
            if (m_Hands != null && m_Hands.LeftController != null)
                m_Haptics = m_Hands.LeftController.GetComponentInParent<HapticImpulsePlayer>(true);
        }
        return head != null && m_Hands != null && m_Hands.LeftController != null;
    }

    void FindWrist()
    {
        var hand = m_Hands.LeftController;
        m_Wrist = transform.InverseTransformPoint(hand.TransformPoint(0f, -0.02f, -0.11f));
        m_WristAxis = transform.InverseTransformDirection(hand.forward);
    }

    // ---------------------------------------------------------------- attack

    bool InFirstZone(Transform head) => firstZone.Contains(transform.InverseTransformPoint(head.position));

    bool InZone(Transform head) => zone.Contains(transform.InverseTransformPoint(head.position)) || (!m_FirstDone && InFirstZone(head));

    void Wait(Transform head)
    {
        if (m_Withdrawn || !InZone(head) || (m_Sequence != null && !m_Sequence.InDungeon))
            return;
        m_Wait -= Time.deltaTime;
        if (m_Wait > 0f || !PickRoot(head))
            return;
        m_Phase = Phase.Reaching;
        m_Reach = m_Coil = m_Fear = m_Lit = m_Time = m_NextHaptic = 0f;
        m_Seed = Random.value * 10f;
        m_From = roots[m_Root];
        m_FromNormal = rootNormals[m_Root];
        m_StartX = transform.InverseTransformPoint(head.position).x;
        m_RunTo = InFirstZone(head) ? firstZone.min.x : runLimit;
    }

    /// <summary>A spot on a wall near the hand that the player can see without turning round.</summary>
    bool PickRoot(Transform head)
    {
        int best = -1;
        float bestScore = float.MaxValue;
        var forward = Vector3.ProjectOnPlane(transform.InverseTransformDirection(head.forward), Vector3.up).normalized;
        var eye = transform.InverseTransformPoint(head.position);
        bool first = InFirstZone(head);
        for (int i = 0; i < roots.Length; i++)
        {
            // The next curtain may still be closed: not through it.
            if (first != roots[i].x > firstZone.min.x)
                continue;
            float distance = Vector3.Distance(roots[i], m_Wrist);
            var direction = Vector3.ProjectOnPlane(roots[i] - eye, Vector3.up).normalized;
            float facing = Vector3.Dot(forward, direction);
            if (distance < 0.5f || distance > maxLength * 0.75f || (facing < 0.15f && m_Wait > -0.6f))
                continue;
            float score = Mathf.Abs(distance - 1.2f) + Random.value * 0.8f + (i == m_Root ? 1f : 0f);
            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }
        if (best < 0)
            return false;
        m_Root = best;
        return true;
    }

    void Reach(Transform head)
    {
        m_Time += Time.deltaTime / (m_HasAttacked ? reachSeconds : firstReachSeconds);
        // Running for it only makes the vine faster.
        float way = m_RunTo - m_StartX;
        if (way < -0.3f)
            m_Time = Mathf.Max(m_Time, (transform.InverseTransformPoint(head.position).x - m_StartX) / way);
        // Creeps up, hesitates in front of the hand, then strikes.
        m_Reach = m_Time < 0.7f ? 0.8f * Mathf.SmoothStep(0f, 1f, m_Time / 0.7f)
            : m_Time < 0.88f ? 0.8f + 0.02f * Mathf.Sin((m_Time - 0.7f) * 40f)
            : Mathf.Lerp(0.8f, 1f, Mathf.Pow((m_Time - 0.88f) / 0.12f, 2f));

        // The hand tingles more and more.
        m_NextHaptic -= Time.deltaTime;
        if (m_NextHaptic <= 0f)
        {
            m_NextHaptic = Mathf.Lerp(0.6f, 0.15f, m_Time);
            Haptic(Mathf.Lerp(0.08f, 0.4f, m_Time), 0.05f);
        }

        // Light does nothing to it yet: only the vine that has the hand can be driven off.
        bool outOfReach = Vector3.Distance(roots[m_Root], m_Wrist) > maxLength
            || !InZone(head);
        if (outOfReach)
        {
            Flee();
        }
        else if (m_Time >= 1f)
        {
            StartCoroutine(Catch(head));
        }
    }

    void Flee() => m_Phase = Phase.Fleeing;

    bool IsLit()
    {
        if (!WandLighting.IsOn || m_Reach < 0.08f)
            return false;
        // Anywhere on the half that is in the air near the player, up to the tip.
        for (int i = Rings / 3; i < Rings; i += 3)
            if (WandLighting.BeamIllumination(transform.TransformPoint(m_Centres[i])) >= threshold)
                return true;
        return false;
    }

    IEnumerator Catch(Transform head)
    {
        m_Phase = Phase.Holding;
        m_HasAttacked = true;
        m_FirstDone |= InFirstZone(head);
        m_Reach = 1f;
        m_Lit = m_Fear = 0f;
        m_Voice.pitch = 0.8f;
        m_Voice.PlayOneShot(m_Thud, 1f);
        Haptic(1f, 0.25f);
        m_NextHaptic = 0.3f;
        if (m_Sequence != null)
            m_Sequence.HoldPlayer(true);

        // The last chance: light on the vine and it lets go.
        for (float time = 0f; time < escapeSeconds; time += Time.deltaTime)
        {
            m_Coil = Mathf.SmoothStep(0f, 1f, time / coilSeconds);
            // A heartbeat that gets faster.
            m_NextHaptic -= Time.deltaTime;
            if (m_NextHaptic <= 0f)
            {
                float k = time / escapeSeconds;
                m_NextHaptic = Mathf.Lerp(0.5f, 0.14f, k);
                Haptic(Mathf.Lerp(0.5f, 0.9f, k), 0.08f);
            }
            // It has to have hold of the hand first: a beam that happened to be there does not spoil the catch.
            m_Lit = time >= coilSeconds && IsLit() ? m_Lit + Time.deltaTime : 0f;
            m_Fear = Mathf.Clamp01(m_Lit / litSeconds);
            if (m_Lit >= litSeconds)
            {
                Freed++;
                m_Voice.pitch = 1.3f;
                m_Voice.PlayOneShot(m_Hiss, 0.9f);
                if (m_Sequence != null)
                    m_Sequence.HoldPlayer(false);
                Flee();
                yield break;
            }
            yield return null;
        }

        // Too late: up to the ceiling. The vine now pulls from up there.
        Caught++;
        m_Coil = 1f;
        m_Fear = 0f;
        var eye = transform.InverseTransformPoint(head.position);
        var target = new Vector3(NearestVault(eye.x, out m_Ceiling), m_Ceiling - PinnedGap, Mathf.Clamp(eye.z, zone.center.z - 0.3f, zone.center.z + 0.3f));
        target.y = Mathf.Max(target.y, eye.y);
        m_Pulled = head;
        m_Voice.pitch = 0.7f;
        m_Voice.PlayOneShot(m_Thud, 1f);
        Haptic(1f, snatch.lift);
        if (m_Sequence != null)
            yield return m_Sequence.SendBack(sendBackTo, transform.TransformVector(target - eye), snatch, () => Pin(head), Overgrow, StartOver);
        else
            StartOver();
    }

    float NearestVault(float x, out float height)
    {
        height = 0f;
        float best = x, bestDistance = float.MaxValue;
        foreach (var vault in vaults)
        {
            float inside = Mathf.Clamp(x, Mathf.Min(vault.x, vault.y), Mathf.Max(vault.x, vault.y));
            if (Mathf.Abs(inside - x) < bestDistance)
            {
                bestDistance = Mathf.Abs(inside - x);
                best = inside;
                height = vault.z;
            }
        }
        return best;
    }

    /// <summary>The back hits the stone.</summary>
    void Pin(Transform head)
    {
        m_Voice.pitch = 0.55f;
        m_Voice.PlayOneShot(m_Slam, 1f);
        Haptic(1f, 0.3f);
        m_NextHaptic = snatch.pinned;
        m_Shroud.Show(head);
    }

    /// <summary>While the player hangs there (0..1): their view closes; black by the end.</summary>
    void Overgrow(float k)
    {
        m_Shroud.Growth = Mathf.Clamp01(k / 0.85f);
        m_Shroud.Darkness = Mathf.InverseLerp(0.65f, 0.95f, k); // with the blackout of IntroSequence.SendBack
        m_NextHaptic -= Time.deltaTime;
        if (m_NextHaptic <= 0f)
        {
            m_NextHaptic = 0.1f;
            Haptic(1f - 0.6f * k, 0.1f);
        }
    }

    /// <summary>In the dark: everything as it was when the door opened.</summary>
    void StartOver()
    {
        m_Shroud.Hide();
        m_Pulled = null;
        m_Phase = Phase.Waiting;
        m_FirstDone = false;
        m_Reach = m_Coil = 0f;
        m_Wait = firstDelay;
        foreach (var snare in regrown)
            if (snare != null)
                snare.Regrow();
    }

    void Haptic(float amplitude, float duration)
    {
        if (m_Haptics != null)
            m_Haptics.SendHapticImpulse(amplitude, duration);
    }

    // ---------------------------------------------------------------- mesh

    void BuildMesh()
    {
        int n = Strands * Rings * RingVerts;
        m_Vertices = new Vector3[n];
        m_Normals = new Vector3[n];
        m_UVs = new Vector2[n];
        m_Centres = new Vector3[Rings];
        var triangles = new int[Strands * (Rings - 1) * Sides * 6];
        int t = 0;
        for (int s = 0; s < Strands; s++)
            for (int r = 0; r < Rings - 1; r++)
                for (int k = 0; k < Sides; k++)
                {
                    int a = (s * Rings + r) * RingVerts + k, c = a + RingVerts;
                    triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = c;
                    triangles[t++] = a + 1; triangles[t++] = c + 1; triangles[t++] = c;
                }
        m_Mesh = new Mesh { name = "SnareGrabber" };
        m_Mesh.MarkDynamic();
        m_Mesh.vertices = m_Vertices;
        m_Mesh.normals = m_Normals;
        m_Mesh.uv = m_UVs;
        m_Mesh.triangles = triangles;
        var bounds = zone;
        bounds.Encapsulate(firstZone);
        bounds.Expand(2f);
        m_Mesh.bounds = bounds;
        GetComponent<MeshFilter>().sharedMesh = m_Mesh;
    }

    void Rebuild()
    {
        if (m_Pulled != null)
        {
            // From the ceiling, beyond the hand: not past the player's eyes.
            float move = 10f * Time.deltaTime;
            var outwards = Vector3.ProjectOnPlane(m_Wrist - transform.InverseTransformPoint(m_Pulled.position), Vector3.up).normalized;
            var anchor = m_Wrist + outwards * 0.45f;
            anchor.y = m_Ceiling;
            anchor.z = Mathf.Clamp(anchor.z, zone.min.z + 0.25f, zone.max.z - 0.25f);
            m_From = Vector3.MoveTowards(m_From, anchor, move);
            m_FromNormal = Vector3.MoveTowards(m_FromNormal, Vector3.down, move);
        }
        var root = m_From - m_FromNormal * 0.05f;
        // The coil starts on the side of the wrist the vine comes from.
        var side = Vector3.ProjectOnPlane(root - m_Wrist, m_WristAxis);
        side = side.sqrMagnitude > 1e-5f ? side.normalized : MeshBuilder.AnyPerpendicular(m_WristAxis);
        var around = Vector3.Cross(m_WristAxis, side);
        var entry = m_Wrist + side * CoilRadius - m_WristAxis * (CoilLength * 0.5f);
        float span = Vector3.Distance(root, entry);
        var p1 = root + m_FromNormal * (span * 0.45f) + Vector3.up * (span * 0.12f);
        var p2 = entry + side * (span * 0.2f) - around * (span * 0.22f);

        float coilShare = 0.4f * m_Coil; // part of the rings that has gone round the wrist
        float time = Time.time;
        float speed = 1f + m_Fear * 3f;
        float loose = 1f - m_Coil;
        for (int r = 0; r < Rings; r++)
        {
            float u = r / (float)(Rings - 1);
            Vector3 p;
            if (u <= 1f - coilShare)
            {
                float k = u / (1f - coilShare) * Mathf.Clamp01(m_Reach);
                float q = 1f - k;
                p = q * q * q * root + 3f * q * q * k * p1 + 3f * q * k * k * p2 + k * k * k * entry;
                // It gropes about; taut at both ends once it holds the hand.
                float sway = 0.05f * loose * u * (1.1f - u * 0.6f) * Mathf.Clamp01(span) * (1f - 0.7f * Mathf.Clamp01((m_Reach - 0.8f) * 5f));
                p += Vector3.up * (Mathf.Sin(time * 2.3f * speed + u * 6f + m_Seed) * sway)
                    + m_WristAxis * (Mathf.Sin(time * 1.7f * speed + u * 5f + m_Seed * 2f) * sway);
                // While it waits in front of the hand its tip rears up like a snake.
                if (m_Phase == Phase.Reaching)
                    p += Vector3.up * (0.10f * u * u * u * Mathf.Sin(Mathf.Clamp01(m_Reach) * Mathf.PI));
            }
            else
            {
                float w = (u - (1f - coilShare)) / coilShare * m_Coil;
                float a = w * CoilTurns * Mathf.PI * 2f;
                p = m_Wrist + (side * Mathf.Cos(a) + around * Mathf.Sin(a)) * CoilRadius + m_WristAxis * ((w - 0.5f) * CoilLength);
            }
            m_Centres[r] = p;
        }
        Tube(0, radius, 0f);
        Tube(1, radius * 0.42f, radius + 0.004f);
        m_Mesh.vertices = m_Vertices;
        m_Mesh.normals = m_Normals;
        m_Mesh.uv = m_UVs;
    }

    /// <summary>A tapering tube along the centres; offset > 0: winding round the main one.</summary>
    void Tube(int strand, float thickness, float offset)
    {
        int at = strand * Rings * RingVerts;
        var tangent = (m_Centres[1] - m_Centres[0]).normalized;
        var normal = MeshBuilder.AnyPerpendicular(tangent);
        float along = 0f;
        for (int r = 0; r < Rings; r++)
        {
            var next = (m_Centres[Mathf.Min(r + 1, Rings - 1)] - m_Centres[Mathf.Max(r - 1, 0)]).normalized;
            normal = Vector3.ProjectOnPlane(Quaternion.FromToRotation(tangent, next) * normal, next).normalized;
            tangent = next;
            var binormal = Vector3.Cross(tangent, normal);
            if (r > 0)
                along += Vector3.Distance(m_Centres[r], m_Centres[r - 1]);
            float u = r / (float)(Rings - 1);
            float taper = r == Rings - 1 ? 0.03f : 0.25f + 0.75f * Mathf.Pow(1f - u, 0.7f);
            float rad = thickness * taper * (1f + 0.15f * Mathf.Sin(along * 46f + strand));
            float wind = along * 17f + 1.3f;
            var centre = m_Centres[r] + (normal * Mathf.Cos(wind) + binormal * Mathf.Sin(wind)) * (offset * taper);
            for (int k = 0; k < RingVerts; k++)
            {
                float a = k * Mathf.PI * 2f / Sides;
                var dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                m_Vertices[at] = centre + dir * rad;
                m_Normals[at] = dir;
                m_UVs[at] = new Vector2(k / (float)Sides, along * 2.2f);
                at++;
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.3f, 0.2f);
        Gizmos.DrawWireCube(zone.center, zone.size);
        Gizmos.DrawWireCube(firstZone.center, firstZone.size);
        for (int i = 0; roots != null && i < roots.Length; i++)
            Gizmos.DrawLine(roots[i], roots[i] + rootNormals[i] * 0.2f);
    }
}
