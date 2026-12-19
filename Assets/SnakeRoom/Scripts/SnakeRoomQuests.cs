using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The room's tasks and story lines, shown with the team's own HUD (GameHUD).
///
/// STAGE 6e - THE TASK LIST NOW WORKS EXACTLY LIKE THE PARTNER'S ROOM (it uses GameHUD's own functions, nothing is faked):
///   * a new task appears BIG in the middle of the view (GameHUD.AddObjective with announce = true), stays a moment, then flies into the list;
///   * when the player does it, GameHUD.CompleteObjective is called: the task turns GREEN and is STRUCK THROUGH, and after a few seconds
///     it disappears and the tasks below it move up;
///   * only the task you are working on is in the list, so the player always knows what to do now.
/// A task only appears AFTER the story line (the message box at the bottom) that belongs to it has finished, so the two never overlap
/// (before, the big "light the room" text covered the "it's dark in here" message).
/// GameHUD.cs is NOT changed. (6d painted colours onto the HUD's text by hand; that is gone, the HUD does it itself now.)
///
/// THE 7 STEPS (one at a time):
///   1 Lumos .... light the room                 done when Lumos is on
///   2 Fire ..... light the fire bowl            done when the bowl was lit (the snake is distracted)
///   3 Flames ... put out the flames round the shield (Aguamenti)
///   4 Shield ... move the shield to the pedestal (Leviosa)
///   5 Aim ...... Leviosa again, look at the snake's eyes (you are protected while you aim)
///   6 Book ..... read the spell book next to the exit gate
///   7 Exit ..... leave through the open gate
/// After the player is petrified the room starts over: the task that was on screen is turned into step 1 again (no false "green" mark).
///
/// MESSAGES (Hebrew story lines) are the same lines as in 6d: a queue, one at a time, never over each other, each one checked again
/// at the moment it would be shown ("is it still true in the game?").
/// </summary>
[DefaultExecutionOrder(1000)]
public class SnakeRoomQuests : MonoBehaviour
{
    public SnakeRoomController room;
    public Basilisk basilisk;
    public FireBowl fireBowl;

    [Header("Story lines (Hebrew) - unchanged from 6d")]
    public string msgEnter = "חשוך פה... טוב שלמדנו לחש שיפתור את הבעיה!";
    public string msgSnake = "בסיליסק?! חייבים להסיח את דעתו! אולי נוכל להדליק את קערת האש...";
    public string msgFire = "זה עבד! כדאי למהר לפני שהאש תכבה.";
    public string msgGreen = "המגן מוקף בלהבות!";
    public string msgLevi = "כנראה שצריך להעביר את המגן אל המעמד!";
    public string msgStone = "הצלחנו! נראה שספר לחשים הופיע ליד שער היציאה.";
    public string msgLearned = "למדתם לחש חדש: גלאסיוס!";
    public string msgExit = "השער נפתח. צאו דרך השער הפתוח.";

    [Header("The tasks (what the player is told to do)")]
    public string stepLumos = "האירו את החדר";
    public string stepFire = "הדליקו את קערת האש כדי להסיח את דעתו של הבסיליסק";
    public string stepFlames = "כבו את הלהבות סביב המגן";
    public string stepShield = "העבירו את המגן אל המעמד";
    public string stepAim = "מצאו דרך להביס את הבסיליסק על ידי כיוון המגן בעזרת לחש שלמדנו";
    public string stepBook = "גשו אל ספר הלחשים ליד שער היציאה וקראו בו";
    public string stepExit = "צאו מחדר הסודות דרך השער הפתוח";

    [Header("Stage 13 - hints (the task no longer names the spell)")]
    [Tooltip("On = the texts above are forced to the stage-13 wording when the game starts (a scene may still hold the old, spell-naming texts).")]
    public bool hardTexts = true;
    /// <summary>One shared time (seconds) after which every "which spell?" hint of the room appears.</summary>
    public const float HintSeconds = 30f;
    [Tooltip("If the player has not done the task after this many seconds, the hint for it is shown once at the bottom.")]
    public float hintAfterSeconds = HintSeconds;
    public string hintLumos = "אולי אנסה להשתמש בלחש הלומוס";
    public string hintFire = "אולי אנסה להשתמש בלחש האינסנדיו";
    public string hintFlames = "אולי אשתמש בלחש האגואמנטי";
    public string hintShield = "אנסה להשתמש בלחש הלביוסה כדי להרים את המגן אל המעמד";
    public string hintAim = "אולי אשתמש בלחש הלביוסה כדי לכוון את המגן";
    [Tooltip("Shown a second time, this many seconds after the first aim hint, if the snake is still not stone.")]
    public string hintAim2 = "כוונו את המגן לעיני הבסיליסק";
    public float aim2AfterSeconds = HintSeconds;

