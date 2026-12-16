using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's HUD in VR, built at runtime and drawn on top of the world:
///  - a message panel low in the view for the player's thoughts, things they read and things that speak
///    (<see cref="ShowMessage"/>). A message stays until the player presses A/B/X/Y (or Space/Enter), 8 s at most;
///    messages queue up.
///  - the tasks panel in the top-right corner: a titled plate with a numbered list under it, sorted by
///    priority (room tasks above the main goal above the story goal, see the Priority constants).
///    New tasks are announced big in the middle of the view, then fly into their place in the list.
/// The HUD lazily follows the head's rotation (more comfortable in VR than text glued to the face) and
/// exactly follows its position. Hebrew text is laid out right-to-left.
/// </summary>
public class GameHUD : MonoBehaviour
{
    public enum MessageStyle { Normal, Thought }

    /// <summary>Story goal, e.g. "reunite with your class".</summary>
    public const int PriorityStory = 10;
    /// <summary>The main goal of the game, e.g. "escape the dungeon".</summary>
    public const int PriorityMain = 20;
    /// <summary>Local tasks of the current room.</summary>
    public const int PriorityRoom = 30;

    public static GameHUD Instance { get; private set; }

    [Header("Fonts (overlay materials draw on top of the world)")]
    [SerializeField] private TMP_FontAsset messageFont;
    [SerializeField] private Material messageFontMaterial;
    [SerializeField] private TMP_FontAsset headingFont;
    [SerializeField] private Material headingFontMaterial;
    [SerializeField] private Material panelMaterial;
    [Tooltip("Text is Hebrew: laid out right to left.")]
    [SerializeField] private bool rightToLeft = true;

    [Header("Texts")]
    [SerializeField] private string tasksTitle = "משימות";
    [SerializeField] private string continueHint = "לחצו A / X כדי להמשיך";

    [Header("Message panel (angles in degrees from the view centre, sizes in meters)")]
    [SerializeField] private float distance = 1.5f;
    [SerializeField] private float messagePitch = -21f;
    [SerializeField] private float messageWidth = 1.15f;
    [SerializeField] private float messageFontSize = 0.6f;
    [SerializeField] private float hintFontSize = 0.34f;
    [Tooltip("A message can't be dismissed sooner than this (so a press meant for something else doesn't skip it).")]
    [SerializeField] private float minSecondsBeforeDismiss = 0.7f;
    [Tooltip("A message nobody has closed goes away by itself after this long.")]
    [SerializeField] private float maxSecondsOnScreen = 8f;

    [Header("Tasks panel")]
    [Tooltip("Where the top centre of the tasks panel sits: yaw right, pitch up.")]
    [SerializeField] private Vector2 tasksAngles = new Vector2(18f, 18f);
    [SerializeField] private float tasksWidth = 0.6f;
    [SerializeField] private float taskFontSize = 0.32f;
    [SerializeField] private float titleFontSize = 0.42f;
    [SerializeField] private float announceFontSize = 1.5f;
    [SerializeField] private float announcePitch = 4f;
    [SerializeField] private float announceHoldSeconds = 2.4f;

    [Header("Motion")]
    [SerializeField] private float followSpeed = 3.5f;
    [Tooltip("Beyond this angle off the view the HUD catches up much faster.")]
    [SerializeField] private float catchUpAngle = 28f;

    [Header("Colours")]
    [SerializeField] private Color messageColor = new Color(0.97f, 0.95f, 0.9f);
    [SerializeField] private Color thoughtColor = new Color(0.82f, 0.88f, 1f);
    [SerializeField] private Color taskColor = new Color(0.97f, 0.94f, 0.87f);
    [SerializeField] private Color accentColor = new Color(1f, 0.82f, 0.45f);
    [SerializeField] private Color completedColor = new Color(0.6f, 0.95f, 0.65f);
    [SerializeField] private Color panelColor = new Color(0.02f, 0.03f, 0.06f, 0.8f);
    [SerializeField] private Color titlePanelColor = new Color(0.2f, 0.13f, 0.04f, 0.9f);
    [SerializeField] private Color borderColor = new Color(1f, 0.82f, 0.45f, 0.75f);

