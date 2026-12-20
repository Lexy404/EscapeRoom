using UnityEngine;

/// <summary>
/// The story and tasks of room 3 ("The Hall of Prophecy"), all event driven: the webs on the entrance (no longer
/// used), the spirits' ash carried into the pillars' bowls (<see cref="SpiritAsh"/>), the pillars' fires with the
/// spirits' words circling them (<see cref="Brazier"/>, <see cref="FlameWords"/>), the screaming orbs, the melting
/// lock, the door and the book. One task only ("find how the door
/// opens"): nothing in the task list gives the solution away.
/// While the player is in the room a soft cool fill lights the aisle through <see cref="RoomLighting"/>; the braziers'
/// fire is their own local light (<see cref="Room3LocalLight"/>). Texts are Hebrew (logical order; the HUD lays them
/// out right to left).
/// </summary>
public class Room3Story : MonoBehaviour
{
    [SerializeField] private BurningWeb entranceWebs;
    [SerializeField] private SpiritAsh[] ashes;
    [SerializeField] private ProphecyOrb[] orbs;
    [SerializeField] private Brazier[] braziers;
    [SerializeField] private ProphecyDoorLock doorLock;
    [SerializeField] private Room3ExitDoor door;
    [SerializeField] private SpellBook book;
    [SerializeField] private Room3Bounds bounds;
    [Tooltip("The player sees the webs from this close (m) to the entrance: the first task appears.")]
    [SerializeField] private float approachDistance = 4f;

    [Header("Fill light (always on while the player is inside)")]
    [Tooltip("A faint cool slate fill along the aisle under the ceiling: dark and moody, the braziers bring the warmth.")]
    [SerializeField] private Color fillLight = new Color(0.55f, 0.62f, 0.74f);
    [SerializeField] private float fillIntensity = 0.14f;
    [SerializeField] private float fillRange = 5.5f;
    [Tooltip("The fill line, local to the room: from the entrance end to the lectern end of the aisle, near the ceiling.")]
    [SerializeField] private Vector3 fillFrom = new Vector3(0f, 2.7f, 0.8f);
    [Tooltip("Ends in the alcove, so the exit corridor beyond it stays dark.")]
    [SerializeField] private Vector3 fillTo = new Vector3(0f, 2.7f, 10.8f);

    [Header("Tasks (Hebrew)")]
    [SerializeField] private string websTask = "שרפו את קורי העכביש שחוסמים את הכניסה";
    [Tooltip("The room's one task: it never tells how (no braziers, beams or prophecies).")]
    [SerializeField] private string doorTask = "גלו איך פותחים את הדלת";

    [Header("Thoughts (Hebrew)")]
    [SerializeField] private string seeWebs = "קורי עכביש עבים חוסמים את הדרך. אולי אש תעזור.";
    [SerializeField] private string enter = "כל כך הרבה כדורי זכוכית... והם לוחשים.";
    [Tooltip("Incendio on an empty bowl.")]
    [SerializeField] private string emptyBowl = "הקערה ריקה... לאש אין במה להיאחז.";
    [Tooltip("Ash brought to another spirit's pillar.")]
    [SerializeField] private string wrongBowl = "האפר נרתע מהקערה הזאת. היא לא שלו.";
    [SerializeField] private string firstLit = "האש בוערת בצבע של הרוח... ומילים של אש מסתובבות סביבה!";
    [SerializeField] private string allLit = "שלוש להבות, שלוש רוחות טהורות... כל אחת מחכה שאעלה עליה.";
    [Tooltip("A wrong set of three (they all scream and the fires die); it never says which orb was wrong.")]
    [SerializeField] private string wrongSet = "שלושתם צרחו יחד, והאש כבתה... לפחות אחת מהנבואות שבחרתי שגויה.";
    [SerializeField] private string wrongSetAgain = "שוב צרחות. כדאי לקרוא שוב את הפתקים ולהקשיב היטב לכל נבואה.";
    [SerializeField] private string solved = "המנעול נמס! הדרך פתוחה.";
    [SerializeField] private float thoughtSeconds = 5f;

    const string WebsId = "r3_webs", DoorId = "r3_door";

    bool m_SawWebs, m_Entered, m_FirstLit, m_AllLit, m_LightOn;
    float m_EmptyAt = -100f, m_WrongAt = -100f;

