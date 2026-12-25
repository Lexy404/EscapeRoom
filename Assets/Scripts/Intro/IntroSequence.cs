using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;

/// <summary>
/// Intro: the player wakes up in a dark forest at night and wanders freely. Once they have walked
/// a set distance (in any direction, circles included), the ground collapses under their feet: a short fall
/// down a crooked shaft, a slide on their backside down a winding earth chute, and a drop out of the
/// dungeon ceiling onto the dungeon floor. Then a blackout and they "wake up" with locomotion restored.
///
/// The whole ride moves the XR Origin root (never Camera Offset), with all locomotion, gravity and the
/// CharacterController disabled, so XR tracking and XRI physics cannot fight it.
/// </summary>
public class IntroSequence : MonoBehaviour
{
    enum State { Slideshow, Wandering, Falling, Done }

    [Header("Scene")]
    [SerializeField] private XROrigin xrOrigin;
    [SerializeField] private DarkForest forest;
    [SerializeField] private GameObject forestZone;
    [SerializeField] private GameObject dungeonZone;
    [Tooltip("Floor point in the dungeon where the player should land.")]
    [SerializeField] private Transform landingPoint;
    [SerializeField] private CanvasGroup fadeGroup;
    [SerializeField] private Light moonLight;
    [Tooltip("When the forest appears, the moon is turned to rise this many degrees from where the player is looking (negative = to the left), so it's in view whichever way they stand.")]
    [SerializeField] private float moonYawFromView = -25f;
    [Tooltip("Optional opening slideshow; while it plays the player is frozen and the forest is off.")]
    [SerializeField] private IntroSlideshow slideshow;

    [Header("First moments in the forest (HUD)")]
    [SerializeField] private float thoughtDelay = 0.8f;
    [TextArea(2, 4)]
    [SerializeField] private string firstThought = "מתי הספיק להחשיך כל כך? חייבים לחזור מהר, אחרת יורידו לי נקודות!";
    [SerializeField] private string firstObjectiveId = "reunite_class";
    [SerializeField] private string firstObjective = "התאחדו עם הכיתה שלכם";
    [Tooltip("After the objective: the player remembers Lumos (thought), then how to use the wand.")]
    [TextArea(2, 4)]
    [SerializeField] private string wandThought = "כל כך חשוך כאן... טוב שלמדנו את לחש לומוס!";
    [TextArea(2, 5)]
    [SerializeField] private string wandTutorial = "לחצו על ההדק הימני כדי להטיל את הלחש הפעיל. לחצו שוב כדי לכבות את האור.\nלחצו על B כדי לפתוח את תפריט הלחשים, הטו את הג'ויסטיק הימני ולחצו על ההדק כדי לבחור.";

    [Header("Chute materials")]
    [SerializeField] private Material chuteEarthMaterial;
    [SerializeField] private Material chuteRootMaterial;
    [SerializeField] private Material glowMaterial;
    [SerializeField] private Material dungeonCeilingMaterial;
    [SerializeField] private Material[] chuteGlowMushroomMaterials;
    [SerializeField] private Material chuteRockMaterial;

    [Header("Walk trigger")]
    [Tooltip("Horizontal distance (m) the head must travel before the ground gives way. ~60 m ≈ 25–30 s of walking.")]
    [SerializeField] private float walkDistanceToFall = 60f;
    [Tooltip("Head movement below this per sample is treated as tracking jitter / swaying.")]
    [SerializeField] private float minStep = 0.08f;
    [Tooltip("The animals (crickets, owl, wolves, bats) wake up once the player has walked this far.")]
    [SerializeField] private float firstStepDistance = 0.5f;
    [SerializeField] private ForestAmbience ambience;
    [SerializeField] private BatFlyby bats;
    [SerializeField] private float sampleInterval = 0.2f;

    [Header("Fall")]
    [SerializeField] private float rumbleDuration = 1.2f;
    [SerializeField] private float holeRadius = 1.35f;
    [Tooltip("The dungeon is moved so that the landing point is this far ahead of the hole (horizontally).")]
    [SerializeField] private float landingAheadDistance = 10f;
    [Tooltip("Eye height above the chute floor while sliding (sitting).")]
    [SerializeField] private float seatedEyeHeight = 0.75f;
    [SerializeField] private float slideFriction = 0.33f;
    [SerializeField] private float airDrag = 0.05f;
    [SerializeField] private float minSlideSpeed = 2f;
    [SerializeField] private float maxSpeed = 11f;
    [Tooltip("How fast the view turns to follow the chute (deg/s). Lower is gentler on the stomach.")]
    [SerializeField] private float yawFollowSpeed = 55f;
    [Tooltip("Eye height above the dungeon floor at the moment of impact (landing on the backside).")]
    [SerializeField] private float landedEyeHeight = 0.6f;
    [Tooltip("Height of the chute's end above the dungeon floor. Must clear the room's ceiling (top of the slab + the chute's radius, ~1.8 m), or the chute cuts through it.")]
    [SerializeField] private float chuteExitHeight = 5.6f;

    [Header("Dungeon arrival")]
    [Tooltip("Shown only once the player has landed (e.g. the end of the chute above the ceiling hole, which would cut through the chute during the ride).")]
    [SerializeField] private GameObject[] showAfterLanding;

    [Header("Development")]
    [Tooltip("DEV ONLY: skip the slideshow, the forest and the fall; start standing at the landing point in the dungeon. Turn off for the real game!")]
    [SerializeField] private bool startInDungeon;
    [Tooltip("DEV ONLY, with startInDungeon: start here instead of the landing point. Empty = the landing point.")]
    [SerializeField] private Transform devStartPoint;
    [Tooltip("DEV ONLY, with startInDungeon: this book opens by itself, so its spell is known. Empty = none.")]
    [SerializeField] private SpellBook devLearn;
    [Tooltip("DEV ONLY: start right in this part, the ones before solved (as the menu's replay does): 2, 3 = that room, 4 = the spider tunnel behind room 3's door. 0 = the real game. Turn off for the real game!")]
    [SerializeField] private int devStartPart;

    static bool s_DevStartUsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDevStart() => s_DevStartUsed = false;

