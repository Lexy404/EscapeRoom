using UnityEngine;

/// <summary>
/// Stage 6d: LIGHT THAT GUIDES. The room tells the player where to look next with light only (no arrows), following the REAL state of the game,
/// and never lights everything at full strength at once:
///   after Lumos (and before the snake appears) ... cinematic key lights on the statue's face: one from below, one warm from the left, one cool-green from the right
///   after the snake appeared ................... the cold fire bowl smoulders (SnakeRoomBowlHint, made stronger by the 6d tool); the key lights calm down a little
///   after the bowl is lit ...................... the shield and its green flames glow stronger (they are only dim before)
///   after the green flames are out ............. the pedestal glows softly (a pale, cool light and a pulsing ring) until the shield stands on it
///   after the snake turned to stone ............ golden torches by the book and the exit gate, and a golden light on the book
///   when the gate really rises ................. the exit lights grow stronger
/// All of them are SnakeRoomFireSource lights (the cheap per-pixel fire lights of the room's shaders), so there are no Unity Light components.
/// Everything is reset when the player is petrified and the room starts over.
/// </summary>
public class SnakeRoomGuidance : MonoBehaviour
{
    public SnakeRoomController room;
    public Basilisk basilisk;
    public FireBowl fireBowl;
    public GreenFlames flames;
    public ShieldTarget shield;
    public Transform gate;

    [Header("Statue key lights (after Lumos, before the snake appears)")]
    public SnakeRoomFireSource keyUnder;
    public SnakeRoomFireSource keyLeft;
    public SnakeRoomFireSource keyRight;
    [Tooltip("Lumos must be on this long (seconds) before the key lights come up (the snake wakes after 2 s of Lumos).")]
    public float keyAfterLumos = 0.6f;

    [Header("The shield and its green flames")]
    public SnakeRoomFireSource greenSource;
    [Range(0f, 1f)] public float greenBeforeFire = 0.3f;

    [Header("The pedestal (after the green flames are out)")]
    public SnakeRoomFireSource pedestalLight;
    public Renderer pedestalGlow;

    [Header("The way out (after the snake turned to stone)")]
    public SnakeRoomFlameFx[] exitTorches;
    public SnakeRoomFireSource bookLight;
    public SnakeRoomFireSource gateLight;
    [Tooltip("How far (metres) the gate must have risen to count as open.")]
    public float gateOpenRise = 0.8f;

    [Header("Speed")]
    public float fadeInSeconds = 1.2f;
    public float fadeOutSeconds = 1.5f;

    float m_LumosTime;
    bool m_KeysOn;
    float m_Key, m_Green, m_Ped, m_Book, m_Gate, m_GateBoost;
    float m_GateClosedY;
    bool m_GateKnown, m_ExitLit, m_Hooked;
    Material m_GlowMat;
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    void OnEnable() { Hook(); }

    void OnDisable()
    {
        if (room != null && m_Hooked) room.RoomReset -= OnReset;
        m_Hooked = false;
    }

    void Hook()
    {
        if (m_Hooked || room == null) return;
        room.RoomReset += OnReset;
        m_Hooked = true;
    }

    void Awake()
    {
        if (pedestalGlow != null) m_GlowMat = pedestalGlow.material;      // own copy
    }

    void Start()
    {
        if (gate != null) { m_GateClosedY = gate.position.y; m_GateKnown = true; }
    }

    void OnReset(bool teleported)
    {
        m_LumosTime = 0f;
        m_KeysOn = false;
        m_ExitLit = false;
        if (exitTorches != null)
            foreach (var t in exitTorches) if (t != null) t.PutOut(true);
        if (gate != null) { m_GateClosedY = gate.position.y; m_GateKnown = true; }      // (the controller puts the gate back first)
    }

    static float Approach(float value, float target, float dt, float inSeconds, float outSeconds)
    {
        float speed = target > value ? 1f / Mathf.Max(0.05f, inSeconds) : 1f / Mathf.Max(0.05f, outSeconds);
        return Mathf.MoveTowards(value, target, dt * speed);
    }