    [Header("Timing")]
    [Tooltip("How long a story line stays (seconds). It disappears by itself.")]
    public float messageSeconds = 6f;
    [Tooltip("The first snake line comes this long after the snake woke up (the head is out by then).")]
    public float snakeMessageDelay = 2.2f;
    [Tooltip("The green-flames line comes this long after the fire was lit (it waits behind 'it worked').")]
    public float greenHintDelay = 2.0f;
    [Tooltip("The Leviosa line comes this long after the green flames were put out.")]
    public float leviHintDelay = 1.5f;
    [Tooltip("A new task appears this long after the story line before it has gone away.")]
    public float pauseAfterMessage = 0.7f;
    [Tooltip("A new task appears this long after the previous task was ticked off (so the two animations do not overlap).")]
    public float pauseAfterTick = 1.4f;
    [Tooltip("Show every new task big in the middle first (like the partner's HUD). Off = it just joins the list.")]
    public bool announceTasks = true;
    [Tooltip("Stage 6g: while a new task is flying in (big, in the middle of the view) no line is shown at the bottom. About how long that takes (seconds).")]
    public float announceBlockSeconds = 4.2f;

    // ---- Old fields of 6b-6d. NOT USED any more (the tasks above replace them). They stay only so that the older Unity menu tools
    // (SnakeRoom > Upgrade Room 6b / 6c / 6d), which still write to them, keep compiling. Safe to ignore.
    [Header("Not used since 6e (kept so the older menu tools still compile)")]
    [HideInInspector] public string taskLumos = "";
    [HideInInspector] public string taskDistract = "";
    [HideInInspector] public string taskDefeat = "";
    [HideInInspector] public string taskLearn = "";
    [HideInInspector] public string taskExit = "";
    [HideInInspector] public string activeColor = "";
    [HideInInspector] public string waitingColor = "";
    [HideInInspector] public string doneColor = "";

    const int Count = 7;
    enum State { Hidden, Shown, Done }

    readonly State[] m_State = new State[Count];
    readonly string[] m_HudId = new string[Count];
    readonly bool[] m_Announced = new bool[Count];
    readonly float[] m_ShownAt = new float[Count];
    readonly bool[] m_Hinted = new bool[Count];
    float m_Hint2At = -1f;
    bool m_Hinted2;
    int m_Gen;
    float m_QuietUntil, m_NextShowAt, m_AnnounceUntil;
    bool m_WasShowingMessage;

    // per play (kept over resets)
    bool m_SaidEnter, m_SaidSnake, m_SaidFire, m_SaidStone, m_SaidLearned, m_SaidExit;
    // per attempt (cleared by a reset, so the hint can come again when the situation comes again)
    bool m_SaidGreen, m_SaidLevi, m_BowlSeen, m_LumosSeen;
    float m_LitAt = -1f, m_OutAt = -1f, m_AwakeSince = -1f;
    bool m_Hooked;

    struct Line
    {
        public string text;
        public System.Func<bool> valid;       // null = always valid
    }
    readonly Queue<Line> m_Pending = new Queue<Line>();

    /// <summary>The step the player is working on now (0-6), or -1 when no task is on screen.</summary>
    public int CurrentStep
    {
        get
        {
            for (int i = 0; i < Count; i++)
                if (m_State[i] == State.Shown)
                    return i;
            return -1;
        }
    }

    /// <summary>Where the current task wants the player to look / go (used by the direction arrow). Null = nothing to point at.</summary>
    public Transform GuideTarget
    {
        get
        {
            if (room == null)
                return null;
            switch (CurrentStep)
            {
                case 1: return fireBowl != null ? fireBowl.transform : null;
                case 2: return room.flames != null ? room.flames.transform : null;
                case 3:
                    if (room.shield == null) return null;
                    return room.shield.IsCarried && room.shield.placePoint != null ? room.shield.placePoint : room.shield.transform;   // 7: while it hangs on the wand the arrow points to the pedestal
                case 4: return room.shield != null ? room.shield.transform : null;     // (never the snake: looking at it is the dangerous part)
                case 5: return room.book;
                case 6: return room.gate;
                default: return null;
            }
        }
    }