    [Header("Fall thoughts (HUD)")]
    [Tooltip("When the rumble under the feet starts; replaced by the scream.")]
    [SerializeField] private string rumbleThought = "מה זה הרעש הזה?";
    [SerializeField] private string fallScream = "אאאאאאאאא!!!";
    [Tooltip("The scream starts this long after the ground has opened.")]
    [SerializeField] private float screamDelay = 0.4f;
    [SerializeField] private float screamSeconds = 4f;
    [Tooltip("Lumos goes out this long before the player hits the dungeon floor, so they wake up in the dark.")]
    [SerializeField] private float lightOutBeforeImpact = 1f;

    [Header("Fall sounds")]
    [Range(0f, 1f)]
    [SerializeField] private float rumbleVolume = 1f;
    [Range(0f, 1f)]
    [SerializeField] private float slideVolume = 1f;
    [Range(0f, 1f)]
    [SerializeField] private float grabVolume = 1f;
    [Tooltip("Seconds between failed attempts to grab the chute wall while sliding.")]
    [SerializeField] private Vector2 grabInterval = new Vector2(0.9f, 2f);
    [Range(0f, 1f)]
    [SerializeField] private float windVolume = 0.6f;
    [Range(0f, 1f)]
    [SerializeField] private float impactVolume = 1f;

    [Header("Fades")]
    [SerializeField] private float startFadeIn = 2.5f;
    [SerializeField] private float landingFadeOut = 0.35f;
    [SerializeField] private float blackoutHold = 1.2f;
    [SerializeField] private float wakeFadeIn = 2.5f;

    [Header("Underground lighting")]
    [SerializeField] private Color undergroundAmbient = new Color(0.32f, 0.27f, 0.22f);
    [SerializeField] private Color undergroundFog = new Color(0.012f, 0.01f, 0.009f);
    [SerializeField] private float undergroundFogDensity = 0.12f;
    [SerializeField] private float dungeonFogDensity = 0.04f;

    const float Gravity = 9.81f;

    State m_State = State.Wandering;
    float m_Walked;
    float m_SampleTimer;
    Vector2 m_LastSample;
    float m_NextLogAt = 10f;

    readonly List<Behaviour> m_DisabledBehaviours = new List<Behaviour>();
    AudioSource m_OneShot, m_Grab, m_Slide, m_Wind;
    AudioClip m_RumbleClip, m_ImpactClip;
    readonly List<AudioClip> m_GrabClips = new List<AudioClip>();
    float m_NextGrab;
    int m_LastGrab = -1;
    CharacterController m_CharacterController;

    public float WalkedDistance => m_Walked;

    /// <summary>True once the player stands in the dungeon (after the fall or the dev start).</summary>
    public bool InDungeon => m_State == State.Done;

    /// <summary>Raised once the player stands in the dungeon and can move (after the fall or the dev start).</summary>
    public event System.Action DungeonEntered;

    void Awake()
    {
        // the dev start acts once per run, like a replay; a later replay from the menu works as usual
        if (devStartPart > 0 && !s_DevStartUsed && RoomSkipper.ReplayRoom == 0)
            RoomSkipper.ReplayRoom = devStartPart;
        s_DevStartUsed = true;
        // Before any Start: a disabled slideshow never starts playing.
        if ((startInDungeon || RoomSkipper.ReplayRoom > 0) && slideshow != null)
            slideshow.enabled = false;
    }

    void Start()
    {
        BuildFallAudio();
        if (RoomSkipper.ReplayRoom > 0)
        {
            StartCoroutine(ReplayStart());
            return;
        }
        if (startInDungeon)
        {
            StartCoroutine(DevStartInDungeon());
            return;
        }
        if (slideshow != null && slideshow.IsPlaying)
        {
            // The slideshow draws its own pictures in the dark; the forest comes after it.
            m_State = State.Slideshow;
            if (Wand.Instance != null)
                Wand.Instance.SetInputEnabled(false);
            if (fadeGroup != null)
                fadeGroup.alpha = 0f;
            if (xrOrigin != null)
                FreezePlayer();
            return;
        }
        StartCoroutine(EnterForest());
    }

    /// <summary>Called by the slideshow when its last picture has faded out.</summary>
    public void OnSlideshowFinished()
    {
        if (m_State != State.Slideshow)
            return;
        StartCoroutine(EnterForest());
    }

    IEnumerator EnterForest()
    {
        if (fadeGroup != null)
            fadeGroup.alpha = 1f;
        if (forestZone != null && !forestZone.activeSelf)
        {
            forestZone.SetActive(true); // generates the forest around the player behind the black screen
            yield return null;
        }
        if (dungeonZone != null && !dungeonZone.activeSelf)
        {
            // Wake it once behind the black screen: it makes its sounds and meshes then, which would freeze the fall.
            dungeonZone.SetActive(true);
            dungeonZone.SetActive(false);
            yield return null;
        }
        FaceMoonToPlayer();
        if (m_State == State.Slideshow)
        {
            if (m_CharacterController != null)
                m_CharacterController.enabled = true; // or they walk through the trees
            RestoreBehaviours(onlyGravity: false);
        }
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        m_State = State.Wandering;
        if (xrOrigin != null)
            m_LastSample = HeadXZ();
        m_Walked = 0f;

        if (fadeGroup != null)
            yield return Fade(1f, 0f, startFadeIn);

        m_FirstMoments = StartCoroutine(FirstMoments());
    }

    /// <summary>The player's first thought, the first objective, then the wand. The fall cuts it short.</summary>
    IEnumerator FirstMoments()
    {
        yield return new WaitForSeconds(thoughtDelay);
        var hud = GameHUD.Instance;
        if (hud == null)
            yield break;
        hud.ShowMessage(firstThought, 0f, GameHUD.MessageStyle.Thought);
        while (hud != null && hud.IsShowingMessage)
            yield return null;
        yield return new WaitForSeconds(0.4f);
        if (hud != null && !string.IsNullOrEmpty(firstObjective))
            hud.AddObjective(firstObjectiveId, firstObjective, GameHUD.PriorityStory, announce: true);

        // Then the wand: it's dark, light it up.
        yield return new WaitForSeconds(4.6f); // the objective's announcement flies into the list
        TeachWand();
    }

