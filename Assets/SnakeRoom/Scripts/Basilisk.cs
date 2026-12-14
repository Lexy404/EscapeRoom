using UnityEngine;

/// <summary>
/// The basilisk's brain. One simple idea:
///   every frame the eyes shoot two beams towards an "aim point". The aim point slowly moves towards a target:
///     - the shield, if it stands on the pedestal   -> the snake is reflected and turns to stone
///     - the fire, if it burns                      -> the snake stares at the fire
///     - otherwise the last place it saw the player -> danger!
///   If the player stands in a beam for killSeconds, the player is petrified.
/// The head also slides out of the walls at different places (slots) and the body follows the head.
/// </summary>
public class Basilisk : MonoBehaviour
{
    [Header("Parts")]
    public Transform head;
    public Transform eyeLeft, eyeRight;
    public Transform[] segments;
    [Tooltip("For every slot: where the head waits out of sight, and where it comes out.")]
    public Transform[] hidePoints;
    public Transform[] showPoints;
    [Tooltip("Where the head goes when the shield stands on the pedestal.")]
    public Transform finalShowPoint;
    [Tooltip("Everything that should turn grey when the snake turns to stone.")]
    public Renderer[] bodyRenderers;

    [Header("Links")]
    public FireBowl fireBowl;
    public ShieldTarget shield;
    public SnakeRoomController room;
    public Material beamMaterial;

    [Header("Timing (seconds)")]
    public float huntSeconds = 11f;      // how long the beams need to reach the player
    public float killSeconds = 1.5f;     // how long in the beam until the player turns to stone
    public float stoneSeconds = 4f;      // how long the reflection takes to turn the snake to stone
    public float moveSeconds = 3f;       // head coming out / going back
    public float staySeconds = 7f;       // head stays out
    public float waitSeconds = 2f;       // pause between slots
    public float segmentSpacing = 0.7f;
    public float beamLength = 18f;

    bool m_Awake, m_Stone;
    float m_Exposure, m_ReflectTimer, m_PhaseTimer, m_HuntSpeed;
    int m_Slot, m_Phase;          // phase: 0 coming out, 1 staying, 2 going back, 3 waiting
    Vector3 m_AimPoint, m_LastKnown;
    LineRenderer[] m_Beams, m_ReturnBeams;
    Material[] m_Materials;
    Color[] m_BaseColors, m_SelfColors;
    static readonly Color StoneColor = new Color(0.5f, 0.5f, 0.52f, 1f);

    public bool IsAwake => m_Awake;

    void Awake()
    {
        m_Beams = new[] { MakeBeam("BeamLeft"), MakeBeam("BeamRight") };
        m_ReturnBeams = new[] { MakeBeam("ReturnLeft"), MakeBeam("ReturnRight") };   // light coming back from the shield
        m_Materials = new Material[bodyRenderers.Length];
        m_BaseColors = new Color[bodyRenderers.Length];
        m_SelfColors = new Color[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            m_Materials[i] = bodyRenderers[i].material;   // own copy, so only the snake changes colour
            m_BaseColors[i] = m_Materials[i].GetColor("_BaseColor");
            m_SelfColors[i] = m_Materials[i].GetColor("_SelfLight");
        }
    }

    LineRenderer MakeBeam(string beamName)
    {
        var go = new GameObject(beamName);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.material = beamMaterial;
        line.startWidth = 0.2f;
        line.endWidth = 1.2f;        // the beam is a thin cone: narrow at the eye, wide far away
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }

    // ---------------------------------------------------------------- start / reset

    /// <summary>The snake wakes up (Lumos was on for a moment).</summary>
    public void Wake()
    {
        if (m_Awake || m_Stone)
            return;
        m_Awake = true;
        m_LastKnown = SnakeRoomUtil.PlayerHead();
        m_AimPoint = Vector3.Lerp(EyeCenter(), m_LastKnown, 0.25f);
        m_HuntSpeed = Vector3.Distance(m_AimPoint, m_LastKnown) / huntSeconds;
        m_Slot = 0;
        m_Phase = 0;
        m_PhaseTimer = 0f;
        SnakeRoomSound.Play(head.position, 1f);
    }

