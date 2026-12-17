using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The story of room 2 on the HUD, like <see cref="Room1Story"/>: thoughts at the key moments, tasks, and hints for a
/// player who has been stuck for a while. It only watches the room. What the symbols on the stones mean it never says:
/// the one hint about them is the bridge's own, after three wrong steps (<see cref="StoneBridge"/>).
/// </summary>
public class Room2Story : MonoBehaviour
{
    [Header("The room")]
    [SerializeField] private StoneBridge bridge;
    [SerializeField] private SpellBook book;
    [Tooltip("The same book, walled in behind moss.")]
    [SerializeField] private HiddenBook hidden;
    [SerializeField] private Burnable roots;
    [SerializeField] private SerpentDoor door;
    [Tooltip("The player is in the hall beyond the first z, and across the pit beyond the second (local).")]
    [SerializeField] private Vector2 hallAndFarZ = new Vector2(9.7f, 17.9f);
    [Tooltip("What is left of the laboratory (local): looked at from close by = seen.")]
    [SerializeField] private Vector3 laboratory;
    [SerializeField] private float laboratoryDistance = 2.6f;

    [Header("Tasks")]
    [SerializeField] private string crossTask = "מצאו דרך לעבור את התהום";
    [SerializeField] private string doorTask = "פנו את השורשים מהדלת";

    [Header("Thoughts")]
    [TextArea(2, 4)]
    [SerializeField] private string enter = "חצי מהאולם פשוט קרס... והתהום הזאת, לא רואים לה סוף.";
    [TextArea(2, 4)]
    [SerializeField] private string across = "עברתי! עכשיו הדלת... היא כולה מכוסה בשורשים.";
    [TextArea(2, 4)]
    [SerializeField] private string lab = "קדרה, שיקויים, גולגולות... אילו ניסויים וולדמורט ערך כאן?";
    [TextArea(2, 4)]
    [SerializeField] private string doorOpen = "הדרך פתוחה! אבל מה מחכה שם, בחושך?";

    [Header("Hints for a stuck player")]
    [TextArea(2, 4)]
    [SerializeField] private string useTheStones = "האבנים שנפלו מהתקרה... אולי אפשר לבנות מהן את הגשר מחדש? וינגרדיום לביוסה ירים אותן.";
    [TextArea(2, 4)]
    [SerializeField] private string lightTheHall = "אולי משהו מסתתר כאן. לומוס כבר גילה לי דברים שלא רואים בלעדיו.";
    [TextArea(2, 4)]
    [SerializeField] private string lightTheMoss = "האזוב על הקיר השמאלי, ליד הפינה, נראה עבה במיוחד. כדאי להאיר עליו.";
    [TextArea(2, 4)]
    [SerializeField] private string drawItOut = "ביד זה לא ילך... אבל וינגרדיום לביוסה מזיז דברים בלי לגעת בהם.";
    [TextArea(2, 4)]
    [SerializeField] private string burnTheRoots = "השורשים האלה יבשים לגמרי. אינסנדיו ישרוף אותם בקלות.";
    [Tooltip("Seconds in the hall without a single stone on the bridge.")]
    [SerializeField] private float useTheStonesAfter = 75f;
    [Tooltip("Seconds across the pit without finding the book; the second hint comes after as long again.")]
    [SerializeField] private float findTheBookAfter = 45f;
    [Tooltip("Seconds after they have seen that it sits too deep.")]
    [SerializeField] private float drawItOutAfter = 35f;
    [Tooltip("Seconds with the spell without lighting the roots.")]
    [SerializeField] private float burnTheRootsAfter = 40f;

    [Header("Timing (s)")]
    [Tooltip("Said while the player is on the move: goes away by itself.")]
    [SerializeField] private float passingThought = 7f;
    [SerializeField] private float lookSeconds = 0.8f;
    [Tooltip("A new task is shown big, then flies into the list; the next one waits for that.")]
    [SerializeField] private float taskSeconds = 4.6f;

    const string CrossId = "room2_cross", DoorId = "room2_door";

    readonly Queue<Action<GameHUD>> m_Steps = new Queue<Action<GameHUD>>();
    IntroSequence m_Sequence;
    bool m_Entered, m_Across, m_LabSeen, m_HintStones, m_HintRoots;
    int m_HintBook;
    float m_Stuck, m_RootsWait, m_Looking, m_Wait;

