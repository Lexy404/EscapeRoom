using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stage 6e: LIGHT FOR THE POINTS OF INTEREST + BIG TORCHES THAT NO PILLAR HIDES.
///
/// This component is added to the room by itself when the game starts (see Boot below). You do not add it, and no Unity menu has to be run.
/// Everything here happens while the game runs (nothing is saved in the scene), so it also works when the scene was not saved after 6c / 6d.
///
///  1. TORCHES: the two old wall torches (Torch_Left / Torch_Right) stood against the back wall, right behind the pillars. They are MOVED to the
///     floor, one on each side of the statue, in FRONT of the statue's pillars, made 1.85x bigger (about 2.3 m tall) with a heavy iron base.
///     Their flames are made bigger and the light stronger and farther-reaching. They keep their old behaviour (they light up a moment after Lumos,
///     and go out when the room starts over), because they are the same objects, only moved. The old brackets on the wall are hidden.
///  2. THE STATUE: two torches light it from both sides, the "from below" light of 6d is made stronger, and the statue gets a small
///     "fill light" in its material (self light) once Lumos is on, so it never stays a black shape. (6d's left / right statue lights are switched
///     off: the torches do that job now, and the room only has 8 fire-light slots, so none is wasted.)
///  3. THE GATE (always, once the room is lit), THE BOOK (after the snake turned to stone) and THE SHIELD (until it flies away): each gets its own
///     warm / cool fire light. The gate light grows when the snake is stone and again when the gate really opens.
/// All the lights are SnakeRoomFireSource objects (the room's cheap per-pixel fire lights), not Unity lights.
/// </summary>
public class SnakeRoomStage6e : MonoBehaviour
{
    // ------------------------------------------------------------ settings (changeable in the Inspector while testing)
    [Header("Torches (placed on the floor in front of the statue, room coordinates)")]
    public float torchX = 3.3f;
    public float torchZ = 5.1f;
    public float torchScale = 2.4f;
    [Tooltip("Brightness and reach of each statue torch.")]
    public float torchIntensity = 5.5f;
    public float torchRange = 13f;

    [Header("Statue fill (self light added to the statue material once the room is lit)")]
    public Color statueFill = new Color(0.20f, 0.19f, 0.16f);

    [Header("Gate / book / shield lights")]
    public float gateIntensity = 3.2f;
    public float bookIntensity = 3.0f;
    public float shieldIntensity = 2.0f;
    [Tooltip("How far (metres) the gate must have risen to count as open.")]
    public float gateOpenRise = 0.8f;

