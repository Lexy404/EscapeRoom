using System.Collections;
using UnityEngine;

/// <summary>
/// The conductor of Room 4 ("The Basilisk's Lair").
/// Stage 4c: the room is only "alive" while the player is inside it (so it can sit in the team's main scene without waking
/// up when Lumos is used in another room), the tail and the snake's gaze can petrify (all through PlayerPetrified), and the
/// view darkens gradually with whichever danger is bigger.
///   Entry  : dark room, a tail slides by now and then.
///   Lumos  : after the wand light has been on for a moment, the basilisk wakes up.
///   (Basilisk, FireBowl, GreenFlames and ShieldTarget handle their own parts.)
///   Win    : the basilisk turns to stone -> the gate opens and the Glacius book appears.
///   Death  : the player turns to stone -> screen goes grey -> the room starts over (finished puzzle steps stay done).
/// </summary>
public class SnakeRoomController : MonoBehaviour
{
    [Header("Parts")]
    public Basilisk basilisk;
    public FireBowl fireBowl;
    public GreenFlames flames;
    public ShieldTarget shield;
    public TailPass tailPass;
    public Transform startPoint;
    public Transform gate;
    public Transform book;
    [Tooltip("Stage 6b: the partner's SpellBook (the Glacius book on its lectern). When set, the book teaches the spell by itself (touch / point / walk up close); the old 'walk close = collected' is not used.")]
    public SpellBook spellBook;
    [Tooltip("Stage 6b: walking this close (metres) to the appearing book opens it, as the old book was collected by walking up to it.")]
    public float bookOpenDistance = 1.3f;
    [Tooltip("Material of the grey screen that covers the view when the player turns to stone.")]
    public Material overlayMaterial;

    [Header("Settings")]
    public bool teleportOnStart = true;
    public float wakeDelay = 2f;          // seconds of Lumos before the snake wakes
    public float tailEverySeconds = 25f;
    [Tooltip("Stage 4b: while the snake is awake the tail passes again every so often (random seconds, min and max).")]
    public Vector2 tailAwakeRange = new Vector2(18f, 28f);

    [Header("Stage 4c")]
    [Tooltip("The first teleport to the start point (when the scene starts) happens only in the test scene named SnakeRoom. In the team's main scene the room never moves the player at start.")]
    public bool teleportOnlyInTestScene = true;
    [Tooltip("After a petrify, nothing can petrify the player again for this many seconds (no chain of unavoidable fails).")]
    public float respawnGraceSeconds = 1.5f;
    [Tooltip("The room only reacts while the player is inside it, plus this margin (metres) around the walls.")]
    public float insideMargin = 0.6f;
    [Tooltip("Hebrew hint (once) that the puddle shows the snake safely. Empty = no hint.")]
    public string reflectionHint = "";            // stage 6b: no spoken hint about the puddle any more (empty = none)
    [Tooltip("How long the hint stays on screen (seconds).")]
    public float reflectionHintSeconds = 5f;

    [Header("Stage 8 - one snake")]
    [Tooltip("On = the tail passes soon after the head has gone back into its hole and leaves the room through the hole the head went into (the body follows the head), and never starts while the head is out. Off = the old, independent timing.")]
    public bool tailFollowsHead = true;

    [Header("Stage 6c - cinematic emergence")]
    [Tooltip("When the snake wakes up, the tail waits at least this many seconds before it may pass for the first time, so it never hides the head while the head slides out of the statue's mouth. After that the normal tail timing applies.")]
    public float tailDelayAfterWake = 10f;

    [Header("Stage 4d")]
    [Tooltip("Not used since 6f (see 'Tail While Shield Stands').")]
    public bool tailInEnding = true;
    [Tooltip("Stage 6f. Off (default) = once the shield stands on the pedestal, the tail does not pass any more (a tail that is passing at that moment is taken away), so it never blocks the way between the player and the pedestal while aiming. On = the old behaviour.")]
    public bool tailWhileShieldStands = false;