    // Stage 10: the scene may still hold the old first line (a saved value wins over the default above), so it is replaced here.
    void Awake()
    {
        if (!string.IsNullOrEmpty(msgEnter) && msgEnter.Contains("מזל שלמדנו את לחש הלומוס"))
            msgEnter = "חשוך פה... טוב שלמדנו לחש שיפתור את הבעיה!";
        ForceTexts();
    }

    // Stage 15: the later stages (7, 9) write their own texts into this component when the game starts, so the wording is set again every frame.
    void ForceTexts()
    {
        if (!hardTexts)
            return;
        hintAfterSeconds = HintSeconds;       // a scene may hold an old value (60)
        aim2AfterSeconds = HintSeconds;
        stepLumos = "האירו את החדר";
        stepFlames = "כבו את הלהבות סביב המגן";
        stepShield = "העבירו את המגן אל המעמד";
        stepAim = "מצאו דרך להביס את הבסיליסק על ידי כיוון המגן בעזרת לחש שלמדנו";
        msgGreen = "המגן מוקף בלהבות!";
        msgLevi = "כנראה שצריך להעביר את המגן אל המעמד!";
    }

    string HintOf(int i)
    {
        switch (i)
        {
            case 0: return hintLumos;
            case 1: return hintFire;
            case 2: return hintFlames;
            case 3: return hintShield;
            case 4: return hintAim;
            default: return null;
        }
    }

    void OnEnable() { Hook(); }

    void OnDisable()
    {
        if (room != null && m_Hooked)
        {
            room.RoomReset -= OnReset;
            room.SpellLearned -= OnLearned;
        }
        m_Hooked = false;
    }

    void Hook()
    {
        if (m_Hooked || room == null)
            return;
        room.RoomReset += OnReset;
        room.SpellLearned += OnLearned;
        m_Hooked = true;
    }

    string TextOf(int i)
    {
        switch (i)
        {
            case 0: return stepLumos;
            case 1: return stepFire;
            case 2: return stepFlames;
            case 3: return stepShield;
            case 4: return stepAim;
            case 5: return stepBook;
            default: return stepExit;
        }
    }

    // ---------------------------------------------------------------- reset (the player was petrified, the room starts over)

    void OnReset(bool teleported)
    {
        var hud = GameHUD.Instance;
        // The task that is on screen belongs to the attempt that just ended. It is turned into the first step again (no false green tick).
        string reuse = null;
        for (int i = 0; i < Count; i++)
        {
            if (m_State[i] == State.Shown && hud != null && !string.IsNullOrEmpty(m_HudId[i]) && hud.HasObjective(m_HudId[i]))
            {
                if (reuse == null)
                    reuse = m_HudId[i];
                else
                    hud.CompleteObjective(m_HudId[i]);       // (there is never a second one; this only keeps the list clean if it happens)
            }
            m_State[i] = State.Hidden;
            m_HudId[i] = null;
        }
        if (reuse != null)
        {
            hud.SetObjectiveText(reuse, stepLumos);
            m_HudId[0] = reuse;
            m_State[0] = State.Shown;
            m_Announced[0] = true;
            m_ShownAt[0] = Time.time;
        }
        for (int k = 0; k < Count; k++)
            m_Hinted[k] = false;
        m_Hinted2 = false;
        m_Hint2At = -1f;

        // stage 10: after a petrify the fire task and the shield task are shown big in the middle again, in order (fire first)
        m_Announced[1] = false;
        m_Announced[3] = false;
        m_AwakeSince = -1f;
        m_Pending.Clear();           // lines that were waiting belong to the attempt that ended
        m_SaidGreen = false;
        m_SaidLevi = false;
        m_BowlSeen = false;
        m_LumosSeen = false;
        m_LitAt = -1f;
        m_OutAt = -1f;
    }

    // ---------------------------------------------------------------- every frame