    void OnEnable()
    {
        if (entranceWebs != null)
            entranceWebs.Burned += OnWebsBurned;
        if (braziers != null)
            foreach (var b in braziers)
                if (b != null)
                {
                    b.LitChanged += OnLitChanged;
                    b.FoundEmpty += OnFoundEmpty;
                }
        if (ashes != null)
            foreach (var a in ashes)
                if (a != null)
                    a.Refused += OnAshRefused;
        if (doorLock != null)
        {
            doorLock.Solved += OnSolved;
            doorLock.Failed += OnWrongSet;
        }
        if (book != null)
            book.Learned += OnLearned;
    }

    void OnDisable()
    {
        if (entranceWebs != null)
            entranceWebs.Burned -= OnWebsBurned;
        if (braziers != null)
            foreach (var b in braziers)
                if (b != null)
                {
                    b.LitChanged -= OnLitChanged;
                    b.FoundEmpty -= OnFoundEmpty;
                }
        if (ashes != null)
            foreach (var a in ashes)
                if (a != null)
                    a.Refused -= OnAshRefused;
        if (doorLock != null)
        {
            doorLock.Solved -= OnSolved;
            doorLock.Failed -= OnWrongSet;
        }
        if (book != null)
            book.Learned -= OnLearned;
        if (m_LightOn)
            RoomLighting.Off();
        m_LightOn = false;
    }

    static GameHUD Hud => GameHUD.Instance;

    void Thought(string text, float seconds = -1f)
    {
        if (Hud != null && !string.IsNullOrEmpty(text))
            Hud.ShowMessage(text, seconds < 0f ? thoughtSeconds : seconds, GameHUD.MessageStyle.Thought);
    }

    void Task(string id, string text)
    {
        if (Hud != null && !Hud.HasObjective(id))
            Hud.AddObjective(id, text, GameHUD.PriorityRoom);
    }

    void Complete(string id)
    {
        if (Hud != null && Hud.HasObjective(id))
            Hud.CompleteObjective(id);
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam == null)
            return;
        var head = cam.transform.position;
        if (!m_SawWebs && entranceWebs != null && !entranceWebs.IsBurned
            && Vector3.Distance(head, entranceWebs.transform.position + Vector3.up * 1.3f) < approachDistance)
        {
            m_SawWebs = true;
            Thought(seeWebs);
            Task(WebsId, websTask);
        }
        bool inside = bounds == null || bounds.Contains(head);
        if (!m_Entered && inside && (entranceWebs == null || entranceWebs.IsBurned))
        {
            m_Entered = true;
            Thought(enter);
            Task(DoorId, doorTask);
        }
        UpdateFireLight(inside);
    }

    /// <summary>The room's one shader line light (RoomLighting): a faint cool fill along the aisle while inside. The
    /// braziers light their own surroundings (Room3LocalLight). Outside the room it is off, so other rooms keep theirs.</summary>
    void UpdateFireLight(bool inside)
    {
        if (inside && fillIntensity > 0f)
        {
            RoomLighting.Set(transform.TransformPoint(fillFrom), transform.TransformPoint(fillTo), fillRange, fillLight, fillIntensity);
            m_LightOn = true;
        }
        else if (m_LightOn)
        {
            RoomLighting.Off();
            m_LightOn = false;
        }
    }

    void OnWebsBurned()
    {
        m_SawWebs = true;
        Complete(WebsId);
    }

    void OnLitChanged(Brazier b)
    {
        if (!b.IsLit)
            return;
        if (!m_FirstLit)
        {
            m_FirstLit = true;
            Thought(firstLit, 6f);
            return;
        }
        if (m_AllLit || braziers == null)
            return;
        foreach (var other in braziers)
            if (other != null && !other.IsLit)
                return;
        m_AllLit = true;
        Thought(allLit, 7f);
    }

    void OnFoundEmpty(Brazier b)
    {
        if (Time.time - m_EmptyAt < 20f)
            return;
        m_EmptyAt = Time.time;
        Thought(emptyBowl);
    }

    void OnAshRefused(SpiritAsh a, Brazier b)
    {
        if (Time.time - m_WrongAt < 10f)
            return;
        m_WrongAt = Time.time;
        Thought(wrongBowl);
    }

    void OnWrongSet()
    {
        if (Hud != null)
            Hud.ShowUrgent(doorLock.Failures <= 1 ? wrongSet : wrongSetAgain, thoughtSeconds, GameHUD.MessageStyle.Thought);
    }

    void OnSolved()
    {
        Complete(DoorId);
        Thought(solved);
    }

    void OnLearned() => Complete(DoorId);
}