    [Header("Room air (only while the player is inside this room; the forest's settings come back on leaving)")]
    public bool darkAir = true;
    public Color fogColor = new Color(0.005f, 0.005f, 0.008f);
    public float fogDensity = 0.05f;
    public Color ambientColor = new Color(0.03f, 0.03f, 0.04f);
    [Tooltip("The room's inside, relative to this object (the builder's room is 16 x 7 x 16 m).")]
    public Vector3 roomHalfSize = new Vector3(8.2f, 4f, 8.2f);
    public float roomCenterHeight = 3.5f;

    public bool IsDead { get; private set; }

    /// <summary>Stage 6b: the book was read (the spell is learned) - the room is solved.</summary>
    public bool BookLearned => m_Won;
    /// <summary>Stage 6b: raised when the player has learned Glacius from the book.</summary>
    public event System.Action SpellLearned;
    /// <summary>Stage 6b: raised at the end of every reset (the argument: the player was teleported back to the start). Used by the tasks / messages.</summary>
    public event System.Action<bool> RoomReset;
    /// <summary>Stage 6c: raised when the snake wakes up (the head starts to come out of the statue).</summary>
    public event System.Action BasiliskWoke;
    /// <summary>Stage 6c: raised when the basilisk has turned to stone and the gate starts to rise.</summary>
    public event System.Action BasiliskStoned;

    /// <summary>Set by the snake every frame: how close the beams / the gaze are to petrifying the player (0..1). Used for the view darkening.</summary>
    public float BeamDanger { get; set; }

    /// <summary>Has the "look at the water" hint been shown in this play (it is shown only once)?</summary>
    public bool ReflectionHintShown { get; set; }

    int m_InsideFrame = -1;
    bool m_Inside;
    float m_NoKillUntil;
    float m_LastOverlay = -1f;

    /// <summary>
    /// Is the player inside the room (the walls plus a small margin)? While they are not, the snake, the tail, the spells
    /// and the wake-up timer all sleep, so the room does not disturb the other rooms of the game.
    /// </summary>
    public bool PlayerInside
    {
        get
        {
            if (m_InsideFrame == Time.frameCount)
                return m_Inside;
            m_InsideFrame = Time.frameCount;
            var cam = Camera.main;
            if (cam == null)
            {
                m_Inside = false;
                return false;
            }
            Vector3 p = transform.InverseTransformPoint(cam.transform.position) - Vector3.up * roomCenterHeight;
            m_Inside = Mathf.Abs(p.x) < roomHalfSize.x + insideMargin
                    && Mathf.Abs(p.y) < roomHalfSize.y + 1f
                    && Mathf.Abs(p.z) < roomHalfSize.z + insideMargin;
            return m_Inside;
        }
    }

    /// <summary>
    /// The tail may petrify while the puzzle is still on, also after the shield stands (stage 4d). Never once the snake has started
    /// to turn to stone, after the win, during a reset or right after one.
    /// </summary>
    public bool TailMayHurt
    {
        get
        {
            return !IsDead && !m_Won && Time.time >= m_NoKillUntil && PlayerInside
                && (basilisk == null || !basilisk.IsEnding);
        }
    }

    /// <summary>Is this point in the small safe area around the start point? (Used by the tail: it never hurts there.)</summary>
    public bool InSpawnSafeArea(Vector3 point)
    {
        if (startPoint == null || basilisk == null)
            return false;
        Vector3 flat = point - startPoint.position;
        flat.y = 0f;
        return flat.magnitude < basilisk.safeSpawnRadius;
    }

    /// <summary>The room that is currently in the scene (spells ask it whether the puzzle is open).</summary>
    public static SnakeRoomController Current { get; private set; }

