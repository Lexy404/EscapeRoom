using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Stage 13 - THE ENTRANCE DOOR of the Snake Room (the connection point to the partner's corridor scene).
///
/// How it works (local axes of this object): the door stands in the wall opening, local +Z points INTO the room, local +X is to the right.
///   * The door starts CLOSED. When the player's head comes close from the corridor side it opens by itself.
///   * When the player has walked in (past the door, into the room) it closes behind them and onPlayerEntered fires (once per entry).
///     The room itself stays dark until Lumos (the room's own fog / ambient light are switched on as soon as the door opens).
///   * Nothing here teleports, loads scenes or touches the team's rig.
///
/// FOR THE PARTNER'S SCENE (all optional, nothing is required):
///   public void OpenDoor() / CloseDoor()        open or close it from any script, UnityEvent, button...
///   public bool HasEntered                     true once the player walked in
///   public UnityEvent onPlayerEntered          hook anything to it in the Inspector
///   public Transform InsidePoint               a point just inside the room: put the player here to "enter" without walking
///                                              (or simply use the room's own Start Point)
/// To use this door as the entrance of the room in another scene, drag the whole "EntranceDoor" object (or the SnakeRoom prefab, which holds it)
/// to the corridor's end. Nothing else is needed.
/// </summary>
public class SnakeRoomEntranceDoor : MonoBehaviour
{
    [Header("Size (metres)")]
    public float width = 1.3f;
    public float height = 2.4f;
    public float frameThickness = 0.18f;
    public float leafThickness = 0.08f;

    [Header("Behaviour")]
    public bool openAutomatically = true;
    [Tooltip("The door opens when the player's head is this close in front of it (metres, corridor side).")]
    public float openDistance = 1.6f;
    public bool closeBehindPlayer = true;
    [Tooltip("On for the room's entrance door (the room goes dark as it opens). Off for any other door (e.g. the corridor's end door).")]
    public bool affectsRoomAir = true;
    public float openSeconds = 1.4f;
    public float closeSeconds = 0.9f;
    public float openAngle = 100f;
    [Tooltip("Which way the door swings: 1 = the left edge is the hinge and it swings into the room, -1 = the right edge.")]
    public float hingeSide = 1f;
    [Tooltip("Build the frame and the door from simple boxes at start (switch off if you place your own model as the child 'Leaf').")]
    public bool buildGeometry = true;
    public Color woodColor = new Color(0.16f, 0.1f, 0.06f);
    public Color frameColor = new Color(0.12f, 0.12f, 0.12f);

    [Header("Connection points")]
    public Transform insidePoint;
    public UnityEvent onPlayerEntered;
    public UnityEvent onDoorOpened;
    public UnityEvent onDoorClosed;

    public bool HasEntered { get; private set; }
    public bool IsOpen => m_Open > 0.02f;

    /// <summary>True while a door is open / opening and the player is at it: the room uses it to switch its dark air on (so the room is dark, not lit by the corridor).</summary>
    public static bool NearDoor { get; private set; }

    Transform m_Leaf, m_Hinge;
    Collider m_LeafCollider;
    float m_Open;            // 0 closed .. 1 open
    bool m_WantOpen;
    float m_CloseAt = -1f;
    bool m_WasOpen;
    SnakeRoomController m_Room;

    void Awake()
    {
        if (buildGeometry && transform.Find("Leaf") == null)
            Build();
        else
        {
            m_Leaf = transform.Find("Leaf");
            m_Hinge = m_Leaf;
        }
        if (m_Leaf != null)
            m_LeafCollider = m_Leaf.GetComponentInChildren<Collider>();
    }

    void OnDisable() { NearDoor = false; }
    void OnDestroy() { NearDoor = false; }

    void Build()
    {
        float hw = width * 0.5f;
        Box("PostL", new Vector3(-hw - frameThickness * 0.5f, height * 0.5f, 0f), new Vector3(frameThickness, height, frameThickness * 1.4f), frameColor, false);
        Box("PostR", new Vector3(hw + frameThickness * 0.5f, height * 0.5f, 0f), new Vector3(frameThickness, height, frameThickness * 1.4f), frameColor, false);
        Box("Lintel", new Vector3(0f, height + frameThickness * 0.5f, 0f), new Vector3(width + frameThickness * 2f, frameThickness, frameThickness * 1.4f), frameColor, false);

        // the hinge is at one edge; the leaf is a child of it, so rotating the hinge swings the door
        var hinge = new GameObject("Leaf").transform;
        hinge.SetParent(transform, false);
        hinge.localPosition = new Vector3(-hw * Mathf.Sign(hingeSide), 0f, 0f);
        var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plank.name = "LeafBoard";
        plank.transform.SetParent(hinge, false);
        plank.transform.localScale = new Vector3(width, height, leafThickness);
        plank.transform.localPosition = new Vector3(hw * 2f * 0.5f * Mathf.Sign(hingeSide), height * 0.5f, 0f);
        Tint(plank, woodColor);
        // a dark iron band so the door does not look like a plain box (cheap detail, no textures)
        for (int i = 0; i < 2; i++)
        {
            var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            band.name = "Band" + i;
            Destroy(band.GetComponent<Collider>());
            band.transform.SetParent(plank.transform, false);
            band.transform.localScale = new Vector3(1.02f, 0.06f, 1.4f);
            band.transform.localPosition = new Vector3(0f, i == 0 ? 0.28f : -0.28f, 0f);
            Tint(band, new Color(0.05f, 0.05f, 0.05f));
        }
        m_Leaf = hinge;
        m_Hinge = hinge;
    }

    void Box(string n, Vector3 pos, Vector3 scale, Color c, bool collider)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.SetParent(transform, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        if (!collider)
            Destroy(g.GetComponent<Collider>());
        Tint(g, c);
    }

    static void Tint(GameObject g, Color c)
    {
        var r = g.GetComponent<Renderer>();
        if (r == null) return;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", c);      // URP/Lit
        mpb.SetColor("_Color", c);          // built-in shaders
        r.SetPropertyBlock(mpb);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ---------------------------------------------------------------- public API (for the partner's scene / UnityEvents)

    public void OpenDoor() { m_WantOpen = true; m_CloseAt = -1f; }
    public void CloseDoor() { m_WantOpen = false; m_CloseAt = -1f; }
    /// <summary>Forget that the player entered (e.g. when the corridor scene starts over).</summary>
    public void ResetDoor() { HasEntered = false; m_WantOpen = false; m_CloseAt = -1f; }

    // ---------------------------------------------------------------- every frame

    void Update()
    {
        var cam = Camera.main;
        if (m_Room == null)
            m_Room = Object.FindFirstObjectByType<SnakeRoomController>();
        if (cam != null)
        {
            Vector3 p = transform.InverseTransformPoint(cam.transform.position);
            bool lateral = Mathf.Abs(p.x) < width * 0.5f + 0.9f;
            bool inFront = p.z < 0f && p.z > -openDistance && lateral && p.y > -0.5f && p.y < height + 1f;
            bool inside = p.z > 0.35f && p.z < 6f && Mathf.Abs(p.x) < width * 0.5f + 4f;
            bool done = m_Room != null && m_Room.BookLearned;

            if (openAutomatically && !HasEntered && inFront && (!done || !affectsRoomAir))
                OpenDoor();
            if (!HasEntered && p.z > 0.55f && lateral && p.y > -0.5f && p.y < height + 1f)
            {
                HasEntered = true;
                onPlayerEntered?.Invoke();
                if (closeBehindPlayer)
                    m_CloseAt = Time.time + 0.8f;
            }
            if (HasEntered && !inside && p.z < -0.5f && !m_WantOpen)
                HasEntered = false;      // the player went back out into the corridor: the door may open again next time
            if (m_CloseAt > 0f && Time.time >= m_CloseAt)
            {
                m_CloseAt = -1f;
                m_WantOpen = false;
            }
            // the room's dark air is wanted from the moment the door starts to open until the player is inside (the room does it from there)
            if (affectsRoomAir)
                NearDoor = (m_WantOpen || m_Open > 0.02f) && !HasEntered;
        }

        float target = m_WantOpen ? 1f : 0f;
        float speed = 1f / Mathf.Max(0.05f, m_WantOpen ? openSeconds : closeSeconds);
        m_Open = Mathf.MoveTowards(m_Open, target, speed * Time.deltaTime);
        if (m_Hinge != null)
        {
            float ease = Mathf.SmoothStep(0f, 1f, m_Open);
            m_Hinge.localRotation = Quaternion.Euler(0f, -hingeSide * openAngle * ease, 0f);
        }
        if (m_LeafCollider != null)
            m_LeafCollider.enabled = m_Open < 0.5f;       // a closed door blocks; an open one lets the player through

        bool isOpen = m_Open > 0.02f;
        if (isOpen && !m_WasOpen) onDoorOpened?.Invoke();
        if (!isOpen && m_WasOpen) onDoorClosed?.Invoke();
        m_WasOpen = isOpen;
    }

    void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
        Gizmos.DrawWireCube(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, 0.1f));
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(0f, 0.1f, 0f), new Vector3(0f, 0.1f, 1.5f));      // the arrow points INTO the room
        Gizmos.DrawWireSphere(new Vector3(0f, 0.1f, 1.5f), 0.1f);
    }
}
