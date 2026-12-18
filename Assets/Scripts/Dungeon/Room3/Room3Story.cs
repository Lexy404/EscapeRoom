using UnityEngine;

/// <summary>
/// The story and tasks of room 3 ("The Hall of Prophecy"), all event driven: the webs on the entrance (no longer
/// used), the words in the spirits' ash (<see cref="HallSpirits"/>; read with Lumos), the screaming orbs, the braziers, the melting lock, the door and the book. One task only ("find how the door
/// opens"): nothing in the task list gives the solution away. A note's words appear the moment it is read.
/// While the player is in the room a soft cool fill lights the aisle through <see cref="RoomLighting"/>; the braziers'
/// fire is their own local light (<see cref="Room3LocalLight"/>). Texts are Hebrew (logical order; the HUD lays them
/// out right to left).
/// </summary>
public class Room3Story : MonoBehaviour
{
    [SerializeField] private BurningWeb entranceWebs;
    [SerializeField] private HiddenInscription[] notes;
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
    [SerializeField] private string notesRead = "שלוש נבואות. אם אמצא אותן, אולי הדלת תיפתח.";
    // The brackets are typed mirrored, ")לומוס(", on purpose: the HUD's right-to-left layout reverses the characters
    // but not the brackets' shapes, so this is what shows as (לומוס) on screen.
    [SerializeField] private string seeNotes = "משהו חרוט באפר, אבל אי אפשר לקרוא... אולי אור השרביט )לומוס( יחשוף אותו.";
    [Tooltip("Voldemort's notes, in the order of the notes array: shown at once (urgent) when that note is read.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] noteLines = new string[0];
    [SerializeField] private float noteSeconds = 9f;
    [Tooltip("Head this close (m) to the notes, none read yet: the hint above, once.")]
    [SerializeField] private float notesHintDistance = 2.3f;
    [Tooltip("A wrong set of three (they all scream and the fires die); it never says which orb was wrong.")]
    [SerializeField] private string wrongSet = "שלושתם צרחו יחד, והאש כבתה... לפחות אחת מהנבואות שבחרתי שגויה.";
    [SerializeField] private string wrongSetAgain = "שוב צרחות. כדאי לקרוא שוב את הפתקים ולהקשיב היטב לכל נבואה.";
    [SerializeField] private string solved = "המנעול נמס! הדרך פתוחה.";
    [SerializeField] private float thoughtSeconds = 5f;

    const string WebsId = "r3_webs", DoorId = "r3_door";

    bool m_SawWebs, m_Entered, m_NotesDone, m_LightOn, m_SawNotes;
    int m_NotesRead;
    bool[] m_NoteShown;

    void OnEnable()
    {
        if (entranceWebs != null)
            entranceWebs.Burned += OnWebsBurned;
        if (notes != null)
            foreach (var n in notes)
                if (n != null)
                    n.Read += OnNoteRead;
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
        if (notes != null)
            foreach (var n in notes)
                if (n != null)
                    n.Read -= OnNoteRead;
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
        if (m_Entered && !m_SawNotes && m_NotesRead == 0 && NearestNote(head) < notesHintDistance)
        {
            m_SawNotes = true;
            Thought(seeNotes, 7f);
        }
        ShowReadNotes();
        UpdateFireLight(inside);
    }

    /// <summary>How far the head is from the nearest writing that is there to be seen (the ash appears in the fight).</summary>
    float NearestNote(Vector3 head)
    {
        float best = float.MaxValue;
        if (notes != null)
            foreach (var note in notes)
                if (note != null && note.isActiveAndEnabled)
                    best = Mathf.Min(best, Vector3.Distance(head, note.transform.position));
        return best;
    }

    /// <summary>A note's words, at once (urgent: never queued behind another message), the moment it is read.</summary>
    void ShowReadNotes()
    {
        if (notes == null)
            return;
        if (m_NoteShown == null || m_NoteShown.Length != notes.Length)
            m_NoteShown = new bool[notes.Length];
        for (int i = 0; i < notes.Length; i++)
        {
            if (m_NoteShown[i] || notes[i] == null || !notes[i].IsRead)
                continue;
            m_NoteShown[i] = true;
            // The words show on the parchment itself: no copy of them in the HUD.
            if (Hud != null)
                Hud.DismissMessage(seeNotes);
        }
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

    void OnNoteRead()
    {
        m_NotesRead++;
        if (m_NotesDone || notes == null || m_NotesRead < notes.Length)
            return;
        m_NotesDone = true;
        Thought(notesRead);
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
