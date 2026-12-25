using System.Reflection;
using UnityEngine;

/// <summary>
/// Stage 7 (added to the room by itself when the game starts; no Unity menu to run, nothing is saved in the scene):
///  1. THE BOOK is lower and its pages are bright. The team's SpellBook hovers 1.36 m above the lectern's floor when it opens; here the lectern is lowered
///     (only our own copy of it, the team's prefab is not touched) so the open book hangs about 0.2 m below the player's eyes (never higher than before,
///     never lower than 0.9 m). It is adjusted while the player is still more than 2.2 m away, so nothing moves in front of them. The pages' glow
///     (the SpellBook's "Page Glow", private, set with reflection) is raised from almost black to warm paper, so the dark ink can be read.
///  2. THE LINES: "pay attention to the shield" comes first, then the task; the shield task now says "lift it".
///  3. THE FINALE tolerance: the aim tolerance of the snake is tightened (12 -> 8 degrees; the head itself now moves, see Basilisk "Finale Sway").
/// </summary>
public class SnakeRoomStage7 : MonoBehaviour
{
    [Header("1. The book")]
    public bool fixBook = true;
    [Tooltip("The open book hangs this far (metres) below the player's eyes.")]
    public float belowEyes = 0.2f;
    [Tooltip("The open book is never lower than this (metres above the floor) and never higher than the team's original 1.36.")]
    public Vector2 hoverRange = new Vector2(0.9f, 1.36f);
    [Tooltip("The lectern stops moving when the player is closer than this (metres).")]
    public float freezeDistance = 2.2f;
    [Tooltip("Colour of the pages' own light while the book is open (the team's value was 0.10, 0.075, 0.04 = almost black in our dark room).")]
    public Color pageLight = new Color(0.62f, 0.57f, 0.45f, 1f);

    [Header("2. The lines")]
    public bool changeTexts = true;
    public string lineGreen = "פנו אל המגן – הוא מוקף בלהבות! מזל שלמדנו את לחש האגואמנטי.";
    public string taskFlames = "כבו את הלהבות סביב המגן בלחש האגואמנטי";
    public string lineLevi = "אולי נוכל להשתמש בלחש הלביוסה כדי להרים את המגן ולהעביר אותו אל המעמד.";
    public string taskShield = "הרימו את המגן בלחש הלביוסה והובילו אותו אל המעמד המואר";

    [Header("3. The finale")]
    public bool tightenAim = true;

    SnakeRoomController m_Room;
    bool m_BookReady;
    Transform m_Lectern;
    Transform m_Hover;
    float m_BaseLocalY;
    bool m_BookLogged;

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room == null)
        {
            enabled = false;
            return;
        }
        if (changeTexts)
        {
            var quests = GetComponentInChildren<SnakeRoomQuests>(true);
            if (quests != null)
            {
                quests.msgGreen = lineGreen;
                quests.stepFlames = taskFlames;
                quests.msgLevi = lineLevi;
                quests.stepShield = taskShield;
            }
            else
                Debug.Log("[SnakeRoom 7] No SnakeRoomQuests in the room: the lines were not changed.");
        }
        if (tightenAim && m_Room.basilisk != null)
        {
            var b = m_Room.basilisk;
            b.aimToleranceDegrees = Mathf.Min(b.aimToleranceDegrees, b.finaleAimTolerance);
        }
    }

    void Update()
    {
        if (fixBook)
            UpdateBook();
    }

    void SetUpBook()
    {
        var book = m_Room.spellBook;
        if (book == null)
            return;
        m_Lectern = book.transform;
        m_BaseLocalY = m_Lectern.localPosition.y;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var glow = typeof(SpellBook).GetField("pageGlow", flags);
        if (glow != null)
            glow.SetValue(book, pageLight);
        var hover = typeof(SpellBook).GetField("hoverPoint", flags);
        if (hover != null)
            m_Hover = hover.GetValue(book) as Transform;
        m_BookReady = true;
        if (!m_BookLogged)
        {
            m_BookLogged = true;
            Debug.Log("[SnakeRoom 7] Glacius book: pages' light " + (glow != null ? "raised" : "NOT found (field name changed?)") + ", hover point " + (m_Hover != null ? "found" : "NOT found") + ".");
        }
    }

    void UpdateBook()
    {
        if (!m_BookReady)
        {
            SetUpBook();
            if (!m_BookReady)
                return;
        }
        var book = m_Room.spellBook;
        var cam = Camera.main;
        if (book == null || m_Lectern == null || m_Hover == null || cam == null || m_Room.book == null)
            return;
        if (book.IsOpen)
            return;
        if (Vector3.Distance(cam.transform.position, m_Room.book.position) < freezeDistance)
            return;
        float floorY = m_Room.transform.position.y;
        float hoverLocal = m_Hover.localPosition.y * Mathf.Abs(m_Lectern.lossyScale.y);       // the original hover height above the lectern's base (1.36)
        float wanted = Mathf.Clamp(cam.transform.position.y - belowEyes - floorY, hoverRange.x, Mathf.Min(hoverRange.y, hoverLocal));
        float lecternY = floorY + wanted - hoverLocal;
        Vector3 p = m_Lectern.position;
        p.y = Mathf.MoveTowards(p.y, lecternY, 0.4f * Time.deltaTime);
        m_Lectern.position = p;
        // never higher than where the team's prefab was put in the room (that is the original height)
        Vector3 local = m_Lectern.localPosition;
        if (local.y > m_BaseLocalY)
        {
            local.y = m_BaseLocalY;
            m_Lectern.localPosition = local;
        }
    }

    // ---------------------------------------------------------------- boot: attach this to the room when the game starts

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        new GameObject("SnakeRoom7_Boot").AddComponent<SnakeRoomStage7Boot>();
    }
}

public class SnakeRoomStage7Boot : MonoBehaviour
{
    float m_Next;
    float m_GiveUp = 180f;

    void Update()
    {
        if (Time.unscaledTime < m_Next) return;
        m_Next = Time.unscaledTime + 0.5f;
        m_GiveUp -= 0.5f;
        var room = Object.FindFirstObjectByType<SnakeRoomController>(FindObjectsInactive.Include);
        if (room != null)
        {
            if (room.GetComponent<SnakeRoomStage7>() == null)
                room.gameObject.AddComponent<SnakeRoomStage7>();
            Destroy(gameObject);
        }
        else if (m_GiveUp <= 0f)
        {
            Destroy(gameObject);
        }
    }
}