    /// <summary>Back to the start of the room: asleep, hidden, not stone.</summary>
    public void ResetState()
    {
        m_Awake = false;
        m_Stone = false;
        m_Exposure = 0f;
        m_ReflectTimer = 0f;
        m_Slot = 0;
        m_Phase = 3;
        m_PhaseTimer = 0f;
        SetAllBeams(false);
        eyeLeft.gameObject.SetActive(true);
        eyeRight.gameObject.SetActive(true);
        Tint(0f);

        PlaceHeadInHole(0);
    }

    // Puts the head in a slot's hiding place, with the body laid out straight behind it (outside the room),
    // so when the head comes out the body trails out of the same hole instead of cutting across the room.
    void PlaceHeadInHole(int slot)
    {
        head.position = hidePoints[slot].position;
        head.rotation = Quaternion.LookRotation((showPoints[slot].position - hidePoints[slot].position).normalized, Vector3.up);
        for (int i = 0; i < segments.Length; i++)
            segments[i].position = head.position - head.forward * segmentSpacing * (i + 1);
    }

    // ---------------------------------------------------------------- every frame

    void Update()
    {
        if (!m_Awake || m_Stone)
            return;
        float dt = Time.deltaTime;

        UpdateSlots(dt);

        // 1. Where does the snake want to look?
        Vector3 player = SnakeRoomUtil.PlayerHead();
        if (SnakeRoomUtil.LumosOn())
            m_LastKnown = player;                 // the snake only sees the player while the wand is lit
        bool shieldMode = shield != null && shield.IsPlaced;
        Vector3 desired = m_LastKnown;
        float speed = m_HuntSpeed;
        if (shieldMode)
        {
            desired = shield.transform.position;
            speed = 8f;
        }
        else if (fireBowl != null && fireBowl.IsLit)
        {
            desired = fireBowl.lookPoint.position;
            speed = 8f;
        }
        m_AimPoint = Vector3.MoveTowards(m_AimPoint, desired, speed * dt);

        // 2. Turn the head and shoot the beams.
        Vector3 eye = EyeCenter();
        Vector3 dir = m_AimPoint - eye;
        if (dir.sqrMagnitude < 0.0001f)
            dir = head.forward;
        dir.Normalize();
        head.rotation = Quaternion.LookRotation(dir, Vector3.up);

        // The beams are only on while the head is out of the wall.
        bool headOut = shieldMode || m_Phase != 3;
        float length = beamLength;
        if (SnakeRoomUtil.FirstHit(eye, dir, beamLength, out var hit))
            length = hit.distance;               // walls and pillars stop the beam
        // Looking at the fire or the shield: the beams end there instead of going on past it.
        bool distracted = shieldMode || (fireBowl != null && fireBowl.IsLit);
        if (distracted)
            length = Mathf.Min(length, Vector3.Distance(eye, m_AimPoint));
        if (headOut)
            DrawBeams(dir, length, shieldMode && m_ReflectTimer > 0f, distracted);
        else
            SetAllBeams(false);

        // 3. Is the player in the beam?
        bool inBeam = headOut && !shieldMode && !room.IsDead && PlayerInBeam(eye, dir, length, player);
        if (inBeam)
            m_Exposure += dt;
        else
            m_Exposure = Mathf.Max(0f, m_Exposure - dt * 2f);
        if (!room.IsDead)
            room.SetStoneAmount(m_Exposure / killSeconds);
        if (m_Exposure >= killSeconds)
        {
            m_Exposure = 0f;
            room.PlayerPetrified();
        }

        // 4. Is the beam hitting the shield? Then it bounces back and the snake slowly turns to stone.
        if (shieldMode)
        {
            bool onShield = Vector3.Distance(m_AimPoint, shield.transform.position) < 0.5f && ShieldIsVisible(eye);
            m_ReflectTimer = onShield ? m_ReflectTimer + dt : Mathf.Max(0f, m_ReflectTimer - dt);
            DrawReturnBeams(onShield);
            Tint(m_ReflectTimer / stoneSeconds);
            if (m_ReflectTimer >= stoneSeconds)
                BecomeStone();
        }
    }