    void TeachWand()
    {
        var hud = GameHUD.Instance;
        if (m_WandTaught || hud == null)
            return;
        m_WandTaught = true;
        var lumos = Wand.Instance != null ? Wand.Instance.FindSpell<LumosSpell>() : null;
        if (lumos != null && lumos.IsLit)
            return; // already found it on their own
        hud.ShowMessage(wandThought, 0f, GameHUD.MessageStyle.Thought);
        hud.ShowMessage(wandTutorial);
    }

    /// <summary>The ground is giving way: thoughts about the forest no longer fit, but the objective stays.</summary>
    void CutFirstMoments()
    {
        var hud = GameHUD.Instance;
        if (m_FirstMoments != null)
            StopCoroutine(m_FirstMoments);
        if (hud == null)
            return;
        // Still explaining the wand: the player may not have read it, so once more in the dungeon.
        if (m_WandTaught && hud.IsShowingMessage)
            m_WandTaught = false;
        hud.ClearMessages();
        if (!string.IsNullOrEmpty(firstObjective))
            hud.AddObjective(firstObjectiveId, firstObjective, GameHUD.PriorityStory, announce: false);
    }

    /// <summary>They fell before they learned to use the wand: after their first thought in the dungeon.</summary>
    IEnumerator TeachWandInDungeon()
    {
        yield return new WaitForSeconds(1.5f);
        TeachWand();
    }

    Coroutine m_FirstMoments;
    bool m_WandTaught;

    void Update()
    {
        if (m_State != State.Wandering || xrOrigin == null)
            return;

        m_SampleTimer += Time.deltaTime;
        if (m_SampleTimer < sampleInterval)
            return;
        m_SampleTimer = 0f;

        var head = HeadXZ();
        float step = Vector2.Distance(head, m_LastSample);
        if (step < minStep)
            return; // jitter / swaying: keep the old reference so slow walking still adds up
        m_LastSample = head;
        if (step > 3f)
            return; // teleport or tracking glitch, don't count

        m_Walked += step;
        if (!m_AnimalsAwake && m_Walked >= firstStepDistance)
            WakeAnimals();
        if (m_Walked >= m_NextLogAt)
        {
            Debug.Log($"[IntroSequence] Walked {m_Walked:F0} / {walkDistanceToFall:F0} m");
            m_NextLogAt += 10f;
        }

        if (m_Walked >= walkDistanceToFall && CanCollapseHere())
            BeginFall();
    }

    bool CanCollapseHere()
    {
        if (forest == null)
            return true;
        // The forest is endless: anywhere works, as long as no trunk stands in the hole.
        return forest.IsClearOfTrees(xrOrigin.Camera.transform.position, holeRadius + 0.4f);
    }