    // Layout constants (meters, in the panel's plane).
    const float Pad = 0.03f;
    const float Border = 0.006f;
    const float Corner = 0.03f;
    const float TitleHeight = 0.085f;
    const float TitleGap = 0.014f;
    const float RowGap = 0.02f;
    const float BadgeSize = 0.05f;
    const float BadgeGap = 0.018f;
    const float AnnounceMaxWidth = 1.6f;

    // Draw order (all HUD layers ignore depth; the queue decides what's on top; text is 4002).
    const int QueueBorder = 3998;
    const int QueuePanel = 3999;
    const int QueueBadge = 4000;

    class Objective
    {
        public string id;
        public int priority;
        public int order;
        public bool done;
        public bool flying;
        public bool placed;
        public TextMeshPro text;
        public Panel badge;
        public TextMeshPro number;
        public float textHeight;
        public float height;
        public float y, targetY;
        public float alpha = 1f;
        public float badgeAlpha = 1f;
    }

    struct Message
    {
        public string text;
        public float seconds;
        public MessageStyle style;
    }

    Transform m_Root;
    Transform m_Camera;
    bool m_Visible = true;

    // Message panel.
    Transform m_MessagePanel;
    Panel m_MessageBorder, m_MessageBackground;
    TextMeshPro m_MessageText, m_Hint;
    readonly Queue<Message> m_Messages = new Queue<Message>();
    Coroutine m_MessageRoutine;
    InputAction m_Continue;
    bool m_ContinuePressed;
    string m_MessageOnScreen;
    bool m_Skip; // close the message on screen now

    // Tasks panel.
    Transform m_Tasks;
    Panel m_TitlePlate, m_TitleBorder, m_ListPanel, m_ListBorder;
    TextMeshPro m_Title;
    readonly List<Objective> m_Objectives = new List<Objective>();
    int m_NextOrder;
    float m_GroupAlpha;
    float m_ListHeight, m_ListTargetHeight;
    float m_LineHeight;