    void OnEnable() => door.Opened += OnDoorOpened;

    void OnDisable() => door.Opened -= OnDoorOpened;

    void OnDoorOpened()
    {
        Complete(DoorId);
        Say(doorOpen);
    }

    void Update()
    {
        if (m_Sequence == null)
            m_Sequence = FindAnyObjectByType<IntroSequence>();
        var hud = GameHUD.Instance;
        var cam = Camera.main;
        if (hud == null || cam == null || m_Sequence == null || !m_Sequence.InDungeon) // also not in the middle of a fall or a throw
            return;
        var head = transform.InverseTransformPoint(cam.transform.position);
        if (!m_Entered && head.z > hallAndFarZ.x)
        {
            m_Entered = true;
            Say(enter);
            Add(CrossId, crossTask);
        }
        if (!m_Across && head.z > hallAndFarZ.y)
        {
            m_Across = true;
            m_Stuck = 0f;
            Complete(CrossId);
            if (!roots.IsBurnt)
            {
                Say(across);
                Add(DoorId, doorTask);
            }
        }
        if (hud.IsShowingMessage)
            return;
        if (m_Steps.Count > 0)
        {
            if (Time.time >= m_Wait)
                m_Steps.Dequeue()(hud);
            return;
        }
        // The rest can wait until the player has nothing else to read.
        if (m_Across)
            WatchLaboratory(head, transform.InverseTransformDirection(cam.transform.forward));
        if (m_Entered)
            WatchStuck();
    }

    void WatchLaboratory(Vector3 head, Vector3 gaze)
    {
        if (m_LabSeen || book.IsOpen && !book.IsLearned)
            return;
        var to = laboratory - head;
        bool seen = to.magnitude < laboratoryDistance && Vector3.Angle(gaze, to) < 22f;
        m_Looking = seen ? m_Looking + Time.deltaTime : 0f;
        if (m_Looking < lookSeconds)
            return;
        m_LabSeen = true;
        Say(lab);
    }

    void WatchStuck()
    {
        if (!m_Across)
        {
            m_Stuck = bridge.Placed > 0 || bridge.Thrown + bridge.Burst > 0 ? 0f : m_Stuck + Time.deltaTime;
            if (!m_HintStones && m_Stuck >= useTheStonesAfter)
            {
                m_HintStones = true;
                Say(useTheStones, 0f);
            }
        }
        else if (!book.IsOpen)
        {
            // Found it: the clock starts again.
            if (hidden.IsRevealed && m_HintBook < 2)
            {
                m_HintBook = 2;
                m_Stuck = 0f;
            }
            if (!hidden.IsRevealed || hidden.IsTooDeepTold)
                m_Stuck += Time.deltaTime;
            if (m_HintBook > 2 || m_Stuck < (m_HintBook == 2 ? drawItOutAfter : findTheBookAfter))
                return;
            if (m_HintBook < 2 || hidden.IsRevealed)
            {
                Say(m_HintBook == 0 ? lightTheHall : m_HintBook == 1 ? lightTheMoss : drawItOut, 0f);
                m_HintBook++;
                m_Stuck = 0f;
            }
        }
        else if (book.IsLearned && !roots.IsBurning && !roots.IsBurnt && !m_HintRoots)
        {
            m_RootsWait += Time.deltaTime;
            if (m_RootsWait < burnTheRootsAfter)
                return;
            m_HintRoots = true;
            Say(burnTheRoots, 0f);
        }
    }

    // ---------------------------------------------------------------- telling it, one thing after another

    void Say(string text) => Say(text, passingThought);

    /// <summary>seconds 0 = until a button is pressed.</summary>
    void Say(string text, float seconds) => m_Steps.Enqueue(hud => hud.ShowMessage(text, seconds, GameHUD.MessageStyle.Thought));

    void Add(string id, string text) => m_Steps.Enqueue(hud =>
    {
        hud.AddObjective(id, text, GameHUD.PriorityRoom);
        m_Wait = Time.time + taskSeconds;
    });

    void Complete(string id) => m_Steps.Enqueue(hud => hud.CompleteObjective(id));
}