    /// <summary>Spells on the puzzle only work after the snake woke up (so the room can't be solved in the dark), and only while the player is in the room.</summary>
    public bool PuzzleOpen => basilisk != null && basilisk.IsAwake && !IsDead && !m_Won && PlayerInside;

    float m_LumosTimer, m_TailTimer, m_NextTail = 2.5f, m_Alpha;
    bool m_WasHeadOut;
    bool m_Won, m_WasAwake, m_HeadSeenThisWake;
    Vector3 m_GateClosed;
    Transform m_Overlay;
    Material m_OverlayMaterial;
    Coroutine m_GateRoutine;

    bool m_AirApplied, m_SavedFog;
    Color m_SavedFogColor, m_SavedAmbient;
    float m_SavedFogDensity;
    FogMode m_SavedFogMode;
    UnityEngine.Rendering.AmbientMode m_SavedAmbientMode;
    UnityEngine.Rendering.SphericalHarmonicsL2 m_SavedProbe;

    void OnEnable()
    {
        Current = this;
        if (spellBook != null)
            spellBook.Learned += OnBookLearned;
        // If the room was switched off in the middle of a petrify or while the gate was opening (e.g. by the main scene),
        // the coroutine stopped with it: put the room back in order instead of staying stuck.
        if (IsDead)
        {
            IsDead = false;
            SetStoneAmount(0f);
        }
        if (basilisk != null && basilisk.IsStone && gate != null && !m_Won)
        {
            gate.position = m_GateClosed + Vector3.up * 3.2f;
            if (book != null)
                book.gameObject.SetActive(true);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Current = null; }

    void OnDisable()
    {
        if (spellBook != null)
            spellBook.Learned -= OnBookLearned;
        if (Current == this)
            Current = null;
        RestoreAir();
    }

    void Awake()
    {
        if (gate != null)
            m_GateClosed = gate.position;
    }

    void Start()
    {
        m_GateClosed = gate.position;
        bool teleport = teleportOnStart && (!teleportOnlyInTestScene || SnakeRoomUtil.IsTestScene) && !SnakeRoomLobby.StartsInLobby;      // stage 15: the player starts in the lobby
        ResetRoom(teleport, false);
    }

    void Update()
    {
        if (IsDead || m_Won)
            return;

        // The view darkens with the bigger of the two dangers (the snake's beams / gaze, or the tail).
        float danger = Mathf.Max(BeamDanger, tailPass != null ? tailPass.Danger : 0f);
        if (!Mathf.Approximately(danger, m_LastOverlay))
        {
            m_LastOverlay = danger;
            SetStoneAmount(danger);
        }

        if (!PlayerInside)
        {
            m_LumosTimer = 0f;           // the room sleeps while the player is somewhere else
            return;
        }

        if (!basilisk.IsAwake)
        {
            m_LumosTimer = SnakeRoomUtil.LumosOn() ? m_LumosTimer + Time.deltaTime : 0f;
            if (m_LumosTimer >= wakeDelay)
                basilisk.Wake();
        }

        // Stage 6c: the first tail pass after the snake wakes up is delayed, so the player sees the head come out of the statue clearly.
        bool awakeNow = basilisk.IsAwake;
        if (awakeNow && !m_WasAwake)
        {
            m_TailTimer = 0f;
            m_NextTail = Mathf.Max(0f, tailDelayAfterWake);
            m_HeadSeenThisWake = false;
            // Stage 6d: a tail pass that started BEFORE the wake-up (the player was slow with Lumos) must not cross the statue while the head comes out
            if (tailPass != null && tailPass.IsPlaying)
                tailPass.Withdraw();         // stage 7: it slides quickly into the nearest hole (before: it vanished on the spot)
            BasiliskWoke?.Invoke();
        }
        m_WasAwake = awakeNow;

        // The tail slides through the room now and then, also while the snake is awake (it is an obstacle, stage 4b).
        // Not in the ending (the shield stands) and never through the player: it stops by itself if someone is in the way.
        // Stage 6d: the delay is measured from the WAKE-UP (and from the head being out), not from entering the room:
        //  - while Lumos is on and the snake is about to wake, no new tail pass starts (it would be passing exactly when the head appears);
        //  - after the wake-up the clock only starts once the head is out of the statue, then tailDelayAfterWake seconds must pass.
        bool holdTail = false;
        if (!basilisk.IsAwake && m_LumosTimer > 0.01f)
            holdTail = true;
        if (basilisk.IsAwake && !m_HeadSeenThisWake)
        {
            if (basilisk.HeadOut) { m_HeadSeenThisWake = true; m_TailTimer = 0f; }
            else holdTail = true;
        }
        if (basilisk.IsAwake && basilisk.FirstShowHold)
            holdTail = true;                 // stage 12: no tail in front of the first appearance
        if (holdTail)
            m_TailTimer = 0f;
        // Stage 8: the tail and the head belong to one body. When the head has just gone back into its hole, the tail comes soon after (the body is
        // drawn after the head); while the head is out, no new tail pass starts.
        bool headOutNow = basilisk.IsAwake && basilisk.HeadOut;
        bool coupled = tailFollowsHead && basilisk.IsAwake;
        if (coupled && m_WasHeadOut && !headOutNow && m_TailTimer >= m_NextTail * 0.4f)
            m_NextTail = m_TailTimer + Random.Range(0.8f, 1.6f);
        m_WasHeadOut = headOutNow;
        // Stage 6f: the tail must not cross between the player and the pedestal while the shield is being aimed.
        bool shieldStands = shield != null && shield.IsPlaced;
        if (shieldStands && !tailWhileShieldStands && tailPass != null && tailPass.IsPlaying)
            tailPass.Withdraw();             // stage 7: same here
        if (!holdTail && !basilisk.IsEnding && (!shieldStands || tailWhileShieldStands))
        {
            m_TailTimer += Time.deltaTime;
            if (m_TailTimer >= m_NextTail && !(coupled && headOutNow))
            {
                m_TailTimer = 0f;
                float next = basilisk.IsAwake
                    ? Random.Range(Mathf.Min(tailAwakeRange.x, tailAwakeRange.y), Mathf.Max(tailAwakeRange.x, tailAwakeRange.y))
                    : tailEverySeconds;
                bool started = coupled ? tailPass.PlayTowards(basilisk.CurrentHolePoint, true) : tailPass.Play();
                m_NextTail = started ? next : 3f;
            }
        }

        // The book: walking up close opens it (stage 6b: the partner's SpellBook then plays its opening and teaches the spell).
        if (book.gameObject.activeSelf && Camera.main != null)
        {
            if (spellBook != null)
            {
                if (!spellBook.IsOpen && Vector3.Distance(Camera.main.transform.position, book.position) < bookOpenDistance)
                    spellBook.Open();
            }
            else if (Vector3.Distance(Camera.main.transform.position, book.position) < 1.6f)
                CollectBook();
        }
    }

    // ---------------------------------------------------------------- room air (fog + ambient), local to this room

    public float airFadeDistance = 4.5f;     // stage 17: the light of the outside fades into the room's darkness over the last metres before the doorway
    float m_AirBlend;

    void LateUpdate()
    {
        var cam = Camera.main;
        float target = 0f;
        if (darkAir && cam != null)
        {
            Vector3 p = transform.InverseTransformPoint(cam.transform.position) - Vector3.up * roomCenterHeight;
            // distance from the player to the room's box (0 inside)
            float dx = Mathf.Max(0f, Mathf.Abs(p.x) - roomHalfSize.x);
            float dy = Mathf.Max(0f, Mathf.Abs(p.y) - roomHalfSize.y);
            float dz = Mathf.Max(0f, Mathf.Abs(p.z) - roomHalfSize.z);
            float d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            target = Mathf.Clamp01(1f - d / airFadeDistance);
            target = target * target * (3f - 2f * target);               // smooth start and end
            if (SnakeRoomEntranceDoor.NearDoor)
                target = 1f;           // stage 13: the entrance door is opening: the room is dark from the first crack (not lit by the corridor)
        }
        m_AirBlend = Mathf.MoveTowards(m_AirBlend, target, Time.unscaledDeltaTime * 1.2f);
        if (m_AirBlend > 0.001f)
            ApplyAir(m_AirBlend);
        else
            RestoreAir();
    }

    void ApplyAir(float k)
    {
        if (!m_AirApplied)
        {
            // remember the forest's settings, to give them back when the player leaves
            m_SavedFog = RenderSettings.fog;
            m_SavedFogMode = RenderSettings.fogMode;
            m_SavedFogColor = RenderSettings.fogColor;
            m_SavedFogDensity = RenderSettings.fogDensity;
            m_SavedAmbientMode = RenderSettings.ambientMode;
            m_SavedAmbient = RenderSettings.ambientLight;
            m_SavedProbe = RenderSettings.ambientProbe;
            m_AirApplied = true;
        }
        // the outside values (what it was before we touched it)
        Color outAmbient = m_SavedAmbient;
        if (m_SavedAmbientMode != UnityEngine.Rendering.AmbientMode.Flat)
        {
            var dirs = new Vector3[] { Vector3.up };
            var cols = new Color[1];
            m_SavedProbe.Evaluate(dirs, cols);
            outAmbient = cols[0];
        }
        float outDensity = m_SavedFog ? m_SavedFogDensity : 0f;
        Color outFog = m_SavedFog ? m_SavedFogColor : fogColor;
        Color amb = Color.Lerp(outAmbient, ambientColor, k);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = Color.Lerp(outFog, fogColor, k);
        RenderSettings.fogDensity = Mathf.Lerp(outDensity, fogDensity, k);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = amb;
        var probe = new UnityEngine.Rendering.SphericalHarmonicsL2();
        probe.AddAmbientLight(amb);
        RenderSettings.ambientProbe = probe;
    }

    void RestoreAir()
    {
        if (!m_AirApplied)
            return;
        m_AirApplied = false;
        RenderSettings.fog = m_SavedFog;
        RenderSettings.fogMode = m_SavedFogMode;
        RenderSettings.fogColor = m_SavedFogColor;
        RenderSettings.fogDensity = m_SavedFogDensity;
        RenderSettings.ambientMode = m_SavedAmbientMode;
        RenderSettings.ambientLight = m_SavedAmbient;
        RenderSettings.ambientProbe = m_SavedProbe;
    }

    // ---------------------------------------------------------------- stage 17: entering from the main scene

    /// <summary>
    /// For the main scene (EscapeRoom_Main): brings the player to the start of the room (the lobby), with the wand light off.
    /// Call it from the transition into Room 4, or use EnterRoomWithFade(). Makes sure that Aguamenti and Glacius exist on the wand, and that
    /// Incendio and Aguamenti are known (as the room needs them). Leviosa is never unlocked here: Room 1 does that.
    /// </summary>
    public void EnterRoom()
    {
        SnakeRoomIntegration.InstallSpells();
        var wand = Wand.Instance;
        if (wand != null)
        {
            wand.UnlockSpell("incendio", false, false);
            wand.UnlockSpell("aguamenti", false, false);
            var lumos = wand.FindSpell<LumosSpell>();
            if (lumos != null && lumos.IsLit)
                lumos.SetLit(false, false);
        }
        var lobby = GetComponentInChildren<SnakeRoomLobby>(true);
        if (lobby != null && lobby.spawn != null)
        {
            ResetRoom(false, false);
            SnakeRoomLobby.PlaceAt(lobby.spawn);
        }
        else
        {
            ResetRoom(true, false);
        }
        m_LastOverlay = -1f;
    }

    /// <summary>Like EnterRoom(), with a short fade to dark and back (the same dark view the room uses for the stone gaze).</summary>
    public void EnterRoomWithFade()
    {
        StartCoroutine(EnterRoutine());
    }

    IEnumerator EnterRoutine()
    {
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            SetStoneAmount(t / 0.6f);
            yield return null;
        }
        SetStoneAmount(1f);
        EnterRoom();
        yield return new WaitForSeconds(0.25f);
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            SetStoneAmount(1f - t / 0.8f);
            yield return null;
        }
        SetStoneAmount(0f);
        m_LastOverlay = -1f;
    }

    // ---------------------------------------------------------------- called by the other parts

    /// <summary>0 = normal view, 1 = completely grey. Used while the beam is on the player.</summary>
    public void SetStoneAmount(float amount)
    {
        m_Alpha = Mathf.Clamp01(amount);
        EnsureOverlay();
        if (m_Overlay == null)
            return;
        m_Overlay.gameObject.SetActive(m_Alpha > 0.01f);
        // Dark stone-grey, never fully opaque: a bright grey wall in front of the eyes is blinding in the headset.
        m_OverlayMaterial.color = new Color(0.1f, 0.1f, 0.11f, m_Alpha * 0.9f);
    }

    /// <summary>The player stood in the beam too long (or was held by the tail). "cause" is only written to the Console, to help find out what petrified them.</summary>
    public void PlayerPetrified(string cause = null)
    {
        if (IsDead || m_Won || Time.time < m_NoKillUntil)
            return;
        if (basilisk != null && basilisk.IsEnding)
            return;                              // stage 4d: from the moment the snake turns to stone the player is safe
        Debug.Log("[SnakeRoom] Player petrified by " + (string.IsNullOrEmpty(cause) ? "(unknown)" : cause));
        StartCoroutine(DeathRoutine());
    }

    /// <summary>Stage 4d: the final petrification started. The tail stops being dangerous at once and the warning goes away.</summary>
    public void OnPetrifyStarted()
    {
        BeamDanger = 0f;
        if (tailPass != null)
            tailPass.ClearDanger();
        SetStoneAmount(0f);
        m_LastOverlay = -1f;
    }

    /// <summary>The basilisk turned to stone: the room is solved.</summary>
    public void OnBasiliskStone()
    {
        m_GateRoutine = StartCoroutine(OpenGate());
        BasiliskStoned?.Invoke();
        book.gameObject.SetActive(true);
        shield.HideMessage();             // the aiming instruction goes away now that the snake is stone
    }

    // ---------------------------------------------------------------- routines

    IEnumerator DeathRoutine()
    {
        IsDead = true;
        // About 0.9 seconds in all: darken 0.25 s, hold 0.25 s (the reset happens here, unseen), clear 0.4 s.
        float from = m_Alpha;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            SetStoneAmount(Mathf.Lerp(from, 1f, t / 0.25f));
            yield return null;
        }
        SetStoneAmount(1f);
        yield return new WaitForSeconds(0.25f);
        ResetRoom(true, true);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            SetStoneAmount(1f - t / 0.4f);
            yield return null;
        }
        SetStoneAmount(0f);
        m_LastOverlay = -1f;
        IsDead = false;
    }

    IEnumerator OpenGate()
    {
        Vector3 from = gate.position;
        Vector3 to = m_GateClosed + Vector3.up * 3.2f;
        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            gate.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / 3f));
            yield return null;
        }
        gate.position = to;
    }

    /// <summary>Stage 6b: the SpellBook finished its opening and called Wand.UnlockSpell("glacius") itself.</summary>
    void OnBookLearned()
    {
        if (m_Won)
            return;
        m_Won = true;
        Debug.Log("[SnakeRoom] Glacius book read - room solved.");
        SpellLearned?.Invoke();
    }

    void CollectBook()
    {
        m_Won = true;
        book.gameObject.SetActive(false);
        if (Wand.Instance != null)
            Wand.Instance.UnlockSpell("glacius");     // does nothing until the team adds a spell with this id
        Debug.Log("[SnakeRoom] Book collected - room solved.");
        SpellLearned?.Invoke();
    }

    // ---------------------------------------------------------------- reset

    /// <summary>
    /// Back to the start. keepProgress (after the player was petrified): puzzle steps that are done for good stay done
    /// (the green flames stay out, a shield that already stands on the pedestal stays there). Temporary things start
    /// over: the fire goes out, Lumos goes out, the snake falls asleep again (Lumos wakes it, as at the start).
    /// The order of the puzzle is still enforced by the parts themselves: Aguamenti needs the fire lit in this attempt,
    /// Leviosa needs the green flames out.
    /// </summary>
    void ResetRoom(bool teleport, bool keepProgress)
    {
        if (m_GateRoutine != null)
            StopCoroutine(m_GateRoutine);
        m_Won = false;
        m_WasAwake = false;
        BeamDanger = 0f;
        m_LastOverlay = -1f;
        m_NoKillUntil = keepProgress ? Time.time + Mathf.Max(0f, respawnGraceSeconds) : 0f;
        m_LumosTimer = 0f;
        m_TailTimer = 0f;
        m_NextTail = 2.5f;
        m_WasHeadOut = false;
        gate.position = m_GateClosed;
        book.gameObject.SetActive(false);
        tailPass.Stop();
        fireBowl.ResetState();
        if (!(keepProgress && flames.Extinguished))
            flames.ResetState();
        if (!(keepProgress && shield.IsPlaced))
            shield.ResetState();       // also stops a shield that was still flying: it goes home and can be sent again
        basilisk.ResetState();
        // Back to the very start: the wand light goes out too, so the snake sleeps until Lumos is cast again.
        // (Not at the very start of the main scene, when the player is somewhere else: then Lumos is none of our business.)
        var lumos = Wand.Instance != null ? Wand.Instance.FindSpell<LumosSpell>() : null;
        if (lumos != null && (teleport || PlayerInside))
            lumos.SetLit(false, false);
        if (teleport)
            TeleportToStart();
        RoomReset?.Invoke(teleport);
    }

    void TeleportToStart()
    {
        var cam = Camera.main;
        if (cam == null || startPoint == null)
            return;
        Transform root = cam.transform.root;
        var controller = root.GetComponentInChildren<CharacterController>();
        bool wasOn = controller != null && controller.enabled;
        if (wasOn)
            controller.enabled = false;           // a CharacterController must be off while we move the player

        float turn = startPoint.eulerAngles.y - cam.transform.eulerAngles.y;
        root.RotateAround(cam.transform.position, Vector3.up, turn);
        Vector3 shift = startPoint.position - cam.transform.position;
        shift.y = 0f;
        root.position += shift;
        root.position = new Vector3(root.position.x, startPoint.position.y, root.position.z);

        if (wasOn)
            controller.enabled = true;
    }

    // A grey square right in front of the camera.
    void EnsureOverlay()
    {
        if (m_Overlay != null || Camera.main == null || overlayMaterial == null)
            return;
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(quad.GetComponent<Collider>());
        quad.name = "StoneOverlay";
        m_Overlay = quad.transform;
        m_Overlay.SetParent(Camera.main.transform, false);
        m_Overlay.localPosition = new Vector3(0f, 0f, 0.3f);
        m_Overlay.localScale = new Vector3(2f, 2f, 1f);
        m_OverlayMaterial = new Material(overlayMaterial);
        m_OverlayMaterial.renderQueue = 4000;      // drawn last, on top of everything
        var renderer = quad.GetComponent<Renderer>();
        renderer.material = m_OverlayMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quad.SetActive(false);
    }
}
