using UnityEngine;

/// <summary>
/// The basilisk's brain. One simple idea:
///   every frame the eyes shoot two beams towards an "aim point". The aim point moves towards a target, in this order:
///     1. the shield, if it stands on the pedestal   -> the snake is reflected and turns to stone
///     2. the fire, if it burns                      -> the snake stares at the fire
///     3. otherwise it sweeps the room on a fixed, predictable path (side to side). It never chases the player.
///   The snake can only see the player while the wand is lit (Lumos), or for a few seconds after the player cast a
///   puzzle spell (the spell's flash gives them away; Nox does not cancel that).
///   When a beam touches a player it can see, the beam stops where it touched ("stare") and stays there: it does NOT
///   follow the player. Staying in the beam for killSeconds (without a break) petrifies the player.
/// The head slides out of the walls at different places (slots) and the body follows the head.
/// The snake keeps out of the player's personal space: it pulls back into its hole instead of passing through them.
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
    [Tooltip("How long the player must stay in a beam, without a break, to turn to stone.")]
    public float killSeconds = 2.5f;
    public float stoneSeconds = 4f;      // no longer used: see reflectSeconds (active ending)
    public float moveSeconds = 3f;       // head coming out / going back
    public float staySeconds = 7f;       // head stays out
    public float waitSeconds = 2f;       // pause between slots
    public float segmentSpacing = 0.7f;
    public float beamLength = 18f;

    [Header("Sweep (the fixed path of the beams)")]
    [Tooltip("Seconds for one full sweep: from one side to the other and back.")]
    public float sweepSeconds = 12f;
    [Tooltip("How far (degrees) the beams swing to each side of the room's centre.")]
    public float sweepHalfAngle = 60f;
    [Tooltip("How far from the hole (metres, measured flat) the beams reach the floor.")]
    public float sweepDistance = 16f;
    [Tooltip("Fastest the aim point may move (metres per second).")]
    public float aimSpeed = 8f;

    [Header("Seeing the player")]
    [Tooltip("After the beam touched a player it can see, it stays still this long once the player is out of it.")]
    public float stareHoldSeconds = 1.5f;
    [Tooltip("A puzzle spell (Incendio, Aguamenti, Leviosa) gives the player away for this long, even in the dark. Nox does not cancel it.")]
    public float spellRevealSeconds = 4f;
    [Tooltip("Colour of the glow at the wand while the player is given away.")]
    public Color revealGlowColor = new Color(0.55f, 0.5f, 0.35f);

    [Header("Personal space (VR)")]
    [Tooltip("The snake never comes closer than this (metres, measured flat) to the player's head; it pulls back into its hole instead.")]
    public float personalSpace = 1.3f;
    [Tooltip("A small safe area around the start point (metres, measured flat): the beams never petrify a player standing inside it.")]
    public float safeSpawnRadius = 1.5f;
    [Tooltip("Seconds to pull back into the hole when the player comes too close.")]
    public float retreatSeconds = 1.5f;
    [Tooltip("The hole the head comes out of for the ending (the one nearest the final point).")]
    public int finalSlot = 0;

    [Header("Active ending (aiming the shield)")]
    [Tooltip("After the shield stands and Leviosa switches on aiming: this many seconds of aiming at the eyes, in a row, turn the snake to stone.")]
    public float reflectSeconds = 1.5f;
    [Tooltip("How far (degrees) the aim, and the turned shield, may be from the snake's eyes and still count as a hit.")]
    public float aimToleranceDegrees = 12f;
    public Color lockColor = new Color(1f, 0.85f, 0.3f);

    [Header("Beam brightness (VR comfort, Stage 4a)")]
    [Tooltip("How bright the beam is at the eye (1 = the old, very bright look). Lower = dimmer.")]
    [Range(0f, 1f)] public float beamStartBrightness = 0.3f;
    [Tooltip("How bright the wide far end of the beam is (this is the part that fills the player's view).")]
    [Range(0f, 1f)] public float beamEndBrightness = 0.15f;
    [Tooltip("Extra dimming (multiplier) while the player stands in the beam, so it does not blind them.")]
    [Range(0f, 1f)] public float beamBrightnessOnPlayer = 0.6f;

    const float MaxHeadSpeed = 5f;
    const float MinAimMoveDegrees = 10f;        // the player must really move the aim (not just stand and look) before the light can lock
    const float ShieldTurnDegreesPerSecond = 120f;
    const float ReturnBeamLength = 6f;       // metres per second: no sudden jumps of the head

    bool m_Awake, m_Stone, m_Staring, m_Retreating;
    bool m_WasLocked, m_AimInit, m_AimMoved;
    Vector3 m_FreeDir, m_OutDir, m_AimStartDir;
    float m_Exposure, m_ReflectTimer, m_PhaseTimer, m_SweepTime, m_StareRelease, m_RevealUntil;
    int m_Slot, m_Phase;          // phase: 0 coming out, 1 staying, 2 going back, 3 waiting
    Vector3 m_AimPoint, m_AimVelocity, m_StarePoint;
    LineRenderer[] m_Beams, m_ReturnBeams;
    Material[] m_Materials;
    Color[] m_BaseColors, m_SelfColors;
    Transform m_RevealGlow;
    Light m_RevealLight;
    static readonly Color StoneColor = new Color(0.5f, 0.5f, 0.52f, 1f);

    public bool IsAwake => m_Awake;

    /// <summary>Can the snake see the player right now? (wand lit, or a spell just gave them away)</summary>
    public bool PlayerVisible => SnakeRoomUtil.LumosOn() || Time.time < m_RevealUntil;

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
        m_Slot = 0;
        m_Phase = 0;
        m_PhaseTimer = 0f;
        m_SweepTime = 0f;
        m_Staring = false;
        m_Retreating = false;
        m_AimPoint = SweepPoint();
        m_AimVelocity = Vector3.zero;
        SnakeRoomSound.Play(head.position, 1f);
    }

    /// <summary>Back to the start of the room: asleep, hidden, not stone.</summary>
    public void ResetState()
    {
        m_Awake = false;
        m_Stone = false;
        m_Staring = false;
        m_Retreating = false;
        m_Exposure = 0f;
        m_ReflectTimer = 0f;
        m_WasLocked = false;
        m_AimInit = false;
        m_AimMoved = false;
        m_RevealUntil = 0f;
        m_Slot = 0;
        m_Phase = 3;
        m_PhaseTimer = 0f;
        SetAllBeams(false);
        if (m_RevealGlow != null)
            m_RevealGlow.gameObject.SetActive(false);
        eyeLeft.gameObject.SetActive(true);
        eyeRight.gameObject.SetActive(true);
        Tint(0f);

        PlaceHeadInHole(0);
    }

    /// <summary>A puzzle spell was cast: its flash shows the snake where the player is, for spellRevealSeconds.</summary>
    public void RevealPlayer()
    {
        if (!m_Awake || m_Stone)
            return;
        m_RevealUntil = Time.time + spellRevealSeconds;
    }

    // Puts the head in a slot's hiding place, with the body laid out straight behind it (outside the room),
    // so when the head comes out the body trails out of the same hole instead of cutting across the room.
    void PlaceHeadInHole(int slot)
    {
        head.position = hidePoints[slot].position;
        head.rotation = Quaternion.LookRotation((ShowPosition(slot) - hidePoints[slot].position).normalized, Vector3.up);
        for (int i = 0; i < segments.Length; i++)
            segments[i].position = head.position - head.forward * segmentSpacing * (i + 1);
    }

    // ---------------------------------------------------------------- every frame

    void Update()
    {
        UpdateRevealGlow();
        if (!m_Awake || m_Stone)
            return;
        float dt = Time.deltaTime;

        UpdateSlots(dt);

        // 1. Where does the snake want to look? Shield first, then fire, then its fixed sweep.
        Vector3 player = SnakeRoomUtil.PlayerHead();
        bool shieldMode = ShieldMode;
        bool fireMode = !shieldMode && FireBurns();
        if (shieldMode || fireMode)
            m_Staring = false;
        Vector3 desired;
        if (shieldMode)
            desired = shield.transform.position;
        else if (fireMode)
            desired = fireBowl.lookPoint.position;
        else if (m_Staring)
            desired = m_StarePoint;           // stays where it touched the player; it does not follow them
        else
        {
            m_SweepTime += dt;
            desired = SweepPoint();
        }
        m_AimPoint = Vector3.SmoothDamp(m_AimPoint, desired, ref m_AimVelocity, 0.2f, aimSpeed, dt);

        // 2. Turn the head and shoot the beams.
        Vector3 eye = EyeCenter();
        Vector3 dir = m_AimPoint - eye;
        if (dir.sqrMagnitude < 0.0001f)
            dir = head.forward;
        dir.Normalize();
        head.rotation = Quaternion.LookRotation(dir, Vector3.up);

        // The beams are only on while the head is out of the wall.
        bool headOut = m_Phase != 3;
        float length = beamLength;
        if (SnakeRoomUtil.FirstHit(eye, dir, beamLength, out var hit))
            length = hit.distance;               // walls, pillars and the floor stop the beam
        // Looking at the fire or the shield: the beams end there instead of going on past it.
        bool distracted = shieldMode || fireMode;
        if (distracted)
            length = Mathf.Min(length, Vector3.Distance(eye, m_AimPoint));
        if (headOut)
            DrawBeams(dir, length, shieldMode && m_ReflectTimer > 0f, distracted);
        else
            SetAllBeams(false);

        // 3. Is the player in the beam, and can the snake see them?
        bool inBeam = headOut && !shieldMode && !room.IsDead && PlayerVisible && PlayerInBeam(eye, dir, length, player);
        if (inBeam)
        {
            m_Exposure += dt;
            if (!m_Staring && !distracted)
            {
                m_Staring = true;
                m_StarePoint = m_AimPoint;
                SnakeRoomSound.Play(head.position, 0.9f);    // "I see you"
            }
            m_StareRelease = stareHoldSeconds;
        }
        else
        {
            m_Exposure = Mathf.Max(0f, m_Exposure - dt * 2f);
            if (m_Staring)
            {
                m_StareRelease -= dt;
                if (m_StareRelease <= 0f || !headOut)
                    m_Staring = false;           // back to the sweep, smoothly from where it stopped
            }
        }
        if (!room.IsDead)
            room.SetStoneAmount(m_Exposure / killSeconds);
        if (m_Exposure >= killSeconds)
        {
            m_Exposure = 0f;
            m_Staring = false;
            room.PlayerPetrified();
        }

        // 4. Is the beam hitting the shield? Then it bounces back and the snake slowly turns to stone.
        if (shieldMode)
        {
            bool onShield = headOut && Vector3.Distance(m_AimPoint, shield.transform.position) < 0.5f && ShieldIsVisible(eye);
            UpdateAiming(eye, onShield, dt);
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

    // ---------------------------------------------------------------- the sweep

    /// <summary>
    /// The point on the floor the beams aim at while sweeping: it swings smoothly from side to side around the
    /// room's centre, as seen from the current hole. Always the same path, so the player can learn it.
    /// </summary>
    Vector3 SweepPoint()
    {
        Vector3 from = ShowPosition(m_Slot);
        Vector3 center = room != null ? room.transform.position : transform.position;   // the room's floor centre
        Vector3 flat = center - from;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.0001f)
            flat = Vector3.forward;
        float period = Mathf.Max(1f, sweepSeconds);
        float yaw = Mathf.Sin(m_SweepTime * 2f * Mathf.PI / period) * sweepHalfAngle;
        Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * flat.normalized;
        Vector3 point = from + dir * sweepDistance;
        point.y = center.y;
        return point;
    }

    // ---------------------------------------------------------------- the glow that shows the player was given away

    void UpdateRevealGlow()
    {
        float left = m_RevealUntil - Time.time;
        bool show = m_Awake && !m_Stone && left > 0f;
        if (!show)
        {
            if (m_RevealGlow != null && m_RevealGlow.gameObject.activeSelf)
                m_RevealGlow.gameObject.SetActive(false);
            return;
        }
        if (m_RevealGlow == null)
        {
            // Only light, no visible ball: a small warm point light at the wand.
            var go = new GameObject("SpellRevealGlow");
            go.transform.SetParent(transform, false);
            m_RevealLight = go.AddComponent<Light>();
            m_RevealLight.type = LightType.Point;
            m_RevealLight.shadows = LightShadows.None;
            m_RevealLight.range = 4f;
            m_RevealLight.color = revealGlowColor;
            m_RevealGlow = go.transform;
        }
        if (!m_RevealGlow.gameObject.activeSelf)
            m_RevealGlow.gameObject.SetActive(true);

        // At the wand's tip (headset), or a little in front of the view (editor).
        var wand = Wand.Instance;
        bool headset = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid;
        var cam = Camera.main;
        if (headset && wand != null && wand.Tip != null && wand.Tip.gameObject.activeInHierarchy)
            m_RevealGlow.position = wand.Tip.position;
        else if (cam != null)
            m_RevealGlow.position = cam.transform.position + cam.transform.forward * 0.6f - cam.transform.up * 0.25f;

        float strength = Mathf.Clamp01(left / Mathf.Max(0.01f, spellRevealSeconds));
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 9f);
        m_RevealLight.intensity = 1.5f * (0.4f + 0.6f * strength) * pulse;
    }

    // ---------------------------------------------------------------- helpers

    Vector3 EyeCenter() => (eyeLeft.position + eyeRight.position) * 0.5f;

    bool ShieldMode => shield != null && shield.IsPlaced;

    int FinalSlot => Mathf.Clamp(finalSlot, 0, hidePoints.Length - 1);

    /// <summary>Where the head comes out of this hole (in the ending, the final hole leads to the final point).</summary>
    Vector3 ShowPosition(int slot)
    {
        if (ShieldMode && slot == FinalSlot && finalShowPoint != null)
            return finalShowPoint.position;
        return showPoints[slot].position;
    }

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

    // ---------------------------------------------------------------- personal space

    /// <summary>Flat distance between the player's head and a point, or "far" if the point is well above or below them.</summary>
    static float FlatDistanceToPlayer(Vector3 point, Vector3 player)
    {
        Vector3 d = point - player;
        if (d.y > 1.6f || d.y < -2.2f)
            return float.MaxValue;
        d.y = 0f;
        return d.magnitude;
    }

    /// <summary>Is the head, or a part of the body, too close to the player?</summary>
    bool SnakeTooClose()
    {
        var cam = Camera.main;
        if (cam == null)
            return false;
        Vector3 player = cam.transform.position;
        if (FlatDistanceToPlayer(head.position, player) < personalSpace)
            return true;
        foreach (var segment in segments)
            if (FlatDistanceToPlayer(segment.position, player) < personalSpace * 0.75f)
                return true;
        return false;
    }

    /// <summary>The player stands where the head would come out of this hole, or on its way.</summary>
    bool PlayerBlocksSlot(int slot)
    {
        var cam = Camera.main;
        if (cam == null)
            return false;
        Vector3 player = cam.transform.position;
        Vector3 a = hidePoints[slot].position, b = ShowPosition(slot);
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(player - a, ab) / ab.sqrMagnitude) : 0f;
        return FlatDistanceToPlayer(a + ab * t, player) < personalSpace + 0.5f;
    }

    /// <summary>
    /// The next hole in turn that the player is not standing in front of. While the fire burns, a hole that can see
    /// the fire is preferred. In the ending, only the final hole. -1 = no hole is free right now (wait, try again).
    /// </summary>
    int NextSlot()
    {
        int count = hidePoints.Length;
        if (ShieldMode)
            return PlayerBlocksSlot(FinalSlot) ? -1 : FinalSlot;
        if (FireBurns())
            for (int step = 1; step <= count; step++)
            {
                int slot = (m_Slot + step) % count;
                if (!FireBlockedFrom(slot) && !PlayerBlocksSlot(slot))
                    return slot;
            }
        for (int step = 1; step <= count; step++)
        {
            int slot = (m_Slot + step) % count;
            if (!PlayerBlocksSlot(slot))
                return slot;
        }
        return -1;
    }

    /// <summary>Go back into the hole from where the head is now (outT = how far out it is, 0..1).</summary>
    void GoBack(float outT, bool quick)
    {
        m_Phase = 2;
        m_Retreating = quick;
        m_PhaseTimer = MoveDuration() * (1f - Mathf.Clamp01(outT));
    }

    float MoveDuration() => m_Retreating ? Mathf.Max(0.1f, retreatSeconds) : moveSeconds;

    void MoveHead(Vector3 target, float dt)
    {
        head.position = Vector3.MoveTowards(head.position, target, MaxHeadSpeed * dt);
    }

    void UpdateSlots(float dt)
    {
        bool shieldMode = ShieldMode;
        // The ending only uses the final hole: from any other hole, go back in first (never through a wall).
        if (shieldMode && m_Slot != FinalSlot && (m_Phase == 0 || m_Phase == 1))
            GoBack(m_Phase == 1 ? 1f : Mathf.Clamp01(m_PhaseTimer / moveSeconds), true);

        m_PhaseTimer += dt;
        Vector3 hide = hidePoints[m_Slot].position;
        Vector3 show = ShowPosition(m_Slot);
        switch (m_Phase)
        {
            case 0:
            {
                bool tooClose = SnakeTooClose();
                if (shieldMode && tooClose)
                    m_PhaseTimer -= dt;          // the ending waits (it never goes back) until the player steps aside
                float t = Mathf.Clamp01(m_PhaseTimer / moveSeconds);
                MoveHead(Vector3.Lerp(hide, show, Mathf.SmoothStep(0f, 1f, t)), dt);
                if (!shieldMode && tooClose)
                    GoBack(t, true);             // the player is in the way: pull back and come out somewhere else
                else if (!shieldMode && FireBlockedFrom(m_Slot))
                    GoBack(t, false);            // the fire was lit and this hole can't see it: try another hole
                else if (t >= 1f) { m_Phase = 1; m_PhaseTimer = 0f; }
                break;
            }
            case 1:
                MoveHead(show, dt);
                if (shieldMode)
                {
                    m_PhaseTimer = 0f;           // stays out for the ending
                    break;
                }
                if (SnakeTooClose()) { GoBack(1f, true); break; }
                if (FireBurns())
                {
                    if (FireBlockedFrom(m_Slot)) { GoBack(1f, false); break; }   // can't see it from here
                    m_PhaseTimer = 0f;                                         // stays out, staring at the fire
                }
                if (m_PhaseTimer >= staySeconds)
                    GoBack(1f, false);
                break;
            case 2:
            {
                float t = Mathf.Clamp01(m_PhaseTimer / MoveDuration());
                MoveHead(Vector3.Lerp(show, hide, Mathf.SmoothStep(0f, 1f, t)), dt);
                if (t >= 1f) { m_Phase = 3; m_PhaseTimer = 0f; m_Retreating = false; }
                break;
            }
            default:
                head.position = hide;
                if (m_PhaseTimer >= (shieldMode ? 0.5f : waitSeconds))
                {
                    int next = NextSlot();
                    if (next < 0)
                    {
                        m_PhaseTimer = 0f;       // the player blocks every hole: stay hidden and try again
                        break;
                    }
                    m_Slot = next;
                    PlaceHeadInHole(m_Slot);
                    m_AimPoint = SweepPoint();   // the beams are off inside the hole, so this jump is not seen
                    m_AimVelocity = Vector3.zero;
                    m_Staring = false;
                    m_Phase = 0;
                    m_PhaseTimer = 0f;
                    SnakeRoomSound.Play(hidePoints[m_Slot].position, 0.9f);
                }
                break;
        }
    }

    // ---------------------------------------------------------------- beams

    void DrawBeams(Vector3 dir, float length, bool strong, bool meetAtAim)
    {
        float scale = strong ? 1.7f : 1f;
        float dim = m_Exposure > 0.01f ? beamBrightnessOnPlayer : 1f;
        foreach (var beam in m_Beams)
        {
            // The beam material adds light (Glow shader): the vertex alpha scales how bright it is.
            beam.startColor = new Color(1f, 1f, 1f, beamStartBrightness * dim);
            beam.endColor = new Color(1f, 1f, 1f, beamEndBrightness * dim);
            beam.startWidth = 0.2f * scale;
            beam.endWidth = 1.2f * scale;
        }
        if (meetAtAim)
        {
            // both beams end on the same point (the flame / the shield), each stopped by anything in its way
            SetBeamTo(m_Beams[0], eyeLeft.position, length);
            SetBeamTo(m_Beams[1], eyeRight.position, length);
            return;
        }
        SetBeam(m_Beams[0], eyeLeft.position, dir, length);
        SetBeam(m_Beams[1], eyeRight.position, dir, length);
    }

    /// <summary>
    /// The active ending. The shield stands; a second Leviosa switched on aiming. The light bounces from the shield towards
    /// where the player aims (wand, or the view on a PC). If that is within aimToleranceDegrees of the snake's eyes, the
    /// light snaps to the eyes (gold); after reflectSeconds in a row the snake turns to stone. The player is never in danger here.
    /// </summary>
    void UpdateAiming(Vector3 eye, bool onShield, float dt)
    {
        bool aiming = shield.IsAiming && SnakeRoomUtil.GetAim(out _, out _);
        bool locked = false;
        Vector3 shieldPos = shield.transform.position;
        Vector3 toEye = (eye - shieldPos).normalized;
        if (!shield.IsAiming)
            m_AimInit = false;
        if (aiming)
        {
            SnakeRoomUtil.GetAim(out var origin, out var aimDir);
            if (!m_AimInit)
            {
                // Aiming just started: the shield stands crooked, so the light goes away from the eyes until the player aims.
                m_AimInit = true;
                m_AimMoved = false;
                m_AimStartDir = aimDir;
                m_OutDir = Quaternion.AngleAxis(shield.startYawOffset, Vector3.up) * toEye;
                m_FreeDir = m_OutDir;
            }
            if (Vector3.Angle(aimDir, m_AimStartDir) >= MinAimMoveDegrees)
                m_AimMoved = true;

            float angle = Vector3.Angle(aimDir, eye - origin);          // how far the aim is from the eyes
            bool onEyes = onShield && angle <= aimToleranceDegrees && !EyeHidden(eye, origin);
            // Where the free (not locked) light goes: to the spot the player is pointing at (pointing at the shield itself changes nothing).
            float reach = SnakeRoomUtil.FirstHit(origin, aimDir, 12f, out var hit) ? hit.distance : 12f;
            Vector3 free = origin + aimDir * reach - shieldPos;
            if (free.magnitude > 1.2f)
                m_FreeDir = free.normalized;
            // The shield turns (it is not instant), so the player must hold the aim until it has turned to the eyes.
            Vector3 target = onEyes ? toEye : m_FreeDir;
            m_OutDir = Vector3.RotateTowards(m_OutDir, target, ShieldTurnDegreesPerSecond * Mathf.Deg2Rad * dt, 0f);
            locked = onEyes && m_AimMoved && Vector3.Angle(m_OutDir, toEye) <= aimToleranceDegrees;
        }
        Vector3 outDir = aiming ? (locked ? toEye : m_OutDir) : toEye;

        m_ReflectTimer = locked ? m_ReflectTimer + dt : Mathf.Max(0f, m_ReflectTimer - dt * 2f);
        float progress = m_ReflectTimer / Mathf.Max(0.1f, reflectSeconds);
        if (locked && !m_WasLocked)
            SnakeRoomSound.Play(shieldPos, 0.7f);          // "click": the light found the eyes
        m_WasLocked = locked;

        if (aiming)
            shield.AimVisual(toEye, outDir, progress);
        DrawReturnBeams(aiming && onShield, locked, outDir, shieldPos);
        Tint(progress);
        if (m_ReflectTimer >= reflectSeconds)
            BecomeStone();
    }

    /// <summary>Is something solid (a pillar, a wall) between the snake's eyes and where the player aims from?
    /// (Cast from the eye, so the snake's own head is not in the way. The shield and the player do not count.)</summary>
    bool EyeHidden(Vector3 eye, Vector3 origin)
    {
        Vector3 d = origin - eye;
        return FirstBlock(eye, d.normalized, d.magnitude - 0.1f, out _);
    }

    /// <summary>The first solid thing on a ray, ignoring the player and the shield.</summary>
    bool FirstBlock(Vector3 from, Vector3 dir, float maxDistance, out float distance)
    {
        distance = maxDistance;
        if (maxDistance <= 0f)
            return false;
        var root = SnakeRoomUtil.PlayerRoot;
        bool found = false;
        foreach (var h in Physics.RaycastAll(from, dir, maxDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (root != null && h.transform.root == root)
                continue;
            if (h.transform.IsChildOf(shield.transform))
                continue;
            if (h.distance < distance)
            {
                distance = h.distance;
                found = true;
            }
        }
        return found;
    }

    // Light flows back from the shield: a thin gold line into the eyes when locked, a thinner pale one where the player aims otherwise.
    // The pale one stops at the first pillar or wall.
    void DrawReturnBeams(bool on, bool locked, Vector3 outDir, Vector3 shieldPos)
    {
        float length = ReturnBeamLength;
        if (!locked && on)
            FirstBlock(shieldPos + outDir * 0.3f, outDir, ReturnBeamLength, out length);
        for (int i = 0; i < m_ReturnBeams.Length; i++)
        {
            var eye = i == 0 ? eyeLeft : eyeRight;
            var beam = m_ReturnBeams[i];
            beam.startWidth = locked ? 0.07f : 0.03f;
            beam.endWidth = 0.04f;
            beam.startColor = beam.endColor = locked ? lockColor : new Color(0.75f, 0.8f, 0.9f);
            beam.SetPosition(0, shieldPos);
            beam.SetPosition(1, locked ? eye.position : shieldPos + outDir * (length + 0.3f));
            beam.enabled = on;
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

    /// <summary>
    /// The player is hit if the beam passes close to their body: a vertical line from just above the floor up to the head.
    /// (The beam slopes down to the floor, so checking only the head would miss a player standing in it.)
    /// </summary>
    bool PlayerInBeam(Vector3 eye, Vector3 dir, float length, Vector3 player)
    {
        if (room != null && room.startPoint != null)
        {
            Vector3 flat = player - room.startPoint.position;
            flat.y = 0f;
            if (flat.magnitude < safeSpawnRadius)
                return false;                    // the small safe area around the start
        }
        float floorY = room != null ? room.transform.position.y : player.y - 1.6f;
        Vector3 feet = new Vector3(player.x, Mathf.Min(player.y, floorY + 0.3f), player.z);
        float distance = SegmentDistance(eye, eye + dir * length, feet, player, out float s);
        float along = s * length;
        if (along < 0.5f)
            return false;
        float halfWidth = Mathf.Lerp(0.1f, 0.6f, along / beamLength) + 0.2f;   // beam radius + body radius
        return distance < halfWidth;
    }

    /// <summary>Shortest distance between segments p1-q1 and p2-q2; s = where on the first one (0..1).</summary>
    static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out float s)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float t;
        if (a <= 1e-6f && e <= 1e-6f)
        {
            s = 0f;
            return r.magnitude;
        }
        if (a <= 1e-6f)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-6f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float denom = a * e - b * b;
                s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Mathf.Clamp01((b - c) / a);
                }
            }
        }
        return (p1 + d1 * s - (p2 + d2 * t)).magnitude;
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
        if (shield != null)
            shield.HideGlow();                   // the shield's rim glow goes out when the snake is stone
        eyeLeft.gameObject.SetActive(false);     // stone eyes do not glow
        eyeRight.gameObject.SetActive(false);
        Tint(1f);
        room.SetStoneAmount(0f);
        room.OnBasiliskStone();
    }
}
