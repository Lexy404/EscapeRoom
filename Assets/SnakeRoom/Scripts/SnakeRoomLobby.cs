using UnityEngine;

/// <summary>
/// Stage 15 - THE ENTRANCE LOBBY (built into the scene by the menu SnakeRoom > Build Lobby and Corridor).
/// A bright, over-sweet playroom outside the room's front wall. In the wall there is an opening (the "Doorway"): the player starts in the lobby,
/// walks through the open doorway into the dark room and arrives in the spawn area in front of the statue. Nothing opens, nothing needs to be pressed.
/// Once the player is well inside and not looking back, the opening is closed with a stone plug that looks exactly like the rest of the wall,
/// so from inside the room there is no way back and no sign of a doorway.
///
/// For the partner's scene: the lobby is only the START of the room. To enter from another scene, put the player at "LobbySpawn"
/// (SnakeRoomLobby.PlaceAt(spawn)) or simply walk them into the doorway. Nothing is loaded or teleported by the lobby except at the very start of the
/// room's own test scene (Start In Lobby, switch it off to keep the old start inside the room).
/// </summary>
public class SnakeRoomLobby : MonoBehaviour
{
    [Tooltip("In the room's own test scene (named SnakeRoom) the player starts in the lobby, facing the doorway.")]
    public bool startInLobby = true;
    public Transform spawn;
    [Tooltip("The stone plug that closes the opening (inactive until needed).")]
    public GameObject plug;
    [Tooltip("The plug closes when the player is this far inside the room (metres from the front wall).")]
    public float closeDepth = 1.6f;
    [Tooltip("Closes at once at this depth even if the player is still looking back.")]
    public float forceCloseDepth = 3.2f;

    /// <summary>True when the first teleport into the room (at the start of the test scene) must not happen, because the lobby is the start.</summary>
    public static bool StartsInLobby { get; private set; }

    public bool HasEntered { get; private set; }
    public System.Action PlayerEntered;

    SnakeRoomController m_Room;
    bool m_Placed;

    void Awake()
    {
        StartsInLobby = startInLobby && SnakeRoomUtil.IsTestScene && spawn != null;
    }

    void OnDestroy() { StartsInLobby = false; }

    void Start()
    {
        m_Room = GetComponentInParent<SnakeRoomController>();
        if (StartsInLobby)
            PlaceAt(spawn);
    }

    /// <summary>Moves the player (the whole rig) so that their head is over this point, facing the way it faces. Keeps the rig upright.</summary>
    public static void PlaceAt(Transform target)
    {
        var cam = Camera.main;
        if (cam == null || target == null)
            return;
        Transform root = cam.transform.root;
        var controller = root.GetComponentInChildren<CharacterController>();
        bool wasOn = controller != null && controller.enabled;
        if (wasOn)
            controller.enabled = false;
        float turn = target.eulerAngles.y - cam.transform.eulerAngles.y;
        root.RotateAround(cam.transform.position, Vector3.up, turn);
        Vector3 shift = target.position - cam.transform.position;
        shift.y = 0f;
        root.position += shift;
        root.position = new Vector3(root.position.x, target.position.y, root.position.z);
        if (wasOn)
            controller.enabled = true;
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam == null || m_Room == null)
            return;
        if (!m_Placed)
        {
            m_Placed = true;
            // the room starts dark and the wand light is off (otherwise the snake wakes up by itself)
            var lumos = Wand.Instance != null ? Wand.Instance.FindSpell<LumosSpell>() : null;
            if (lumos != null && StartsInLobby)
                lumos.SetLit(false, false);
        }
        if (plug == null || plug.activeSelf)
            return;
        Vector3 p = m_Room.transform.InverseTransformPoint(cam.transform.position);
        float depth = p.z + 8.1f;                       // metres inside the room, measured from the front wall (local z = -8.1)
        if (Mathf.Abs(p.x) > 6f || p.y < -1f)
            return;
        if (depth > 0.3f && !HasEntered)
        {
            HasEntered = true;
            PlayerEntered?.Invoke();
        }
        if (!HasEntered)
            return;
        // looking back = the camera looks towards the lobby (-Z of the room)
        float lookBack = Vector3.Dot(cam.transform.forward, -m_Room.transform.forward);
        if (depth > forceCloseDepth || (depth > closeDepth && lookBack < 0.25f))
        {
            plug.SetActive(true);
            Debug.Log("[SnakeRoom 15] The player is in the room: the doorway is closed (it is a plain wall now).");
        }
    }
}