    // ------------------------------------------------------------ boot: attach this to the room when the game starts
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("SnakeRoom6e_Boot");
        go.AddComponent<SnakeRoomStage6eBoot>();
    }

    // ------------------------------------------------------------ state
    SnakeRoomController m_Room;
    Basilisk m_Basilisk;
    Transform m_Gate, m_Book, m_ShieldT;
    float m_GateClosedY;
    bool m_GateKnown;

    SnakeRoomFireSource m_GateSrc, m_BookSrc, m_ShieldSrc;
    float m_GateLevel, m_BookLevel, m_ShieldLevel, m_Fill;
    float m_LumosTime;
    bool m_KeysOn;

    readonly List<Material> m_StatueMats = new List<Material>();
    readonly List<Color> m_StatueBase = new List<Color>();
    SnakeRoomGuidance m_Guidance;
    static readonly int SelfLightId = Shader.PropertyToID("_SelfLight");

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room == null)
        {
            enabled = false;
            return;
        }
        m_Basilisk = m_Room.basilisk;
        m_Gate = m_Room.gate;
        m_Book = m_Room.book;
        m_ShieldT = m_Room.shield != null ? m_Room.shield.transform : null;
        if (m_Gate != null) { m_GateClosedY = m_Gate.position.y; m_GateKnown = true; }

        // the fire-light system must exist, or no fire source lights anything
        if (Object.FindFirstObjectByType<SnakeRoomFireLights>(FindObjectsInactive.Include) == null)
        {
            gameObject.AddComponent<SnakeRoomFireLights>();
            Debug.Log("[SnakeRoom 6e] SnakeRoomFireLights was missing in the scene, added it for this run.");
        }

        SetupTorches();
        SetupStatue();
        TuneGuidance();
        MakeLights();

        if (GetComponent<SnakeRoomShieldBody>() == null) gameObject.AddComponent<SnakeRoomShieldBody>();
        // Stage 6f: the yellow arrow card of 6e is gone; the magic sparks guide the player instead, and one pillar is moved away from the gate.
        if (GetComponent<SnakeRoomMagicGuide>() == null) gameObject.AddComponent<SnakeRoomMagicGuide>();
        if (GetComponent<SnakeRoomStage6f>() == null) gameObject.AddComponent<SnakeRoomStage6f>();
    }

    void OnDestroy()
    {
        foreach (var m in m_StatueMats)
            if (m != null) Destroy(m);
    }

    // ------------------------------------------------------------ helpers

    Transform Find(string name)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }

    Vector3 Room(float x, float y, float z) { return transform.TransformPoint(new Vector3(x, y, z)); }

    SnakeRoomFireSource MakeSource(string name, Vector3 worldPos, Color colour, float intensity, float range, float flicker)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = worldPos;
        var s = go.AddComponent<SnakeRoomFireSource>();
        s.color = colour; s.intensity = intensity; s.range = range; s.flicker = flicker;
        s.extra = 0f;
        s.enabled = false;
        return s;
    }

    static void Drive(SnakeRoomFireSource src, float level)
    {
        if (src == null) return;
        src.extra = level;
        src.enabled = level > 0.01f;
    }

    static float Approach(float value, float target, float dt, float inSeconds, float outSeconds)
    {
        float speed = target > value ? 1f / Mathf.Max(0.05f, inSeconds) : 1f / Mathf.Max(0.05f, outSeconds);
        return Mathf.MoveTowards(value, target, dt * speed);
    }

    // ------------------------------------------------------------ 1. torches

    void SetupTorches()
    {
        int moved = 0;
        foreach (float sign in new[] { -1f, 1f })
        {
            var torch = Find(sign < 0f ? "Torch_Left" : "Torch_Right");
            if (torch == null) continue;

            // the old wall brackets (they are children of the same holder) are hidden
            var holder = torch.parent;
            if (holder != null)
                foreach (Transform c in holder)
                    if (c.name == "Bracket" || c.name == "Arm")
                        c.gameObject.SetActive(false);

            torch.position = Room(sign * torchX, 0f, torchZ);
            torch.rotation = transform.rotation;                      // upright (it leaned into the room on the wall)
            torch.localScale = Vector3.one * torchScale;

            // flames must grow with the torch
            foreach (var ps in torch.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }

            // an iron base, so it reads as a standing torch
            Material iron = null;
            foreach (var r in torch.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "Rings") { iron = r.sharedMaterial; break; }
            if (iron == null)
                foreach (var r in torch.GetComponentsInChildren<MeshRenderer>(true)) { iron = r.sharedMaterial; break; }
            if (iron != null)
            {
                // sizes are in metres: a wide flat foot, a thicker stem, and a collar under the flame bowl
                AddBase(torch, "Stage6e_TorchBase_A", 0.05f, 0.75f, 0.10f, iron);
                AddBase(torch, "Stage6e_TorchBase_B", 0.22f, 0.40f, 0.25f, iron);
                AddBase(torch, "Stage6e_TorchBase_C", 1.00f, 0.30f, 0.10f, iron);
            }

            // the light
            var fx = torch.GetComponentInChildren<SnakeRoomFlameFx>(true);
            var src = torch.GetComponentInChildren<SnakeRoomFireSource>(true);
            if (src == null)
            {
                var host = fx != null ? fx.gameObject : torch.gameObject;
                src = host.AddComponent<SnakeRoomFireSource>();
                src.follow = fx;
                src.color = new Color(1f, 0.62f, 0.26f);
            }
            src.intensity = Mathf.Max(src.intensity, torchIntensity);
            src.range = Mathf.Max(src.range, torchRange);
            src.flicker = 0.25f;
            moved++;
        }
        Debug.Log("[SnakeRoom 6e] Torches moved in front of the statue: " + moved + " of 2.");
    }

    void AddBase(Transform torch, string name, float centreHeight, float diameter, float height, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.name = name;
        go.transform.SetParent(torch.parent != null ? torch.parent : transform, true);
        go.transform.position = torch.position + torch.up * centreHeight;
        go.transform.rotation = torch.rotation;
        go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);      // (a Unity cylinder is 1 wide and 2 tall)
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // ------------------------------------------------------------ 2. statue + the guidance of 6d

    void SetupStatue()
    {
        var statue = Find("SlytherinStatue");
        if (statue == null)
        {
            Debug.LogWarning("[SnakeRoom 6e] The statue (SlytherinStatue) was not found, so it gets no fill light.");
            return;
        }
        foreach (var r in statue.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.materials;                                  // own copies (the project's material files stay untouched)
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].HasProperty(SelfLightId)) continue;
                m_StatueMats.Add(mats[i]);
                m_StatueBase.Add(mats[i].GetColor(SelfLightId));
            }
        }
    }

    void TuneGuidance()
    {
        m_Guidance = GetComponentInChildren<SnakeRoomGuidance>(true);
        if (m_Guidance == null) return;
        var g = m_Guidance;
        // the torches light the statue from both sides now: 6d's left / right statue lights are not needed (saves fire-light slots)
        if (g.keyLeft != null) { g.keyLeft.extra = 0f; g.keyLeft.enabled = false; g.keyLeft = null; }
        if (g.keyRight != null) { g.keyRight.extra = 0f; g.keyRight.enabled = false; g.keyRight = null; }
        // the light from below stays, stronger and wider
        if (g.keyUnder != null) { g.keyUnder.intensity = Mathf.Max(g.keyUnder.intensity, 4.5f); g.keyUnder.range = Mathf.Max(g.keyUnder.range, 10f); }
        // the gate and the book lights are taken over by this script (it also lights the gate BEFORE the snake turns to stone)
        if (g.gateLight != null) { g.gateLight.extra = 0f; g.gateLight.enabled = false; g.gateLight = null; }
        if (g.bookLight != null) { g.bookLight.extra = 0f; g.bookLight.enabled = false; g.bookLight = null; }
    }

    // ------------------------------------------------------------ 3. gate, book, shield lights

    void MakeLights()
    {
        if (m_Gate != null)
        {
            Vector3 gl = transform.InverseTransformPoint(m_Gate.position);
            m_GateSrc = MakeSource("Stage6e_GateGlow", transform.TransformPoint(gl + new Vector3(-1.2f, 0.9f, 0f)), new Color(1f, 0.8f, 0.45f), gateIntensity, 9f, 0.08f);
        }
        if (m_Book != null)
        {
            Vector3 bl = transform.InverseTransformPoint(m_Book.position);
            m_BookSrc = MakeSource("Stage6e_BookGlow", transform.TransformPoint(bl + new Vector3(-0.45f, 1.1f, 0f)), new Color(1f, 0.78f, 0.4f), bookIntensity, 6.5f, 0.12f);
        }
        if (m_ShieldT != null)
            m_ShieldSrc = MakeSource("Stage6e_ShieldGlow", m_ShieldT.position, new Color(0.62f, 0.92f, 0.85f), shieldIntensity, 5.5f, 0.1f);
    }

    // ------------------------------------------------------------ every frame

    void Update()
    {
        if (m_Room == null || m_Basilisk == null) return;
        float dt = Time.deltaTime;
        bool inside = m_Room.PlayerInside;
        bool dead = m_Room.IsDead;
        bool awake = m_Basilisk.IsAwake;
        bool stone = m_Basilisk.IsStone;

        // "the room is lit": Lumos has been on a moment (or the snake is up). Lost when the room starts over.
        if (inside && !dead)
        {
            m_LumosTime = SnakeRoomUtil.LumosOn() ? m_LumosTime + dt : 0f;
            if (m_LumosTime >= 0.6f || awake) m_KeysOn = true;
        }
        if (dead) m_KeysOn = false;

        // statue fill
        float fillTarget = !m_KeysOn ? 0f : (stone ? 0.55f : 1f);
        float prev = m_Fill;
        m_Fill = Approach(m_Fill, fillTarget, dt, 1.5f, 1.5f);
        if (!Mathf.Approximately(prev, m_Fill))
            for (int i = 0; i < m_StatueMats.Count; i++)
                if (m_StatueMats[i] != null)
                {
                    Color b = m_StatueBase[i];
                    m_StatueMats[i].SetColor(SelfLightId, new Color(b.r + statueFill.r * m_Fill, b.g + statueFill.g * m_Fill, b.b + statueFill.b * m_Fill, b.a));
                }

        // gate: a calm light once the room is lit, stronger when the snake is stone, strongest when the gate is really open
        bool gateOpen = m_GateKnown && m_Gate != null && m_Gate.position.y - m_GateClosedY > gateOpenRise;
        float gateTarget = dead ? 0f : (gateOpen ? 1.9f : (stone ? 1.0f : (m_KeysOn ? 0.55f : 0f)));
        m_GateLevel = Approach(m_GateLevel, gateTarget, dt, 1.5f, 1.5f);
        Drive(m_GateSrc, m_GateLevel * (0.93f + 0.07f * Mathf.Sin(Time.time * 2.0f)));

        // book: after the snake turned to stone (dimmer once the book was read)
        float bookTarget = stone && !dead ? (m_Room.BookLearned ? 0.6f : 1f) : 0f;
        m_BookLevel = Approach(m_BookLevel, bookTarget, dt, 1.4f, 1.5f);
        Drive(m_BookSrc, m_BookLevel * (0.9f + 0.1f * Mathf.Sin(Time.time * 3.1f)));

        // shield: a cool light in front of it, so it can be seen, wherever it is (it follows the shield when it flies)
        if (m_ShieldSrc != null && m_ShieldT != null)
        {
            Vector3 centre = transform.TransformPoint(new Vector3(0f, transform.InverseTransformPoint(m_ShieldT.position).y, 0f));
            Vector3 toCentre = centre - m_ShieldT.position;
            toCentre.y = 0f;
            toCentre = toCentre.sqrMagnitude > 0.01f ? toCentre.normalized : transform.right;
            m_ShieldSrc.transform.position = m_ShieldT.position + toCentre * 1.0f + Vector3.up * 0.3f;
            float shieldTarget = !m_KeysOn || dead ? 0f : (stone ? 0.3f : 1f);
            m_ShieldLevel = Approach(m_ShieldLevel, shieldTarget, dt, 1.5f, 1.5f);
            Drive(m_ShieldSrc, m_ShieldLevel);
        }
    }
}

/// <summary>Waits for the room to exist (it may appear a little after the scene loads), attaches SnakeRoomStage6e to it, and removes itself.</summary>
public class SnakeRoomStage6eBoot : MonoBehaviour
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
            if (room.GetComponent<SnakeRoomStage6e>() == null)
                room.gameObject.AddComponent<SnakeRoomStage6e>();
            Destroy(gameObject);
        }
        else if (m_GiveUp <= 0f)
        {
            Destroy(gameObject);
        }
    }
}
