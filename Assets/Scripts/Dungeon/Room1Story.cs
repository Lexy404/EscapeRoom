using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The story of room 1 on the HUD: what the player thinks at the key moments, their tasks, and hints that only
/// come when they have been stuck for a while. It only watches the room's puzzles; they do not know about it.
/// Everything goes through one queue, so nothing is shown on top of anything else; only "my hand! light!" cuts in.
/// </summary>
public class Room1Story : MonoBehaviour
{
    [Header("The room")]
    [SerializeField] private HiddenInscription inscription;
    [SerializeField] private CrystalSequenceLock crystals;
    [SerializeField] private SerpentDoor door;
    [SerializeField] private DevilsSnare firstCurtain;
    [SerializeField] private SnareGrabber grabber;
    [SerializeField] private SpellBook book;
    [Tooltip("Points on the shed snake skin (local): the beam on one of them = the player has seen it.")]
    [SerializeField] private Vector3[] skinPoints;

    [Header("Tasks")]
    [SerializeField] private string escapeTask = "מצאו דרך לצאת מהמרתף";
    [SerializeField] private string doorTask = "גלו איך פותחים את הדלת";
    [SerializeField] private string plantsTask = "בדקו מה מסתתר מאחורי הצמחים";

    [Header("Thoughts")]
    [TextArea(2, 4)]
    [SerializeField] private string wakeUp = "איי... איפה אני? נפלתי כל כך עמוק. אף אחד לא ישמע אותי כאן.";
    [TextArea(2, 4)]
    [SerializeField] private string snakeSkin = "זה עור של נחש? הוא ארוך ממני... ואיפה הנחש עכשיו?";
    [TextArea(2, 4)]
    [SerializeField] private string doorOpen = "הנחשים זזו! מי בונה דלת כזאת מתחת ליער?";
    [TextArea(2, 4)]
    [SerializeField] private string plantsFlee = "הצמחים האלה בורחים מהאור!";
    [TextArea(2, 4)]
    [SerializeField] private string firstCapture = "היד שלי! מהר, אור!";
    [TextArea(2, 4)]
    [SerializeField] private string draggedOff = "מה זה היה?! אם זה יתפוס אותי שוב, צריך להאיר עליו מיד.";
    [TextArea(2, 4)]
    [SerializeField] private string signature = "וולדמורט?! אז המקום הזה שלו... חייבים לצאת מכאן!";

    [Header("Hints for a stuck player")]
    [TextArea(2, 4)]
    [SerializeField] private string lightTheWalls = "אולי יש כאן משהו שרואים רק באור. כדאי להאיר על הקירות.";
    [TextArea(2, 4)]
    [SerializeField] private string findTheSymbols = "הסמלים האלה... אולי הם מופיעים בעוד מקומות בחדר.";
    [TextArea(2, 4)]
    [SerializeField] private string lookEverywhere = "כדאי לחפש גם למעלה, וגם בתוך דברים.";
    [TextArea(2, 4)]
    [SerializeField] private string orderMatters = "אולי הסדר חשוב. הסמלים כתובים מלמעלה למטה.";
    [Tooltip("Seconds without finding the writing.")]
    [SerializeField] private float lightTheWallsAfter = 90f;
    [Tooltip("Seconds after reading it without a single crystal.")]
    [SerializeField] private float findTheSymbolsAfter = 90f;
    [Tooltip("Seconds without another crystal.")]
    [SerializeField] private float lookEverywhereAfter = 120f;
    [SerializeField] private int orderMattersAfterMistakes = 2;

    [Header("Timing (s)")]
    [SerializeField] private float wakeUpDelay = 0.8f;
    [Tooltip("Said while the player is on the move: goes away by itself.")]
    [SerializeField] private float passingThought = 7f;
    [SerializeField] private float plantsFleeSeconds = 4f;
    [Tooltip("Beam on the snake skin before it counts as seen.")]
    [SerializeField] private float skinSeconds = 0.7f;
    [Tooltip("A new task is shown big, then flies into the list; the next one waits for that.")]
    [SerializeField] private float taskSeconds = 4.6f;

    const string EscapeId = "escape_dungeon", DoorId = "room1_door", PlantsId = "room1_plants";

    class Step
    {
        public string say;      // a thought...
        public float seconds;   // ...until a button is pressed (0) or for this long
        public Func<bool> when; // still makes sense once its turn comes?
        public string add, text, complete; // or a task
        public int priority;
    }

    readonly List<Step> m_Steps = new List<Step>();
    IntroSequence m_Sequence;
    bool m_Started, m_Awake, m_SkinSeen, m_Fled, m_Captured, m_Dragged;
    bool m_HintWalls, m_HintSymbols, m_HintEverywhere, m_HintOrder;
    float m_TaskFree, m_SkinLit, m_Stuck;
    int m_Mistakes, m_Progress, m_Stage;

    bool InDungeon => m_Sequence == null || m_Sequence.InDungeon;
    bool AnyCrystal => m_Mistakes > 0 || crystals.Progress > 0;

    void OnEnable()
    {
        crystals.Failed += OnMistake;
        door.Opened += OnDoorOpened;
        book.Learned += OnLearned;
        StartCoroutine(Tell());
    }

    void OnDisable()
    {
        crystals.Failed -= OnMistake;
        door.Opened -= OnDoorOpened;
        book.Learned -= OnLearned;
    }

    // ---------------------------------------------------------------- what happens in the room