    void LateUpdate()
    {
        // The body follows the head, each part keeping a fixed distance from the part in front of it.
        if (segments == null || head == null)
            return;
        Vector3 previous = head.position;
        foreach (var segment in segments)
        {
            Vector3 offset = segment.position - previous;
            if (offset.sqrMagnitude < 0.0001f)
                offset = -head.forward * 0.01f;
            segment.position = previous + offset.normalized * segmentSpacing;
            previous = segment.position;
        }
    }

    // ---------------------------------------------------------------- helpers

    Vector3 EyeCenter() => (eyeLeft.position + eyeRight.position) * 0.5f;

    bool FireBurns() => fireBowl != null && fireBowl.IsLit && fireBowl.lookPoint != null;

    /// <summary>The fire burns, and from this hole a wall or pillar hides it.</summary>
    bool FireBlockedFrom(int slot) => FireBurns() && !CanSee(showPoints[slot].position, fireBowl.lookPoint.position);

    // Nothing solid between the two points (a little tolerance at the far end, e.g. the bowl's own rim).
    static bool CanSee(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float distance = d.magnitude;
        if (distance < 0.01f || !SnakeRoomUtil.FirstHit(from, d / distance, distance, out var hit))
            return true;
        return hit.distance >= distance - 0.8f;
    }

    /// <summary>The next hole in turn; while the fire burns, the next one that can see the fire (if any can).</summary>
    int NextSlot()
    {
        int count = hidePoints.Length;
        if (FireBurns())
            for (int step = 1; step <= count; step++)
            {
                int slot = (m_Slot + step) % count;
                if (!FireBlockedFrom(slot))
                    return slot;
            }
        return (m_Slot + 1) % count;
    }

    void UpdateSlots(float dt)
    {
        if (shield != null && shield.IsPlaced)
        {
            head.position = Vector3.MoveTowards(head.position, finalShowPoint.position, 4f * dt);
            return;
        }

        m_PhaseTimer += dt;
        Vector3 hide = hidePoints[m_Slot].position;
        Vector3 show = showPoints[m_Slot].position;
        switch (m_Phase)
        {
            case 0:
            {
                float t = Mathf.Clamp01(m_PhaseTimer / moveSeconds);
                head.position = Vector3.Lerp(hide, show, Mathf.SmoothStep(0f, 1f, t));
                if (FireBlockedFrom(m_Slot))
                {
                    // the fire was lit and this hole can't see it: go back in (from where we are) and try another hole
                    m_Phase = 2;
                    m_PhaseTimer = moveSeconds * (1f - t);
                }
                else if (t >= 1f) { m_Phase = 1; m_PhaseTimer = 0f; }
                break;
            }
            case 1:
                head.position = show;
                if (FireBurns())
                {
                    if (FireBlockedFrom(m_Slot)) { m_Phase = 2; m_PhaseTimer = 0f; }   // can't see it from here
                    else m_PhaseTimer = 0f;                                            // stays out, staring at the fire
                }
                if (m_PhaseTimer >= staySeconds) { m_Phase = 2; m_PhaseTimer = 0f; }
                break;
            case 2:
            {
                float t = Mathf.Clamp01(m_PhaseTimer / moveSeconds);
                head.position = Vector3.Lerp(show, hide, Mathf.SmoothStep(0f, 1f, t));
                if (t >= 1f) { m_Phase = 3; m_PhaseTimer = 0f; }
                break;
            }
            default:
                head.position = hide;
                if (m_PhaseTimer >= waitSeconds)
                {
                    m_Slot = NextSlot();
                    PlaceHeadInHole(m_Slot);
                    m_Phase = 0;
                    m_PhaseTimer = 0f;
                    SnakeRoomSound.Play(hidePoints[m_Slot].position, 0.9f);
                }
                break;
        }
    }