    void Update()
    {
        ForceTexts();
        var hud = GameHUD.Instance;
        if (room == null || basilisk == null || hud == null)
        {
            FlushMessages();
            return;
        }
        if (fireBowl == null)
            fireBowl = room.fireBowl;
        Hook();

        bool inside = room.PlayerInside;
        bool dead = room.IsDead;
        bool awake = basilisk.IsAwake;
        bool stone = basilisk.IsStone;
        bool ending = basilisk.IsEnding;
        var flames = room.flames;
        var shield = room.shield;

        // when a message has just gone away, wait a moment before the next task appears
        bool showing = hud.IsShowingMessage;
        if (m_WasShowingMessage && !showing)
            m_QuietUntil = Time.time + pauseAfterMessage;
        m_WasShowingMessage = showing;

        // ---- story lines (they follow the REAL state of the game)
        if (inside && !m_SaidEnter)
        {
            m_SaidEnter = true;
            Say(msgEnter);
        }
        if (inside && !dead)
        {
            if (SnakeRoomUtil.LumosOn())
                m_LumosSeen = true;
            if (awake && !stone)
            {
                if (m_AwakeSince < 0f)
                    m_AwakeSince = Time.time;
                if (!m_SaidSnake && Time.time - m_AwakeSince >= snakeMessageDelay && basilisk.HeadOut && !basilisk.FirstShowHold)     // stage 12: not during the first, calm appearance
                {
                    m_SaidSnake = true;
                    Say(msgSnake);
                }
            }
            else if (!awake)
            {
                m_AwakeSince = -1f;
            }
            if (fireBowl != null && fireBowl.IsLit && awake)
            {
                m_BowlSeen = true;
                if (!m_SaidFire)
                {
                    m_SaidFire = true;
                    Say(msgFire);
                }
            }
            if (fireBowl != null && fireBowl.IsLit && awake && !ending)
            {
                if (m_LitAt < 0f) m_LitAt = Time.time;
                if (!m_SaidGreen && flames != null && !flames.Extinguished && Time.time - m_LitAt >= greenHintDelay)
                {
                    m_SaidGreen = true;
                    Say(msgGreen, () => flames != null && !flames.Extinguished && basilisk.IsAwake && !basilisk.IsEnding && !room.IsDead);
                }
            }
            if (flames != null && flames.Extinguished && awake && !ending)
            {
                if (m_OutAt < 0f && m_BowlSeen) m_OutAt = Time.time;      // stage 10: only once the snake is distracted again in this attempt
                if (!m_SaidLevi && m_BowlSeen && m_OutAt >= 0f && shield != null && !shield.IsPlaced && Time.time - m_OutAt >= leviHintDelay)
                {
                    m_SaidLevi = true;
                    Say(msgLevi, () => flames != null && flames.Extinguished && shield != null && !shield.IsPlaced && basilisk.IsAwake && !basilisk.IsEnding && !room.IsDead);
                }
            }
        }
        // the snake turned to stone (a fact about the room, also checked when the player is not "inside")
        if (stone && !m_SaidStone)
        {
            m_SaidStone = true;
            Say(msgStone);
        }

        // ---- the tasks
        bool bowlDone = m_BowlSeen || stone;
        bool flamesOut = flames != null && flames.Extinguished;
        bool placed = shield != null && shield.IsPlaced;
        bool learned = room.BookLearned;
        bool open = inside && !dead;

        for (int i = 0; i < Count; i++)
        {
            if (m_State[i] == State.Done)
                continue;
            bool done, want;
            switch (i)
            {
                case 0:
                    done = m_LumosSeen && open;
                    want = open && m_SaidEnter && !learned;
                    break;
                case 1:
                    done = bowlDone;
                    want = open && awake && !ending && m_SaidSnake && basilisk.HeadOut;
                    break;
                case 2:
                    done = flamesOut && bowlDone;
                    want = open && bowlDone && awake && !ending && !flamesOut && m_SaidGreen;
                    break;
                case 3:
                    done = placed && flamesOut;
                    want = open && flamesOut && m_BowlSeen && awake && !ending && !placed && m_SaidLevi;
                    break;
                case 4:
                    done = stone;
                    want = open && placed && awake && !ending && (shield == null || shield.LandingHintDone);   // 6f: the short message at the bottom first, then this task in the middle
                    break;
                case 5:
                    done = learned;
                    want = stone && !dead && m_SaidStone;
                    break;
                default:
                    done = learned && !inside;
                    want = learned && inside && m_SaidExit;
                    break;
            }

            if (m_State[i] == State.Hidden)
            {
                if (done)
                {
                    m_State[i] = State.Done;                 // it was solved before it was ever shown: it simply never appears
                    continue;
                }
                if (want && CanShowNow(hud, i))
                    Show(hud, i);
            }
            else if (m_State[i] == State.Shown && done)
            {
                Complete(hud, i);
            }
            else if (m_State[i] == State.Shown && !m_Hinted[i] && open && !string.IsNullOrEmpty(HintOf(i))
                     && Time.time - m_ShownAt[i] >= hintAfterSeconds && m_Pending.Count == 0)
            {
                // stage 13: the player is stuck - the task itself never names the spell, so after a minute one soft hint at the bottom
                m_Hinted[i] = true;
                int step = i;
                Say(HintOf(i), () => m_State[step] == State.Shown && !room.IsDead);
                if (i == 4)
                {
                    m_Hint2At = Time.time + aim2AfterSeconds;
                    m_Hinted2 = false;
                }
            }
            else if (i == 4 && m_State[i] == State.Shown && m_Hinted[i] && !m_Hinted2 && m_Hint2At > 0f && Time.time >= m_Hint2At && open && m_Pending.Count == 0)
            {
                m_Hinted2 = true;
                Say(hintAim2, () => m_State[4] == State.Shown && !room.IsDead);
            }
        }

        FlushMessages();
    }