    static void Drive(SnakeRoomFireSource src, float level)
    {
        if (src == null) return;
        src.extra = level;
        src.enabled = level > 0.01f;
    }

    void Update()
    {
        if (room == null || basilisk == null) return;
        Hook();
        float dt = Time.deltaTime;
        bool inside = room.PlayerInside;
        bool dead = room.IsDead;
        bool awake = basilisk.IsAwake;
        bool stone = basilisk.IsStone;
        bool ending = basilisk.IsEnding;

        // ---- statue key lights: Lumos on for a moment (or the snake already awake) -> they come up and stay until the room starts over
        if (inside && !dead)
        {
            m_LumosTime = SnakeRoomUtil.LumosOn() ? m_LumosTime + dt : 0f;
            if (m_LumosTime >= keyAfterLumos || awake) m_KeysOn = true;
        }
        if (dead) m_KeysOn = false;
        float keyTarget = !m_KeysOn ? 0f : (stone ? 0.55f : (awake ? 0.8f : 1f));
        m_Key = Approach(m_Key, keyTarget, dt, fadeInSeconds, fadeOutSeconds);
        Drive(keyUnder, m_Key * (awake && !stone ? 1.0f : 1.0f));       // the one from below stays: the head comes out against it
        Drive(keyLeft, m_Key);
        Drive(keyRight, m_Key);

        // ---- the shield and its green flames: dim in the dark start, stronger once the bowl burned
        float pulse = 0.9f + 0.1f * Mathf.Sin(Time.time * 2.3f);
        float greenTarget = 0f;
        if (flames != null && !flames.Extinguished)
            greenTarget = (fireBowl != null && (fireBowl.IsLit || fireBowl.WasLit)) && awake && !ending ? 1.35f : greenBeforeFire;
        m_Green = Approach(m_Green, greenTarget, dt, 1.5f, 0.6f);
        Drive(greenSource, m_Green * pulse);

        // ---- the pedestal: once the flames are out and until the shield stands on it
        bool pedWanted = flames != null && flames.Extinguished && shield != null && !shield.IsPlaced && awake && !ending && inside && !dead;
        m_Ped = Approach(m_Ped, pedWanted ? 1f : 0f, dt, 1.6f, 1.2f);
        float ppulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 2.6f);
        Drive(pedestalLight, m_Ped * ppulse);
        if (pedestalGlow != null)
        {
            pedestalGlow.enabled = m_Ped > 0.01f;
            if (m_GlowMat != null) m_GlowMat.SetFloat(IntensityId, 1.1f * m_Ped * ppulse);
            var cam = Camera.main;
            if (cam != null && pedestalGlow.enabled)
                pedestalGlow.transform.rotation = Quaternion.LookRotation(pedestalGlow.transform.position - cam.transform.position);
        }

        // ---- the way out
        if (stone && inside && !dead && !m_ExitLit)
        {
            m_ExitLit = true;
            if (exitTorches != null)
                foreach (var t in exitTorches) if (t != null) t.Ignite();
        }
        bool gateOpen = m_GateKnown && gate != null && gate.position.y - m_GateClosedY > gateOpenRise;
        float bookTarget = stone && !dead ? (room.BookLearned ? 0.6f : 1f) : 0f;
        m_Book = Approach(m_Book, bookTarget, dt, 1.4f, 1.5f);
        Drive(bookLight, m_Book * (0.9f + 0.1f * Mathf.Sin(Time.time * 3.1f)));
        float gateTarget = stone && !dead ? 0.8f : 0f;
        m_Gate = Approach(m_Gate, gateTarget, dt, 1.4f, 1.5f);
        m_GateBoost = Approach(m_GateBoost, gateOpen && !dead ? 1f : 0f, dt, 1.5f, 1.5f);
        Drive(gateLight, m_Gate * (1f + 0.9f * m_GateBoost) * (0.92f + 0.08f * Mathf.Sin(Time.time * 2.0f)));
    }
}