    void Update()
    {
        if (m_Sequence == null)
            m_Sequence = FindAnyObjectByType<IntroSequence>();
        if (!m_Started)
        {
            if (m_Sequence == null || !m_Sequence.InDungeon)
                return;
            m_Started = true;
            StartCoroutine(WakeUp());
            return;
        }
        WatchSnares();
        // The rest can wait until the player has nothing else to read.
        var hud = GameHUD.Instance;
        if (!m_Awake || hud == null || hud.IsShowingMessage || m_Steps.Count > 0 || !InDungeon || crystals.IsSolved || book.IsLearned)
            return;
        WatchSkin();
        WatchStuck();
    }

    IEnumerator WakeUp()
    {
        yield return new WaitForSeconds(wakeUpDelay);
        Say(wakeUp); // before anything the wand may already be shining on
        m_Awake = true;
        Add(EscapeId, escapeTask, GameHUD.PriorityMain);
        Add(DoorId, doorTask, GameHUD.PriorityRoom);
    }

    void OnDoorOpened()
    {
        Complete(DoorId);
        Say(doorOpen, passingThought);
        Add(PlantsId, plantsTask, GameHUD.PriorityRoom);
    }

    void OnLearned()
    {
        Complete(PlantsId);
        Say(signature); // after the book's own "how to use it"
    }

    void OnMistake()
    {
        m_Mistakes++;
        if (m_HintOrder || m_Mistakes < orderMattersAfterMistakes)
            return;
        m_HintOrder = true;
        Say(orderMatters, 0f, () => !crystals.IsSolved);
    }

    void WatchSnares()
    {
        if (!m_Fled && door.IsOpen && firstCurtain.Coverage < 0.75f) // a still beam drives off about a third of them
        {
            m_Fled = true;
            Say(plantsFlee, plantsFleeSeconds, () => !m_Captured && !book.IsOpen);
        }
        var hud = GameHUD.Instance;
        if (!m_Captured && grabber.IsHolding)
        {
            m_Captured = true;
            if (hud != null)
                hud.ShowUrgent(firstCapture, 10f, GameHUD.MessageStyle.Thought);
            StartCoroutine(UntilLetGo());
        }
        if (!m_Dragged && grabber.Caught > 0)
        {
            m_Dragged = true;
            Say(draggedOff);
        }
    }

    IEnumerator UntilLetGo()
    {
        int freed = grabber.Freed, caught = grabber.Caught;
        while (grabber.Freed == freed && grabber.Caught == caught)
            yield return null;
        if (GameHUD.Instance != null)
            GameHUD.Instance.DismissMessage(firstCapture);
    }

    void WatchSkin()
    {
        if (m_SkinSeen || !WandLighting.IsOn)
            return;
        bool lit = false;
        foreach (var point in skinPoints)
        {
            var p = transform.TransformPoint(point);
            if (WandLighting.BeamIllumination(p) >= 0.45f && !LightBarrier.Hides(p))
            {
                lit = true;
                break;
            }
        }
        m_SkinLit = lit ? m_SkinLit + Time.deltaTime : 0f;
        if (m_SkinLit < skinSeconds)
            return;
        m_SkinSeen = true;
        Say(snakeSkin);
    }

    void WatchStuck()
    {
        // Any progress starts the clock again.
        int stage = (inscription.IsRead ? 1 : 0) + (AnyCrystal ? 2 : 0);
        if (stage != m_Stage || crystals.Progress != m_Progress)
        {
            m_Stage = stage;
            m_Progress = crystals.Progress;
            m_Stuck = 0f;
        }
        m_Stuck += Time.deltaTime;
        if (!inscription.IsRead)
        {
            if (!m_HintWalls && m_Stuck >= lightTheWallsAfter)
            {
                m_HintWalls = true;
                Say(lightTheWalls);
            }
        }
        else if (!AnyCrystal)
        {
            if (!m_HintSymbols && m_Stuck >= findTheSymbolsAfter)
            {
                m_HintSymbols = true;
                Say(findTheSymbols);
            }
            else if (m_HintSymbols && !m_HintEverywhere && m_Stuck >= findTheSymbolsAfter + lookEverywhereAfter)
            {
                m_HintEverywhere = true;
                Say(lookEverywhere);
            }
        }
        else if (!m_HintEverywhere && m_Stuck >= lookEverywhereAfter)
        {
            m_HintEverywhere = true;
            Say(lookEverywhere);
        }
    }

    // ---------------------------------------------------------------- telling it, one thing after another

    void Say(string text, float seconds = 0f, Func<bool> when = null) =>
        m_Steps.Add(new Step { say = text, seconds = seconds, when = when });

    void Add(string id, string text, int priority) =>
        m_Steps.Add(new Step { add = id, text = text, priority = priority });

    void Complete(string id) => m_Steps.Add(new Step { complete = id });

    IEnumerator Tell()
    {
        while (true)
        {
            var hud = GameHUD.Instance;
            bool busy = hud == null || hud.IsShowingMessage || !InDungeon || grabber.IsHolding;
            if (busy || m_Steps.Count == 0)
            {
                yield return null;
                continue;
            }
            var step = m_Steps[0];
            if ((step.add != null || step.complete != null) && Time.time < m_TaskFree)
            {
                yield return null;
                continue;
            }
            m_Steps.RemoveAt(0);
            if (step.say != null)
            {
                if (step.when == null || step.when())
                    hud.ShowMessage(step.say, step.seconds, GameHUD.MessageStyle.Thought);
            }
            else if (step.add != null)
            {
                hud.AddObjective(step.add, step.text, step.priority);
                m_TaskFree = Time.time + taskSeconds;
            }
            else
            {
                hud.CompleteObjective(step.complete);
            }
        }
    }
}