    bool CanShowNow(GameHUD hud, int i)
    {
        if (m_Pending.Count > 0 || hud.IsShowingMessage)
            return false;                                    // the story line comes first
        if (Time.time < m_QuietUntil || Time.time < m_NextShowAt || room.IsDead)
            return false;
        for (int j = 0; j < i; j++)
            if (m_State[j] == State.Shown)
                return false;                                // one task at a time
        return true;
    }

    void Show(GameHUD hud, int i)
    {
        string id = "sr6e_" + i + "_" + (m_Gen++);
        if (announceTasks && !m_Announced[i])
            m_AnnounceUntil = Time.time + announceBlockSeconds;        // 6g: no bottom line while this one is flying in
        hud.AddObjective(id, TextOf(i), GameHUD.PriorityRoom, announceTasks && !m_Announced[i]);
        m_Announced[i] = true;
        m_HudId[i] = id;
        m_State[i] = State.Shown;
        m_ShownAt[i] = Time.time;
        m_Hinted[i] = false;
    }

    void Complete(GameHUD hud, int i)
    {
        m_State[i] = State.Done;
        m_NextShowAt = Time.time + pauseAfterTick;
        if (!string.IsNullOrEmpty(m_HudId[i]) && hud.HasObjective(m_HudId[i]))
            hud.CompleteObjective(m_HudId[i]);               // green + struck through, then it leaves the list and the others move up
    }

    void OnLearned()
    {
        // The real unlock is Wand.UnlockSpell("glacius"), called by the SpellBook. If the team has not added a spell with that id yet,
        // nothing was unlocked: say so in the Console (the player still sees the line, so the room can be tested alone).
        var wand = Wand.Instance;
        bool exists = wand != null && wand.FindSpell("glacius") != null;
        if (!exists)
        {
            Debug.LogWarning("[SnakeRoom] There is no spell with the id \"glacius\" on the wand yet, so nothing was really unlocked. The team's wand needs a Spell child with the id \"glacius\" (see README).");
            Say(msgLearned);
        }
        m_SaidLearned = true;
        if (!m_SaidExit)
        {
            m_SaidExit = true;
            Say(msgExit);                 // points the player to the open gate
        }
    }

    // ---------------------------------------------------------------- messages

    void Say(string text, System.Func<bool> stillTrue = null) => m_Pending.Enqueue(new Line { text = text, valid = stillTrue });

    /// <summary>Shows queued lines one at a time, never while the player is in danger / petrifying / the screen is going grey.
    /// A line whose condition is no longer true when its turn comes is dropped silently (it would be wrong to say it now).</summary>
    void FlushMessages()
    {
        var hud = GameHUD.Instance;
        while (m_Pending.Count > 0 && m_Pending.Peek().valid != null && !m_Pending.Peek().valid())
            m_Pending.Dequeue();
        if (m_Pending.Count == 0)
            return;
        if (hud == null || room == null)
            return;
        if (room.IsDead || room.BeamDanger > 0.15f || hud.IsShowingMessage)
            return;
        if (Time.time < m_AnnounceUntil && !room.IsDead)
            return;                                          // 6g: a new task is flying in; the line waits (never both at once)
        SnakeRoomUtil.Say(m_Pending.Dequeue().text, messageSeconds);
    }
}