    void DrawBeams(Vector3 dir, float length, bool strong, bool meetAtAim)
    {
        if (meetAtAim)
        {
            // both beams end on the same point (the flame / the shield), each stopped by anything in its way
            float scaleM = strong ? 1.7f : 1f;
            foreach (var beam in m_Beams)
            {
                beam.startWidth = 0.2f * scaleM;
                beam.endWidth = 1.2f * scaleM;
            }
            SetBeamTo(m_Beams[0], eyeLeft.position, length);
            SetBeamTo(m_Beams[1], eyeRight.position, length);
            return;
        }

        float scale = strong ? 1.7f : 1f;
        foreach (var beam in m_Beams)
        {
            beam.startWidth = 0.2f * scale;
            beam.endWidth = 1.2f * scale;
        }
        SetBeam(m_Beams[0], eyeLeft.position, dir, length);
        SetBeam(m_Beams[1], eyeRight.position, dir, length);
    }

    // While the shield catches the beams, thick light flows back from the shield into the snake's eyes.
    void DrawReturnBeams(bool on)
    {
        for (int i = 0; i < m_ReturnBeams.Length; i++)
        {
            var eye = i == 0 ? eyeLeft : eyeRight;
            m_ReturnBeams[i].startWidth = 0.9f;
            m_ReturnBeams[i].endWidth = 0.15f;
            m_ReturnBeams[i].SetPosition(0, shield.transform.position);
            m_ReturnBeams[i].SetPosition(1, eye.position);
            m_ReturnBeams[i].enabled = on;
        }
    }

    void SetAllBeams(bool on)
    {
        foreach (var beam in m_Beams)
            beam.enabled = on;
        foreach (var beam in m_ReturnBeams)
            beam.enabled = on;
    }

    void SetBeamTo(LineRenderer beam, Vector3 from, float maxLength)
    {
        Vector3 toAim = m_AimPoint - from;
        float length = Mathf.Min(toAim.magnitude, maxLength + 0.5f);
        SetBeam(beam, from, toAim.sqrMagnitude > 0.0001f ? toAim.normalized : head.forward, length);
    }

    static void SetBeam(LineRenderer beam, Vector3 from, Vector3 dir, float length)
    {
        beam.SetPosition(0, from);
        beam.SetPosition(1, from + dir * length);
        beam.enabled = true;
    }

    // The player is hit if their head is close to the beam's centre line (the beam is wider far away).
    bool PlayerInBeam(Vector3 eye, Vector3 dir, float length, Vector3 player)
    {
        Vector3 toPlayer = player - eye;
        float along = Vector3.Dot(toPlayer, dir);
        if (along < 0.5f || along > length)
            return false;
        float sideways = (toPlayer - dir * along).magnitude;
        float halfWidth = Mathf.Lerp(0.1f, 0.6f, along / beamLength) + 0.15f;
        return sideways < halfWidth;
    }

    bool ShieldIsVisible(Vector3 eye)
    {
        Vector3 toShield = shield.transform.position - eye;
        if (!SnakeRoomUtil.FirstHit(eye, toShield.normalized, toShield.magnitude + 0.5f, out var hit))
            return false;
        return hit.collider.GetComponentInParent<ShieldTarget>() == shield;
    }

    /// <summary>amount 0 = normal, 1 = fully stone.</summary>
    void Tint(float amount)
    {
        amount = Mathf.Clamp01(amount);
        for (int i = 0; i < m_Materials.Length; i++)
        {
            m_Materials[i].SetColor("_BaseColor", Color.Lerp(m_BaseColors[i], StoneColor, amount));
            m_Materials[i].SetColor("_SelfLight", Color.Lerp(m_SelfColors[i], Color.black, amount));
        }
    }

    void BecomeStone()
    {
        m_Stone = true;
        SetAllBeams(false);
        eyeLeft.gameObject.SetActive(false);     // stone eyes do not glow
        eyeRight.gameObject.SetActive(false);
        Tint(1f);
        room.SetStoneAmount(0f);
        room.OnBasiliskStone();
    }
}
