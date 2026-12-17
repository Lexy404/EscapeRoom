using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stage 12 (added to the room by itself when the game starts; no Unity menu to run, nothing is saved in the scene, so the scene is never overwritten):
///  THE EXIT GATE. After the snake turned to stone the gate slab (the object "Gate") rises, but the grid of bars and the two snakes that hang in the
///  opening ("GateOrnament": BarH_*, BarV_*, Serpent_*) stayed where they were: they were meant to follow the gate with a small helper script
///  (SnakeRoomFollow6), but that helper sits inside another script's file, so Unity can not find it ("Missing script" on GateOrnament) and it never ran.
///  So the gate was open, and the bars still closed the opening.
///  Now: while the gate starts to rise, the bars and the snakes shrink away to nothing (about the first metre of the rise, i.e. about one second) and
///  are switched off; the gate's own collider is switched off once the gate is high above the player's head. The frame (jambs, lintel, keystone), the book,
///  the gate's lights and the way the room ends are not touched. When the room starts over, everything is back and closed.
/// </summary>
public class SnakeRoomStage12 : MonoBehaviour
{
    [Header("Exit gate")]
    public bool fixGate = true;
    [Tooltip("The bars and snakes in the opening (an object of the room with this name).")]
    public string ornamentName = "GateOrnament";
    [Tooltip("The bars and snakes start to shrink when the gate has risen this far (metres) and are gone when it has risen shrinkEnd.")]
    public float shrinkStart = 0.05f;
    public float shrinkEnd = 1.0f;
    [Tooltip("The gate's own collider is switched off once the gate has risen this many metres (its lower edge is then above the player's head).")]
    public float colliderOffRise = 2.4f;

    SnakeRoomController m_Room;
    Transform m_Gate, m_Ornament;
    float m_GateRestY;
    bool m_RestKnown, m_Warned, m_Logged;
    Vector3 m_OrnamentScale = Vector3.one;
    Renderer[] m_Renderers;
    bool[] m_WasEnabled;
    Collider[] m_OrnamentColliders;
    bool[] m_ColliderWasEnabled;
    Collider m_GateCollider;

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room == null || !fixGate)
            enabled = false;
    }

    bool FindParts()
    {
        if (m_Room.gate == null)
            return false;
        m_Gate = m_Room.gate;
        m_GateCollider = m_Gate.GetComponent<Collider>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == ornamentName)
            {
                m_Ornament = t;
                break;
            }
        if (m_Ornament == null)
        {
            if (!m_Warned)
            {
                m_Warned = true;
                Debug.LogWarning("[SnakeRoom 12] No object named \"" + ornamentName + "\" in the room: the gate's bars were not touched.");
            }
            return false;
        }
        m_OrnamentScale = m_Ornament.localScale;
        m_Renderers = m_Ornament.GetComponentsInChildren<Renderer>(true);
        m_WasEnabled = new bool[m_Renderers.Length];
        for (int i = 0; i < m_Renderers.Length; i++)
            m_WasEnabled[i] = m_Renderers[i].enabled;
        m_OrnamentColliders = m_Ornament.GetComponentsInChildren<Collider>(true);
        m_ColliderWasEnabled = new bool[m_OrnamentColliders.Length];
        for (int i = 0; i < m_OrnamentColliders.Length; i++)
            m_ColliderWasEnabled[i] = m_OrnamentColliders[i].enabled;
        return true;
    }

    void LateUpdate()
    {
        if (m_Room == null || m_Room.basilisk == null)
            return;
        if (m_Gate == null || m_Ornament == null)
        {
            if (!FindParts())
                return;
        }
        // where the gate rests when it is shut (the room puts it back there at every reset; 3.2 m is how far the room lifts it)
        if (!m_RestKnown || !m_Room.basilisk.IsStone)
        {
            m_GateRestY = m_Room.basilisk.IsStone ? m_Gate.position.y - 3.2f : m_Gate.position.y;
            m_RestKnown = true;
        }
        float rise = m_Gate.position.y - m_GateRestY;
        float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shrinkStart, Mathf.Max(shrinkStart + 0.1f, shrinkEnd), rise));
        m_Ornament.localScale = m_OrnamentScale * Mathf.Max(0.0001f, k);
        bool shown = k > 0.02f;
        for (int i = 0; i < m_Renderers.Length; i++)
            if (m_Renderers[i] != null)
                m_Renderers[i].enabled = m_WasEnabled[i] && shown;
        for (int i = 0; i < m_OrnamentColliders.Length; i++)
            if (m_OrnamentColliders[i] != null)
                m_OrnamentColliders[i].enabled = m_ColliderWasEnabled[i] && shown;
        bool open = rise >= colliderOffRise;
        if (m_GateCollider != null)
            m_GateCollider.enabled = !open;
        if (open && !m_Logged)
        {
            m_Logged = true;
            Debug.Log("[SnakeRoom 12] Exit gate open: the gate rose " + rise.ToString("0.0") + " m, the bars and snakes in the opening are gone, the gate's collider is off.");
        }
        else if (rise < 0.05f)
            m_Logged = false;
    }

    // ---------------------------------------------------------------- boot: attach this to the room when the game starts

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        new GameObject("SnakeRoom12_Boot").AddComponent<SnakeRoomStage12Boot>();
    }
}

public class SnakeRoomStage12Boot : MonoBehaviour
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
            if (room.GetComponent<SnakeRoomStage12>() == null)
                room.gameObject.AddComponent<SnakeRoomStage12>();
            Destroy(gameObject);
        }
        else if (m_GiveUp <= 0f)
        {
            Destroy(gameObject);
        }
    }
}

/// <summary>Stage 12: a short crawling sound from inside the walls (the snake's body sliding from one hole to the statue). Uses the room's own tail sound.</summary>
public static class SnakeRoomCrawl
{
    public static void PlayAt(Vector3 position, float volume)
    {
        var go = new GameObject("SR_Crawl");
        go.transform.position = position;
        var src = go.AddComponent<AudioSource>();
        src.clip = SnakeRoomSynth.TailLoop();
        src.loop = false;
        src.spatialBlend = 1f;
        src.minDistance = 2f;
        src.maxDistance = 16f;
        src.volume = Mathf.Clamp01(volume);
        src.Play();
        go.AddComponent<SnakeRoomCrawlFade>().Begin(src, 1.6f);
    }
}

public class SnakeRoomCrawlFade : MonoBehaviour
{
    AudioSource m_Src;
    float m_Seconds, m_T, m_Volume;

    public void Begin(AudioSource src, float seconds)
    {
        m_Src = src;
        m_Seconds = Mathf.Max(0.2f, seconds);
        m_Volume = src.volume;
    }

    void Update()
    {
        if (m_Src == null)
        {
            Destroy(gameObject);
            return;
        }
        m_T += Time.deltaTime;
        float k = m_T / m_Seconds;
        m_Src.volume = m_Volume * Mathf.Clamp01(Mathf.Min(1f, (1f - k) * 3f));     // full, then the last third fades out
        if (k >= 1f)
        {
            m_Src.Stop();
            Destroy(gameObject);
        }
    }
}
