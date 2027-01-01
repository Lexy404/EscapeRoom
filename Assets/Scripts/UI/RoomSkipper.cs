using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Skipping the current part of the game, for tests and demonstrations: hold the left trigger. A ring shows up in
/// front of the eyes (see-through) and fills while the trigger is held; let go early and nothing happens. Once it is
/// full the part is done as if the player had solved it, and they stand at the entrance of the next one:
/// the opening (slideshow and forest) -> the dungeon's first room; room 1 -> room 2 (the wall sinks, Leviosa is known);
/// room 2 -> before room 3 (Incendio is known, the bridge lies, the door is open); room 3 -> the lock melts;
/// room 3 solved, or the spider cave -> the queen lies dead, Glacius's book still on her chest (touch it to learn the
/// spell), and the cracked wall to room 4 still stands (rocks thrown at it break it). That is the last skip: once she
/// is dead, holding the trigger does nothing.
/// </summary>
public class RoomSkipper : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private IntroSequence intro;
    [SerializeField] private Transform dungeon;

    [Header("Rooms' stories: switched off when their room is skipped")]
    [SerializeField] private Room1Story room1Story;
    [SerializeField] private Room2Story room2Story;

    [Header("Room 1")]
    [SerializeField] private CrystalSequenceLock crystals;
    [SerializeField] private SerpentDoor room1Door;
    [SerializeField] private SpellBook leviosaBook;
    [SerializeField] private SinkingWall wall;
    [Tooltip("Where room 2 starts (in front of the sinking wall).")]
    [SerializeField] private Transform room2Start;

    [Header("Room 2")]
    [SerializeField] private CeilingCollapse collapse;
    [SerializeField] private StoneBridge bridge;
    [SerializeField] private SpellBook incendioBook;
    [SerializeField] private Burnable roots;
    [SerializeField] private SerpentDoor room2Door;
    [Tooltip("In the passage before room 3 (dungeon space).")]
    [SerializeField] private Vector3 room3Start = new Vector3(0f, 0f, 28.8f);
    [Tooltip("Room 3 begins at this z (dungeon space).")]
    [SerializeField] private float room3Z = 29.9f;

    [Header("Room 3")]
    [SerializeField] private ProphecyDoorLock prophecyLock;
    [SerializeField] private HallSpirits spirits;
    [Tooltip("Before the north door (dungeon space).")]
    [SerializeField] private Vector3 room3End = new Vector3(0f, 0f, 68.4f);

    [Header("The spider cave (behind room 3's north door)")]
    [Tooltip("The cave begins at this z (the cave's space).")]
    [SerializeField] private float caveZ = 70.4f;
    [Tooltip("How far from the dead queen the player stands after the cave is skipped.")]
    [SerializeField] private float queenDistance = 4f;
    [Tooltip("Testing (devStartAtGate): how far in front of the broken wall to room 4 the player stands.")]
    [SerializeField] private float passageDistance = 1.3f;

    [Header("Testing")]
    [Tooltip("Builds for testing the way to room 4: on start, skip everything up to the broken wall by itself.")]
    [SerializeField] private bool devStartAtGate;

    [Header("Look")]
    [SerializeField] private float holdSeconds = 2f;
    [SerializeField] private float distance = 1.2f;
    [SerializeField] private float radius = 0.09f;
    [SerializeField] private float thickness = 0.022f;
    [SerializeField] private Color ringColor = new Color(1f, 0.85f, 0.5f);
    [SerializeField] private Material panelMaterial;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Material fontMaterial;
    [SerializeField] private string label = "דילוג";

    const int Segments = 64;

    InputAction m_Hold;
    Transform m_Root;
    Mesh m_Fill;
    Material m_BackMaterial, m_FillMaterial;
    TextMeshPro m_Label;
    float m_Held, m_Alpha, m_Flash;
    bool m_Busy, m_NeedRelease, m_AtGate;
    SpiderSwarm m_Swarm;

    /// <summary>The room to play again after the scene is loaded once more (0: none). Kept over the reload.</summary>
    public static int ReplayRoom;

    /// <summary>0 in the opening (pictures, forest), else the room the player is in (1..3).</summary>
    public int CurrentRoom
    {
        get
        {
            if (intro == null || !intro.InDungeon) // the opening, or being moved (a fall, a skip)
                return 0;
            var cam = Camera.main;
            if (cam == null || dungeon == null || !dungeon.gameObject.activeInHierarchy)
                return 0;
            var head = dungeon.InverseTransformPoint(cam.transform.position);
            if (head.z >= room3Z)
                return 3;
            if (room2Start != null && head.z >= dungeon.InverseTransformPoint(room2Start.position).z - 2f)
                return 2;
            return 1;
        }
    }

    void Start()
    {
        if (devStartAtGate)
            StartCoroutine(SkipToGate());
    }

    /// <summary>Skips part after part, as if the trigger were held each time, until the player stands before the broken
    /// wall to room 4, Glacius known.</summary>
    IEnumerator SkipToGate()
    {
        for (int i = 0; i < 8 && !m_AtGate; i++)
        {
            while (m_Busy || !CanSkip())
                yield return null;
            yield return new WaitForSeconds(0.5f);
            yield return Skip(true);
        }
    }

    void OnEnable()
    {
        m_Hold = new InputAction("SkipRoom", InputActionType.Button);
        m_Hold.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        m_Hold.AddBinding("<Keyboard>/k");
        m_Hold.Enable();
    }

    void OnDisable()
    {
        if (m_Hold == null)
            return;
        m_Hold.Disable();
        m_Hold.Dispose();
        m_Hold = null;
    }

    void OnDestroy()
    {
        if (m_Root != null)
            Destroy(m_Root.gameObject);
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        bool pressed = m_Hold != null && m_Hold.IsPressed();
        // The trigger also confirms in the game menu: a hold that began there doesn't count.
        if (GameMenu.IsOpen)
            m_NeedRelease = true;
        else if (!pressed)
            m_NeedRelease = false;
        bool held = pressed && !m_NeedRelease && !m_Busy && CanSkip() && !QueenDead();
        if (held)
            m_Held += dt;
        else if (m_Flash <= 0f)
            m_Held = 0f;
        float k = Mathf.Clamp01(m_Held / holdSeconds);
        if (held && k >= 1f)
        {
            m_Flash = 0.5f;
            StartCoroutine(Skip());
        }
        m_Flash = Mathf.Max(0f, m_Flash - dt);
        float target = held || m_Flash > 0f ? 1f : 0f;
        m_Alpha = Mathf.MoveTowards(m_Alpha, target, dt * (target > 0f ? 8f : 4f));
        if (m_Alpha <= 0f)
        {
            if (m_Root != null)
                m_Root.gameObject.SetActive(false);
            return;
        }
        if (m_Root == null)
            Build();
        m_Root.gameObject.SetActive(true);
        Follow();
        Arc(m_Fill, m_Flash > 0f ? 1f : k);
        float flash = m_Flash > 0f ? 1f + m_Flash : 1f;
        m_BackMaterial.color = new Color(0f, 0f, 0f, 0.35f * m_Alpha);
        m_FillMaterial.color = new Color(ringColor.r * flash, ringColor.g * flash, ringColor.b * flash, 0.75f * m_Alpha);
        m_Label.text = Loc.T(label);
        m_Label.isRightToLeftText = Loc.RightToLeft;
        m_Label.color = new Color(ringColor.r, ringColor.g, ringColor.b, 0.8f * m_Alpha);
    }

    bool CanSkip() => intro != null && (intro.InIntro || intro.CanMovePlayer);

    /// <summary>The queen is dead (killed or skipped): nothing is left to skip.</summary>
    bool QueenDead()
    {
        if (m_Swarm == null)
            m_Swarm = FindAnyObjectByType<SpiderSwarm>(FindObjectsInactive.Include);
        return m_Swarm != null && m_Swarm.Queen != null && !m_Swarm.Queen.Alive;
    }

    // ---------------------------------------------------------------- the skip

    /// <summary>toGate (testing): the cave's skip also takes the book and breaks the wall, and ends before it.</summary>
    IEnumerator Skip(bool toGate = false)
    {
        m_Busy = true;
        m_Held = 0f;
        var hud = GameHUD.Instance;
        if (intro.InIntro)
        {
            intro.SkipIntro();
        }
        else
        {
            MusicDirector.Instance.Stop(); // the skipped room's music fades out with it
            var head = Camera.main != null ? dungeon.InverseTransformPoint(Camera.main.transform.position) : Vector3.zero;
            var cave = InCave();
            // Room 3 already solved (standing before its north door, or in the tunnel): the next part is the cave.
            if (cave == null && head.z >= room3Z && prophecyLock != null && prophecyLock.IsSolved)
                cave = FindAnyObjectByType<SpiderSwarm>(FindObjectsInactive.Include);
            // Past room 2's door (or already in the hall): the next part is room 3.
            bool inRoom3 = head.z >= room3Z || room2Door != null && room2Door.IsOpen;
            bool room1Done = wall == null || wall.IsOpen || wall.IsOpening;
            if (cave != null)
            {
                var wall = cave.GetComponentInChildren<QueenWall>(true);
                var queen = cave.Queen;
                // testing: right before the broken wall to room 4, facing it
                var point = wall != null ? wall.Center + Flat(wall.Normal) * passageDistance : Camera.main.transform.position;
                var forward = wall != null ? -Flat(wall.Normal) : dungeon.forward;
                if (!toGate && queen != null)
                {
                    // on the cave's side of the queen, facing her: the cracked wall is behind her
                    var home = cave.QueenHome;
                    if (wall != null)
                        forward = Flat(wall.Center - home);
                    point = home - forward * queenDistance;
                }
                point.y = cave.transform.position.y;
                yield return intro.MovePlayer(point, forward, () =>
                {
                    // The cave sleeps (RoomCulling) while the player is in room 3: wake it before it is solved.
                    for (var t = cave.transform; t != null; t = t.parent)
                        if (!t.gameObject.activeSelf)
                            t.gameObject.SetActive(true);
                    cave.SkipNow(toGate);
                    if (toGate && queen != null)
                        queen.TakeBookNow(); // Glacius known, the book gone from her chest
                });
                m_AtGate = true;
            }
            else if (inRoom3)
                yield return intro.MovePlayer(dungeon.TransformPoint(room3End), dungeon.forward, SolveRoom3);
            else if (!room1Done)
                yield return intro.MovePlayer(room2Start.position, room2Start.forward, SolveRoom1);
            else
                yield return intro.MovePlayer(dungeon.TransformPoint(room3Start), dungeon.forward, SolveRoom2);
            if (hud != null)
            {
                hud.ClearMessages();
                hud.CompleteObjectives(GameHUD.PriorityRoom);
            }
        }
        yield return new WaitForSeconds(1f);
        m_Busy = false;
    }

    /// <summary>The cave's swarm if the player is inside the spider cave (past room 3's north door), else null.</summary>
    SpiderSwarm InCave()
    {
        var cam = Camera.main;
        if (cam == null)
            return null;
        var swarm = FindAnyObjectByType<SpiderSwarm>();
        if (swarm == null || !swarm.isActiveAndEnabled)
            return null;
        return swarm.transform.InverseTransformPoint(cam.transform.position).z >= caveZ ? swarm : null;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
    }

    // ---------------------------------------------------------------- playing a room again (GameMenu)

    /// <summary>Plays a room again from its start: the scene is loaded anew (every puzzle as it was), the rooms
    /// before it solved.</summary>
    public void Replay(int room)
    {
        if (m_Busy)
            return;
        StartCoroutine(ReplayRoutine(room));
    }

    IEnumerator ReplayRoutine(int room)
    {
        m_Busy = true;
        if (intro != null)
            yield return intro.FadeOutForReload();
        ReplayRoom = Mathf.Clamp(room, 1, 3);
        if (GameHUD.Instance != null)
            GameHUD.Instance.ClearMessages();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>After the reload, while the screen is black: the rooms before the one played again are solved; the
    /// point where it starts.</summary>
    public void PrepareReplay(ref Vector3 point, ref Vector3 forward)
    {
        if (ReplayRoom >= 2)
        {
            SolveRoom1();
            point = room2Start.position;
            forward = room2Start.forward;
        }
        if (ReplayRoom >= 3)
        {
            SolveRoom2();
            point = dungeon.TransformPoint(room3Start);
            forward = dungeon.forward;
        }
        if (ReplayRoom >= 2 && GameHUD.Instance != null)
            GameHUD.Instance.CompleteObjectives(GameHUD.PriorityRoom);
        Debug.Log("[RoomSkipper] Playing room " + ReplayRoom + " again.");
    }

    void SolveRoom1()
    {
        if (room1Story != null)
            room1Story.enabled = false;
        var ambience = FindAnyObjectByType<Room1Ambience>(FindObjectsInactive.Include);
        if (ambience != null)
            ambience.SkipMusic();
        if (crystals != null)
            crystals.Solve();
        if (room1Door != null)
            room1Door.SetOpenNow();
        if (leviosaBook != null)
            leviosaBook.LearnNow();
        if (wall != null)
            wall.OpenNow();
        Debug.Log("[RoomSkipper] Room 1 skipped.");
    }

    void SolveRoom2()
    {
        if (room1Story != null)
            room1Story.enabled = false;
        if (room2Story != null)
            room2Story.enabled = false;
        if (wall != null)
            wall.OpenNow();
        if (leviosaBook != null)
            leviosaBook.LearnNow();
        if (collapse != null)
            collapse.SkipNow();
        if (bridge != null)
            bridge.SolveNow();
        if (incendioBook != null)
            incendioBook.LearnNow();
        if (roots != null && !roots.IsBurning && !roots.IsBurnt)
            roots.Ignite(roots.transform.position);
        if (room2Door != null)
            room2Door.SetOpenNow();
        Debug.Log("[RoomSkipper] Room 2 skipped.");
    }

    void SolveRoom3()
    {
        if (spirits != null)
        {
            foreach (var spirit in spirits.GetComponentsInChildren<ShadowSpirit>(true))
                spirit.gameObject.SetActive(false);
            spirits.enabled = false;
        }
        if (prophecyLock != null)
            prophecyLock.Solve();
        Debug.Log("[RoomSkipper] Room 3 skipped.");
    }

    // ---------------------------------------------------------------- the ring

    void Build()
    {
        m_Root = new GameObject("SkipRing").transform;
        var shader = Shader.Find("EscapeRoom/HUDPanel");
        m_BackMaterial = panelMaterial != null ? new Material(panelMaterial) : new Material(shader);
        m_BackMaterial.mainTexture = Texture2D.whiteTexture;
        m_BackMaterial.renderQueue = 4100;
        m_FillMaterial = new Material(m_BackMaterial) { renderQueue = 4101 };

        var back = new Mesh { name = "SkipRingBack" };
        Arc(back, 1f);
        Part("Back", back, m_BackMaterial);
        m_Fill = new Mesh { name = "SkipRingFill" };
        m_Fill.MarkDynamic();
        Part("Fill", m_Fill, m_FillMaterial);

        var go = new GameObject("Label");
        go.transform.SetParent(m_Root, false);
        go.transform.localPosition = new Vector3(0f, -radius - 0.045f, 0f);
        m_Label = go.AddComponent<TextMeshPro>();
        if (font != null)
            m_Label.font = font;
        if (fontMaterial != null)
            m_Label.fontSharedMaterial = fontMaterial;
        m_Label.fontSize = 0.32f;
        m_Label.alignment = TextAlignmentOptions.Center;
        m_Label.textWrappingMode = TextWrappingModes.NoWrap;
        m_Label.rectTransform.sizeDelta = new Vector2(0.5f, 0.06f);
        m_Label.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void Part(string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(m_Root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    /// <summary>The ring from the top, clockwise, this much of it (0..1).</summary>
    void Arc(Mesh mesh, float amount)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(Segments * amount));
        var v = new Vector3[(n + 1) * 2];
        var uv = new Vector2[v.Length];
        var t = new int[n * 6];
        float inner = radius - thickness * 0.5f, outer = radius + thickness * 0.5f;
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.Min(i / (float)Segments, amount) * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
            v[i * 2] = dir * inner;
            v[i * 2 + 1] = dir * outer;
            uv[i * 2] = new Vector2(0.5f, 0.5f);
            uv[i * 2 + 1] = new Vector2(0.5f, 0.5f);
        }
        for (int i = 0; i < n; i++)
        {
            int a = i * 2;
            t[i * 6] = a; t[i * 6 + 1] = a + 1; t[i * 6 + 2] = a + 2;
            t[i * 6 + 3] = a + 2; t[i * 6 + 4] = a + 1; t[i * 6 + 5] = a + 3;
        }
        mesh.Clear();
        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = amount > 0.001f ? t : new int[0];
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
    }

    /// <summary>In front of the eyes, a little below the middle, upright.</summary>
    void Follow()
    {
        var cam = Camera.main;
        if (cam == null)
            return;
        var f = cam.transform.forward;
        var pos = cam.transform.position + f * distance - cam.transform.up * 0.08f;
        m_Root.SetPositionAndRotation(pos, Quaternion.LookRotation(f, cam.transform.up));
    }
}
