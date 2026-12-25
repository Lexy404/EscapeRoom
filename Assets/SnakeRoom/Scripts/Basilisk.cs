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
/// Stage 4b: the head is less predictable (random hole, random timing, short peeks), it stretches out into the room towards
/// the player (never closer than approachDistance, never through the player), the sweep varies and leans towards where the
/// player was last seen, and the body wriggles. The ending (shield, fire) behaves as before.
/// Stage 4c: the beams are dimmer when you look straight at the snake (the puddle shows it clearly and safely), a long stare
/// into its eyes is dangerous (head direction, not eye tracking), real cover protects, the beams light up gently after the head
/// appears, the start area is safe only for a few seconds, and the head keeps away from the tail.
/// Stage 4e: the head comes out of hidden hatches (a cover slides away first) in the walls, and rarely the ceiling and floor;
/// every appearance is different (peek, long scan, deep reach, sudden partial lunge, close approach), the sweep changes style,
/// and the beams petrify at a different speed depending on how the player looks (straight at the snake, elsewhere, or at the puddle).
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

    [Header("Stage 5a - smooth procedural body, head and tail")]
    [Tooltip("On: the smooth procedural body, head and tail are drawn. Off: the old spheres come back (the movement and the rules are the same either way).")]
    public bool useProceduralBody = true;
    [Tooltip("The smooth skin of the body (made by SnakeRoom > Upgrade Room (Stage 5a)).")]
    public SnakeSkin bodySkin;
    [Tooltip("The old head sphere and chain of spheres. They are hidden while the procedural body is on (they still move, so nothing else changes).")]
    public Renderer[] legacyRenderers;
    [Tooltip("What only exists for the procedural body (body skin, skull, jaw, tongue, pupils). Hidden when 'Use Procedural Body' is off.")]
    public Renderer[] proceduralRenderers;
    [Tooltip("Moves the jaw and the tongue.")]
    public SnakeHeadAnimator headAnimator;
    [Tooltip("The new snout reaches this far (metres) beyond the old head sphere, so the head stays this much further from the player's face than before.")]
    public float snoutExtra = 0.46f;

    [Header("Links")]
    public FireBowl fireBowl;
    public ShieldTarget shield;
    public SnakeRoomController room;
    public Material beamMaterial;

    [Header("Timing (seconds)")]
    [Tooltip("Not used since stage 4e (kept so a saved scene stays valid). The beams now use Beam Seconds Direct Look / No Look / Reflection (Stage 4e).")]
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

    [Header("Stage 12 - polish")]
    [Tooltip("The FIRST appearance only: after the head is fully out, it stays out and moves around for this many seconds before the big instructions in the middle of the view appear (the tail does not start either). 0 = off.")]
    public float firstShowSeconds = 5.5f;
    [Tooltip("On = while the fire burns the snake stays at the hole it is in at that moment (it does not go back in and does not change holes) until the fire is out. The shield stage always has priority.")]
    public bool lockHoleWhileFireBurns = true;
    [Tooltip("On = when the shield is put on its stand and the snake is at another hole, it pulls back quickly WITHOUT looking at the shield first, and only then comes out of the statue.")]
    public bool smoothShieldHandover = true;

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

    [Header("Stage 4b - less predictable, more threatening")]
    [Tooltip("0 = old scene values. Play (or SnakeRoom > Upgrade Room (Stage 4b)) applies the 4b values and sets this to 2.")]
    public int settingsVersion = 0;
    [Tooltip("Random: seconds the head stays out (min, max).")]
    public Vector2 stayRange = new Vector2(5f, 9f);
    [Tooltip("Random: seconds the head waits hidden between two appearances (min, max).")]
    public Vector2 waitRange = new Vector2(0.8f, 2.4f);
    [Tooltip("Random: seconds the head takes to come out (min, max). A short one is a quick, surprising appearance.")]
    public Vector2 emergeRange = new Vector2(1.8f, 3.2f);
    [Tooltip("Chance (0..1) that an appearance is only a short peek.")]
    [Range(0f, 1f)] public float peekChance = 0.2f;
    [Tooltip("How far (metres) the head may stretch out into the room beyond its normal spot.")]
    public float reachExtra = 3.5f;
    [Tooltip("Half the width of the head (metres): the head's sweep towards the room must have this much free space. Set it to the real head's size when the model is replaced.")]
    public float headRadius = 0.55f;
    [Tooltip("The head turns up to this many degrees towards the player while stretching out.")]
    public float maxReachYaw = 40f;
    [Tooltip("While stretching out, the head stays at least this far (metres, measured flat) from the player. Never less than Personal Space.")]
    public float approachDistance = 2.4f;
    [Tooltip("Random: seconds between two stretch / pull-back moves (min, max).")]
    public Vector2 lungeInterval = new Vector2(2.5f, 5f);
    [Tooltip("Speed (metres per second) of stretching out. Kept slow for VR comfort.")]
    public float lungeSpeed = 2.4f;
    [Tooltip("Speed (metres per second) of pulling back.")]
    public float pullBackSpeed = 3.5f;
    [Tooltip("How much the body wriggles sideways (metres).")]
    public float undulation = 0.25f;
    [Tooltip("Random: seconds of one full sweep (min, max).")]
    public Vector2 sweepPeriodRange = new Vector2(9f, 13.5f);
    [Tooltip("Each sweep is shifted left or right by up to this many degrees.")]
    public float sweepCenterJitter = 25f;
    [Tooltip("0..1: how strongly the sweep leans towards the place where the player was last seen / cast a spell. It does not follow the player.")]
    [Range(0f, 1f)] public float huntBias = 0.7f;
    public float huntFadeSeconds = 10f;

    [Header("Stage 4c - reflections are the smart way to look, a stare is dangerous")]
    [Tooltip("0 = old scene values. Play (or SnakeRoom > Upgrade Room (Stage 4c)) applies the 4c values and sets this to 3.")]
    public int settingsVersion4c = 0;
    [Tooltip("The beams are dimmed to this fraction while the player looks straight at the snake's eyes. In the puddle they stay clear.")]
    [Range(0.1f, 1f)] public float directStareBeamScale = 0.45f;
    [Tooltip("Dimming of the real glowing eyes (1 = as before). The eyes in the puddle stay fully bright.")]
    [Range(0.1f, 1f)] public float eyeDirectBrightness = 0.55f;
    [Tooltip("The beams fade in over this many seconds after the head appears, and cannot petrify during that time (a fair warning).")]
    public float beamArmSeconds = 0.7f;
    [Tooltip("The small safe area around the start point protects only this many seconds after the snake wakes (0 = no safe area at all). It used to be permanent, which let you solve the room without moving.")]
    public float spawnGraceSeconds = 5f;
    [Header("Stage 7 - a calm start (first wake-up only)")]
    [Tooltip("The FIRST time the snake wakes up, the player standing near the start point (see Safe Spawn Radius + Extra Start Radius) cannot be petrified for this many seconds, so the first instructions can be read in peace. Later wake-ups use Spawn Grace Seconds.")]
    public float firstSpawnGraceSeconds = 40f;
    [Tooltip("Added to Safe Spawn Radius during that first grace time (the player may shift a little while reading).")]
    public float extraStartRadius = 0.8f;
    [Tooltip("During that first grace time the head does not use holes whose coming-out point is left of this room X (metres, room coordinates): that is the side of the shield and the start. Set very low (-99) to switch off.")]
    public float firstGraceLeftLimitX = -1.5f;
    [Header("Stage 7 - the finale is not a still target")]
    [Tooltip("While the player aims the shield at the eyes, the head moves about (sideways and up/down) and darts to new places now and then.")]
    public bool finaleSway = true;
    [Tooltip("Stage 15: from the moment the shield stands, the head already sways a little on the spot (this share of the full sway range). Full sway starts when the aiming starts.")]
    [Range(0f, 1f)] public float idleSwayScale = 0.3f;
    [Tooltip("How far (metres) the head may move sideways and up/down around its final spot. The hole is 2.2 m wide, so keep the first number under about 1.1.")]
    public Vector2 finaleSwayRange = new Vector2(1.05f, 0.5f);
    [Tooltip("Seconds between two new places for the head (random in this range).")]
    public Vector2 finaleSwayInterval = new Vector2(1.7f, 3.1f);
    [Tooltip("Seconds the head takes to glide to a new place (smaller = faster dart).")]
    public float finaleSwaySmooth = 0.42f;
    [Tooltip("The aiming tolerance in the finale (degrees). The old value was 12. Applied once when the game starts (Stage 7 script).")]
    public float finaleAimTolerance = 8f;
    [Tooltip("A long stare into the snake's eyes (the direction the HEAD faces, seen through the headset; no eye tracking) petrifies, even outside the beams. Looking at the puddle never counts.")]
    public bool gazeDanger = true;
    [Tooltip("Seconds of staring, in a row, that petrify. Looking away makes it run down quickly.")]
    public float gazeSeconds = 3.5f;
    [Tooltip("How far (degrees) from the middle of the view the eyes may be and still count as a stare.")]
    public float gazeAngleDegrees = 9f;
    [Tooltip("The eyes must be closer than this (metres).")]
    public float gazeRange = 11f;
    [Tooltip("The snake's face must point at the player within this many degrees (it cannot catch your eye from behind its head).")]
    public float gazeFacingDegrees = 80f;
    [Tooltip("Cover really protects: a wall or pillar between the beam and the player's head AND chest means they are not hit.")]
    public bool coverBlocksBeams = true;
    [Tooltip("The beams get dim when the player's head is inside them (how dim, 0..1).")]
    [Range(0.05f, 1f)] public float headInsideBeamScale = 0.3f;

    [Header("Stage 4d - dramatic ending, puddle advantage")]
    [Tooltip("The final petrification: seconds from the moment the light locks on the eyes until the snake is stone and the gate opens. The beams stay on the whole time, and the player is safe.")]
    [Range(1f, 8f)] public float petrifySeconds = 4f;
    [Tooltip("0 = the whole snake turns grey at once. Higher = the grey spreads from the head to the tail (the shape of the snake shows how the light works).")]
    [Range(0f, 1.5f)] public float petrifySpread = 0.8f;
    [Tooltip("Not used since stage 4e (kept so a saved scene stays valid). See Beam Seconds Direct Look / No Look / Reflection (Stage 4e).")]
    public float beamReactionSeconds = 0.4f;
    [Tooltip("The beam is 'close' to the player when it passes within this many metres of their body. The puddle's beam turns orange-red and the wand buzzes softly before the beam touches them.")]
    public float beamWarnDistance = 2.5f;
    [Tooltip("Soft buzz in the wand hand while a beam is close but not on the player.")]
    public bool nearBeamBuzz = true;
    [Tooltip("The view in a reflection (puddle) is never counted as a stare at the real eyes, within this extra tolerance (times Gaze Angle Degrees).")]
    public float reflectionGazeMargin = 1.6f;

    [Header("Stage 4e - hidden hatches and an unpredictable snake")]
    [Tooltip("0 = old scene values. Play (or SnakeRoom > Upgrade Room (Stage 4e)) sets this to 5.")]
    public int settingsVersion4e = 0;
    [Tooltip("One hatch per hole, in the same order as Hide Points. An empty entry = that hole has no cover (the head just comes out). The upgrade menu fills this in.")]
    public SnakeHatch[] hatches;
    [Tooltip("Random: seconds from the moment the hatch starts to open until the head starts to come out (min, max). A rumble, then the snake.")]
    public Vector2 hatchLeadRange = new Vector2(0.9f, 2.2f);
    [Tooltip("NOT USED since stage 4f (see Ceiling Chance and Floor Chance). Kept so that the saved scene does not break.")]
    [Range(0f, 0.5f)] public float verticalChance = 0.14f;
    [Tooltip("Chance (0..1) that, while the snake is hidden, a hatch somewhere else rattles and hisses (a trick: the snake comes out elsewhere).")]
    [Range(0f, 1f)] public float decoyChance = 0.3f;

    [Header("Stage 4e - kinds of appearance (higher number = more often)")]
    public float normalWeight = 24f;
    [Tooltip("A short peek: out for a moment, then back.")]
    public float peekWeight = 22f;
    [Tooltip("A long scan: stays out a long time and sweeps slowly.")]
    public float scanWeight = 22f;
    [Tooltip("Deep: reaches far into the room (Deep Reach Multiplier times Reach Extra).")]
    public float deepWeight = 18f;
    [Tooltip("A sudden partial lunge: a fast dart out of the hole, a short strike, and back. Never closer than Approach Distance.")]
    public float lungeWeight = 14f;
    public float deepReachMultiplier = 1.8f;
    [Tooltip("Speed (metres per second) of the quick strike of a sudden lunge. The snake never comes closer than Approach Distance in a lunge.")]
    public float strikeSpeed = 5.5f;
    [Tooltip("Chance (0..1) that a scan or deep appearance creeps close to the player. It then stays this far (metres, head to head, min and max), never closer, and slowly.")]
    [Range(0f, 1f)] public float closeApproachChance = 0.25f;
    public Vector2 closeApproachDistance = new Vector2(1.4f, 1.5f);

    [Header("Stage 4f - ceiling and floor openings, looming, head direction")]
    [Tooltip("Share (0..1) of the regular appearances that come from a CEILING hatch. The real share is checked and corrected as the game goes on (a hatch that is blocked at that moment is made up for later).")]
    [Range(0f, 0.5f)] public float ceilingChance = 0.2f;
    [Tooltip("Share (0..1) of the regular appearances that come from a FLOOR hatch.")]
    [Range(0f, 0.5f)] public float floorChance = 0.2f;
    [Tooltip("When the player comes close to the head (flat distance, metres), the snake may loom over them: it lowers / leans its head towards the player, hisses, and holds a safe distance.")]
    public float loomTriggerDistance = 3.4f;
    [Tooltip("How close the head comes to the player's head when it looms (metres, head to head, min and max). Never less than Personal Space + 0.35.")]
    public Vector2 loomDistance = new Vector2(1.6f, 1.9f);
    [Tooltip("How long one loom lasts (seconds, min and max).")]
    public Vector2 loomSeconds = new Vector2(2f, 3.5f);
    [Tooltip("Quiet time after a loom before the next one (seconds, min and max).")]
    public Vector2 loomCooldown = new Vector2(4f, 8f);
    [Tooltip("How eagerly it looms once the player is close: chance per second. 0 = never.")]
    [Range(0f, 3f)] public float loomRatePerSecond = 1.2f;
    [Tooltip("The head never turns more than this many degrees sideways away from the direction of its hole (wall holes). It looks down or up freely.")]
    public float maxHeadTurnDegrees = 80f;
    [Tooltip("Ceiling and floor holes: the head never turns more than this many degrees away from the direction of the hole (straight down / straight up).")]
    public float maxHeadTurnVerticalDegrees = 110f;
    [Header("Stage 6b")]
    [Tooltip("While the fire burns the head turns less far from its hole's direction (sideways), so the neck does not fold over the face and eyes. A hole that would need a bigger turn counts as 'cannot see the fire' and another hole is used.")]
    public float fireHeadTurnDegrees = 58f;

    [Header("Stage 4e - variation")]
    [Tooltip("Random: the whole path of a wall appearance is moved up or down by up to this many metres (the hole is 2.2 m high).")]
    public float heightVariation = 0.45f;
    [Tooltip("Random: metres the head comes out farther (+) or less far (-) than the normal spot (min, max).")]
    public Vector2 depthVariation = new Vector2(-0.6f, 0.9f);
    [Tooltip("Pause between two appearances: usually Wait Range, sometimes a quick one, sometimes a long silence.")]
    public Vector2 waitQuickRange = new Vector2(0.3f, 0.9f);
    public Vector2 waitLongRange = new Vector2(3.5f, 7.5f);
    [Range(0f, 0.5f)] public float waitQuickChance = 0.25f;
    [Range(0f, 0.5f)] public float waitLongChance = 0.25f;
    [Tooltip("From a ceiling hatch the head drops at most this far (metres) below its normal spot.")]
    public float ceilingMaxDrop = 2.4f;
    [Tooltip("From a floor hatch the head rises at most this far (metres) above its normal spot.")]
    public float floorMaxRise = 1.4f;
    [Tooltip("Chance (0..1) of each sweep style: darting (pauses, quick turns) and creeping (slow drift). The rest is the smooth side-to-side sweep.")]
    [Range(0f, 1f)] public float dartChance = 0.4f;
    [Range(0f, 1f)] public float creepChance = 0.2f;
    [Tooltip("Height (metres above the floor) the beams sweep at when the snake rises from the floor.")]
    public float floorSweepHeight = 1.3f;

    [Header("Stage 4e - how fast the beams petrify, depending on how the player looks")]
    [Tooltip("A beam on the player while they look straight at the snake: petrified after this many seconds.")]
    public float beamSecondsDirectLook = 2f;
    [Tooltip("A beam on the player while they look somewhere else: petrified after this many seconds.")]
    public float beamSecondsNoLook = 4f;
    [Tooltip("A beam on the player while they look at the puddle (the reflection): petrified after this many seconds.")]
    public float beamSecondsReflection = 6f;
    [Tooltip("How fast the petrify meter drains (fraction per second) while no beam is on the player. 0.6 = full to empty in about 1.7 s. Switching how you look never empties it.")]
    public float exposureRecoveryPerSecond = 0.6f;
    [Tooltip("The view counts as 'straight at the snake' when the eyes are within about this many degrees of the middle of the view (head direction, no eye tracking).")]
    public float directLookDegrees = 22f;

    [Header("Stage 8 - the head comes to the fire, the shield protects, a warning before the beams")]
    [Tooltip("While the fire burns, the head and neck really stretch towards the bowl (not only the head turning), hesitate, weave and look it over. When the fire goes out it draws back and looks for the player again.")]
    public bool fireApproach = true;
    [Tooltip("The head never comes closer than this (metres) to the flame, so it never touches the bowl.")]
    public float fireStopDistance = 2.3f;
    [Tooltip("At most this far (metres) from its normal spot.")]
    public float fireApproachMax = 5.5f;
    [Tooltip("Speed (metres per second) of stretching towards the fire. Slow = threatening.")]
    public float fireApproachSpeed = 1.5f;
    [Tooltip("On = while the player carries the shield (Leviosa) and holds it between themselves and the snake, the beams and the gaze cannot petrify them.")]
    public bool shieldProtects = true;
    [Tooltip("How close (metres) the shield's middle must be to the line from the eyes to the player's head or chest.")]
    public float shieldCoverRadius = 0.65f;
    [Tooltip("A short low swell is heard when the head starts to come out (just before the beams are armed).")]
    public bool armWarningSound = true;
    [Tooltip("Stage 8b: how eager the snake is about the burning bowl. 0 = calm (stage 8). 1 = it stretches faster, darts forward now and then, bobs and sways its head and hisses.")]
    [Range(0f, 1f)] public float fireExcitement = 1f;

    const float RoomTop = 7f;                     // the ceiling's underside, in the room's own coordinates (the builder's room is 7 m high)
    const float MaxHeadSpeed = 5f;
    const float MinAimMoveDegrees = 10f;        // the player must really move the aim (not just stand and look) before the light can lock
    const float ShieldTurnDegreesPerSecond = 120f;
    const float ReturnBeamLength = 6f;       // metres per second: no sudden jumps of the head

    // stage 8
    float m_FireLean, m_FireLeanLimit, m_NextFireLeanCheck, m_NextFireHiss, m_NextFireHiss2, m_FireSwayScale = 1f, m_FireDance;

    bool m_Awake, m_Stone, m_Staring, m_Retreating;
    // stage 5b: after the head has gone back into the hole, the body is first pulled all the way in, and only then does the hatch close
    bool m_Tuck;
    float m_TuckTimer;
    bool m_BodyShown = true;
    const float TuckSpeed = 7f;              // metres per second at which a part of the body that is still in the room slides into the hole
    const float TuckMaxSeconds = 2.5f;       // safety: the hatch closes after this even if something is still not in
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
    // stage 4b
    Vector3[] m_Raw;                       // the body's real positions (the wriggle is added only to what is drawn)
    Vector3 m_Mouth, m_Axis;               // where the active hole meets the room, and the hole's direction (into the room)
    float m_Reach, m_ReachTarget, m_ReachLimit, m_NextReachCheck, m_NextLunge;
    float m_MoveSec = 3f, m_StayTarget = 7f, m_WaitTarget = 2f;
    bool m_Peek;
    int m_PrevSlot = -1;
    float m_SweepPhase, m_SweepPeriod = 12f, m_PeriodTarget = 12f, m_SweepCenterYaw, m_CenterTarget;
    float m_HuntT;
    Vector3 m_HuntPoint;
    // stage 4c
    float m_Gaze, m_Arm, m_SpawnGraceUntil, m_NextPulse, m_HintAt = -1f;
    bool m_Dormant;
    bool m_FirstWakeDone, m_FirstGrace;                              // stage 7
    Vector3 m_SwayOffset, m_SwayTarget, m_SwayVel;                  // stage 7
    float m_NextSway;
    // stage 4d
    bool m_Petrifying;
    float m_PetrifyT, m_EyeLife = 1f, m_NextNearBuzz;
    float[] m_PetrifyOrder;
    bool m_Hissed1, m_Hissed2;
    string[] m_EyeProperty;
    Material[] m_EyeMaterials;
    Color[] m_EyeFullColors;
    // stage 4e
    enum Appearance { Normal, Peek, Scan, Deep, Lunge }
    enum SweepStyle { Smooth, Darting, Creeping }
    Appearance m_Appearance = Appearance.Normal, m_LastAppearance = Appearance.Normal;
    SweepStyle m_Style;
    HatchKind m_Kind;
    Vector3 m_Offset;                      // moves the whole path of the active hole (height variation)
    float m_Depth;                         // moves the show point along the hole's axis (depth variation)
    float m_Lead, m_ReachMax, m_ReachHeight, m_HeadSpeed = MaxHeadSpeed, m_AimSpeedScale = 1f;
    bool m_CloseNow, m_Struck;
    float m_CloseDistance = 1.45f;
    int m_SinceVertical = 5, m_DecoySlot = -1;
    // stage 4f
    int m_Regular, m_CeilCount, m_FloorCount, m_VerticalStreak, m_ForceVerticalAt = 3;
    float m_Loom, m_LoomTarget, m_LoomUntil, m_NextLoomAt, m_LoomDistance = 1.7f, m_NextLoomCheck;
    Vector3 m_LastFlat = Vector3.forward;
    float m_DecoyAt = -1f;
    readonly int[] m_History = { -1, -1, -1, -1 };
    float m_Yaw, m_YawTarget, m_YawHold, m_YawSpeed;
    float m_Direct, m_Reflect, m_BeamSeconds;
    readonly System.Collections.Generic.List<int> m_Candidates = new System.Collections.Generic.List<int>();
    readonly System.Collections.Generic.List<float> m_Weights = new System.Collections.Generic.List<float>();
    static readonly RaycastHit[] s_Hits = new RaycastHit[24];
    static readonly Color StoneColor = new Color(0.5f, 0.5f, 0.52f, 1f);

    public bool IsAwake => m_Awake;

    // stage 12
    bool m_FirstShowOn;
    float m_FirstShowUntil = -1f, m_FirstShowGiveUp;
    int m_FireLockSlot = -1;
    bool m_CrawlPlayed, m_HandoverRetreat;

    /// <summary>Stage 12: true during the first appearance's calm moment (the head is out and the big instructions + the tail wait).</summary>
    public bool FirstShowHold
    {
        get
        {
            if (!m_FirstShowOn)
                return false;
            if (m_Stone || m_Petrifying || ShieldMode || FireBurns() || (room != null && room.IsDead))
            {
                m_FirstShowOn = false;
                return false;
            }
            float end = m_FirstShowUntil > 0f ? m_FirstShowUntil : m_FirstShowGiveUp;     // (until the head is out; a safety limit if it never gets out)
            if (Time.time >= end)
            {
                m_FirstShowOn = false;
                return false;
            }
            return true;
        }
    }

    /// <summary>Stage 12: the fire burns and the snake keeps the hole it is in. The shield stage has priority (then this is false).</summary>
    bool FireLocked => lockHoleWhileFireBurns && m_FireLockSlot >= 0 && m_FireLockSlot == m_Slot && !ShieldMode && !m_Petrifying && FireBurns();

    void UpdateFireLock()
    {
        if (!lockHoleWhileFireBurns || ShieldMode || m_Petrifying || m_Stone || !FireBurns())
        {
            m_FireLockSlot = -1;
            return;
        }
        // lit while the head is out: this hole stays. Lit while the head is coming out / the hatch is opening: it keeps this hole only if it can see the
        // fire from it (else another hole is chosen, as before). Lit while it is going back / hidden: the next hole it comes out of is the one it keeps.
        if (m_FireLockSlot < 0 && (m_Phase == 1 || ((m_Phase == 0 || m_Phase == 4) && !FireBlockedFrom(m_Slot))))
            m_FireLockSlot = m_Slot;
    }

    /// <summary>The snake has turned to stone (the room is solved).</summary>
    public bool IsStone => m_Stone;

    /// <summary>Stage 4d: the final petrification has started (the player is safe from now on). True until the room is reset, also after the snake is stone.</summary>
    public bool IsEnding => m_Petrifying || m_Stone;

    /// <summary>Stage 4d: 0..1, how close a real beam passes to the player's body (1 = on them). The puddle's beam marker shows it.</summary>
    public float BeamThreat { get; private set; }

    /// <summary>The full (undimmed) colour of the eyes, for the reflections.</summary>
    public Color EyeFullColor
    {
        get
        {
            Color c = m_EyeFullColors != null && m_EyeFullColors.Length > 0 ? m_EyeFullColors[0] : new Color(1f, 0.9f, 0.2f);
            return c * m_EyeLife;        // stage 4d: the eyes (and their reflection) go dark while the snake turns to stone
        }
    }

    /// <summary>For the reflections: where beam 0 / 1 starts and ends right now (false = that beam is off).</summary>
    public bool TryGetBeam(int index, out Vector3 from, out Vector3 to, out float widthScale)
    {
        from = to = Vector3.zero;
        widthScale = 1f;
        if (m_Beams == null || index < 0 || index >= m_Beams.Length || m_Beams[index] == null || !m_Beams[index].enabled)
            return false;
        from = m_Beams[index].GetPosition(0);
        to = m_Beams[index].GetPosition(1);
        widthScale = m_Beams[index].startWidth / 0.2f;
        return true;
    }

    /// <summary>Can the snake see the player right now? (wand lit, or a spell just gave them away)</summary>
    public bool PlayerVisible => SnakeRoomUtil.LumosOn() || Time.time < m_RevealUntil;

    /// <summary>The stage 4b balance (called by Play when the scene still has the old values, and by the upgrade menu).</summary>
    public void ApplyStage4bDefaults()
    {
        killSeconds = 2.0f;          // was 2.5
        reflectSeconds = 1.0f;       // the snake's own petrification: was 1.5
        sweepHalfAngle = 65f;        // was 60
        settingsVersion = 2;
    }

    /// <summary>The hatch of this hole (null = it has none).</summary>
    SnakeHatch HatchOf(int slot)
    {
        return hatches != null && slot >= 0 && slot < hatches.Length ? hatches[slot] : null;
    }

    /// <summary>The hatch whose opening is nearest to a point (within radius metres), or null. The tail uses it for its two holes.</summary>
    public SnakeHatch HatchNear(Vector3 world, float radius)
    {
        if (hatches == null)
            return null;
        SnakeHatch best = null;
        float bestDistance = radius;
        foreach (var hatch in hatches)
        {
            if (hatch == null)
                continue;
            float d = Vector3.Distance(hatch.Center, world);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = hatch;
            }
        }
        return best;
    }

    void SnapAllHatches()
    {
        if (hatches == null)
            return;
        foreach (var hatch in hatches)
            if (hatch != null)
                hatch.SnapClosed();
    }

    /// <summary>The stage 4e marker (every 4e value has its own default; nothing in an older scene needs to change).</summary>
    public void ApplyStage4eDefaults()
    {
        settingsVersion4e = 5;
    }

    /// <summary>The stage 4c values (called by Play when the scene still has the old ones, and by the upgrade menu).</summary>
    public void ApplyStage4cDefaults()
    {
        if (Mathf.Abs(beamStartBrightness - 0.3f) < 0.001f)
            beamStartBrightness = 0.2f;      // was 0.3: the real beams are dimmer, the puddle shows them clearly
        if (Mathf.Abs(beamEndBrightness - 0.15f) < 0.001f)
            beamEndBrightness = 0.09f;       // was 0.15
        settingsVersion4c = 3;
    }

    void Awake()
    {
        if (settingsVersion < 2)
            ApplyStage4bDefaults();
        if (settingsVersion4c < 3)
            ApplyStage4cDefaults();
        if (settingsVersion4e < 5)
            ApplyStage4eDefaults();
        SetUpEyes();
        m_Raw = new Vector3[segments != null ? segments.Length : 0];
        m_Beams = new[] { MakeBeam("BeamLeft"), MakeBeam("BeamRight") };
        m_ReturnBeams = new[] { MakeBeam("ReturnLeft"), MakeBeam("ReturnRight") };   // light coming back from the shield
        m_Materials = new Material[bodyRenderers.Length];
        m_BaseColors = new Color[bodyRenderers.Length];
        m_SelfColors = new Color[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            m_Materials[i] = bodyRenderers[i].material;   // own copy, so only the snake changes colour
            // (A model with another shader may lack these two colours: then it simply does not turn grey, and nothing breaks.)
            m_BaseColors[i] = m_Materials[i].HasProperty("_BaseColor") ? m_Materials[i].GetColor("_BaseColor") : Color.white;
            m_SelfColors[i] = m_Materials[i].HasProperty("_SelfLight") ? m_Materials[i].GetColor("_SelfLight") : Color.black;
        }
        ApplyBodyMode();
    }

    // Stage 5a: the procedural body replaces the old spheres on screen (the spheres keep moving, so the rules do not change).
    bool ProceduralBodyOn => useProceduralBody && bodySkin != null;

    float SnoutExtra => (ProceduralBodyOn && headAnimator != null) ? snoutExtra : 0f;

    void ApplyBodyMode()
    {
        bool on = ProceduralBodyOn;
        if (legacyRenderers != null)
            foreach (var r in legacyRenderers)
                if (r != null)
                    r.enabled = !on;
        if (proceduralRenderers != null)
            foreach (var r in proceduralRenderers)
                if (r != null)
                    r.enabled = on;
    }

    void Hiss(float seconds)
    {
        if (headAnimator != null)
            headAnimator.Hiss(seconds);
    }

    /// <summary>0..1: how far the head has come down towards the player (the threatening approach).</summary>
    public float LoomAmount => m_Loom;

    /// <summary>The head is out of its hole (not hidden or waiting behind the hatch).</summary>
    public bool HeadOut => m_Phase != 3 && m_Phase != 4;

    /// <summary>Stage 8: where the hole is that the head is in (or last used), in the world. The tail leaves through the hole nearest to it.</summary>
    public Vector3 CurrentHolePoint
    {
        get
        {
            if (hidePoints != null && m_Slot >= 0 && m_Slot < hidePoints.Length && hidePoints[m_Slot] != null)
                return hidePoints[m_Slot].position;
            return transform.position;
        }
    }

    // The real eyes get their own material copy and glow less; the reflections use EyeFullColor, so the puddle shows them fully.
    void SetUpEyes()
    {
        var eyes = new[] { eyeLeft, eyeRight };
        m_EyeMaterials = new Material[eyes.Length];
        m_EyeFullColors = new Color[eyes.Length];
        m_EyeProperty = new string[eyes.Length];
        for (int i = 0; i < eyes.Length; i++)
        {
            var r = eyes[i] != null ? eyes[i].GetComponent<Renderer>() : null;
            if (r == null)
                continue;
            var m = r.material;                         // own copy
            string property = m.HasProperty("_Color") ? "_Color" : (m.HasProperty("_BaseColor") ? "_BaseColor" : null);
            if (property == null)
                continue;
            Color full = m.GetColor(property);
            m_EyeMaterials[i] = m;
            m_EyeFullColors[i] = full;
            m_EyeProperty[i] = property;
            Color dim = full * eyeDirectBrightness;
            dim.a = full.a;
            m.SetColor(property, dim);
        }
    }

    // Stage 4d: 1 = the eyes glow as normal, 0 = dark (stone). Both the real eyes and the puddle's / shield's copies follow it.
    void SetEyeLife(float life)
    {
        m_EyeLife = Mathf.Clamp01(life);
        if (m_EyeMaterials == null)
            return;
        for (int i = 0; i < m_EyeMaterials.Length; i++)
        {
            if (m_EyeMaterials[i] == null || m_EyeProperty == null || m_EyeProperty[i] == null)
                continue;
            Color c = m_EyeFullColors[i] * eyeDirectBrightness * m_EyeLife;
            c.a = m_EyeFullColors[i].a;
            m_EyeMaterials[i].SetColor(m_EyeProperty[i], c);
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
        m_SweepPhase = 0f;
        m_SweepPeriod = m_PeriodTarget = Mathf.Max(1f, sweepSeconds);
        m_SweepCenterYaw = m_CenterTarget = 0f;
        m_HuntT = 0f;
        m_Reach = m_ReachTarget = 0f;
        m_Peek = false;
        m_MoveSec = moveSeconds;
        m_Staring = false;
        m_Retreating = false;
        m_Tuck = false;
        m_Arm = 0f;
        m_Gaze = 0f;
        // stage 7: the first wake-up gives a long calm start (to read the first instructions); later ones use the old short grace
        m_FirstGrace = !m_FirstWakeDone;
        m_FirstWakeDone = true;
        m_SpawnGraceUntil = Time.time + Mathf.Max(0f, m_FirstGrace ? Mathf.Max(spawnGraceSeconds, firstSpawnGraceSeconds) : spawnGraceSeconds);
        m_HintAt = -1f;
        m_Exposure = 0f;
        m_Direct = m_Reflect = 0f;
        m_BeamSeconds = 0f;
        m_LastAppearance = Appearance.Normal;
        m_SinceVertical = 5;
        ResetVerticalStats();
        m_FireLockSlot = -1;
        m_FirstShowOn = m_FirstGrace && firstShowSeconds > 0.01f;      // stage 12: the first wake-up only
        m_FirstShowUntil = -1f;
        m_FirstShowGiveUp = Time.time + 40f;
        StartAppearance(FirstSlot(), true);  // the first appearance is a plain one (stage 7: never from a hole on the shield's side)
        SnakeRoomSound.Play(head.position, 1f);
        Hiss(1.2f);
    }

    /// <summary>Stage 7: the hole of the first appearance: the first hole, unless it is on the left side; then the hole nearest to the middle of the back wall.</summary>
    int FirstSlot()
    {
        if (hidePoints == null || hidePoints.Length == 0)
            return 0;
        if (!IsLeftHole(0))
            return 0;
        Transform rt = room != null ? room.transform : transform;
        Vector3 back = new Vector3(0f, 3f, 6.4f);
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < hidePoints.Length; i++)
        {
            if (hidePoints[i] == null || showPoints[i] == null || IsLeftHole(i))
                continue;
            float d = Vector3.Distance(rt.InverseTransformPoint(showPoints[i].position), back);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }
        return best;
    }

    /// <summary>Stage 7: does this hole come out on the left side (the shield's side and the start's), in the room's own coordinates?</summary>
    bool IsLeftHole(int slot)
    {
        if (slot < 0 || slot >= showPoints.Length || showPoints[slot] == null)
            return false;
        Transform rt = room != null ? room.transform : transform;
        return rt.InverseTransformPoint(showPoints[slot].position).x < firstGraceLeftLimitX;
    }

    bool FirstGraceOn => m_FirstGrace && Time.time < m_SpawnGraceUntil;

    /// <summary>Back to the start of the room: asleep, hidden, not stone.</summary>
    public void ResetState()
    {
        m_Awake = false;
        m_Stone = false;
        m_Staring = false;
        m_Retreating = false;
        m_Tuck = false;
        m_Exposure = 0f;
        m_ReflectTimer = 0f;
        m_WasLocked = false;
        m_AimInit = false;
        m_AimMoved = false;
        m_RevealUntil = 0f;
        m_Gaze = 0f;
        m_Arm = 0f;
        m_Dormant = false;
        m_HintAt = -1f;
        m_Petrifying = false;
        m_PetrifyT = 0f;
        m_Hissed1 = m_Hissed2 = false;
        BeamThreat = 0f;
        m_SwayOffset = m_SwayTarget = m_SwayVel = Vector3.zero;
        m_NextSway = 0f;
        m_FireLean = m_FireLeanLimit = 0f;
        m_FirstShowOn = false;
        m_FirstShowUntil = -1f;
        m_FireLockSlot = -1;
        m_HandoverRetreat = false;
        SetEyeLife(1f);
        if (room != null)
            room.BeamDanger = 0f;
        m_Slot = 0;
        m_PrevSlot = -1;
        m_Phase = 3;
        m_PhaseTimer = 0f;
        m_Reach = m_ReachTarget = m_ReachLimit = 0f;
        m_Peek = false;
        m_HuntT = 0f;
        m_MoveSec = moveSeconds;
        m_WaitTarget = waitSeconds;
        // stage 4e: every hatch shut (the screen is dark during a reset), the appearance state cleared
        m_Offset = Vector3.zero;
        m_Depth = 0f;
        m_Kind = HatchKind.Wall;
        m_Appearance = m_LastAppearance = Appearance.Normal;
        m_CloseNow = false;
        m_Struck = false;
        m_Direct = m_Reflect = 0f;
        m_BeamSeconds = 0f;
        m_DecoyAt = -1f;
        m_DecoySlot = -1;
        m_SinceVertical = 5;
        ResetVerticalStats();
        for (int i = 0; i < m_History.Length; i++)
            m_History[i] = -1;
        SnapAllHatches();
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
        MarkPlayerSeen();            // the flash tells it roughly where they stand (it does not follow them afterwards)
    }

    void MarkPlayerSeen()
    {
        m_HuntPoint = SnakeRoomUtil.PlayerHead();
        m_HuntT = huntFadeSeconds;
    }

    // Puts the head in a slot's hiding place, with the body laid out straight behind it (outside the room),
    // so when the head comes out the body trails out of the same hole instead of cutting across the room.
    void PlaceHeadInHole(int slot)
    {
        Vector3 hide = HidePosition(slot);
        Vector3 inward = (ShowPosition(slot) - hide).normalized;
        head.position = hide;
        head.rotation = Quaternion.LookRotation(inward, Mathf.Abs(inward.y) > 0.95f ? Vector3.forward : Vector3.up);     // (a ceiling / floor hole points straight down / up)
        for (int i = 0; i < segments.Length; i++)
        {
            segments[i].position = head.position - head.forward * segmentSpacing * (i + 1);
            if (m_Raw != null && i < m_Raw.Length)
                m_Raw[i] = segments[i].position;
        }
        RefreshMouth();
    }

    // ---------------------------------------------------------------- every frame

    void Update()
    {
        UpdateRevealGlow();
        if (!m_Awake || m_Stone)
            return;
        // Stage 4c: while the player is somewhere else (the room sits in the main scene) the snake sleeps where it is.
        if (room != null && !room.PlayerInside && !m_Petrifying)
        {
            if (!m_Dormant)
            {
                m_Dormant = true;
                SetAllBeams(false);
                room.BeamDanger = 0f;
                BeamThreat = 0f;
            }
            return;
        }
        m_Dormant = false;
        float dt = Time.deltaTime;
        m_Arm += dt;

        m_HuntT = Mathf.Max(0f, m_HuntT - dt);
        UpdateSlots(dt);

        // 1. Where does the snake want to look? Shield first, then fire, then its fixed sweep.
        Vector3 player = SnakeRoomUtil.PlayerHead();
        bool shieldMode = ShieldMode;
        // stage 12: the shield stands but the head is still at another hole: it does not look at the shield now, it just pulls back (see UpdateSlots)
        bool leaving = smoothShieldHandover && shieldMode && !m_Petrifying && m_Slot != FinalSlot;
        bool fireMode = !shieldMode && FireBurns();
        if (shieldMode || fireMode)
            m_Staring = false;
        Vector3 desired;
        if (leaving)
            desired = head.position + (m_Axis.sqrMagnitude > 0.0001f ? m_Axis : head.forward) * 4f;       // straight out of the hole it is leaving
        else if (shieldMode)
            desired = shield.transform.position;
        else if (fireMode)
            desired = fireBowl.lookPoint.position;
        else if (m_Loom > 0.4f && m_Phase == 1)
            desired = player + Vector3.down * 0.35f;      // stage 4f: looming: the head turns down / towards the player
        else if (m_Staring)
            desired = m_StarePoint;           // stays where it touched the player; it does not follow them
        else
        {
            m_SweepTime += dt;
            AdvanceSweep(dt);
            desired = SweepPoint();
        }
        m_AimPoint = Vector3.SmoothDamp(m_AimPoint, desired, ref m_AimVelocity, 0.2f, aimSpeed * m_AimSpeedScale, dt);

        // 2. Turn the head and shoot the beams.
        Vector3 eye = EyeCenter();
        Vector3 dir = m_AimPoint - eye;
        if (dir.sqrMagnitude < 0.0001f)
            dir = head.forward;
        dir.Normalize();
        if (!shieldMode || leaving)
            dir = ClampHeadDirection(dir);      // stage 4f: no extreme twist of the head against the body
        head.rotation = StableLook(dir);

        // The beams are only on while the head is out of the wall.
        bool headOut = m_Phase != 3 && m_Phase != 4;         // (4 = the hatch is opening, the head is still hidden)
        float length = beamLength;
        if (SnakeRoomUtil.FirstHit(eye, dir, beamLength, out var hit))
            length = hit.distance;               // walls, pillars and the floor stop the beam
        // stage 8: the shield the player carries is a real cover: the beam ends on it, and it cannot petrify the one behind it
        bool covered = ShieldCovers(eye, player);
        if (covered && Vector3.Angle(dir, player - eye) < 30f)
            length = Mathf.Min(length, Vector3.Distance(eye, shield.transform.position));
        // Looking at the fire or the shield: the beams end there instead of going on past it.
        bool distracted = shieldMode || fireMode;
        if (distracted)
            length = Mathf.Min(length, Vector3.Distance(eye, m_AimPoint));
        float armed = Mathf.Clamp01(m_Arm / Mathf.Max(0.05f, beamArmSeconds));      // the beams fade in after the head appears
        if (headOut && !leaving)
            DrawBeams(dir, length, shieldMode && m_ReflectTimer > 0f, distracted, armed, eye);
        else
            SetAllBeams(false);

        // 3. Is the player in the beam, and can the snake see them? (not in the first moments after the head appears)
        UpdateViewStates(eye, dt);              // stage 4e: how the player looks (straight at the snake, at the puddle, elsewhere)
        // stage 6b: while the fire burns and the snake is drawn to it, the beams are only for show: the player can walk through them safely.
        // (Before, only the gaze was switched off here, so a beam that was still turning towards the fire, or a player standing between the
        // snake and the bowl, could still fill the petrify meter.)
        bool inBeam = headOut && armed >= 1f && !shieldMode && !distracted && !covered && !room.IsDead && PlayerVisible && PlayerInBeam(eye, dir, length, player);
        UpdateBeamThreat(headOut && armed >= 1f && !shieldMode && !distracted && !covered && !room.IsDead && PlayerVisible && !InSpawnGrace(player),
                         inBeam, eye, dir, length, player, dt);
        if (inBeam)
        {
            m_Exposure += dt * ExposureRate();       // stage 4e: a fraction of the meter per second, depending on how the player looks
            m_BeamSeconds += dt;
            m_HuntPoint = player;                // remembers where it saw them (the beam itself stays put)
            m_HuntT = huntFadeSeconds;
            if (!m_Staring && !distracted)
            {
                m_Staring = true;
                m_StarePoint = m_AimPoint;
                SnakeRoomSound.Play(head.position, 0.9f);    // "I see you"
                Hiss(1.0f);
            }
            m_StareRelease = stareHoldSeconds;
        }
        else
        {
            m_Exposure = Mathf.Max(0f, m_Exposure - dt * Mathf.Max(0.05f, exposureRecoveryPerSecond) * (distracted ? 4f : 1f));   // stage 6b: the warning clears fast once the fire has the snake's attention
            if (m_Exposure <= 0f)
                m_BeamSeconds = 0f;
            if (m_Staring)
            {
                m_StareRelease -= dt;
                if (m_StareRelease <= 0f || !headOut)
                    m_Staring = false;           // back to the sweep, smoothly from where it stopped
            }
        }

        // 3b. Stage 4c: a long stare straight into the eyes (the way the head faces, no eye tracking). Not while the snake
        // looks at the fire or the shield (then it is not looking at the player), and never through the puddle.
        bool gazing = gazeDanger && headOut && armed >= 1f && !distracted && !covered && !room.IsDead && PlayerVisible
                      && !InSpawnGrace(player) && PlayerStaresAtEyes(eye);
        m_Gaze = gazing ? m_Gaze + dt : Mathf.Max(0f, m_Gaze - dt * 2f);

        float beamDanger = Mathf.Clamp01(m_Exposure);      // stage 4e: the meter is 0..1 (full = petrified)
        float gazeDanger01 = m_Gaze / Mathf.Max(0.5f, gazeSeconds);
        float danger = Mathf.Max(beamDanger, gazeDanger01);
        if (!room.IsDead)
        {
            room.BeamDanger = danger;            // the room darkens the view with it
            WarnPlayer(danger, dt);
        }
        if (m_Exposure >= 1f || m_Gaze >= gazeSeconds)
        {
            string cause = m_Exposure >= 1f
                ? "BEAM (" + ViewStateName() + ", about " + m_BeamSeconds.ToString("0.0") + " s in the beam)"
                : "GAZE (stared at the real eyes " + m_Gaze.ToString("0.0") + " s)";
            var reflections = SnakeReflections.Current;
            cause += "; looking at the reflection: "
                + (reflections != null && reflections.IsViewOnReflection(Camera.main.transform.position, Camera.main.transform.forward, eye, gazeAngleDegrees * reflectionGazeMargin) ? "yes" : "no");
            m_Exposure = 0f;
            m_BeamSeconds = 0f;
            m_Gaze = 0f;
            m_Staring = false;
            room.PlayerPetrified(cause);
        }
        UpdateReflectionHint(danger, distracted);

        // 4. Is the beam hitting the shield? Then it bounces back and the snake slowly turns to stone.
        if (shieldMode)
        {
            if (m_Petrifying)
            {
                UpdatePetrify(eye, dt);
            }
            else
            {
                bool onShield = headOut && Vector3.Distance(m_AimPoint, shield.transform.position) < 0.5f && ShieldIsVisible(eye);
                UpdateAiming(eye, onShield, dt);
            }
        }
    }

    void LateUpdate()
    {
        // The body follows the head, each part keeping a fixed distance from the part in front of it.
        // Parts that are still behind the hole's mouth stay on the hole's line (so the body never bends through a wall).
        if (segments == null || head == null || m_Raw == null || m_Raw.Length != segments.Length)
            return;
        // Stage 11: a statue does not move. (The wriggle used to slow down only WHILE it was turning to stone and started again the moment it
        // was stone, because the "petrifying" flag is switched off at that point.) The body stays exactly as it was drawn.
        if (m_Stone)
            return;
        RefreshMouth();
        Vector3 previous = head.position;
        Vector3 previousDirection = head.forward;
        for (int i = 0; i < segments.Length; i++)
        {
            Vector3 offset = m_Raw[i] - previous;
            if (offset.sqrMagnitude < 0.0001f)
                offset = -head.forward * 0.01f;
            Vector3 p = previous + offset.normalized * segmentSpacing;
            float along = Vector3.Dot(p - m_Mouth, m_Axis);
            if (along < 0f)
                p = m_Mouth + m_Axis * along;
            bool tucking = m_Tuck && m_Phase == 2;
            if (m_Phase >= 3 || tucking)
            {
                // stage 5b: waiting behind the hatch the body lies straight behind the head, inside the hole (as it does when the head comes
                // out); right after a retreat the parts that are still in the room slide there first (see the Tuck in phase 2)
                Vector3 inside = HidePosition(m_Slot) - m_Axis * (segmentSpacing * (i + 1));
                p = m_Phase >= 3 ? inside : Vector3.MoveTowards(p, inside, TuckSpeed * Time.deltaTime);
                along = Vector3.Dot(p - m_Mouth, m_Axis);
            }
            m_Raw[i] = p;

            // the wriggle: only what is drawn is moved, the real chain stays smooth
            Vector3 toFront = (previous - p);
            Vector3 side = Vector3.Cross(Vector3.up, toFront.sqrMagnitude > 0.0001f ? toFront.normalized : previousDirection);
            float amount = undulation * Mathf.Clamp01(along / 3f) * (0.5f + 0.5f * (i / Mathf.Max(1f, segments.Length - 1f)));
            if (m_Petrifying)
                amount *= 1f - Mathf.SmoothStep(0f, 1f, PetrifyProgress());      // the body slows down and freezes as it turns to stone
            segments[i].position = p + side.normalized * (Mathf.Sin(Time.time * 2.1f - i * 0.85f) * amount);
            previousDirection = toFront;
            previous = p;
        }
        KeepEyesInView();
        if (ProceduralBodyOn)
        {
            // stage 5b: while the snake waits behind a closed hatch its skin is not drawn at all (so nothing of it can show in the wall,
            // the ceiling, the floor or the reflections); it is drawn again when the hatch starts to open
            bool shown = m_Phase != 3;
            if (shown != m_BodyShown)
            {
                m_BodyShown = shown;
                bodySkin.SetVisible(shown);
            }
            if (shown)
                bodySkin.Rebuild();              // stage 5a: the smooth skin follows the chain (after it has moved)
        }
    }

    [Header("Stage 11 - the body never hides the eyes")]
    [Tooltip("When the face is turned towards the player and a part of the body would cover the eyes (an odd pose), only the DRAWN body bends a little to the side, so the eyes stay visible. The real chain, the hole and the rules of the game are not touched.")]
    public bool keepEyesVisible = true;
    [Tooltip("How many parts of the body, counted from the head, may bend away.")]
    [Range(2, 14)] public int eyeClearSegments = 11;
    [Tooltip("Free space (metres) kept between the line of sight to the eyes and the skin of the body.")]
    public float eyeClearMargin = 0.12f;
    [Tooltip("The most a part of the body may be moved aside (metres).")]
    public float eyeClearMaxShift = 1.4f;
    [Tooltip("How fast (metres per second) the body bends away and back, so that nothing jumps.")]
    public float eyeClearSpeed = 3.5f;
    Vector3[] m_EyeShift;

    // Stage 11: after the chain has been drawn for this frame: if one of the first parts lies on the line between the player's eyes and the snake's
    // eyes, it is moved sideways (smoothly) until the line is free. Not when the face is turned away (no eyes to see), not while the part is still
    // inside its hole, and never the part next to the head (so the neck stays joined to the head).
    void KeepEyesInView()
    {
        if (segments == null)
            return;
        if (m_EyeShift == null || m_EyeShift.Length != segments.Length)
            m_EyeShift = new Vector3[segments.Length];
        var cam = Camera.main;
        bool active = keepEyesVisible && !m_Stone && cam != null && HeadOut && m_Phase != 3 && eyeLeft != null && eyeRight != null;
        Vector3 eye = Vector3.zero, dir = Vector3.forward;
        float dist = 0f;
        if (active)
        {
            eye = EyeCenter();
            Vector3 toCam = cam.transform.position - eye;
            dist = toCam.magnitude;
            // stage 17: also while the head looks at the bowl / the shield (sideways or away): then the line is drawn to the middle of the HEAD,
            // so the neck never passes between the player and the head
            if (Vector3.Dot(head.forward, toCam / dist) < 0.2f)
            {
                eye = head.position;
                toCam = cam.transform.position - eye;
                dist = toCam.magnitude;
            }
            if (dist < 0.8f)
                active = false;
            else
                dir = toCam / dist;
        }
        int count = Mathf.Min(eyeClearSegments, segments.Length);
        for (int i = 0; i < segments.Length; i++)
        {
            Vector3 target = Vector3.zero;
            if (active && i < count && segments[i] != null)
            {
                Vector3 pos = segments[i].position;
                Vector3 v = pos - eye;
                float along = Vector3.Dot(v, dir);
                if (along > 0f && along < dist)
                {
                    Vector3 perp = v - dir * along;
                    float d = perp.magnitude;
                    float radius = bodySkin != null ? Mathf.Lerp(bodySkin.neckRadius, bodySkin.bulkRadius, Mathf.Clamp01(i / 3f)) : 0.55f;
                    float clear = radius + eyeClearMargin;
                    if (d < clear)
                    {
                        Vector3 away;
                        if (d > 0.05f)
                            away = perp / d;
                        else
                        {
                            away = Vector3.Cross(dir, Vector3.up);
                            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right;
                        }
                        float weight = Mathf.SmoothStep(0f, 1f, (i + 1.3f) / 2.5f);                              // stage 15: the part next to the head also bends away (was almost fixed)
                        weight *= 1f - Mathf.SmoothStep(0f, 1f, (i - (count - 3f)) / 3f);                        // the far end of the bent part fades out
                        weight *= Mathf.SmoothStep(0f, 1f, Vector3.Dot(pos - m_Mouth, m_Axis));                 // inside the hole: no move
                        target = away * (Mathf.Min(clear - d, eyeClearMaxShift) * weight);
                    }
                }
            }
            m_EyeShift[i] = Vector3.MoveTowards(m_EyeShift[i], target, eyeClearSpeed * Time.deltaTime);
            if (segments[i] != null && m_EyeShift[i].sqrMagnitude > 1e-8f)
                segments[i].position += m_EyeShift[i];
        }
    }

    /// <summary>
    /// Stage 5b: is any part of the snake (the head, or the body with its width) still in the room, or sticking out through the surface of
    /// the wall / ceiling / floor of the hole it is going into? Measured along the hole's axis from the opening ("the mouth").
    /// </summary>
    bool BodyStillShows()
    {
        const float margin = 0.12f;
        if (head == null || segments == null)
            return false;
        float bodyRadius = bodySkin != null ? Mathf.Max(bodySkin.bulkRadius, bodySkin.neckRadius) : 0.6f;
        if (Vector3.Dot(head.position - m_Mouth, m_Axis) + headRadius * 1.6f > -margin)
            return true;
        for (int i = 0; i < segments.Length; i++)
            if (segments[i] != null && Vector3.Dot(segments[i].position - m_Mouth, m_Axis) + bodyRadius > -margin)
                return true;
        return false;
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
        Vector3 baseDir = flat.normalized;
        // Leans towards the place where the player was last seen (it fades out; it does not follow them live).
        float hunt = huntBias * Mathf.Clamp01(m_HuntT / Mathf.Max(0.1f, huntFadeSeconds));
        if (hunt > 0.01f)
        {
            Vector3 toHunt = m_HuntPoint - from;
            toHunt.y = 0f;
            if (toHunt.sqrMagnitude > 0.25f)
                baseDir = Vector3.Slerp(baseDir, toHunt.normalized, hunt).normalized;
        }
        Vector3 dir = Quaternion.Euler(0f, m_Yaw, 0f) * baseDir;
        // Stage 4e: from the ceiling the snake looks steeply down at the floor (a shorter reach); from the floor the beams sweep at chest height.
        float distance = m_Kind == HatchKind.Ceiling ? sweepDistance * 0.45f : sweepDistance;
        Vector3 point = from + dir * distance;
        point.y = center.y + (m_Kind == HatchKind.Floor ? floorSweepHeight : (m_Kind == HatchKind.Ceiling ? 0.15f : 0f));
        return point;
    }

    /// <summary>The sweep keeps its side-to-side shape, but each round has its own speed and is shifted a little.</summary>
    void AdvanceSweep(float dt)
    {
        m_SweepPeriod = Mathf.MoveTowards(m_SweepPeriod, m_PeriodTarget, 1.5f * dt);
        m_SweepCenterYaw = Mathf.MoveTowards(m_SweepCenterYaw, m_CenterTarget, 10f * dt);
        m_SweepPhase += dt * 2f * Mathf.PI / Mathf.Max(1f, m_SweepPeriod);
        if (m_SweepPhase >= 2f * Mathf.PI)
        {
            m_SweepPhase -= 2f * Mathf.PI;
            m_PeriodTarget = Random.Range(Mathf.Min(sweepPeriodRange.x, sweepPeriodRange.y), Mathf.Max(sweepPeriodRange.x, sweepPeriodRange.y));
            m_CenterTarget = Random.Range(-sweepCenterJitter, sweepCenterJitter);
        }
        // Stage 4e: the sweep has three styles. Smooth = the old side-to-side wave. Darting = holds still, then turns quickly to
        // a new random direction. Creeping = a slow drift to a new random direction. The style changes with every appearance.
        if (m_Style == SweepStyle.Smooth)
        {
            m_Yaw = m_SweepCenterYaw + Mathf.Sin(m_SweepPhase) * sweepHalfAngle;
        }
        else if (m_YawHold > 0f)
        {
            m_YawHold -= dt;
        }
        else
        {
            m_Yaw = Mathf.MoveTowards(m_Yaw, m_YawTarget, m_YawSpeed * dt);
            if (Mathf.Abs(m_Yaw - m_YawTarget) < 0.01f)
                PickYawTarget();
        }
    }

    void PickYawTarget()
    {
        float target = m_SweepCenterYaw + Random.Range(-sweepHalfAngle, sweepHalfAngle);
        if (Mathf.Abs(target - m_Yaw) < 15f)                      // not a tiny move: go to the other side
            target = m_Yaw + (target >= m_Yaw ? 1f : -1f) * Random.Range(25f, 50f);
        m_YawTarget = Mathf.Clamp(target, m_SweepCenterYaw - sweepHalfAngle, m_SweepCenterYaw + sweepHalfAngle);
        if (m_Style == SweepStyle.Darting)
        {
            m_YawSpeed = Random.Range(22f, 48f);                  // degrees per second
            m_YawHold = Random.Range(0.3f, 1.6f);
        }
        else
        {
            m_YawSpeed = Random.Range(5f, 12f);
            m_YawHold = 0f;
        }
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
        Vector3 p = showPoints[slot].position;
        if (slot == m_Slot && !ShieldMode)
        {
            // stage 4e: this appearance comes out a little farther or less far, and a little higher or lower
            Vector3 axis = p - hidePoints[slot].position;
            if (axis.sqrMagnitude > 0.0001f)
                p += axis.normalized * m_Depth;
            p += m_Offset;
        }
        return p;
    }

    /// <summary>Where the head waits out of sight in this hole (stage 4e: the active hole's path may be shifted a little in height).</summary>
    Vector3 HidePosition(int slot)
    {
        Vector3 p = hidePoints[slot].position;
        if (slot == m_Slot && !ShieldMode)
            p += m_Offset;
        return p;
    }

    /// <summary>Wall, ceiling or floor? From the hatch, or (a scene without hatches) from the direction of the hole.</summary>
    HatchKind KindOf(int slot)
    {
        var hatch = HatchOf(slot);
        if (hatch != null)
            return hatch.kind;
        Vector3 d = showPoints[slot].position - hidePoints[slot].position;
        float flat = new Vector2(d.x, d.z).magnitude;
        if (Mathf.Abs(d.y) > Mathf.Max(0.5f, flat))
            return d.y < 0f ? HatchKind.Ceiling : HatchKind.Floor;
        return HatchKind.Wall;
    }

    bool FireBurns() => fireBowl != null && fireBowl.IsLit && fireBowl.lookPoint != null;

    /// <summary>The fire burns, and from this hole a wall or pillar hides it.</summary>
    bool FireBlockedFrom(int slot) => FireBurns() && (!CanSee(showPoints[slot].position, fireBowl.lookPoint.position) || TwistedToFire(slot));

    /// <summary>Stage 4f: to look at the fire from this hole the head would have to twist too far from the direction of the hole: another hole is better.</summary>
    bool TwistedToFire(int slot)
    {
        Vector3 show = showPoints[slot].position;
        Vector3 axis = show - hidePoints[slot].position;
        Vector3 to = fireBowl.lookPoint.position - show;
        if (axis.sqrMagnitude < 0.0001f || to.sqrMagnitude < 0.0001f)
            return false;
        HatchKind kind = KindOf(slot);
        return LookTwist(axis, kind, to) > (kind == HatchKind.Wall ? Mathf.Min(maxHeadTurnDegrees, fireHeadTurnDegrees) : Mathf.Min(maxHeadTurnVerticalDegrees, fireHeadTurnDegrees + 25f));
    }

    /// <summary>How far (degrees) a look direction is turned away from the hole's direction. Wall holes: sideways turn only (looking down / up is free). Ceiling / floor: the full angle.</summary>
    static float LookTwist(Vector3 axis, HatchKind kind, Vector3 dir)
    {
        if (kind != HatchKind.Wall)
            return Vector3.Angle(axis, dir);
        Vector3 a = new Vector3(axis.x, 0f, axis.z), d = new Vector3(dir.x, 0f, dir.z);
        if (a.sqrMagnitude < 0.0001f || d.sqrMagnitude < 0.0025f)
            return 0f;
        return Vector3.Angle(a, d);
    }

    /// <summary>Keeps the head's direction inside what a neck can do (see Max Head Turn Degrees), so the head and the beams never look "through" the body.</summary>
    Vector3 ClampHeadDirection(Vector3 dir)
    {
        if (m_Axis.sqrMagnitude < 0.0001f)
            return dir;
        if (m_Kind != HatchKind.Wall)
            return Vector3.RotateTowards(m_Axis, dir, (FireBurns() ? Mathf.Min(maxHeadTurnVerticalDegrees, fireHeadTurnDegrees + 25f) : maxHeadTurnVerticalDegrees) * Mathf.Deg2Rad, 0f).normalized;
        Vector3 axisFlat = new Vector3(m_Axis.x, 0f, m_Axis.z);
        if (axisFlat.sqrMagnitude < 0.0001f)
            return dir;
        axisFlat.Normalize();
        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        float pitch = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f));
        pitch = Mathf.Clamp(pitch, -90f * Mathf.Deg2Rad, 55f * Mathf.Deg2Rad);
        Vector3 flatDir = axisFlat;
        if (flat.sqrMagnitude > 0.0025f)
        {
            float turnLimit = FireBurns() ? Mathf.Min(maxHeadTurnDegrees, fireHeadTurnDegrees) : maxHeadTurnDegrees;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(axisFlat, flat, Vector3.up), -turnLimit, turnLimit);
            flatDir = Quaternion.AngleAxis(yaw, Vector3.up) * axisFlat;
        }
        return (flatDir * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)).normalized;
    }

    /// <summary>A stable "look at" rotation: when the head looks almost straight down / up the "up" of the head follows the last horizontal direction (no flipping, no odd roll).</summary>
    Quaternion StableLook(Vector3 dir)
    {
        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        if (flat.sqrMagnitude > 0.04f)
            m_LastFlat = flat.normalized;
        float t = Mathf.InverseLerp(0.8f, 0.97f, Mathf.Abs(dir.y));
        Vector3 up = Vector3.up;
        if (t > 0f)
            up = Vector3.Slerp(Vector3.up, dir.y < 0f ? m_LastFlat : -m_LastFlat, t);
        return Quaternion.LookRotation(dir, up);
    }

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

    /// <summary>
    /// Stage 4f: real 3D distance from a point to the player's body, which is taken as a vertical capsule axis from 1.5 m below the
    /// head up to the head. (It used to be a flat distance, so a head hanging 1.4 m ABOVE the player counted as "too close".)
    /// </summary>
    static float PlayerDistance(Vector3 point, Vector3 player)
    {
        float y = Mathf.Clamp(point.y, player.y - 1.5f, player.y);
        return Vector3.Distance(point, new Vector3(player.x, y, player.z));
    }

    /// <summary>Distance from the player's body (head, chest, legs) to a line segment, e.g. the snake's neck.</summary>
    static float PlayerDistanceToSegment(Vector3 player, Vector3 a, Vector3 b)
    {
        float best = DistanceToSegment(player, a, b);
        best = Mathf.Min(best, DistanceToSegment(player + Vector3.down * 0.7f, a, b));
        return Mathf.Min(best, DistanceToSegment(player + Vector3.down * 1.4f, a, b));
    }

    /// <summary>Is the head, or a part of the body, too close to the player?</summary>
    bool SnakeTooClose()
    {
        var cam = Camera.main;
        if (cam == null)
            return false;
        Vector3 player = cam.transform.position;
        // stage 4f: real 3D distance. A head or body ABOVE the player (even straight above) is not "too close" while the gap is enough.
        if (PlayerDistance(head.position, player) < personalSpace)
            return true;
        foreach (var segment in segments)
            if (PlayerDistance(segment.position, player) < personalSpace * 0.75f)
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
        Vector3 a = HidePosition(slot), b = ShowPosition(slot);
        for (int i = 0; i <= 6; i++)         // stage 4f: along the whole path, real 3D distance
            if (PlayerDistance(Vector3.Lerp(a, b, i / 6f), player) < personalSpace + 0.5f)
                return true;
        return false;
    }

    /// <summary>The tail is sliding through this hole right now (the head then uses another hole).</summary>
    bool TailBlocksSlot(int slot)
    {
        var tailPass = room != null ? room.tailPass : null;
        if (tailPass == null)
            return false;
        // The tail uses its two holes, and its route passes near some other places too: the head waits for it to finish.
        return tailPass.UsesHole(hidePoints[slot].position) || tailPass.PathNear(ShowPosition(slot), 3.2f);
    }

    /// <summary>
    /// The next hole: chosen at random, but never the same one twice in a row, a hole used a moment ago is less likely, so is the
    /// same wall again (stage 4e: the old rule, with only 5 holes, gave a small circle of holes). Ceiling and floor holes are rare
    /// (Vertical Chance) and never twice in a row. A hole the player stands in front of, or the tail slides through, is skipped.
    /// While the fire burns, a hole that can see the fire is needed. In the ending, only the final hole.
    /// -1 = no hole is free right now (wait, try again).
    /// </summary>
    int NextSlot()
    {
        int count = hidePoints.Length;
        if (ShieldMode)
            return PlayerBlocksSlot(FinalSlot) || TailBlocksSlot(FinalSlot) ? -1 : FinalSlot;      // (4d: the tail may pass in the ending too)
        if (FireBurns() && lockHoleWhileFireBurns && m_FireLockSlot >= 0 && m_FireLockSlot < count)
            return PlayerBlocksSlot(m_FireLockSlot) || TailBlocksSlot(m_FireLockSlot) ? -1 : m_FireLockSlot;      // stage 12: the kept hole (wait if it is blocked right now)
        bool fire = FireBurns();
        Vector3 player = SnakeRoomUtil.PlayerHead();
        HatchKind wantKind = ChooseWantedKind();
        for (int pass = 0; pass < 3; pass++)
        {
            // pass 0: the group we want, pass 1: any group, pass 2: anything at all (even the same hole, even one that cannot see the fire)
            m_Candidates.Clear();
            m_Weights.Clear();
            for (int slot = 0; slot < count; slot++)
            {
                if (pass == 0 && KindOf(slot) != wantKind)
                    continue;
                if (pass <= 1 && count > 1 && slot == m_Slot)
                    continue;                                   // not the same hole twice in a row
                if (PlayerBlocksSlot(slot) || TailBlocksSlot(slot))
                    continue;
                if (pass < 2 && FirstGraceOn && IsLeftHole(slot))
                    continue;                                   // stage 7: not on the shield's side while the player is still getting started
                if (fire && pass < 2 && FireBlockedFrom(slot))
                    continue;
                float weight = 1f;
                Vector3 flat = showPoints[slot].position - player;
                flat.y = 0f;
                if (flat.magnitude < 7f)
                    weight += 1f;                               // a hole near the player is more likely
                weight *= HistoryFactor(slot);                  // one used a moment ago is less likely
                if (m_Slot >= 0 && m_Slot < count && Vector3.Distance(hidePoints[slot].position, hidePoints[m_Slot].position) < 6f)
                    weight *= 0.5f;                             // the same wall / corner again is less likely
                if (slot == m_DecoySlot)
                    weight *= 0.3f;                             // the trick: the sound came from there, the snake rarely does
                m_Candidates.Add(slot);
                m_Weights.Add(weight);
            }
            if (m_Candidates.Count == 0)
                continue;
            float total = 0f;
            foreach (float w in m_Weights)
                total += w;
            float pick = Random.value * total;
            for (int k = 0; k < m_Candidates.Count; k++)
            {
                pick -= m_Weights[k];
                if (pick <= 0f)
                    return m_Candidates[k];
            }
            return m_Candidates[m_Candidates.Count - 1];
        }
        return -1;
    }

    void ResetVerticalStats()
    {
        m_Regular = m_CeilCount = m_FloorCount = m_VerticalStreak = 0;
        m_ForceVerticalAt = Random.Range(2, 5);      // by the 3rd-5th regular appearance at the latest, one comes from the ceiling or floor
        m_Loom = m_LoomTarget = 0f;
        m_NextLoomAt = 0f;
    }

    /// <summary>
    /// Stage 4f: wall, ceiling or floor for the next appearance. The target is Ceiling Chance (20%) and Floor Chance (20%) of the
    /// regular appearances. The numbers really used are counted, and a lag (e.g. a ceiling hatch was blocked a few times) raises the
    /// chance a little, so the REAL share follows the target. If none came from the ceiling / floor yet, one is forced within the
    /// first few appearances (which one, and when, is random). Never more than two in a row.
    /// </summary>
    HatchKind ChooseWantedKind()
    {
        float n = m_Regular;
        float pc = Mathf.Clamp(ceilingChance + 0.12f * Mathf.Clamp(ceilingChance * n - m_CeilCount, -2f, 2f), 0f, 0.6f);
        float pf = Mathf.Clamp(floorChance + 0.12f * Mathf.Clamp(floorChance * n - m_FloorCount, -2f, 2f), 0f, 0.6f);
        if (m_CeilCount + m_FloorCount == 0 && m_Regular >= m_ForceVerticalAt && ceilingChance + floorChance > 0.001f)
        {
            pc = ceilingChance / (ceilingChance + floorChance);
            pf = 1f - pc;
        }
        if (m_VerticalStreak >= 2)
            pc = pf = 0f;
        float roll = Random.value;
        if (roll < pc) return HatchKind.Ceiling;
        if (roll < pc + pf) return HatchKind.Floor;
        return HatchKind.Wall;
    }

    // The holes used just before the current one (most recent first): the more recent, the less likely again.
    float HistoryFactor(int slot)
    {
        for (int i = 0; i < m_History.Length; i++)
            if (m_History[i] == slot)
                return i == 0 ? 0.35f : (i == 1 ? 0.6f : (i == 2 ? 0.8f : 0.9f));
        return 1f;
    }

    void PushHistory(int slot)
    {
        if (slot < 0)
            return;
        for (int i = m_History.Length - 1; i > 0; i--)
            m_History[i] = m_History[i - 1];
        m_History[0] = slot;
    }

    /// <summary>How long the head stays hidden before the next appearance: usually Wait Range, sometimes quick, sometimes a long silence.</summary>
    float PickWait()
    {
        float roll = Random.value;
        Vector2 range = roll < waitQuickChance ? waitQuickRange : (roll < waitQuickChance + waitLongChance ? waitLongRange : waitRange);
        return Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));
    }

    // ---------------------------------------------------------------- one appearance (stage 4e)

    /// <summary>
    /// The head starts an appearance from this hole: picks what kind it is (peek, scan, deep, lunge or plain), its height and depth,
    /// how it sweeps, and opens the hatch. The head stays hidden until the hatch is open and a short, random rumble has passed.
    /// </summary>
    void StartAppearance(int slot, bool first)
    {
        bool shieldMode = ShieldMode;
        PushHistory(m_Slot);
        m_PrevSlot = m_Slot;
        m_Slot = slot;
        m_Kind = KindOf(slot);
        m_SinceVertical = m_Kind != HatchKind.Wall ? 0 : m_SinceVertical + 1;
        bool plain = first || shieldMode;
        if (!plain)
        {
            m_Regular++;
            m_CeilCount += m_Kind == HatchKind.Ceiling ? 1 : 0;
            m_FloorCount += m_Kind == HatchKind.Floor ? 1 : 0;
            m_VerticalStreak = m_Kind != HatchKind.Wall ? m_VerticalStreak + 1 : 0;
        }
        m_Loom = m_LoomTarget = 0f;
        m_NextLoomAt = Time.time + Random.Range(1.5f, 3.5f);
        PickAppearance(plain);

        // height and depth: this appearance is a little higher / lower and farther / less far than the normal spot
        m_Depth = 0f;
        m_Offset = Vector3.zero;
        if (!plain)
        {
            if (m_Kind == HatchKind.Wall)
            {
                m_Depth = Random.Range(Mathf.Min(depthVariation.x, depthVariation.y), Mathf.Max(depthVariation.x, depthVariation.y));
                m_Offset = Vector3.up * Random.Range(-heightVariation, heightVariation);
            }
            else if (m_Kind == HatchKind.Ceiling)
                m_Depth = Random.Range(-0.8f, 0.5f);
            else
                m_Depth = Random.Range(-0.2f, 0.5f);
            if (m_Appearance == Appearance.Peek)
                m_Depth = Mathf.Min(m_Depth, 0f) - (m_Kind == HatchKind.Wall ? 0.5f : 0f);
        }
        // how high the head holds itself while it leans into the room (wall holes)
        float floorY = room != null ? room.transform.position.y : transform.position.y;
        float roll = Random.value;
        m_ReachHeight = floorY + (roll < 0.4f ? Random.Range(1.4f, 1.9f) : (roll < 0.7f ? Random.Range(1.9f, 2.5f) : Random.Range(3.0f, 4.2f)));

        // how the beams sweep
        float style = Random.value;
        m_Style = plain ? SweepStyle.Smooth : (style < dartChance ? SweepStyle.Darting : (style < dartChance + creepChance ? SweepStyle.Creeping : SweepStyle.Smooth));
        if (m_Appearance == Appearance.Lunge)
            m_Style = SweepStyle.Darting;
        m_AimSpeedScale = m_Style == SweepStyle.Darting ? 2.2f : 1f;
        m_Yaw = m_SweepCenterYaw + (m_Style == SweepStyle.Smooth ? Mathf.Sin(m_SweepPhase) * sweepHalfAngle : Random.Range(-sweepHalfAngle, sweepHalfAngle));
        if (m_Style != SweepStyle.Smooth)
        {
            PickYawTarget();
            m_YawHold = Random.Range(0.2f, 0.8f);
        }

        PlaceHeadInHole(m_Slot);
        m_AimPoint = SweepPoint();           // the beams are off inside the hole, so this jump is not seen
        m_AimVelocity = Vector3.zero;
        m_Staring = false;
        m_Reach = m_ReachTarget = 0f;
        m_PhaseTimer = 0f;
        m_Arm = 0f;

        var hatch = HatchOf(m_Slot);
        if (hatch != null)
        {
            // phase 4: the hatch opens (shudder, grinding), the head waits behind it
            m_Phase = 4;
            m_Lead = first ? Random.Range(0.8f, 1.2f)
                   : (shieldMode ? Random.Range(0.5f, 0.9f)
                   : (Random.value < 0.15f ? Random.Range(2.4f, 3.4f)
                                           : Random.Range(Mathf.Min(hatchLeadRange.x, hatchLeadRange.y), Mathf.Max(hatchLeadRange.x, hatchLeadRange.y))));
            hatch.Open();
        }
        else
        {
            m_Phase = 0;
            SnakeRoomSound.Play(hidePoints[m_Slot].position, 0.9f);
        }
        if (!plain && Random.value < decoyChance * 0.6f)
            PlayDecoy(m_Slot);
    }

    void PickAppearance(bool plain)
    {
        bool fire = FireBurns();
        Appearance pick = Appearance.Normal;
        if (!plain)
        {
            float wNormal = normalWeight, wPeek = peekWeight, wScan = scanWeight, wDeep = deepWeight, wLunge = lungeWeight;
            if (fire)
                wPeek = wDeep = wLunge = 0f;                  // while the fire burns the snake just comes out and stares at it
            if (m_LastAppearance == Appearance.Lunge)
                wLunge = 0f;                                  // never two lunges in a row
            if (m_LastAppearance == Appearance.Peek)
                wPeek *= 0.4f;
            if (m_LastAppearance == Appearance.Deep)
                wDeep *= 0.4f;
            float total = wNormal + wPeek + wScan + wDeep + wLunge;
            float r = Random.value * Mathf.Max(0.01f, total);
            if ((r -= wPeek) <= 0f) pick = Appearance.Peek;
            else if ((r -= wScan) <= 0f) pick = Appearance.Scan;
            else if ((r -= wDeep) <= 0f) pick = Appearance.Deep;
            else if ((r -= wLunge) <= 0f) pick = Appearance.Lunge;
        }
        m_Appearance = pick;
        m_LastAppearance = pick;
        m_Peek = pick == Appearance.Peek;
        m_Struck = false;
        m_CloseNow = !plain && !fire && (pick == Appearance.Scan || pick == Appearance.Deep) && Random.value < closeApproachChance;
        m_CloseDistance = Random.Range(Mathf.Min(closeApproachDistance.x, closeApproachDistance.y), Mathf.Max(closeApproachDistance.x, closeApproachDistance.y));
        m_ReachMax = reachExtra * (pick == Appearance.Deep ? deepReachMultiplier : (pick == Appearance.Scan ? 0.8f : (pick == Appearance.Lunge ? 0.7f : 1f)));
        m_HeadSpeed = pick == Appearance.Lunge ? 8f : MaxHeadSpeed;
        if (plain)
            m_MoveSec = moveSeconds;
        else if (pick == Appearance.Peek)
            m_MoveSec = Random.Range(0.9f, 1.6f);
        else if (pick == Appearance.Lunge)
            m_MoveSec = Random.Range(0.8f, 1.1f);
        else if (pick == Appearance.Scan)
            m_MoveSec = Random.Range(2.2f, 3.8f);
        else if (pick == Appearance.Deep)
            m_MoveSec = Random.Range(1.8f, 3.0f);
        else
            m_MoveSec = Random.Range(Mathf.Min(emergeRange.x, emergeRange.y), Mathf.Max(emergeRange.x, emergeRange.y));
    }

    /// <summary>
    /// A trick: a hatch in another part of the room (far from the one that will really open, in the player's view) rattles and hisses.
    /// </summary>
    void PlayDecoy(int realSlot)
    {
        if (hidePoints == null || hidePoints.Length < 3 || realSlot < 0 || realSlot >= hidePoints.Length)
            return;
        Vector3 player = SnakeRoomUtil.PlayerHead();
        Vector3 toReal = showPoints[realSlot].position - player;
        toReal.y = 0f;
        m_Candidates.Clear();
        for (int i = 0; i < hidePoints.Length; i++)
        {
            if (i == realSlot || i == m_Slot)
                continue;
            var hatch = HatchOf(i);
            if (hatch != null && !hatch.IsClosed)
                continue;
            Vector3 to = showPoints[i].position - player;
            to.y = 0f;
            if (toReal.sqrMagnitude > 1f && to.sqrMagnitude > 1f && Vector3.Angle(toReal, to) < 70f)
                continue;                                    // it must come from another direction
            m_Candidates.Add(i);
        }
        if (m_Candidates.Count == 0)
            return;
        m_DecoySlot = m_Candidates[Random.Range(0, m_Candidates.Count)];
        SnakeRoomSound.Play(showPoints[m_DecoySlot].position, 0.55f);
        var decoy = HatchOf(m_DecoySlot);
        if (decoy != null)
            decoy.Rattle();
    }

    /// <summary>Go back into the hole from where the head is now (outT = how far out it is, 0..1).</summary>
    void GoBack(float outT, bool quick)
    {
        m_Phase = 2;
        m_Retreating = quick;
        m_PhaseTimer = MoveDuration() * (1f - Mathf.Clamp01(outT));
    }

    float MoveDuration() => m_Retreating ? Mathf.Max(0.1f, m_HandoverRetreat ? Mathf.Min(retreatSeconds, 0.9f) : retreatSeconds) : m_MoveSec;

    void MoveHead(Vector3 target, float dt)
    {
        head.position = Vector3.MoveTowards(head.position, target, m_HeadSpeed * dt);
    }

    // ---------------------------------------------------------------- stretching out into the room (stage 4b)

    /// <summary>Where the active hole meets the room, and which way the hole points.</summary>
    void RefreshMouth()
    {
        if (hidePoints == null || hidePoints.Length == 0 || m_Slot < 0 || m_Slot >= hidePoints.Length)
            return;
        Vector3 a = HidePosition(m_Slot), b = ShowPosition(m_Slot);
        m_Axis = b - a;
        if (m_Axis.sqrMagnitude < 0.0001f)
            m_Axis = Vector3.forward;
        m_Axis.Normalize();
        Transform rt = room != null ? room.transform : transform;
        Vector3 half = room != null ? room.roomHalfSize : new Vector3(8.2f, 4f, 8.2f);
        if (InsideWalls(rt, a, half)) { m_Mouth = a; return; }
        if (!InsideWalls(rt, b, half)) { m_Mouth = b; return; }
        float lo = 0f, hi = 1f;
        for (int i = 0; i < 12; i++)
        {
            float mid = (lo + hi) * 0.5f;
            if (InsideWalls(rt, Vector3.Lerp(a, b, mid), half))
                hi = mid;
            else
                lo = mid;
        }
        m_Mouth = Vector3.Lerp(a, b, hi);
    }

    static bool InsideWalls(Transform rt, Vector3 p, Vector3 half)
    {
        Vector3 l = rt.InverseTransformPoint(p);
        // (stage 4e: also between the floor and the ceiling, so a ceiling / floor hole has its "mouth" at the ceiling / floor)
        return Mathf.Abs(l.x) <= half.x - 0.2f && Mathf.Abs(l.z) <= half.z - 0.2f && l.y > 0.05f && l.y < RoomTop - 0.05f;
    }

    /// <summary>
    /// Where the head is when it has stretched "reach" metres beyond its normal spot. From a wall hole it leans towards the player's
    /// side (up to maxReachYaw degrees) and comes to this appearance's height. From a ceiling hole it drops down and leans towards
    /// the player; from a floor hole it rises and leans. reach = 0 is exactly the normal spot.
    /// </summary>
    Vector3 ReachPosition(float reach)
    {
        Vector3 show = ShowPosition(m_Slot);
        if (m_Kind != HatchKind.Wall)
            return VerticalReachPosition(show, reach);
        Vector3 toShow = show - m_Mouth;
        Vector3 flatAxis = new Vector3(toShow.x, 0f, toShow.z);
        float baseFlat = flatAxis.magnitude;
        if (baseFlat < 0.01f)
        {
            flatAxis = new Vector3(m_Axis.x, 0f, m_Axis.z);
            baseFlat = 0f;
        }
        if (flatAxis.sqrMagnitude < 0.0001f)
            return show;
        flatAxis.Normalize();
        if (reach <= 0.001f)
            return show;

        Vector3 player = SnakeRoomUtil.PlayerHead();
        Vector3 toPlayer = player - m_Mouth;
        toPlayer.y = 0f;
        float yaw = toPlayer.sqrMagnitude > 0.01f ? Mathf.Clamp(Vector3.SignedAngle(flatAxis, toPlayer, Vector3.up), -maxReachYaw, maxReachYaw) : 0f;
        float t = Mathf.Clamp01(reach / Mathf.Max(0.1f, reachExtra));
        Vector3 dir = Quaternion.AngleAxis(yaw * t, Vector3.up) * flatAxis;
        Vector3 p = m_Mouth + dir * (baseFlat + reach);
        p.y = Mathf.Lerp(show.y, m_ReachHeight, t * 0.6f);
        return p;
    }

    // From a ceiling hole the head drops (up to ceilingMaxDrop) and leans towards the player; from a floor hole it rises (up to
    // floorMaxRise) and leans towards the player. It never leans past the point straight above / below the player, and stays
    // inside the room with a margin from the walls.
    Vector3 VerticalReachPosition(Vector3 show, float reach)
    {
        if (reach <= 0.001f)
            return show;
        Vector3 player = SnakeRoomUtil.PlayerHead();
        Vector3 toPlayer = player - show;
        toPlayer.y = 0f;
        float lean = Mathf.Min(reach * 0.85f, toPlayer.magnitude);
        Vector3 p = show + (toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized * lean : Vector3.zero);
        if (m_Kind == HatchKind.Ceiling)
            p.y -= Mathf.Min(ceilingMaxDrop, reach * 0.6f);
        else
            p.y += Mathf.Min(floorMaxRise, reach * 0.45f);
        Transform rt = room != null ? room.transform : transform;
        Vector3 half = room != null ? room.roomHalfSize : new Vector3(8.2f, 4f, 8.2f);
        Vector3 l = rt.InverseTransformPoint(p);
        l.x = Mathf.Clamp(l.x, -(half.x - 1.2f), half.x - 1.2f);
        l.z = Mathf.Clamp(l.z, -(half.z - 1.2f), half.z - 1.2f);
        return rt.TransformPoint(l);
    }

    /// <summary>The farthest stretch that is still allowed: far enough from the player, and nothing solid in the way.</summary>
    float ComputeReachLimit()
    {
        for (float r = m_ReachMax; r > 0.01f; r -= 0.5f)
            if (ReachOk(ReachPosition(r)))
                return r;
        return 0f;
    }

    // How close the head may come to the player's head (metres): normally Approach Distance, in a close approach about 1.4-1.5.
    float MinApproach()
    {
        return (m_CloseNow ? Mathf.Max(m_CloseDistance, personalSpace + 0.15f) : Mathf.Max(approachDistance, personalSpace + 0.5f)) + SnoutExtra;
    }

    bool ReachOk(Vector3 p)
    {
        Vector3 player = SnakeRoomUtil.PlayerHead();
        float minHead = MinApproach();
        if (PlayerDistance(p, player) < minHead)
            return false;                                           // the head never comes closer than this (stage 4f: real 3D distance)
        float bodyDistance = PlayerDistanceToSegment(player, m_Mouth, p);
        if (bodyDistance < personalSpace)
            return false;                                           // and the body between the hole and the head neither
        var tailPass = room != null ? room.tailPass : null;
        if (tailPass != null && tailPass.PathNear(p, 2.4f))
            return false;                                           // never stretch into the tail that is passing
        Vector3 from = ShowPosition(m_Slot);
        Vector3 d = p - from;
        float length = d.magnitude;
        if (length > 0.05f && SweepBlocked(from, d / length, length, headRadius))
            return false;                                           // a pillar, wall or other solid thing is in the way
        return true;
    }

    // A fat ray (the head's width). The player and the tail do not count (the player is handled by the distances above).
    bool SweepBlocked(Vector3 from, Vector3 dir, float length, float radius)
    {
        var root = SnakeRoomUtil.PlayerRoot;
        int count = Physics.SphereCastNonAlloc(from, radius, dir, s_Hits, length, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var c = s_Hits[i].collider;
            if (c == null || (root != null && c.transform.root == root) || TailPass.IsTailCollider(c))
                continue;
            if (shield != null && c.transform.IsChildOf(shield.transform))
                continue;
            return true;
        }
        return false;
    }

    static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(point, a + ab * t);
    }

    /// <summary>
    /// While the head is out: now and then it stretches farther into the room, then draws back a bit. The rhythm depends on the kind
    /// of appearance: a scan stretches little and often, a deep one goes far, a lunge makes one quick strike and holds.
    /// </summary>
    void UpdateReach(float dt)
    {
        if (Time.time >= m_NextReachCheck)
        {
            m_NextReachCheck = Time.time + 0.15f;             // the checks are cheap, but about 7 times a second is plenty
            m_ReachLimit = ComputeReachLimit();
        }
        if (Time.time >= m_NextLunge)
        {
            float roll = Random.value;
            float previousTarget = m_ReachTarget;
            float next = Random.Range(Mathf.Min(lungeInterval.x, lungeInterval.y), Mathf.Max(lungeInterval.x, lungeInterval.y));
            switch (m_Appearance)
            {
                case Appearance.Lunge:
                    // one quick strike, then it holds there until it goes back
                    m_ReachTarget = m_Struck ? m_ReachTarget : m_ReachMax * Random.Range(0.6f, 1f);
                    m_Struck = true;
                    next = 99f;
                    break;
                case Appearance.Deep:
                    m_ReachTarget = m_CloseNow ? m_ReachMax : (roll < 0.12f ? 0f : (roll < 0.45f ? m_ReachMax * Random.Range(0.5f, 0.8f) : m_ReachMax));
                    next *= 1.3f;
                    break;
                case Appearance.Scan:
                    m_ReachTarget = m_CloseNow ? m_ReachMax : (roll < 0.3f ? 0f : m_ReachMax * Random.Range(0.3f, 0.9f));
                    next *= 0.8f;
                    break;
                default:
                    m_ReachTarget = roll < 0.25f ? 0f : (roll < 0.6f ? reachExtra * Random.Range(0.4f, 0.7f) : reachExtra);
                    break;
            }
            m_NextLunge = Time.time + next;
            if (m_ReachTarget > Mathf.Max(previousTarget, m_Reach) + 0.8f && m_ReachLimit > 0.8f)
            {
                SnakeRoomSound.Play(head.position, 0.8f);     // a hiss as it stretches out
                Hiss(0.9f);
            }
        }
        float target = Mathf.Min(m_ReachTarget, m_ReachLimit);
        float speed = target > m_Reach ? (m_Appearance == Appearance.Lunge ? strikeSpeed : (m_CloseNow ? lungeSpeed * 0.7f : lungeSpeed)) : pullBackSpeed;
        m_Reach = Mathf.MoveTowards(m_Reach, target, speed * dt);
    }

    // ---------------------------------------------------------------- looming (stage 4f)

    /// <summary>
    /// Where the head goes to loom over the player: on the line from where it is now towards the player's head, stopping at the loom
    /// distance (head to head, 3D, never closer than Personal Space + 0.35). False if it is already that close, or the spot is outside
    /// the room or too near the player's body.
    /// </summary>
    bool TryLoomPoint(Vector3 from, Vector3 player, out Vector3 point)
    {
        point = from;
        Vector3 d = player - from;
        float distance = d.magnitude;
        float stop = Mathf.Max(m_LoomDistance, personalSpace + 0.35f) + SnoutExtra;
        if (distance <= stop + 0.05f)
            return false;
        point = player - d / distance * stop;
        if (PlayerDistance(point, player) < personalSpace + 0.25f)
            return false;
        Transform rt = room != null ? room.transform : transform;
        Vector3 half = room != null ? room.roomHalfSize : new Vector3(8.2f, 4f, 8.2f);
        Vector3 l = rt.InverseTransformPoint(point);
        return Mathf.Abs(l.x) <= half.x - 0.8f && Mathf.Abs(l.z) <= half.z - 0.8f && l.y > 0.5f && l.y < RoomTop - 0.5f;
    }

    void UpdateLoom(float dt)
    {
        Vector3 player = SnakeRoomUtil.PlayerHead();
        Vector3 flatToPlayer = player - head.position;
        flatToPlayer.y = 0f;
        float flat = flatToPlayer.magnitude;
        Vector3 from = ReachPosition(m_Reach);
        if (m_LoomTarget < 0.5f)
        {
            if (Time.time < m_NextLoomAt || flat > loomTriggerDistance || m_Arm < 0.6f || Random.value >= dt * loomRatePerSecond)
                return;
            m_LoomDistance = Random.Range(Mathf.Min(loomDistance.x, loomDistance.y), Mathf.Max(loomDistance.x, loomDistance.y));
            Vector3 point;
            if (TryLoomPoint(from, player, out point) && !SweepBlocked(head.position, (point - head.position).normalized, Vector3.Distance(point, head.position), headRadius * 0.8f))
            {
                m_LoomTarget = 1f;
                m_LoomUntil = Time.time + Random.Range(Mathf.Min(loomSeconds.x, loomSeconds.y), Mathf.Max(loomSeconds.x, loomSeconds.y));
                m_NextLoomCheck = Time.time + 0.2f;
                SnakeRoomSound.Play(head.position, 0.85f);        // a threatening hiss as it lowers its head
                Hiss(1.5f);
            }
            else
            {
                m_NextLoomAt = Time.time + 1.5f;
            }
        }
        else
        {
            bool stop = Time.time >= m_LoomUntil || flat > loomTriggerDistance + 1.8f;
            if (!stop && Time.time >= m_NextLoomCheck)
            {
                m_NextLoomCheck = Time.time + 0.2f;
                Vector3 point;
                if (TryLoomPoint(from, player, out point))
                    stop = SweepBlocked(head.position, (point - head.position).normalized, Vector3.Distance(point, head.position), headRadius * 0.8f);
            }
            if (stop)
            {
                m_LoomTarget = 0f;
                m_NextLoomAt = Time.time + Random.Range(Mathf.Min(loomCooldown.x, loomCooldown.y), Mathf.Max(loomCooldown.x, loomCooldown.y));
            }
        }
    }

    /// <summary>The head's position while looming: from the normal spot, a smooth, slow move towards the loom point, with a slight sway.</summary>
    Vector3 LoomPosition(Vector3 normal)
    {
        if (m_Loom <= 0.001f)
            return normal;
        Vector3 player = SnakeRoomUtil.PlayerHead();
        Vector3 point;
        if (!TryLoomPoint(normal, player, out point))
            return normal;
        Vector3 p = Vector3.Lerp(normal, point, Mathf.SmoothStep(0f, 1f, m_Loom));
        Vector3 side = Vector3.Cross(Vector3.up, player - p);
        if (side.sqrMagnitude > 0.0001f)
            p += side.normalized * (Mathf.Sin(Time.time * 2.3f) * 0.08f * m_Loom);
        return p;
    }

    /// <summary>The head is fully out: pick how long it stays and when it first stretches (both depend on the kind of appearance).</summary>
    void BeginStay()
    {
        m_Phase = 1;
        m_PhaseTimer = 0f;
        Vector2 stay = stayRange;
        float firstStretch = Random.Range(0.6f, 1.6f);
        switch (m_Appearance)
        {
            case Appearance.Peek: stay = new Vector2(0.6f, 1.7f); break;
            case Appearance.Scan: stay = new Vector2(9f, 15f); break;
            case Appearance.Deep: stay = new Vector2(6f, 10f); firstStretch = Random.Range(0.4f, 1.0f); break;
            case Appearance.Lunge: stay = new Vector2(1.6f, 2.8f); firstStretch = 0.05f; break;
        }
        m_StayTarget = Random.Range(Mathf.Min(stay.x, stay.y), Mathf.Max(stay.x, stay.y));
        if (m_FirstShowOn && m_FirstShowUntil < 0f)
        {
            m_FirstShowUntil = Time.time + firstShowSeconds;           // stage 12: the head is fully out now: the calm moment starts
            firstStretch = Random.Range(0.8f, 1.4f);                   // and it soon moves: a slow stretch, then it looks around
        }
        m_NextLunge = Time.time + firstStretch;
        m_NextReachCheck = 0f;
        m_ReachTarget = 0f;
        if (m_HintAt < 0f && !m_Peek)
            m_HintAt = Time.time + 7f;       // stage 4c: the "look at the water" hint, if nothing dangerous taught it first
    }

    /// <summary>
    /// Stage 8: while the fire burns, the head (and with it the neck: the body follows the head) really moves towards the bowl, along the line from where it
    /// comes out to the flame. It hesitates, stretches again, and weaves a little, as if it studied the fire. It stops at "Fire Stop Distance" from the flame
    /// and only goes as far as is free (no pillar, wall, tail, or the player's personal space in the way). When the fire goes out it draws back at once.
    /// </summary>
    Vector3 FireLeanOffset(float dt)
    {
        bool want = fireApproach && m_Phase == 1 && !ShieldMode && !m_Petrifying && FireBurns();
        if (!want && m_FireLean < 0.001f && m_FireDance < 0.001f)
        {
            m_FireLean = 0f;
            return Vector3.zero;
        }
        // stage 8c: the excited dance does not depend on how far the head can stretch (it shows even when a pillar or the distance stops the stretch)
        m_FireDance = Mathf.MoveTowards(m_FireDance, want ? 1f : 0f, dt / (want ? 0.6f : 0.4f));
        if (want && Time.time >= m_NextFireLeanCheck)
        {
            m_NextFireLeanCheck = Time.time + 0.15f;
            m_FireLeanLimit = ComputeFireLeanLimit();
        }
        float ex = Mathf.Clamp01(fireExcitement);
        // it stretches, hesitates a little, stretches again; when excited it also darts forward every few seconds
        float wave = Mathf.Lerp(0.82f, 0.72f, ex) + Mathf.Lerp(0.18f, 0.22f, ex) * Mathf.Sin(Time.time * (0.55f + 0.9f * ex) + 1.3f);
        float dart = ex * 0.3f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 1.7f)), 3f);
        float target = want ? m_FireLeanLimit * Mathf.Clamp01(wave + dart) : 0f;
        float speed = fireApproachSpeed * (1f + 0.4f * ex) * (target > m_FireLean ? 1f : 1.6f);
        float before = m_FireLean;
        m_FireLean = Mathf.MoveTowards(m_FireLean, target, Mathf.Max(0.1f, speed) * dt);
        if (want && before < 0.3f && m_FireLean > before && Time.time >= m_NextFireHiss)
        {
            m_NextFireHiss = Time.time + 7f;
            SnakeRoomSound.Play(head.position, 0.7f);
            Hiss(1.2f);
        }
        // excited: close to the flame it hisses again and again (every 4-6 s), as if it can not wait
        if (want && ex > 0.3f && m_FireLean > 0.6f * Mathf.Max(0.5f, m_FireLeanLimit) && Time.time >= m_NextFireHiss2)
        {
            m_NextFireHiss2 = Time.time + Random.Range(4f, 6f);
            SnakeRoomSound.Play(head.position, 0.45f);
            Hiss(0.9f);
        }
        if ((m_FireLean < 0.001f && m_FireDance < 0.001f) || fireBowl == null || fireBowl.lookPoint == null)
            return Vector3.zero;
        Vector3 show = ShowPosition(m_Slot);
        Vector3 to = fireBowl.lookPoint.position - show;
        if (to.sqrMagnitude < 0.01f)
            return Vector3.zero;
        Vector3 dir = to.normalized;
        float k = Mathf.Clamp01(m_FireLean / 1.5f);
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.right;
        float swayScale = m_FireSwayScale;                       // smaller when a pillar or wall is beside the way
        Vector3 lean = dir * m_FireLean
            + side * (Mathf.Sin(Time.time * (1.1f + 1.2f * ex)) * (0.18f + 0.22f * ex) * k * swayScale)
            + Vector3.up * (Mathf.Sin(Time.time * (0.7f + 1.9f * ex) + 1f) * (0.10f + 0.12f * ex) * k * swayScale);
        // the dance: clearly visible rhythmic moves, small enough (at most about 0.4 m) to stay inside the room's free space:
        // quick head bobs up and down (like nodding), a side-to-side weave, and short eager forward flicks towards the flame
        float t = Time.time;
        float d = m_FireDance * ex * Mathf.Lerp(0.55f, 1f, swayScale);
        Vector3 dance = Vector3.up * (Mathf.Sin(t * 5.2f) * 0.20f * d)
            + side * (Mathf.Sin(t * 2.7f) * 0.32f * d)
            + dir * (Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 3.4f)), 2f) * 0.38f * d);
        return lean + dance;
    }

    // The farthest the head may stretch towards the flame (metres from its normal spot). 0 = it stays where it is.
    float ComputeFireLeanLimit()
    {
        m_FireSwayScale = 0.6f;
        if (fireBowl == null || fireBowl.lookPoint == null || head == null)
            return 0f;
        Vector3 show = ShowPosition(m_Slot);
        Vector3 to = fireBowl.lookPoint.position - show;
        float distance = to.magnitude;
        float max = Mathf.Min(Mathf.Max(0f, fireApproachMax), distance - Mathf.Max(1.5f, fireStopDistance));
        if (max <= 0.25f)
            return 0f;
        Vector3 dir = to / distance;
        Vector3 player = SnakeRoomUtil.PlayerHead();
        Transform rt = room != null ? room.transform : transform;
        Vector3 half = room != null ? room.roomHalfSize : new Vector3(8.2f, 4f, 8.2f);
        var tailPass = room != null ? room.tailPass : null;
        for (float r = max; r > 0.25f; r -= 0.4f)
        {
            Vector3 p = show + dir * r;
            if (p.y < 0.9f || !InsideWalls(rt, p, half - new Vector3(0.7f, 0f, 0.7f)))
                continue;
            if (PlayerDistance(p, player) < MinApproach())
                continue;
            if (PlayerDistanceToSegment(player, m_Mouth, p) < personalSpace + 0.2f)
                continue;
            if (tailPass != null && tailPass.PathNear(p, 2.4f))
                continue;
            if (SweepBlocked(show, dir, r, headRadius + 0.1f))
                continue;
            // stage 8b: the excited sway goes sideways and up/down; if something stands beside the end of the way, the sway is made small
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.right;
            bool clearSide = !SweepBlocked(p, side, 0.45f, headRadius) && !SweepBlocked(p, -side, 0.45f, headRadius);
            m_FireSwayScale = clearSide ? 1f : 0.25f;
            return r;
        }
        return 0f;
    }

    /// <summary>
    /// Stage 8: the shield the player carries (Leviosa) is between the snake's eyes and the player's head or chest. Then the beams and the gaze do not petrify.
    /// </summary>
    bool ShieldCovers(Vector3 eye, Vector3 player)
    {
        if (!shieldProtects || shield == null || !shield.IsCarried)
            return false;
        Vector3 c = shield.transform.position;
        return LineCoveredBy(eye, player, c) || LineCoveredBy(eye, player + Vector3.down * 0.45f, c);
    }

    bool LineCoveredBy(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a;
        float length2 = ab.sqrMagnitude;
        if (length2 < 0.01f)
            return false;
        float t = Vector3.Dot(c - a, ab) / length2;
        if (t < 0.1f || t > 0.97f)
            return false;
        return Vector3.Distance(c, a + ab * t) < Mathf.Max(0.3f, shieldCoverRadius);
    }

    /// <summary>
    /// Stage 7: while the shield is being aimed at the eyes, the head glides to new places around its final spot (sideways, up and down), so the player
    /// has to follow it with the wand. Never in the other phases; frozen once the petrification has started; small enough to stay inside the hole.
    /// </summary>
    Vector3 FinaleSway(float dt)
    {
        bool want = finaleSway && ShieldMode && shield != null && m_Slot == FinalSlot && m_Phase == 1;
        float amp = shield != null && shield.IsAiming ? 1f : idleSwayScale;       // stage 15
        if (want && !m_Petrifying)
        {
            if (Time.time >= m_NextSway)
            {
                m_NextSway = Time.time + Random.Range(Mathf.Min(finaleSwayInterval.x, finaleSwayInterval.y), Mathf.Max(finaleSwayInterval.x, finaleSwayInterval.y));
                // a new place on the other side of the middle than the last one most of the time: a real move, not a wiggle
                float sx = Random.Range(0.45f, 1f) * (Random.value < 0.65f ? -Mathf.Sign(m_SwayTarget.x == 0f ? Random.value - 0.5f : m_SwayTarget.x) : Mathf.Sign(Random.value - 0.5f));
                float sy = Random.Range(-1f, 1f);
                m_SwayTarget = new Vector3(sx * finaleSwayRange.x * amp, sy * finaleSwayRange.y * amp, 0f);
            }
        }
        else if (!m_Petrifying)
        {
            m_SwayTarget = Vector3.zero;
        }
        else
        {
            m_SwayTarget = m_SwayOffset;                 // petrifying: stay where it is
        }
        if (m_SwayOffset.sqrMagnitude > 0.00001f || m_SwayTarget.sqrMagnitude > 0.00001f)
            m_SwayOffset = Vector3.SmoothDamp(m_SwayOffset, m_SwayTarget, ref m_SwayVel, Mathf.Max(0.1f, finaleSwaySmooth), 4f, dt);
        // along the final wall: "right" of the room (the head looks into the room from the back wall)
        Transform rt = room != null ? room.transform : transform;
        return rt.right * m_SwayOffset.x + Vector3.up * m_SwayOffset.y;
    }

    void UpdateSlots(float dt)
    {
        bool shieldMode = ShieldMode;
        RefreshMouth();
        UpdateFireLock();                               // stage 12
        // The ending only uses the final hole: from any other hole, go back in first (never through a wall).
        if (shieldMode && !m_Petrifying && m_Slot != FinalSlot && (m_Phase == 0 || m_Phase == 1))
        {
            m_HandoverRetreat = smoothShieldHandover;       // stage 12: a quicker pull back (at most 0.9 s)
            GoBack(m_Phase == 1 ? 1f : Mathf.Clamp01(m_PhaseTimer / Mathf.Max(0.1f, m_MoveSec)), true);
            if (smoothShieldHandover && !m_CrawlPlayed)
            {
                m_CrawlPlayed = true;                    // stage 12: a short crawling sound from the walls while it slides over to the statue
                SnakeRoomCrawl.PlayAt(HidePosition(m_Slot), 0.7f);
            }
        }
        if (!shieldMode)
            m_CrawlPlayed = false;

        // How far the head stretches into the room. Not while it stares at the fire, in a short peek, or in the ending.
        if (m_Phase == 1 && !shieldMode && !m_Peek && !FireBurns())
            UpdateReach(dt);
        else
        {
            m_ReachTarget = 0f;
            m_Reach = Mathf.MoveTowards(m_Reach, 0f, pullBackSpeed * dt);
        }

        // stage 4f: looming (only while the head is out in a normal appearance)
        bool loomAllowed = m_Phase == 1 && !shieldMode && !m_Peek && !FireBurns() && m_Appearance != Appearance.Lunge && !m_Petrifying;
        if (!loomAllowed)
            m_LoomTarget = 0f;
        else
            UpdateLoom(dt);
        m_Loom = Mathf.MoveTowards(m_Loom, m_LoomTarget, dt / (m_LoomTarget > m_Loom ? 1.2f : 0.7f));

        m_PhaseTimer += dt;
        Vector3 hide = HidePosition(m_Slot);
        Vector3 show = ShowPosition(m_Slot);
        Vector3 fireLean = FireLeanOffset(dt);          // stage 8: the head and neck stretch towards the burning bowl
        switch (m_Phase)
        {
            case 0:
            {
                bool tooClose = SnakeTooClose();
                if (shieldMode && tooClose)
                    m_PhaseTimer -= dt;          // the ending waits (it never goes back) until the player steps aside
                float t = Mathf.Clamp01(m_PhaseTimer / Mathf.Max(0.1f, m_MoveSec));
                MoveHead(Vector3.Lerp(hide, show, Mathf.SmoothStep(0f, 1f, t)), dt);
                if (!shieldMode && tooClose)
                    GoBack(t, true);             // the player is in the way: pull back and come out somewhere else
                else if (!shieldMode && FireBlockedFrom(m_Slot) && !FireLocked)
                    GoBack(t, false);            // the fire was lit and this hole can't see it: try another hole (stage 12: not when this hole is kept)
                else if (t >= 1f)
                    BeginStay();
                break;
            }
            case 1:
                MoveHead(LoomPosition(ReachPosition(m_Reach)) + FinaleSway(dt) + fireLean, dt);
                if (shieldMode)
                {
                    m_PhaseTimer = 0f;           // stays out for the ending
                    break;
                }
                if (SnakeTooClose()) { GoBack(1f, true); break; }
                if (FireBurns())
                {
                    if (FireBlockedFrom(m_Slot) && !FireLocked) { GoBack(1f, false); break; }   // can't see it from here (stage 12: unless this hole is kept)
                    m_PhaseTimer = 0f;                                         // stays out, staring at the fire
                }
                if (FirstShowHold)
                    m_PhaseTimer = 0f;                                         // stage 12: the first appearance stays out for a few calm seconds
                if (m_PhaseTimer >= m_StayTarget)
                    GoBack(1f, false);
                break;
            case 2:
            {
                float t = Mathf.Clamp01(m_PhaseTimer / MoveDuration());
                MoveHead(Vector3.Lerp(ReachPosition(m_Reach) + fireLean, hide, Mathf.SmoothStep(0f, 1f, t)), dt);
                if (t >= 1f)
                {
                    // stage 5b: the head is back, but the body may still be sliding in (a part of it can still be in the room, or its width
                    // can still show through the wall's surface). The hatch stays open until all of it is inside, then it closes.
                    if (!m_Tuck)
                    {
                        m_Tuck = true;
                        m_TuckTimer = 0f;
                    }
                    m_TuckTimer += dt;
                    if (BodyStillShows() && m_TuckTimer < (shieldMode ? 1.2f : TuckMaxSeconds))      // stage 12: a quicker handover to the shield stage
                        break;
                    m_Tuck = false;
                    // completely back in: the hatch closes behind it
                    var hatch = HatchOf(m_Slot);
                    if (hatch != null)
                        hatch.Close();
                    m_Phase = 3;
                    m_PhaseTimer = 0f;
                    m_Retreating = false;
                    m_HandoverRetreat = false;
                    m_Reach = m_ReachTarget = 0f;
                    m_WaitTarget = PickWait();
                    m_DecoyAt = !shieldMode && Random.value < decoyChance ? Time.time + Random.Range(0.3f, Mathf.Max(0.5f, m_WaitTarget * 0.8f)) : -1f;
                }
                break;
            }
            case 4:
            {
                // The hatch opens (it shudders, then slides); the head is still hidden behind it.
                var hatch = HatchOf(m_Slot);
                head.position = hide;
                bool blocked = !shieldMode && (PlayerBlocksSlot(m_Slot) || TailBlocksSlot(m_Slot) || (FireBurns() && FireBlockedFrom(m_Slot) && !FireLocked));
                if (blocked || (shieldMode && m_Slot != FinalSlot))
                {
                    // the player moved in the way, the tail started, or the situation changed: shut again and choose another hole
                    if (hatch != null)
                        hatch.Close();
                    m_Phase = 3;
                    m_PhaseTimer = 0f;
                    m_WaitTarget = Random.Range(0.5f, 1.2f);
                    break;
                }
                if (m_PhaseTimer >= m_Lead && (hatch == null || hatch.Openness >= 0.92f))
                {
                    m_Phase = 0;
                    m_PhaseTimer = 0f;
                    m_Arm = 0f;                  // the beams fade in again: a fair warning before they can petrify
                    SnakeRoomSound.Play(hide, 0.9f);
                    if (armWarningSound && !FireBurns())
                        SnakeRoomWarningClip.PlayAt(hide + (show - hide) * 0.5f, 0.8f);      // stage 8: a low swell just before the beams are armed
                }
                break;
            }
            default:
                head.position = hide;
                if (m_DecoyAt > 0f && Time.time >= m_DecoyAt)
                {
                    m_DecoyAt = -1f;
                    PlayDecoy(m_Slot);
                }
                if (m_PhaseTimer >= (shieldMode ? (smoothShieldHandover ? 0.2f : 0.5f) : m_WaitTarget))
                {
                    int next = NextSlot();
                    if (next < 0)
                    {
                        m_PhaseTimer = 0f;       // the player blocks every hole: stay hidden and try again
                        break;
                    }
                    m_DecoyAt = -1f;
                    StartAppearance(next, false);
                }
                break;
        }
    }

    // ---------------------------------------------------------------- beams

    void DrawBeams(Vector3 dir, float length, bool strong, bool meetAtAim, float armed, Vector3 eye)
    {
        float scale = strong ? 1.7f : 1f;
        float dim = m_Exposure > 0.01f ? beamBrightnessOnPlayer : 1f;
        dim *= armed;                                   // fading in after the head appears
        dim *= DirectStareFactor(eye);                  // dimmer when you look straight at the snake (the puddle stays clear)
        if (meetAtAim)
        {
            // both beams end on the same point (the flame / the shield), each stopped by anything in its way
            SetBeamTo(m_Beams[0], eyeLeft.position, length);
            SetBeamTo(m_Beams[1], eyeRight.position, length);
        }
        else
        {
            SetBeam(m_Beams[0], eyeLeft.position, dir, length);
            SetBeam(m_Beams[1], eyeRight.position, dir, length);
        }
        Vector3 cam = SnakeRoomUtil.PlayerHead();
        foreach (var beam in m_Beams)
        {
            // The beam material adds light (Glow shader): the vertex alpha scales how bright it is.
            float own = dim * InsideBeamFactor(beam, cam);
            beam.startColor = new Color(1f, 1f, 1f, beamStartBrightness * own);
            beam.endColor = new Color(1f, 1f, 1f, beamEndBrightness * own);
            beam.startWidth = 0.2f * scale;
            beam.endWidth = 1.2f * scale;
        }
    }

    /// <summary>1 normally; down to directStareBeamScale when the middle of the view is on the snake's eyes.</summary>
    float DirectStareFactor(Vector3 eye)
    {
        return Mathf.Lerp(1f, directStareBeamScale, LookAtEyes01(eye, false));
    }

    /// <summary>
    /// 0..1: how much the middle of the player's view is on the snake's eyes (the direction of the head / headset, no eye tracking).
    /// 1 = right on them, 0 = well away. With checkSight, a pillar or wall between the player and the eyes makes it 0.
    /// </summary>
    float LookAtEyes01(Vector3 eye, bool checkSight)
    {
        var cam = Camera.main;
        if (cam == null)
            return 0f;
        Vector3 from = cam.transform.position;
        Vector3 to = eye - from;
        float distance = to.magnitude;
        if (distance < 0.3f || distance > 30f)
            return 0f;
        float angle = Vector3.Angle(cam.transform.forward, to / distance);
        float look = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(directLookDegrees * 0.55f, directLookDegrees * 1.35f, angle));
        if (look > 0f && checkSight && SnakeRoomUtil.FirstHit(from, to / distance, distance - 0.3f, out _))
            return 0f;
        return look;
    }

    // ---------------------------------------------------------------- how the player looks (stage 4e)

    /// <summary>
    /// Two smoothed numbers: m_Direct (looking straight at the snake) and m_Reflect (looking at the puddle). They go up quickly
    /// but a real look is needed (a quick glance gives only part of the effect), and look-away runs down slowly, so switching
    /// the look back and forth cannot be used to cheat the petrify meter. The meter itself (m_Exposure) is never emptied by a look.
    /// </summary>
    void UpdateViewStates(Vector3 eye, float dt)
    {
        var cam = Camera.main;
        float direct = 0f;
        bool reflecting = false;
        if (cam != null && m_Phase != 3 && m_Phase != 4)
        {
            direct = LookAtEyes01(eye, true);
            var reflections = SnakeReflections.Current;
            if (reflections != null)
                reflecting = reflections.IsViewOnReflection(cam.transform.position, cam.transform.forward, eye, gazeAngleDegrees * reflectionGazeMargin);
        }
        m_Direct = Mathf.MoveTowards(m_Direct, direct, dt / (direct > m_Direct ? 0.12f : 0.5f));
        m_Reflect = Mathf.MoveTowards(m_Reflect, reflecting ? 1f : 0f, dt / (reflecting ? 0.3f : 0.15f));
    }

    /// <summary>The petrify meter fills this fast (fraction of the whole meter per second) while a beam is on the player.</summary>
    float ExposureRate()
    {
        float noLook = 1f / Mathf.Max(0.5f, beamSecondsNoLook);
        float reflection = 1f / Mathf.Max(0.5f, beamSecondsReflection);
        float direct = 1f / Mathf.Max(0.5f, beamSecondsDirectLook);
        float rate = Mathf.Lerp(noLook, reflection, m_Reflect);
        return Mathf.Lerp(rate, direct, m_Direct);                 // looking straight at the snake wins over the puddle
    }

    string ViewStateName()
    {
        return m_Direct > 0.5f ? "looking straight at the snake" : (m_Reflect > 0.5f ? "looking at the puddle" : "not looking at the snake");
    }

    /// <summary>When the player's head is inside a beam, that beam gets dim so it can never fill the view with light.</summary>
    float InsideBeamFactor(LineRenderer beam, Vector3 camera)
    {
        Vector3 a = beam.GetPosition(0), b = beam.GetPosition(1);
        Vector3 ab = b - a;
        float lengthSquared = ab.sqrMagnitude;
        float t = lengthSquared > 0.0001f ? Mathf.Clamp01(Vector3.Dot(camera - a, ab) / lengthSquared) : 0f;
        float distance = Vector3.Distance(camera, a + ab * t);
        float radius = Mathf.Lerp(beam.startWidth, beam.endWidth, t) * 0.5f;
        float outside = Mathf.Clamp01((distance - radius) / 0.8f);     // 0 = inside the beam, 1 = a good way out of it
        return Mathf.Lerp(headInsideBeamScale, 1f, outside);
    }

    // ---------------------------------------------------------------- warnings and the hint (stage 4c)

    bool InSpawnGrace(Vector3 player)
    {
        if (Time.time >= m_SpawnGraceUntil || room == null || room.startPoint == null)
            return false;
        Vector3 flat = player - room.startPoint.position;
        flat.y = 0f;
        return flat.magnitude < safeSpawnRadius + (m_FirstGrace ? Mathf.Max(0f, extraStartRadius) : 0f);
    }

    /// <summary>
    /// Is the player looking straight at the snake's eyes? (The direction of the head in the headset, not eye tracking.)
    /// The eyes must be near the middle of the view, close enough, facing the player, and nothing solid in between.
    /// Looking at the puddle never counts: it is the real eyes that are checked.
    /// </summary>
    bool PlayerStaresAtEyes(Vector3 eye)
    {
        var cam = Camera.main;
        if (cam == null)
            return false;
        Vector3 from = cam.transform.position;
        Vector3 to = eye - from;
        float distance = to.magnitude;
        if (distance < 0.3f || distance > gazeRange)
            return false;
        Vector3 dir = to / distance;
        if (Vector3.Angle(cam.transform.forward, dir) > gazeAngleDegrees)
            return false;
        if (Vector3.Angle(head.forward, -dir) > gazeFacingDegrees)
            return false;                                  // the face points elsewhere
        // Stage 4d: looking at the reflection (the puddle) is never a stare at the real eyes.
        var reflections = SnakeReflections.Current;
        if (reflections != null && reflections.IsViewOnReflection(from, cam.transform.forward, eye, gazeAngleDegrees * reflectionGazeMargin))
            return false;
        return !SnakeRoomUtil.FirstHit(from, dir, distance - 0.2f, out _);     // a pillar or wall in between: no stare
    }

    /// <summary>
    /// Stage 4d: how close a beam passes to the player's body (0..1, 1 = on them), for the puddle's beam marker and a soft
    /// early buzz. It does not change who is hit (that is PlayerInBeam); it only gives the player time to see the danger.
    /// </summary>
    void UpdateBeamThreat(bool active, bool inBeam, Vector3 eye, Vector3 dir, float length, Vector3 player, float dt)
    {
        float threat = 0f;
        if (active)
        {
            float floorY = room != null ? room.transform.position.y : player.y - 1.6f;
            Vector3 feet = new Vector3(player.x, Mathf.Min(player.y, floorY + 0.3f), player.z);
            float distance = SegmentDistance(eye, eye + dir * length, feet, player, out float s);
            float along = s * length;
            float halfWidth = Mathf.Lerp(0.1f, 0.6f, along / beamLength) + 0.2f;
            if (along >= 0.5f)
                threat = 1f - Mathf.Clamp01((distance - halfWidth) / Mathf.Max(0.5f, beamWarnDistance));
            if (inBeam)
                threat = 1f;
        }
        BeamThreat = Mathf.MoveTowards(BeamThreat, threat, (threat > BeamThreat ? 6f : 3f) * dt);
        if (nearBeamBuzz && !inBeam && BeamThreat > 0.35f && Time.time >= m_NextNearBuzz)
        {
            m_NextNearBuzz = Time.time + Mathf.Lerp(0.45f, 0.18f, BeamThreat);
            SnakeRoomUtil.Buzz(Mathf.Lerp(0.06f, 0.2f, BeamThreat), 0.04f);
        }
    }

    /// <summary>A gentle, growing warning: the buzz in the wand hand speeds up with the danger (the view darkens by itself).</summary>
    void WarnPlayer(float danger, float dt)
    {
        if (danger < 0.3f)
            return;
        if (Time.time < m_NextPulse)
            return;
        m_NextPulse = Time.time + Mathf.Lerp(0.4f, 0.12f, Mathf.Clamp01((danger - 0.3f) / 0.7f));
        SnakeRoomUtil.Buzz(Mathf.Lerp(0.12f, 0.4f, Mathf.Clamp01(danger)), 0.05f);
    }

    /// <summary>
    /// One short hint (once per play) that the puddle shows the snake safely: at the first real danger, or some seconds after
    /// the head first comes out in full if nothing dangerous happened. It says nothing about the puzzle itself.
    /// </summary>
    void UpdateReflectionHint(float danger, bool distracted)
    {
        if (room == null || room.ReflectionHintShown || string.IsNullOrEmpty(room.reflectionHint))
            return;
        bool dangerous = danger >= 0.3f;
        bool later = m_HintAt > 0f && Time.time >= m_HintAt && !distracted;
        if (!dangerous && !later)
            return;
        if (GameHUD.Instance != null && GameHUD.Instance.IsShowingMessage)
            return;                                          // try again in a moment
        room.ReflectionHintShown = true;
        SnakeRoomUtil.Say(room.reflectionHint, room.reflectionHintSeconds);
    }

    /// <summary>Is the head (or where it comes out) close to the tail's route? Then the tail waits (they never overlap).</summary>
    public bool HeadInTheWayOf(TailPass tail)
    {
        if (!m_Awake || m_Stone || m_Phase == 3 || tail == null)
            return false;
        return tail.PathNear(head.position, 3.2f) || tail.PathNear(ShowPosition(m_Slot), 3.2f);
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
        Tint(progress * PreLockTint);
        if (m_ReflectTimer >= reflectSeconds && !room.IsDead && (m_Phase == 0 || m_Phase == 1))
            StartPetrify();
    }

    // ---------------------------------------------------------------- the final petrification (stage 4d)

    const float PreLockTint = 0.12f;       // the small grey tint while the light locks on (it used to be the whole fade)

    float PetrifyProgress() => Mathf.Clamp01(m_PetrifyT / Mathf.Max(0.5f, petrifySeconds));

    /// <summary>
    /// The light has locked on the eyes for long enough: from now the snake turns to stone over petrifySeconds, whatever the player
    /// does. The beams stay on between the eyes and the shield, the player is safe (the tail stops being dangerous at once),
    /// and only when it is over do the gate open and the book appear.
    /// </summary>
    void StartPetrify()
    {
        if (m_Petrifying || m_Stone)
            return;
        m_Petrifying = true;
        m_PetrifyT = 0f;
        m_Hissed1 = m_Hissed2 = false;
        m_Exposure = 0f;
        m_Gaze = 0f;
        m_Staring = false;
        room.BeamDanger = 0f;
        // The grey spreads from the head to the tail: order = distance from the head at this moment (0 = nearest).
        m_PetrifyOrder = new float[bodyRenderers.Length];
        float far = 0.01f;
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            m_PetrifyOrder[i] = bodyRenderers[i] != null ? Vector3.Distance(head.position, bodyRenderers[i].bounds.center) : 0f;
            far = Mathf.Max(far, m_PetrifyOrder[i]);
        }
        for (int i = 0; i < m_PetrifyOrder.Length; i++)
            m_PetrifyOrder[i] /= far;
        if (shield != null)
            shield.HideMessage();                 // the aiming instruction is no longer needed
        SnakeRoomSound.Play(head.position, 0.9f);
        room.OnPetrifyStarted();
    }

    void UpdatePetrify(Vector3 eye, float dt)
    {
        m_PetrifyT += dt;
        float p = PetrifyProgress();
        float eased = Mathf.SmoothStep(0f, 1f, p);
        m_ReflectTimer = reflectSeconds;          // keeps the beams strong and the rim lit
        Vector3 shieldPos = shield.transform.position;
        Vector3 toEye = (eye - shieldPos).normalized;
        // Light: eyes -> shield (the two beams drawn above) and shield -> eyes (gold, locked) for the whole time.
        shield.AimVisual(toEye, toEye, 1f);
        DrawReturnBeams(true, true, toEye, shieldPos);
        Tint(Mathf.Lerp(PreLockTint, 1f, eased), petrifySpread, PreLockTint);
        SetEyeLife(1f - Mathf.SmoothStep(0.45f, 1f, p));       // the eyes go dark in the second half
        // Sound: the existing hiss, three times, getting quieter (no new audio).
        if (!m_Hissed1 && p >= 0.4f) { m_Hissed1 = true; SnakeRoomSound.Play(head.position, 0.6f); }
        if (!m_Hissed2 && p >= 0.8f) { m_Hissed2 = true; SnakeRoomSound.Play(head.position, 0.35f); }
        if (m_PetrifyT >= petrifySeconds)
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
        if (!SnakeRoomUtil.FirstHit(from, dir, maxDistance, out var h, shield != null ? shield.transform : null))
            return false;
        distance = h.distance;
        return true;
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
        if (InSpawnGrace(player))
            return false;                        // the small safe area around the start (only for the first seconds)
        float floorY = room != null ? room.transform.position.y : player.y - 1.6f;
        Vector3 feet = new Vector3(player.x, Mathf.Min(player.y, floorY + 0.3f), player.z);
        float distance = SegmentDistance(eye, eye + dir * length, feet, player, out float s);
        float along = s * length;
        if (along < 0.5f)
            return false;
        float halfWidth = Mathf.Lerp(0.1f, 0.6f, along / beamLength) + 0.2f;   // beam radius + body radius
        if (distance >= halfWidth)
            return false;
        // Stage 4c: real cover protects. The beam's middle line missed the pillar, but if a pillar / wall stands between
        // that line and BOTH the player's head and chest, the light does not reach them.
        if (coverBlocksBeams)
        {
            Vector3 centre = eye + dir * along;
            if (!Reaches(centre, player) && !Reaches(centre, player - Vector3.up * 0.45f))
                return false;
        }
        return true;
    }

    // Is there a clear line from a point of the beam to a point of the player's body?
    static bool Reaches(Vector3 from, Vector3 target)
    {
        Vector3 d = target - from;
        float distance = d.magnitude;
        if (distance < 0.2f)
            return true;
        Vector3 dir = d / distance;
        from += dir * 0.12f;                     // start a little off the surface the beam ended on (floor, wall)
        return !SnakeRoomUtil.FirstHit(from, dir, distance - 0.12f - 0.05f, out _);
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

    /// <summary>amount 0 = normal, 1 = fully stone. With "spread" (stage 4d) the grey starts at the parts nearest the head and reaches the tail last.</summary>
    void Tint(float amount, float spread = 0f, float floor = 0f)
    {
        amount = Mathf.Clamp01(amount);
        for (int i = 0; i < m_Materials.Length; i++)
        {
            float local = amount;
            if (spread > 0.001f && m_PetrifyOrder != null && i < m_PetrifyOrder.Length)
                local = Mathf.Clamp01(Mathf.Max(floor, amount * (1f + spread) - spread * m_PetrifyOrder[i]));
            if (m_Materials[i].HasProperty("_BaseColor"))
                m_Materials[i].SetColor("_BaseColor", Color.Lerp(m_BaseColors[i], StoneColor, local));
            if (m_Materials[i].HasProperty("_SelfLight"))
                m_Materials[i].SetColor("_SelfLight", Color.Lerp(m_SelfColors[i], Color.black, local));
            if (m_Materials[i].HasProperty(StoneAmountId))
            {
                // stage 5a: the snake's skin shader does the spreading itself (per point of the body): colour and shine fade to stone
                m_Materials[i].SetFloat(StoneAmountId, amount);
                m_Materials[i].SetFloat(StoneSpreadId, spread);
                m_Materials[i].SetFloat(StoneFloorId, floor);
            }
        }
    }

    static readonly int StoneAmountId = Shader.PropertyToID("_StoneAmount");
    static readonly int StoneSpreadId = Shader.PropertyToID("_StoneSpread");
    static readonly int StoneFloorId = Shader.PropertyToID("_StoneFloor");

    void BecomeStone()
    {
        m_Stone = true;
        SetAllBeams(false);
        if (shield != null)
            shield.HideGlow();                   // the shield's rim glow goes out when the snake is stone
        m_Petrifying = false;
        m_EyeLife = 0f;
        eyeLeft.gameObject.SetActive(false);     // stone eyes do not glow
        eyeRight.gameObject.SetActive(false);
        Tint(1f);
        m_Gaze = 0f;
        m_Exposure = 0f;
        room.BeamDanger = 0f;
        room.OnBasiliskStone();
    }
}