    public bool IsShowingMessage => m_MessageRoutine != null;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        Build();
    }

    void OnEnable()
    {
        m_Continue = new InputAction("HUDContinue", InputActionType.Button);
        m_Continue.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        m_Continue.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
        m_Continue.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
        m_Continue.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
        m_Continue.AddBinding("<Keyboard>/space");
        m_Continue.AddBinding("<Keyboard>/enter");
        m_Continue.performed += OnContinue;
        m_Continue.Enable();
    }

    void OnDisable()
    {
        if (m_Continue == null)
            return;
        m_Continue.performed -= OnContinue;
        m_Continue.Disable();
        m_Continue.Dispose();
        m_Continue = null;
    }

    void OnContinue(InputAction.CallbackContext _) => m_ContinuePressed = true;

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        if (m_Root != null)
            Destroy(m_Root.gameObject);
    }

    // ---------------------------------------------------------------- public API

    /// <summary>
    /// Shows a line in the message panel, queued after the current one. By default it stays until the player
    /// presses a button (or <see cref="maxSecondsOnScreen"/> have passed); seconds &gt; 0 hides it by itself after that long instead.
    /// </summary>
    public void ShowMessage(string text, float seconds = 0f, MessageStyle style = MessageStyle.Normal)
    {
        if (string.IsNullOrEmpty(text))
            return;
        m_Messages.Enqueue(new Message { text = text, seconds = seconds, style = style });
        if (m_MessageRoutine == null)
            m_MessageRoutine = StartCoroutine(MessageLoop());
    }

    /// <summary>Something that cannot wait: takes the place of the message on screen at once, before any queued ones.</summary>
    public void ShowUrgent(string text, float seconds, MessageStyle style = MessageStyle.Normal)
    {
        var waiting = m_Messages.ToArray();
        m_Messages.Clear();
        bool cutIn = m_MessageRoutine != null;
        ShowMessage(text, seconds, style);
        foreach (var message in waiting)
            m_Messages.Enqueue(message);
        if (cutIn)
            m_Skip = true;
    }

    /// <summary>Closes the message on screen, as if the player had pressed the button.</summary>
    public void DismissMessage() => m_ContinuePressed = true;

    /// <summary>Closes the message on screen and forgets the queued ones (the moment they were about has passed).</summary>
    public void ClearMessages()
    {
        m_Messages.Clear();
        if (m_MessageRoutine != null)
            m_Skip = true;
    }

    /// <summary>Closes this message if it is the one on screen (it no longer applies).</summary>
    public void DismissMessage(string text)
    {
        if (m_MessageRoutine != null && m_MessageOnScreen == text)
            m_Skip = true;
    }

    /// <summary>
    /// Adds a task. Higher priority goes higher in the list (see the Priority constants); equal priorities keep
    /// the order they were given in. announce: shown big in the middle first, then flies into the list.
    /// </summary>
    public void AddObjective(string id, string text, int priority = PriorityStory, bool announce = true)
    {
        if (FindObjective(id) != null)
            return;
        var o = new Objective { id = id, priority = priority, order = m_NextOrder++ };
        // Created under the (always active) root so TextMeshPro is initialised and can measure itself.
        o.text = CreateText("Task_" + id, m_Root, messageFont, messageFontMaterial, taskColor);
        o.text.text = text;
        o.badge = new Panel("Badge_" + id, m_Tasks, panelMaterial, CircleTexture(), QueueBadge);
        o.badge.SetSize(BadgeSize, BadgeSize, BadgeSize * 0.5f);
        o.badge.SetColor(accentColor);
        o.number = CreateText("Number_" + id, o.badge.transform, headingFont, headingFontMaterial, new Color(0.12f, 0.08f, 0.02f));
        o.number.isRightToLeftText = false;
        o.number.fontSize = taskFontSize * 0.95f;
        o.number.alignment = TextAlignmentOptions.Center;
        o.number.rectTransform.sizeDelta = new Vector2(BadgeSize, BadgeSize);
        o.number.transform.localPosition = new Vector3(0f, 0.002f, -0.001f);
        Measure(o);
        m_Objectives.Add(o);
        Layout();
        if (announce)
            StartCoroutine(Announce(o));
        else
            Land(o);
    }

    /// <summary>Marks a task as done: it turns green, is struck through and leaves the list.</summary>
    public void CompleteObjective(string id)
    {
        var o = FindObjective(id);
        if (o == null || o.done)
            return;
        o.done = true;
        StartCoroutine(CompleteRoutine(o));
    }

    /// <summary>Moves a task up or down the list (e.g. the story goal becomes secondary in the dungeon).</summary>
    public void SetObjectivePriority(string id, int priority)
    {
        var o = FindObjective(id);
        if (o == null || o.priority == priority)
            return;
        o.priority = priority;
        Layout();
    }

    public void SetObjectiveText(string id, string text)
    {
        var o = FindObjective(id);
        if (o == null)
            return;
        o.text.text = text;
        Measure(o);
        if (!o.flying)
            o.text.rectTransform.sizeDelta = new Vector2(TaskTextWidth, o.textHeight + 0.01f);
        Layout();
    }

    public bool HasObjective(string id) => FindObjective(id) != null;

    /// <summary>Hides or shows the whole HUD (e.g. during cutscenes).</summary>
    public void SetVisible(bool visible)
    {
        m_Visible = visible;
        if (m_Root != null)
            m_Root.gameObject.SetActive(visible);
    }

    // ---------------------------------------------------------------- building

    void Build()
    {
        m_Root = new GameObject("HUD_Root").transform;
        DontDestroyOnLoad(m_Root.gameObject);
        var circle = CircleTexture();
        var ring = RingTexture(Border / (Corner + Border));

        // Message panel.
        m_MessagePanel = new GameObject("MessagePanel").transform;
        m_MessagePanel.SetParent(m_Root, false);
        Place(m_MessagePanel, 0f, messagePitch, distance);
        m_MessageBorder = new Panel("Border", m_MessagePanel, panelMaterial, ring, QueueBorder);
        m_MessageBorder.SetColor(borderColor);
        m_MessageBackground = new Panel("Background", m_MessagePanel, panelMaterial, circle, QueuePanel);
        m_MessageBackground.SetColor(panelColor);
        m_MessageText = CreateText("MessageText", m_MessagePanel, messageFont, messageFontMaterial, messageColor);
        m_MessageText.fontSize = messageFontSize;
        m_MessageText.alignment = TextAlignmentOptions.Top;
        m_MessageText.rectTransform.pivot = new Vector2(0.5f, 1f);
        m_Hint = CreateText("Hint", m_MessagePanel, messageFont, messageFontMaterial, accentColor);
        m_Hint.text = continueHint;
        m_Hint.fontSize = hintFontSize;
        m_Hint.alignment = TextAlignmentOptions.BottomLeft;
        m_Hint.rectTransform.pivot = new Vector2(0f, 0f);
        m_Hint.rectTransform.sizeDelta = new Vector2(messageWidth * 0.6f, 0.06f);
        m_MessagePanel.gameObject.SetActive(false);

        // Tasks panel: a title plate and the list panel under it.
        m_Tasks = new GameObject("Tasks").transform;
        m_Tasks.SetParent(m_Root, false);
        Place(m_Tasks, tasksAngles.x, tasksAngles.y, distance);
        m_TitleBorder = new Panel("TitleBorder", m_Tasks, panelMaterial, ring, QueueBorder);
        m_TitleBorder.SetColor(borderColor);
        m_TitleBorder.SetSize(tasksWidth + Border * 2f, TitleHeight + Border * 2f, Corner + Border);
        m_TitleBorder.transform.localPosition = new Vector3(0f, -TitleHeight * 0.5f, 0f);
        m_TitlePlate = new Panel("TitlePlate", m_Tasks, panelMaterial, circle, QueuePanel);
        m_TitlePlate.SetColor(titlePanelColor);
        m_TitlePlate.SetSize(tasksWidth, TitleHeight, Corner);
        m_TitlePlate.transform.localPosition = new Vector3(0f, -TitleHeight * 0.5f, 0f);
        m_Title = CreateText("Title", m_Tasks, headingFont, headingFontMaterial, accentColor);
        m_Title.text = tasksTitle;
        m_Title.fontSize = titleFontSize;
        m_Title.alignment = TextAlignmentOptions.Center;
        m_Title.rectTransform.sizeDelta = new Vector2(tasksWidth, TitleHeight);
        m_Title.transform.localPosition = new Vector3(0f, -TitleHeight * 0.5f, -0.001f);
        m_ListBorder = new Panel("ListBorder", m_Tasks, panelMaterial, ring, QueueBorder);
        m_ListBorder.SetColor(borderColor);
        m_ListPanel = new Panel("ListPanel", m_Tasks, panelMaterial, circle, QueuePanel);
        m_ListPanel.SetColor(panelColor);

        // Height of one line of task text, to centre the number badges on the first line.
        m_Title.fontSize = taskFontSize;
        m_LineHeight = m_Title.GetPreferredValues("א", 1f, 1f).y;
        m_Title.fontSize = titleFontSize;

        m_GroupAlpha = 0f;
        ApplyTasks(1f);
    }

    static void Place(Transform t, float yaw, float pitch, float dist)
    {
        var dir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
        t.localPosition = dir * dist;
        t.localRotation = Quaternion.LookRotation(dir, Vector3.up); // faces the viewer
    }

    TextMeshPro CreateText(string name, Transform parent, TMP_FontAsset font, Material material, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshPro>();
        if (font != null)
            text.font = font;
        if (material != null)
            text.fontSharedMaterial = material;
        text.isRightToLeftText = rightToLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.color = color;
        text.richText = false;
        var renderer = text.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return text;
    }

    static Texture2D s_Circle;

    /// <summary>
    /// A white anti-aliased disc. Drawn 9-sliced at its centre it gives a rounded rectangle with crisp corners
    /// of any size (see <see cref="Panel"/>); unsliced it is a circle.
    /// </summary>
    public static Texture2D CircleTexture()
    {
        if (s_Circle != null)
            return s_Circle;
        const int size = 128;
        s_Circle = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HUDCircle" };
        var pixels = new Color[size * size];
        float c = size * 0.5f, r = size * 0.5f - 1f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f));
            }
        s_Circle.SetPixels(pixels);
        s_Circle.Apply(false, true);
        return s_Circle;
    }

    static Texture2D s_Ring;

    /// <summary>
    /// Like <see cref="CircleTexture"/> but only the rim (thickness as a fraction of the radius) is opaque:
    /// 9-sliced it draws just the outline of a rounded rectangle whose corner radius is the slice size.
    /// </summary>
    public static Texture2D RingTexture(float thickness)
    {
        if (s_Ring != null)
            return s_Ring;
        const int size = 128;
        s_Ring = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HUDRing" };
        var pixels = new Color[size * size];
        float c = size * 0.5f, r = size * 0.5f - 1f, inner = r - thickness * size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                float a = Mathf.Clamp01(r - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        s_Ring.SetPixels(pixels);
        s_Ring.Apply(false, true);
        return s_Ring;
    }

    /// <summary>A soft-edged box (alpha falls off near the borders), e.g. behind subtitles.</summary>
    public static Texture2D SoftPanelTexture()
    {
        const int w = 128, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HUDSoftPanel" };
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fx = Mathf.Min(x + 0.5f, w - x - 0.5f) / (w * 0.12f);
                float fy = Mathf.Min(y + 0.5f, h - y - 0.5f) / (h * 0.35f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fx)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fy));
                pixels[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }

    /// <summary>A rounded rectangle quad (9-sliced disc texture) with its own material instance for colour/alpha.</summary>
    sealed class Panel
    {
        public readonly Transform transform;
        readonly Mesh m_Mesh;
        readonly Material m_Material;
        readonly Vector3[] m_Vertices = new Vector3[16];
        Color m_Color = Color.white;
        float m_Alpha = 1f;
        Vector3 m_Size = new Vector3(-1f, -1f, -1f);

        public Panel(string name, Transform parent, Material template, Texture texture, int queue)
        {
            var go = new GameObject(name);
            transform = go.transform;
            transform.SetParent(parent, false);
            m_Mesh = new Mesh { name = name };
            m_Mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            m_Material = template != null ? new Material(template) : new Material(Shader.Find("EscapeRoom/HUDPanel"));
            m_Material.mainTexture = texture;
            m_Material.mainTextureScale = Vector2.one;
            m_Material.mainTextureOffset = Vector2.zero;
            m_Material.renderQueue = queue;
            renderer.sharedMaterial = m_Material;

            SetSize(0.1f, 0.1f, 0.02f);
            float[] us = { 0f, 0.5f, 0.5f, 1f };
            var uv = new Vector2[16];
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++)
                    uv[j * 4 + i] = new Vector2(us[i], us[j]);
            var tris = new int[54];
            int t = 0;
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    int a = j * 4 + i;
                    tris[t++] = a; tris[t++] = a + 4; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = a + 4; tris[t++] = a + 5;
                }
            m_Mesh.uv = uv;
            m_Mesh.triangles = tris;
            m_Mesh.RecalculateBounds();
        }

        public void SetSize(float w, float h, float radius)
        {
            var size = new Vector3(w, h, radius);
            if ((size - m_Size).sqrMagnitude < 1e-10f)
                return;
            m_Size = size;
            float r = Mathf.Max(0f, Mathf.Min(radius, w * 0.5f, h * 0.5f));
            float x0 = -w * 0.5f, x1 = x0 + r, x3 = w * 0.5f, x2 = x3 - r;
            float y0 = -h * 0.5f, y1 = y0 + r, y3 = h * 0.5f, y2 = y3 - r;
            float[] xs = { x0, x1, x2, x3 };
            float[] ys = { y0, y1, y2, y3 };
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++)
                    m_Vertices[j * 4 + i] = new Vector3(xs[i], ys[j], 0f);
            m_Mesh.vertices = m_Vertices;
            m_Mesh.RecalculateBounds();
        }

        public void SetColor(Color color)
        {
            m_Color = color;
            Apply();
        }

        public void SetAlpha(float alpha)
        {
            if (Mathf.Approximately(alpha, m_Alpha))
                return;
            m_Alpha = alpha;
            Apply();
        }

        void Apply()
        {
            var c = m_Color;
            c.a *= m_Alpha;
            m_Material.color = c;
        }

        public void Destroy()
        {
            Object.Destroy(m_Material);
            Object.Destroy(m_Mesh);
            Object.Destroy(transform.gameObject);
        }
    }

    // ---------------------------------------------------------------- follow the head

    void LateUpdate()
    {
        if (m_Camera == null)
        {
            var cam = Camera.main;
            if (cam == null)
                return;
            m_Camera = cam.transform;
            m_Root.SetPositionAndRotation(m_Camera.position, HeadRotation());
        }
        if (!m_Visible)
            return;

        var target = HeadRotation();
        float angle = Quaternion.Angle(m_Root.rotation, target);
        float speed = angle > catchUpAngle ? followSpeed * 4f : followSpeed;
        m_Root.SetPositionAndRotation(m_Camera.position,
            Quaternion.Slerp(m_Root.rotation, target, 1f - Mathf.Exp(-speed * Time.deltaTime)));

        ApplyTasks(1f - Mathf.Exp(-8f * Time.deltaTime));
    }

    Quaternion HeadRotation()
    {
        var forward = m_Camera.forward;
        // No roll; near straight up/down keep the previous heading.
        if (Mathf.Abs(forward.y) > 0.98f)
            forward = m_Root.forward;
        return Quaternion.LookRotation(forward, Vector3.up);
    }

    // ---------------------------------------------------------------- messages

    IEnumerator MessageLoop()
    {
        while (m_Messages.Count > 0)
        {
            var message = m_Messages.Dequeue();
            m_MessageOnScreen = message.text;
            m_Skip = false;
            bool thought = message.style == MessageStyle.Thought;
            bool waitForPress = message.seconds <= 0f;
            var color = thought ? thoughtColor : messageColor;

            SetMessageAlpha(color, 0f);
            m_Hint.color = Color.clear;
            m_MessagePanel.gameObject.SetActive(true);
            // Thoughts differ by colour only: slanted Hebrew reads oddly (and TMP misplaces RTL punctuation in italics).
            m_MessageText.text = message.text;
            float textHeight = m_MessageText.GetPreferredValues(message.text, messageWidth, 10f).y;

            float hintRow = waitForPress ? hintFontSize * 0.14f : 0f;
            float w = messageWidth + Pad * 3f;
            float h = textHeight + Pad * 2f + hintRow;
            m_MessageBackground.SetSize(w, h, Corner);
            m_MessageBorder.SetSize(w + Border * 2f, h + Border * 2f, Corner + Border);
            m_MessageText.rectTransform.sizeDelta = new Vector2(messageWidth, textHeight + 0.01f);
            m_MessageText.transform.localPosition = new Vector3(0f, h * 0.5f - Pad, -0.001f);
            m_Hint.transform.localPosition = new Vector3(-w * 0.5f + Pad, -h * 0.5f + Pad * 0.5f, -0.001f);
            m_Hint.gameObject.SetActive(waitForPress);

            yield return FadeMessage(color, 0f, 1f, 0.3f);

            m_ContinuePressed = false;
            float shown = 0f;
            while (true)
            {
                shown += Time.deltaTime;
                if (m_Skip)
                    break;
                if (waitForPress)
                {
                    bool ready = shown >= minSecondsBeforeDismiss;
                    var hint = accentColor;
                    hint.a = ready ? Mathf.Clamp01((shown - minSecondsBeforeDismiss) * 3f) * (0.65f + 0.3f * Mathf.Sin(shown * 3.5f)) : 0f;
                    m_Hint.color = hint;
                    if ((ready && m_ContinuePressed) || shown >= maxSecondsOnScreen)
                        break;
                }
                else if (shown >= message.seconds || m_ContinuePressed)
                {
                    break;
                }
                m_ContinuePressed = false;
                yield return null;
            }
            m_ContinuePressed = false;

            yield return FadeMessage(color, 1f, 0f, m_Skip ? 0.1f : 0.3f);
            m_MessagePanel.gameObject.SetActive(false);
            if (!m_Skip)
                yield return new WaitForSeconds(0.15f);
        }
        m_MessageOnScreen = null;
        m_MessageRoutine = null;
    }

    IEnumerator FadeMessage(Color color, float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            SetMessageAlpha(color, Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        SetMessageAlpha(color, to);
    }

    void SetMessageAlpha(Color color, float alpha)
    {
        color.a = alpha;
        m_MessageText.color = color;
        m_MessageBackground.SetAlpha(alpha);
        m_MessageBorder.SetAlpha(alpha);
        var hint = m_Hint.color;
        hint.a = Mathf.Min(hint.a, alpha);
        m_Hint.color = hint;
    }

    // ---------------------------------------------------------------- tasks

    Objective FindObjective(string id)
    {
        foreach (var o in m_Objectives)
            if (o.id == id)
                return o;
        return null;
    }

    float TaskTextWidth => tasksWidth - Pad * 2f - BadgeSize - BadgeGap;
    float TaskTextRight => tasksWidth * 0.5f - Pad - BadgeSize - BadgeGap;
    float ListTop => -(TitleHeight + TitleGap);

    /// <summary>Height of a task's text at list size (independent of its current, possibly animated, size).</summary>
    void Measure(Objective o)
    {
        float size = o.text.fontSize;
        o.text.fontSize = taskFontSize;
        o.textHeight = o.text.GetPreferredValues(o.text.text, TaskTextWidth, 10f).y;
        o.text.fontSize = size;
        o.height = Mathf.Max(o.textHeight, BadgeSize);
    }

    /// <summary>Sorts by priority, renumbers and computes where every row should go.</summary>
    void Layout()
    {
        m_Objectives.Sort((a, b) => a.priority != b.priority ? b.priority.CompareTo(a.priority) : a.order.CompareTo(b.order));
        float cursor = ListTop - Pad;
        for (int i = 0; i < m_Objectives.Count; i++)
        {
            var o = m_Objectives[i];
            o.number.text = (i + 1).ToString();
            o.targetY = cursor;
            if (!o.placed)
            {
                o.y = o.targetY;
                o.placed = true;
            }
            cursor -= o.height + RowGap;
        }
        // Padding above the first row and below the last one.
        m_ListTargetHeight = m_Objectives.Count > 0 ? (ListTop - cursor) - RowGap + Pad : 0f;
    }

    /// <summary>Moves rows towards their places, sizes the list panel and fades the whole tasks panel.</summary>
    void ApplyTasks(float k)
    {
        float groupTarget = m_Objectives.Count > 0 ? 1f : 0f;
        m_GroupAlpha = Mathf.MoveTowards(m_GroupAlpha, groupTarget, Time.deltaTime * 2.5f);
        if (m_ListHeight <= 0.001f || m_GroupAlpha <= 0.001f)
            m_ListHeight = m_ListTargetHeight;
        else
            m_ListHeight = Mathf.Lerp(m_ListHeight, m_ListTargetHeight, k);

        bool show = m_GroupAlpha > 0.001f;
        if (m_Tasks.gameObject.activeSelf != show)
            m_Tasks.gameObject.SetActive(show);
        if (!show)
            return;

        float a = m_GroupAlpha;
        m_TitlePlate.SetAlpha(a);
        m_TitleBorder.SetAlpha(a);
        var title = accentColor;
        title.a = a;
        m_Title.color = title;

        float h = Mathf.Max(m_ListHeight, Corner * 2f);
        float centreY = ListTop - h * 0.5f;
        m_ListPanel.SetSize(tasksWidth, h, Corner);
        m_ListPanel.transform.localPosition = new Vector3(0f, centreY, 0f);
        m_ListBorder.SetSize(tasksWidth + Border * 2f, h + Border * 2f, Corner + Border);
        m_ListBorder.transform.localPosition = new Vector3(0f, centreY, 0f);
        m_ListPanel.SetAlpha(a);
        m_ListBorder.SetAlpha(a);

        float badgeX = tasksWidth * 0.5f - Pad - BadgeSize * 0.5f;
        foreach (var o in m_Objectives)
        {
            o.y = Mathf.Lerp(o.y, o.targetY, k);
            o.badge.transform.localPosition = new Vector3(badgeX, o.y - m_LineHeight * 0.5f, -0.001f);
            o.badge.SetAlpha(a * o.alpha * o.badgeAlpha);
            var nc = o.number.color;
            nc.a = a * o.alpha * o.badgeAlpha;
            o.number.color = nc;
            if (o.flying)
                continue;
            o.text.transform.localPosition = new Vector3(TaskTextRight, o.y, -0.001f);
            var c = o.done ? completedColor : taskColor;
            c.a = a * o.alpha;
            o.text.color = c;
        }
    }

    /// <summary>Puts a task's text into its list row (list size, top-right pivot).</summary>
    void Land(Objective o)
    {
        var text = o.text;
        text.transform.SetParent(m_Tasks, false);
        text.transform.localRotation = Quaternion.identity;
        text.transform.localScale = Vector3.one;
        text.rectTransform.pivot = new Vector2(1f, 1f);
        text.rectTransform.sizeDelta = new Vector2(TaskTextWidth, o.textHeight + 0.01f);
        text.alignment = TextAlignmentOptions.TopRight;
        text.fontSize = taskFontSize;
        text.transform.localPosition = new Vector3(TaskTextRight, o.y, -0.001f);
        o.flying = false;
    }

    IEnumerator Announce(Objective o)
    {
        o.flying = true;
        o.badgeAlpha = 0f;
        var text = o.text;
        text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = announceFontSize;
        var start = text.GetPreferredValues(text.text, AnnounceMaxWidth, 10f);
        start.x = Mathf.Min(start.x, AnnounceMaxWidth) + 0.01f;
        text.fontSize = taskFontSize;
        var end = text.GetPreferredValues(text.text, TaskTextWidth, 10f);
        end.x = Mathf.Min(end.x, TaskTextWidth) + 0.01f;
        text.fontSize = announceFontSize;
        text.rectTransform.sizeDelta = start;
        Place(text.transform, 0f, announcePitch, distance);
        var startPos = text.transform.localPosition;
        var startRot = text.transform.localRotation;

        // Fade in with a gentle grow, hold, then fly into the list.
        var color = accentColor;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            float k = t / 0.6f;
            color.a = k;
            text.color = color;
            text.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        color.a = 1f;
        text.color = color;
        text.transform.localScale = Vector3.one;
        yield return new WaitForSeconds(announceHoldSeconds);

        const float flight = 1.1f;
        for (float t = 0f; t < flight; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / flight);
            // The row may still be moving (other tasks added/removed): aim at where it is now.
            var rowTopRight = m_Tasks.localPosition + m_Tasks.localRotation * new Vector3(TaskTextRight, o.y, -0.001f);
            var endCentre = rowTopRight + m_Tasks.localRotation * new Vector3(-end.x * 0.5f, -end.y * 0.5f, 0f);
            text.transform.localPosition = Vector3.Lerp(startPos, endCentre, k);
            text.transform.localRotation = Quaternion.Slerp(startRot, m_Tasks.localRotation, k);
            text.fontSize = Mathf.Lerp(announceFontSize, taskFontSize, k);
            text.rectTransform.sizeDelta = Vector2.Lerp(start, end, k);
            text.color = Color.Lerp(accentColor, taskColor, k);
            yield return null;
        }
        Land(o);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            o.badgeAlpha = t / 0.4f;
            yield return null;
        }
        o.badgeAlpha = 1f;
    }

    IEnumerator CompleteRoutine(Objective o)
    {
        while (o.flying)
            yield return null;
        o.text.fontStyle |= FontStyles.Strikethrough;
        o.badge.SetColor(completedColor);
        yield return new WaitForSeconds(2.5f);
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            o.alpha = 1f - t / 0.8f;
            yield return null;
        }
        m_Objectives.Remove(o);
        Destroy(o.text.gameObject);
        o.badge.Destroy();
        Layout();
    }
}