    void FaceMoonToPlayer()
    {
        if (moonLight == null || xrOrigin == null || xrOrigin.Camera == null)
            return;
        var forward = xrOrigin.Camera.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1e-4f)
            return;
        // The visible moon sits opposite the light's direction (see Moon).
        float yaw = Quaternion.LookRotation(forward).eulerAngles.y + moonYawFromView;
        moonLight.transform.rotation = Quaternion.Euler(moonLight.transform.eulerAngles.x, yaw + 180f, 0f);
    }

    bool m_AnimalsAwake;

    /// <summary>The first step: the forest comes alive.</summary>
    void WakeAnimals()
    {
        m_AnimalsAwake = true;
        if (ambience == null)
            ambience = FindAnyObjectByType<ForestAmbience>();
        if (bats == null)
            bats = FindAnyObjectByType<BatFlyby>();
        if (ambience != null)
            ambience.StartAnimals();
        if (bats != null)
            bats.StartFlybys();
    }

    Vector2 HeadXZ()
    {
        var p = xrOrigin.Camera.transform.position;
        return new Vector2(p.x, p.z);
    }

    /// <summary>Starts the collapse immediately (also usable from a debug button or another trigger).</summary>
    [ContextMenu("Begin Fall Now")]
    public void BeginFall()
    {
        if (m_State != State.Wandering || xrOrigin == null)
            return;
        m_State = State.Falling;
        CutFirstMoments();
        StartCoroutine(FallRoutine());
    }

    IEnumerator FallRoutine()
    {
        Debug.Log("[IntroSequence] Ground gives way.");
        FreezePlayer();

        var origin = xrOrigin.Origin.transform;
        var cam = xrOrigin.Camera.transform;

        // 1. Rumble: the ground trembles for a moment (tiny vertical shake only, comfortable in VR).
        //    The sound swells with the shaking and cracks open exactly when the hole appears.
        PlayOneShot(m_RumbleClip, rumbleVolume);
        Think(rumbleThought, rumbleDuration + screamDelay + 1f);
        var basePosition = origin.position;
        for (float t = 0f; t < rumbleDuration; t += Time.deltaTime)
        {
            float k = t / rumbleDuration;
            float shake = (Mathf.PerlinNoise(t * 18f, 0.3f) - 0.5f) * 0.05f * k;
            origin.position = basePosition + Vector3.up * shake;
            yield return null;
        }
        origin.position = basePosition;

        // 2. The ground opens right under the player; the chute and dungeon come into existence below.
        var headPos = cam.position;
        float groundY = forest != null ? forest.GroundHeight(headPos.x, headPos.z) : origin.position.y;
        var holeCenter = new Vector3(headPos.x, groundY, headPos.z);
        if (forest != null)
            forest.OpenHole(holeCenter, holeRadius);
        var facing = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (facing.sqrMagnitude < 1e-4f)
            facing = Vector3.ProjectOnPlane(origin.forward, Vector3.up);
        facing.Normalize();
        if (dungeonZone != null)
        {
            // The player may have walked far in any direction: bring the dungeon under the hole (a bit ahead),
            // keeping its depth, so the chute always has the same length.
            if (landingPoint != null)
            {
                var target = holeCenter + facing * landingAheadDistance;
                var shift = new Vector3(target.x - landingPoint.position.x, 0f, target.z - landingPoint.position.z);
                dungeonZone.transform.position += shift;
                Physics.SyncTransforms();
            }
            dungeonZone.SetActive(true);
        }

        var landing = landingPoint != null ? landingPoint.position : holeCenter + Vector3.down * 20f;
        var chute = FallChute.Create(holeCenter, facing, landing, holeRadius,
            chuteEarthMaterial, chuteRootMaterial, glowMaterial, dungeonCeilingMaterial, Random.Range(0, 100000),
            chuteGlowMushroomMaterials, chuteRockMaterial, chuteExitHeight);
        TurnDungeonToChute(chute, landing);

        // Head position in origin space at the moment of the fall: the ride moves the origin so that
        // this reference point follows the path, while real head motion still works on top of it.
        var headLocal = origin.InverseTransformPoint(headPos);
        float yaw = origin.eulerAngles.y;
        float initialLift = headPos.y - chute.Evaluate(0f).position.y;

        // 3. Fall through the shaft and slide down the chute. Rushing air from the start; the scraping of the
        //    body on the walls follows the speed once the player sits in the chute.
        StartLoop(m_Slide, 0f);
        StartLoop(m_Wind, 0f);
        float s = 0f;
        float v = 0f;
        bool forestHidden = false;
        bool undergroundLit = false;
        bool screamed = false, lightOut = false;
        float falling = 0f;
        Vector3 eye = headPos;
        while (s < chute.Length)
        {
            float dt = Time.deltaTime;
            var sample = chute.Evaluate(s);
            float sinSlope = Mathf.Clamp(-sample.tangent.y, -1f, 1f);
            float cosSlope = Mathf.Sqrt(Mathf.Max(0f, 1f - sinSlope * sinSlope));
            float accel = Gravity * (sinSlope - slideFriction * cosSlope * sample.seat) - airDrag * v * v;
            v = Mathf.Clamp(v + accel * dt, sample.seat > 0.5f ? minSlideSpeed : 0f, maxSpeed);
            s += v * dt;

            sample = chute.Evaluate(s);
            float lift = initialLift * Mathf.Clamp01(1f - s / 2.5f) * (1f - sample.seat);
            float seatDrop = (sample.radius - seatedEyeHeight) * sample.seat;
            eye = sample.position + Vector3.up * (lift - seatDrop);
            eye += Vector3.up * Mathf.Sin(s * 2.7f) * 0.025f * sample.seat * Mathf.Clamp01(v / 5f); // bumps

            var flat = new Vector3(sample.tangent.x, 0f, sample.tangent.z);
            if (sample.seat > 0.3f && flat.sqrMagnitude > 0.1f)
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, yawFollowSpeed * dt);

            PlaceRig(origin, eye, yaw, headLocal);
            UpdateFallAudio(v, sample.seat, dt);
            falling += dt;
            if (!screamed && falling >= screamDelay)
            {
                screamed = true;
                Think(fallScream, screamSeconds);
            }
            if (!lightOut)
            {
                // The rest of the chute, then the drop to the floor.
                var end = chute.Evaluate(chute.Length);
                float toFloor = end.position.y - (landing.y + landedEyeHeight);
                if ((chute.Length - s) / Mathf.Max(v, 0.1f) + DropSeconds(end.tangent.y * v, toFloor) <= lightOutBeforeImpact)
                {
                    lightOut = true;
                    PutOutLight();
                }
            }

            if (!undergroundLit && eye.y < groundY - 0.3f)
            {
                undergroundLit = true;
                ApplyUndergroundLighting();
            }
            if (!forestHidden && s > chute.ShaftLength + 4f)
            {
                forestHidden = true;
                if (forestZone != null)
                    forestZone.SetActive(false);
            }
            yield return null;
        }

        // 4. Shoot out of the dungeon ceiling and drop to the floor. The horizontal speed is set so the player
        //    lands right on the landing point (otherwise a fast slide would carry them into the far wall).
        var exitSample = chute.Evaluate(chute.Length);
        var velocity = exitSample.tangent * v;
        float floorY = landing.y;
        {
            float vy = velocity.y;
            float fallTime = DropSeconds(vy, eye.y - (floorY + landedEyeHeight));
            var toLanding = new Vector3(landing.x - eye.x, 0f, landing.z - eye.z);
            var horizontal = toLanding / Mathf.Max(fallTime, 0.1f);
            velocity = new Vector3(horizontal.x, vy, horizontal.z);
        }
        while (eye.y > floorY + landedEyeHeight)
        {
            float dt = Time.deltaTime;
            if (!lightOut && DropSeconds(velocity.y, eye.y - (floorY + landedEyeHeight)) <= lightOutBeforeImpact)
            {
                lightOut = true;
                PutOutLight();
            }
            velocity.y -= Gravity * dt;
            eye += velocity * dt;
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            if (flat.sqrMagnitude > 0.5f)
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, yawFollowSpeed * dt);
            PlaceRig(origin, eye, yaw, headLocal);
            UpdateFallAudio(velocity.magnitude, 0f, dt); // airborne: no more scraping, only air
            yield return null;
        }

        // 5. Impact: a short dip, then blackout.
        if (m_Slide != null)
            m_Slide.Stop();
        if (m_Wind != null)
            m_Wind.Stop();
        PlayOneShot(m_ImpactClip, impactVolume);
        var impactEye = new Vector3(eye.x, floorY + landedEyeHeight, eye.z);
        for (float t = 0f; t < 0.18f; t += Time.deltaTime)
        {
            PlaceRig(origin, impactEye + Vector3.down * Mathf.Sin(t / 0.18f * Mathf.PI) * 0.12f, yaw, headLocal);
            yield return null;
        }
        PlaceRig(origin, impactEye, yaw, headLocal);
        Debug.Log("[IntroSequence] Landed in the dungeon.");
        if (!lightOut)
            PutOutLight();

        if (fadeGroup != null)
            yield return Fade(0f, 1f, landingFadeOut);

        // 6. In the dark: stand the player up normally on the floor at the landing point, facing into the room,
        //    clean up, restore physics.
        Destroy(chute.gameObject);
        StandAtLanding();
        ShowAfterLanding();
        if (!forestHidden && forestZone != null)
            forestZone.SetActive(false);
        if (!undergroundLit)
            ApplyUndergroundLighting();
        ApplyDungeonLighting();
        if (m_CharacterController != null)
            m_CharacterController.enabled = true;
        RestoreBehaviours(onlyGravity: true);

        yield return new WaitForSeconds(blackoutHold);

        if (fadeGroup != null)
            yield return Fade(1f, 0f, wakeFadeIn);

        RestoreBehaviours(onlyGravity: false);
        m_State = State.Done;
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        Debug.Log("[IntroSequence] Player movement restored.");
        DungeonEntered?.Invoke();
        if (!m_WandTaught)
            StartCoroutine(TeachWandInDungeon());
    }

    static void Think(string text, float seconds)
    {
        if (GameHUD.Instance != null)
            GameHUD.Instance.ShowUrgent(text, seconds, GameHUD.MessageStyle.Thought);
    }

    /// <summary>How long it takes to fall this far, starting at this vertical speed (up = positive).</summary>
    static float DropSeconds(float verticalSpeed, float height) =>
        (verticalSpeed + Mathf.Sqrt(verticalSpeed * verticalSpeed + 2f * Gravity * Mathf.Max(0.1f, height))) / Gravity;

    /// <summary>The wand goes out, and stays out until the player wakes up.</summary>
    static void PutOutLight()
    {
        var wand = Wand.Instance;
        if (wand == null)
            return;
        wand.SetInputEnabled(false);
        var lumos = wand.FindSpell<LumosSpell>();
        if (lumos != null && lumos.IsLit)
            lumos.SetLit(false);
    }

    // ---------------------------------------------------------------- dungeon arrival

    /// <summary>
    /// Turns the dungeon about the landing point so that its forward (the landing point's blue axis) points back at
    /// the chute: it always ends over the hole in the room's ceiling, in front of the landing point. The player flies
    /// in over the room, lands by the wall opposite the door and wakes up with their back to it.
    /// </summary>
    void TurnDungeonToChute(FallChute chute, Vector3 landing)
    {
        if (dungeonZone == null || landingPoint == null)
            return;
        var inward = Vector3.ProjectOnPlane(landing - chute.ExitPoint, Vector3.up);
        var forward = Vector3.ProjectOnPlane(landingPoint.forward, Vector3.up);
        if (inward.sqrMagnitude < 1e-4f || forward.sqrMagnitude < 1e-4f)
            return;
        var turn = Quaternion.AngleAxis(Vector3.SignedAngle(forward, -inward, Vector3.up), Vector3.up);
        var zone = dungeonZone.transform;
        zone.SetPositionAndRotation(landing + turn * (zone.position - landing), turn * zone.rotation);
        Physics.SyncTransforms();
    }

    void StandAtLanding() => StandAt(landingPoint);

    /// <summary>Something holds the player: they can look and use the wand, but not walk, until let go (or sent back).</summary>
    public void HoldPlayer(bool hold)
    {
        if (hold == m_Held || m_State != State.Done || xrOrigin == null)
            return;
        m_Held = hold;
        if (hold)
        {
            FreezePlayer();
            return;
        }
        if (m_CharacterController != null)
            m_CharacterController.enabled = true;
        RestoreBehaviours(onlyGravity: false);
    }

    /// <summary>The player is thrown off their feet to another floor point, without turning; they cannot walk or use the
    /// wand on the way. The view darkens a little in flight: easier on the stomach.</summary>
    public IEnumerator Fling(Vector3 floor, float height, float seconds)
    {
        if (m_State != State.Done || xrOrigin == null)
            yield break;
        m_State = State.Falling;
        if (!m_Held)
            FreezePlayer();
        m_Held = false;
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(false);
        var origin = xrOrigin.Origin.transform;
        var head = xrOrigin.Camera.transform.position;
        var move = new Vector3(floor.x - head.x, floor.y - origin.position.y, floor.z - head.z);
        var moved = Vector3.zero;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.01f, seconds));
            float k = 1f - (1f - t) * (1f - t); // fast off the mark, slower at the end
            var want = move * k + Vector3.up * (height * 4f * t * (1f - t));
            origin.position += want - moved; // the head itself stays free
            moved = want;
            if (fadeGroup != null)
                fadeGroup.alpha = 0.6f * Mathf.Sin(t * Mathf.PI);
            yield return null;
        }
        if (fadeGroup != null)
            fadeGroup.alpha = 0f;
        Physics.SyncTransforms();
        if (m_CharacterController != null)
            m_CharacterController.enabled = true;
        RestoreBehaviours(onlyGravity: false);
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        m_State = State.Done;
    }

    /// <summary>
    /// The player has stepped into the void: they drop, drifting by <paramref name="aside"/> (world space) into the open,
    /// and it goes dark before there is any bottom to see. In the dark they are put where <paramref name="wake"/> says
    /// (a floor point and the way to face) and come to there.
    /// </summary>
    public IEnumerator Plunge(Vector3 aside, float seconds, float dark, float wakeFade, System.Func<Pose> wake)
    {
        if (m_State != State.Done || xrOrigin == null)
            yield break;
        m_State = State.Falling;
        if (!m_Held)
            FreezePlayer();
        m_Held = false;
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(false);
        var origin = xrOrigin.Origin.transform;
        StartLoop(m_Wind, 0f);
        var moved = Vector3.zero;
        for (float t = 0f; t < seconds;)
        {
            t = Mathf.Min(seconds, t + Time.deltaTime);
            float k = t / seconds;
            var want = aside * (1f - (1f - k) * (1f - k)) + Vector3.down * (0.5f * Gravity * t * t);
            origin.position += want - moved; // straight down, no turning: the head itself stays free
            moved = want;
            if (fadeGroup != null)
                fadeGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, k));
            if (m_Wind != null)
            {
                m_Wind.volume = windVolume * k;
                m_Wind.pitch = Mathf.Lerp(0.7f, 1.2f, k);
            }
            yield return null;
        }
        if (fadeGroup != null)
            fadeGroup.alpha = 1f;
        for (float t = 0f; t < dark; t += Time.deltaTime)
        {
            if (m_Wind != null)
                m_Wind.volume = windVolume * Mathf.Clamp01(1f - t / (dark * 0.7f));
            yield return null;
        }
        if (m_Wind != null)
            m_Wind.Stop();

        var to = wake();
        StandAt(to.position, to.forward);
        if (m_CharacterController != null)
            m_CharacterController.enabled = true;
        RestoreBehaviours(onlyGravity: true);
        yield return Fade(1f, 0f, wakeFade);
        RestoreBehaviours(onlyGravity: false);
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        m_State = State.Done;
    }

    /// <summary>How the player is snatched away, in seconds (see <see cref="SendBack"/>).</summary>
    [System.Serializable]
    public struct Snatch
    {
        [Tooltip("The jerk up to the ceiling, the view thrown down at the floor.")]
        public float lift;
        [Tooltip("Pinned under the ceiling, before the view closes.")]
        public float pinned;
        [Tooltip("The view closes and goes black.")]
        public float dark;
    }

    /// <summary>
    /// The player has lost: they are jerked to a spot under the ceiling (the head's way there: world-space
    /// <paramref name="move"/>) and tipped forward, so they hang with their back against it and stare at the floor; then
    /// everything goes dark and they come to at <paramref name="point"/>. hit: they slam into the ceiling; closing: every
    /// frame with 0..1 while it gets dark; whileDark: put the room back in order.
    /// </summary>
    public IEnumerator SendBack(Transform point, Vector3 move, Snatch times, System.Action hit, System.Action<float> closing, System.Action whileDark)
    {
        if (m_State != State.Done || xrOrigin == null)
            yield break;
        m_State = State.Falling;
        if (!m_Held)
            FreezePlayer();
        m_Held = false;
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(false);
        var origin = xrOrigin.Origin.transform;
        var cam = xrOrigin.Camera.transform;
        var upright = origin.rotation;

        // The whole body tips over, so the head stays free to look around. Only as far as the gaze is not down already.
        const float gazeDown = 80f;
        var flat = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.01f)
            flat = Vector3.ProjectOnPlane(cam.up, Vector3.up);
        var axis = Vector3.Cross(Vector3.up, flat.normalized);
        float tip = Mathf.Max(0f, gazeDown - Mathf.Asin(Mathf.Clamp(-cam.forward.y, -1f, 1f)) * Mathf.Rad2Deg);
        var aside = Vector3.ProjectOnPlane(move, Vector3.up);
        float up = move.y, tipped = 0f;
        var moved = Vector3.zero;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.01f, times.lift));
            // Sideways first (out from under an arch), up faster and faster until the ceiling stops them.
            var want = aside * (1f - Mathf.Pow(1f - t, 3f)) + Vector3.up * (up * Mathf.Pow(t, 1.4f));
            origin.position += want - moved;
            moved = want;
            float angle = tip * Mathf.SmoothStep(0f, 1f, t);
            origin.RotateAround(cam.position, axis, angle - tipped);
            tipped = angle;
            yield return null;
        }
        hit?.Invoke();
        yield return new WaitForSeconds(times.pinned);

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, times.dark))
        {
            closing?.Invoke(t);
            if (fadeGroup != null)
                fadeGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 0.97f, t));
            yield return null;
        }
        if (fadeGroup != null)
            fadeGroup.alpha = 1f;
        origin.rotation = upright;
        StandAt(point);
        whileDark?.Invoke();
        if (m_CharacterController != null)
            m_CharacterController.enabled = true;
        RestoreBehaviours(onlyGravity: true);
        yield return new WaitForSeconds(blackoutHold);
        yield return Fade(1f, 0f, 1.5f);
        RestoreBehaviours(onlyGravity: false);
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        m_State = State.Done;
    }

    /// <summary>
    /// The player has no strength left: they sink to their knees and keel over to one side while the view goes dark
    /// (<paramref name="sink"/> s). In the dark whileDark puts things back in order and they come to where
    /// <paramref name="wake"/> says (a floor point and the way to face), after <paramref name="dark"/> s.
    /// </summary>
    public IEnumerator Faint(float sink, float dark, float wakeFade, System.Func<Pose> wake, System.Action whileDark)
    {
        if (m_State != State.Done || xrOrigin == null)
            yield break;
        m_State = State.Falling;
        if (m_Chill != null)
        {
            StopCoroutine(m_Chill);
            m_Chill = null;
        }
        if (!m_Held)
            FreezePlayer();
        m_Held = false;
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(false);
        var origin = xrOrigin.Origin.transform;
        var cam = xrOrigin.Camera.transform;
        var upright = origin.rotation;
        var flat = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.01f)
            flat = Vector3.forward;
        var axis = flat.normalized;
        float side = Random.value < 0.5f ? 1f : -1f, rolled = 0f, from = fadeGroup != null ? fadeGroup.alpha : 0f;
        var moved = Vector3.zero;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.01f, sink));
            // Knees first (down quickly), then over to the side, slowly.
            var want = Vector3.down * (0.85f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.55f, t)));
            origin.position += want - moved;
            moved = want;
            float angle = side * 38f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, t));
            origin.RotateAround(cam.position, axis, angle - rolled);
            rolled = angle;
            if (fadeGroup != null)
                fadeGroup.alpha = Mathf.Lerp(from, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.95f, t)));
            yield return null;
        }
        if (fadeGroup != null)
            fadeGroup.alpha = 1f;
        origin.rotation = upright;
        whileDark?.Invoke();
        var to = wake();
        StandAt(to.position, to.forward);
        if (m_CharacterController != null)
            m_CharacterController.enabled = true;
        RestoreBehaviours(onlyGravity: true);
        yield return new WaitForSeconds(dark);
        yield return Fade(1f, 0f, wakeFade);
        RestoreBehaviours(onlyGravity: false);
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        m_State = State.Done;
    }

    /// <summary>Puts the player's head over a floor point, looking along its forward.</summary>
    void StandAt(Transform point)
    {
        if (point != null)
            StandAt(point.position, point.forward);
    }

    void StandAt(Vector3 target, Vector3 forward)
    {
        if (xrOrigin == null)
            return;
        var origin = xrOrigin.Origin.transform;
        var cam = xrOrigin.Camera.transform;
        var look = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        var want = Vector3.ProjectOnPlane(forward, Vector3.up);
        if (look.sqrMagnitude > 1e-4f && want.sqrMagnitude > 1e-4f)
        {
            float angle = Vector3.SignedAngle(look, want, Vector3.up);
            origin.RotateAround(cam.position, Vector3.up, angle);
        }
        var head = cam.position;
        origin.position += new Vector3(target.x - head.x, target.y - origin.position.y, target.z - head.z);
        Physics.SyncTransforms();
    }

    void ShowAfterLanding()
    {
        if (showAfterLanding == null)
            return;
        foreach (var go in showAfterLanding)
            if (go != null)
                go.SetActive(true);
    }

    // ---------------------------------------------------------------- skipping (RoomSkipper: tests and demos)

    /// <summary>In the slideshow or the forest (not yet falling).</summary>
    public bool InIntro => m_State == State.Slideshow || m_State == State.Wandering;

    /// <summary>Standing in the dungeon, not being moved (a fall, a fling, a faint).</summary>
    public bool CanMovePlayer => m_State == State.Done && xrOrigin != null;

    /// <summary>The opening pictures (with the language choice) are up.</summary>
    public bool InSlideshow => m_State == State.Slideshow;

    public XROrigin XROrigin => xrOrigin;

    /// <summary>Black, then the scene is loaded again (a room played again, <see cref="RoomSkipper.Replay"/>).</summary>
    public IEnumerator FadeOutForReload()
    {
        m_State = State.Falling;
        if (fadeGroup != null)
            yield return Fade(fadeGroup.alpha, 1f, 0.4f);
    }

    /// <summary>The scene was loaded again to play a room once more: no pictures, no forest, straight to that room
    /// (the ones before it as solved).</summary>
    IEnumerator ReplayStart()
    {
        m_State = State.Falling;
        if (fadeGroup != null)
            fadeGroup.alpha = 1f;
        if (forestZone != null)
            forestZone.SetActive(false);
        if (dungeonZone != null)
            dungeonZone.SetActive(true);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        ApplyUndergroundLighting();
        ApplyDungeonLighting();
        ShowAfterLanding();
        ComfortVignette.Tunnel = 0f;
        ComfortVignette.Dim = 0f;
        m_WandTaught = true; // they know the wand already
        var hud = GameHUD.Instance;
        if (hud != null && !string.IsNullOrEmpty(firstObjective))
            hud.AddObjective(firstObjectiveId, firstObjective, GameHUD.PriorityStory, announce: false);
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        // The rooms wake up (their Start) and head tracking starts, so the player is placed by their real head.
        yield return new WaitForSeconds(0.5f);
        var point = landingPoint != null ? landingPoint.position : Vector3.zero;
        var forward = landingPoint != null ? landingPoint.forward : Vector3.forward;
        var skipper = FindAnyObjectByType<RoomSkipper>();
        AudioListener.volume = 0f; // the rooms before are solved out of hearing
        if (skipper != null)
            skipper.PrepareReplay(ref point, ref forward);
        RoomSkipper.ReplayRoom = 0;
        var cc = xrOrigin != null ? xrOrigin.GetComponent<CharacterController>() : null;
        if (cc != null)
            cc.enabled = false;
        StandAt(point, forward);
        if (cc != null)
            cc.enabled = true;
        yield return new WaitForSeconds(1.5f); // the fallen stones settle, the one-shots die away
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            AudioListener.volume = t;
            if (fadeGroup != null)
                fadeGroup.alpha = 1f - t;
            yield return null;
        }
        AudioListener.volume = 1f;
        if (fadeGroup != null)
            fadeGroup.alpha = 0f;
        m_State = State.Done;
        DungeonEntered?.Invoke();
    }

    /// <summary>The slideshow and the forest are skipped: the player wakes up at the landing point in the dungeon.</summary>
    public void SkipIntro()
    {
        if (!InIntro)
            return;
        if (slideshow != null && slideshow.IsPlaying)
            slideshow.Abort();
        if (m_FirstMoments != null)
            StopCoroutine(m_FirstMoments);
        var hud = GameHUD.Instance;
        if (hud != null)
        {
            hud.ClearMessages();
            if (!string.IsNullOrEmpty(firstObjective))
                hud.AddObjective(firstObjectiveId, firstObjective, GameHUD.PriorityStory, announce: false);
        }
        StartCoroutine(SkipIntroRoutine());
    }

    IEnumerator SkipIntroRoutine()
    {
        bool frozen = m_State == State.Slideshow;
        m_State = State.Falling; // no walk counting
        if (fadeGroup != null)
            yield return Fade(fadeGroup.alpha, 1f, 0.3f);
        if (forestZone != null)
            forestZone.SetActive(false);
        if (dungeonZone != null)
            dungeonZone.SetActive(true);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        ApplyUndergroundLighting();
        ApplyDungeonLighting();
        ShowAfterLanding();
        var cc = xrOrigin != null ? xrOrigin.GetComponent<CharacterController>() : null;
        if (cc != null)
            cc.enabled = false;
        StandAtLanding();
        if (frozen)
            RestoreBehaviours(onlyGravity: false); // the slideshow held the player still
        if (cc != null)
            cc.enabled = true;
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        yield return null;
        if (fadeGroup != null)
            yield return Fade(1f, 0f, 0.8f);
        m_State = State.Done;
        DungeonEntered?.Invoke();
        if (!m_WandTaught)
            StartCoroutine(TeachWandInDungeon());
    }

    /// <summary>Moves the player behind a short fade to a floor point, looking along forward (skipping a room).
    /// whileDark runs while the screen is black.</summary>
    public IEnumerator MovePlayer(Vector3 point, Vector3 forward, System.Action whileDark)
    {
        if (!CanMovePlayer)
            yield break;
        m_State = State.Falling;
        if (fadeGroup != null)
            yield return Fade(fadeGroup.alpha, 1f, 0.3f);
        whileDark?.Invoke();
        var cc = xrOrigin.GetComponent<CharacterController>();
        if (cc != null)
            cc.enabled = false;
        StandAt(point, forward);
        if (cc != null)
            cc.enabled = true;
        yield return new WaitForSeconds(0.2f);
        if (fadeGroup != null)
            yield return Fade(1f, 0f, 0.6f);
        m_State = State.Done;
    }

    /// <summary>DEV ONLY (startInDungeon): straight into the dungeon, for testing rooms without the intro.</summary>
    IEnumerator DevStartInDungeon()
    {
        Debug.LogWarning("[IntroSequence] DEV: starting in the dungeon (startInDungeon is on).");
        m_State = State.Falling; // not wandering: no walk counting
        if (fadeGroup != null)
            fadeGroup.alpha = 1f;
        if (forestZone != null)
            forestZone.SetActive(false);
        if (dungeonZone != null)
            dungeonZone.SetActive(true);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        ApplyUndergroundLighting();
        ApplyDungeonLighting();
        ShowAfterLanding();
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        // Let head tracking start so the player is placed by their real head position.
        yield return new WaitForSeconds(0.5f);
        var cc = xrOrigin != null ? xrOrigin.GetComponent<CharacterController>() : null;
        if (cc != null)
            cc.enabled = false;
        StandAt(devStartPoint != null ? devStartPoint : landingPoint);
        if (cc != null)
            cc.enabled = true;
        if (fadeGroup != null)
            yield return Fade(1f, 0f, 1.5f);
        m_State = State.Done;
        if (devLearn != null)
            devLearn.Open();
        DungeonEntered?.Invoke();
    }

    // ---------------------------------------------------------------- fall audio

    void BuildFallAudio()
    {
        m_RumbleClip = FallSounds.Rumble(rumbleDuration);
        m_ImpactClip = FallSounds.Impact();
        for (int i = 0; i < 5; i++)
            m_GrabClips.Add(FallSounds.Grab(i));
        m_OneShot = CreateSource("FallSfx", null, false);
        m_Grab = CreateSource("FallGrab", null, false);
        m_Slide = CreateSource("FallSlide", FallSounds.SlideLoop(), true);
        m_Wind = CreateSource("FallWind", FallSounds.WindLoop(), true);
    }

    AudioSource CreateSource(string name, AudioClip clip, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f; // the player's own body
        src.clip = clip;
        src.loop = loop;
        return src;
    }

    void PlayOneShot(AudioClip clip, float volume)
    {
        if (m_OneShot != null && clip != null)
            m_OneShot.PlayOneShot(clip, volume);
    }

    static void StartLoop(AudioSource src, float volume)
    {
        if (src == null || src.clip == null)
            return;
        src.volume = volume;
        src.time = Random.Range(0f, src.clip.length);
        src.Play();
    }

    /// <summary>Scrape follows speed while sitting in the chute; rushing air follows speed always.</summary>
    void UpdateFallAudio(float speed, float seat, float dt)
    {
        // Now and then the player tries to grab the wall and fails.
        m_NextGrab -= dt;
        if (seat > 0.6f && speed > 2.5f && m_NextGrab <= 0f && m_Grab != null && m_GrabClips.Count > 0)
        {
            m_NextGrab = Random.Range(grabInterval.x, grabInterval.y);
            int clip = Random.Range(0, m_GrabClips.Count);
            if (clip == m_LastGrab)
                clip = (clip + 1) % m_GrabClips.Count;
            m_LastGrab = clip;
            m_Grab.pitch = Random.Range(0.9f, 1.12f);
            m_Grab.PlayOneShot(m_GrabClips[clip], grabVolume);
        }

        float k = Mathf.Clamp01(speed / maxSpeed);
        float smoothing = 1f - Mathf.Exp(-dt * 8f);
        if (m_Slide != null)
        {
            float target = slideVolume * seat * Mathf.Clamp01(0.45f + k * 1.2f);
            m_Slide.volume = Mathf.Lerp(m_Slide.volume, target, smoothing);
            m_Slide.pitch = Mathf.Lerp(0.75f, 1.25f, k);
        }
        if (m_Wind != null)
        {
            float target = windVolume * k * k * (seat > 0.5f ? 0.7f : 1f);
            m_Wind.volume = Mathf.Lerp(m_Wind.volume, target, smoothing);
            m_Wind.pitch = Mathf.Lerp(0.7f, 1.35f, k);
        }
    }

    void PlaceRig(Transform origin, Vector3 eye, float yaw, Vector3 headLocal)
    {
        var rotation = Quaternion.Euler(0f, yaw, 0f);
        origin.SetPositionAndRotation(eye - rotation * headLocal, rotation);
    }

    bool m_Held;

    void FreezePlayer()
    {
        m_DisabledBehaviours.Clear();
        foreach (var provider in xrOrigin.GetComponentsInChildren<LocomotionProvider>(true))
        {
            if (provider.enabled)
            {
                provider.enabled = false;
                m_DisabledBehaviours.Add(provider);
            }
        }
        m_CharacterController = xrOrigin.GetComponent<CharacterController>();
        if (m_CharacterController != null)
            m_CharacterController.enabled = false;
    }

    void RestoreBehaviours(bool onlyGravity)
    {
        for (int i = m_DisabledBehaviours.Count - 1; i >= 0; i--)
        {
            var behaviour = m_DisabledBehaviours[i];
            if (behaviour == null)
            {
                m_DisabledBehaviours.RemoveAt(i);
                continue;
            }
            if (onlyGravity && !(behaviour is GravityProvider))
                continue;
            behaviour.enabled = true;
            m_DisabledBehaviours.RemoveAt(i);
        }
    }

    void ApplyUndergroundLighting()
    {
        if (moonLight != null)
            moonLight.enabled = false;
        DarkForest.SetAmbient(undergroundAmbient);
        RenderSettings.fogColor = undergroundFog;
        RenderSettings.fogDensity = undergroundFogDensity;
        var c = xrOrigin != null ? xrOrigin.Camera : null;
        if (c != null)
            c.backgroundColor = undergroundFog;
    }

    void ApplyDungeonLighting()
    {
        // Thinner fog in the dungeon so the room is readable after waking up.
        RenderSettings.fogDensity = dungeonFogDensity;
    }

    Coroutine m_Chill;

    /// <summary>The view darkens for a moment and clears again (a spirit's touch in room 3); the player keeps control.
    /// Does nothing while the player is being moved (a fall, a fling).</summary>
    public void Chill(float peak, float seconds)
    {
        if (m_State != State.Done || fadeGroup == null)
            return;
        if (m_Chill != null)
            StopCoroutine(m_Chill);
        m_Chill = StartCoroutine(ChillRoutine(peak, Mathf.Max(0.1f, seconds)));
    }

    IEnumerator ChillRoutine(float peak, float seconds)
    {
        float from = fadeGroup.alpha;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (m_State != State.Done)
            {
                m_Chill = null;
                yield break;
            }
            float k = t / seconds;
            fadeGroup.alpha = k < 0.1f ? Mathf.Lerp(from, peak, k / 0.1f) : peak * Mathf.Pow(1f - (k - 0.1f) / 0.9f, 1.6f);
            yield return null;
        }
        if (m_State == State.Done)
            fadeGroup.alpha = 0f;
        m_Chill = null;
    }

    IEnumerator Fade(float from, float to, float duration)
    {
        if (fadeGroup == null)
            yield break;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            fadeGroup.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        fadeGroup.alpha = to;
    }
}
