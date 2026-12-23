using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

/// <summary>
/// The game's own menu, on Y (left controller; M on the keyboard): the language can be changed at any moment, and a
/// room already reached can be played again from its start (<see cref="RoomSkipper.Replay"/>). The left stick moves
/// through the rows (left and right on the language row change the language), the left trigger confirms, Y closes.
/// While it is open the player stands still, the wand rests and the HUD is hidden.
/// </summary>
public class GameMenu : MonoBehaviour
{
    [SerializeField] private IntroSequence intro;
    [SerializeField] private RoomSkipper skipper;
    [SerializeField] private Material panelMaterial;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Material fontMaterial;
    [SerializeField] private float distance = 1.1f;

    [Header("Texts (Hebrew: the key of the translation table)")]
    [SerializeField] private string title = "תפריט";
    [SerializeField] private string languageLabel = "שפה";
    [SerializeField] private string replayLabel = "לשחק שוב בחדר {0}";
    [SerializeField] private string backLabel = "חזרה למשחק";
    [SerializeField] private string controlsLabel = "מקשים";
    [SerializeField, TextArea(6, 12)] private string controls =
        "ג'ויסטיק שמאלי – הליכה\nג'ויסטיק ימני – סיבוב\nהדק ימני – להטיל לחש\nB – תפריט הלחשים (בחירה בג'ויסטיק ימני)\n" +
        "בלוויוסה: ג'ויסטיק ימני – לקרב או להרחיק את החפץ\nA / X – להמשיך אחרי הודעה\nY – התפריט הזה\n" +
        "הדק שמאלי (להחזיק) – דילוג על החדר\nבחדר 3: A – לעלות על רוח, B – לחזור בלי כדור";
    [SerializeField] private string hint = "ג'ויסטיק שמאלי – בחירה · הדק שמאלי – אישור · Y – סגירה";

    const float Width = 0.74f;
    const float RowHeight = 0.075f;
    const float ControlsHeight = 0.36f;
    const int QueueBack = 3990, QueueRow = 3991;
    static readonly string[] s_LanguageNames = { "English", "עברית", "Русский" };
    static readonly Loc.Language[] s_Languages = { Loc.Language.English, Loc.Language.Hebrew, Loc.Language.Russian };

    /// <summary>True while the menu is up (the room skipper waits).</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>The farthest room reached in this run of the game (kept over a replay's reload).</summary>
    static int s_Reached;

    enum Kind { Language, Controls, Replay, Back }

    struct Row
    {
        public Kind kind;
        public int room;
        public TextMeshPro text;
        public Material bar;
    }

    InputAction m_Toggle, m_Stick, m_Confirm;
    Transform m_Root;
    Material m_Back;
    TextMeshPro m_Title, m_Hint, m_Controls;
    Transform m_ControlsPanel;
    bool m_ShowControls;
    readonly TextMeshPro[] m_Languages = new TextMeshPro[3];
    readonly List<Row> m_Rows = new List<Row>();
    readonly List<Behaviour> m_Stopped = new List<Behaviour>();
    int m_Selected;
    float m_StickTime;
    bool m_StickHeld, m_WandWasOn, m_HudWasVisible;

    void OnEnable()
    {
        m_Toggle = new InputAction("GameMenu", InputActionType.Button);
        m_Toggle.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
        m_Toggle.AddBinding("<Keyboard>/m");
        m_Confirm = new InputAction("GameMenuConfirm", InputActionType.Button);
        m_Confirm.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        m_Confirm.AddBinding("<Keyboard>/j");
        m_Stick = new InputAction("GameMenuStick", InputActionType.Value);
        m_Stick.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        m_Stick.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        m_Toggle.Enable();
        m_Confirm.Enable();
        m_Stick.Enable();
        Loc.Changed += Refresh;
    }

    void OnDisable()
    {
        Loc.Changed -= Refresh;
        if (IsOpen)
            Close();
        foreach (var action in new[] { m_Toggle, m_Confirm, m_Stick })
        {
            if (action == null)
                continue;
            action.Disable();
            action.Dispose();
        }
        m_Toggle = m_Confirm = m_Stick = null;
    }

    void OnDestroy()
    {
        IsOpen = false;
        if (m_Root != null)
            Destroy(m_Root.gameObject);
    }

    bool CanOpen => intro != null && !intro.InSlideshow && (intro.InIntro || intro.CanMovePlayer);

    void Update()
    {
        if (skipper != null)
            s_Reached = Mathf.Max(s_Reached, skipper.CurrentRoom);
        if (m_Toggle == null)
            return;
        if (!IsOpen)
        {
            if (m_Toggle.WasPressedThisFrame() && CanOpen)
                Open();
            return;
        }
        if (m_Toggle.WasPressedThisFrame() || !(intro.InIntro || intro.CanMovePlayer))
        {
            Close();
            return;
        }
        Steer(m_Stick.ReadValue<Vector2>());
        if (m_Confirm.WasPressedThisFrame())
            Confirm();
    }

    // ---------------------------------------------------------------- open, close, choose

    void Open()
    {
        if (m_Root == null)
            Build();
        BuildRows();
        m_Selected = 0;
        m_ShowControls = false;
        IsOpen = true;
        m_StickHeld = true; // the stick may still be pushed: wait for it to come back
        Place();
        m_Root.gameObject.SetActive(true);
        Refresh();

        // Standing still, the wand resting, the HUD out of the way.
        m_Stopped.Clear();
        var origin = intro.XROrigin;
        if (origin != null)
            foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>())
                if (provider.enabled && !(provider is UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity.GravityProvider))
                {
                    provider.enabled = false;
                    m_Stopped.Add(provider);
                }
        m_WandWasOn = Wand.Instance != null && Wand.Instance.InputEnabled;
        if (m_WandWasOn)
            Wand.Instance.SetInputEnabled(false);
        var hud = GameHUD.Instance;
        m_HudWasVisible = hud != null && hud.IsVisible;
        if (m_HudWasVisible)
            hud.SetVisible(false);
    }

    void Close()
    {
        IsOpen = false;
        if (m_Root != null)
            m_Root.gameObject.SetActive(false);
        foreach (var b in m_Stopped)
            if (b != null)
                b.enabled = true;
        m_Stopped.Clear();
        if (m_WandWasOn && Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        m_WandWasOn = false;
        if (m_HudWasVisible && GameHUD.Instance != null)
            GameHUD.Instance.SetVisible(true);
        m_HudWasVisible = false;
    }

    void Steer(Vector2 stick)
    {
        if (stick.magnitude < 0.35f)
        {
            m_StickHeld = false;
            return;
        }
        // A push moves once; held, it repeats.
        if (m_StickHeld && Time.unscaledTime < m_StickTime)
            return;
        m_StickTime = Time.unscaledTime + (m_StickHeld ? 0.22f : 0.45f);
        m_StickHeld = true;
        if (Mathf.Abs(stick.y) >= Mathf.Abs(stick.x))
        {
            int step = stick.y > 0f ? -1 : 1;
            m_Selected = (m_Selected + step + m_Rows.Count) % m_Rows.Count;
            Refresh();
        }
        else if (m_Rows[m_Selected].kind == Kind.Language)
        {
            int i = System.Array.IndexOf(s_Languages, Loc.Current);
            i = Mathf.Clamp(i + (stick.x > 0f ? 1 : -1), 0, s_Languages.Length - 1);
            if (s_Languages[i] != Loc.Current)
                Loc.Current = s_Languages[i]; // Refresh comes with Loc.Changed
        }
    }

    void Confirm()
    {
        var row = m_Rows[m_Selected];
        switch (row.kind)
        {
            case Kind.Language:
                int i = System.Array.IndexOf(s_Languages, Loc.Current);
                Loc.Current = s_Languages[(i + 1) % s_Languages.Length];
                break;
            case Kind.Controls:
                m_ShowControls = !m_ShowControls;
                Refresh();
                break;
            case Kind.Replay:
                Close();
                if (skipper != null)
                    skipper.Replay(row.room);
                break;
            case Kind.Back:
                Close();
                break;
        }
    }

    // ---------------------------------------------------------------- looks

    void Place()
    {
        var cam = Camera.main;
        if (cam == null)
            return;
        var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 1e-4f)
            forward = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
        forward.Normalize();
        var pos = cam.transform.position + forward * distance - Vector3.up * 0.05f;
        m_Root.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - cam.transform.position, Vector3.up));
    }

    void LateUpdate()
    {
        // Rides along with the player if the rig is moved under it (a lift, a fall): keeps the distance.
        if (!IsOpen || m_Root == null)
            return;
        var cam = Camera.main;
        if (cam != null && Vector3.Distance(cam.transform.position, m_Root.position) > distance * 2f)
            Place();
    }

    void Build()
    {
        m_Root = new GameObject("GameMenu").transform;
        m_Back = MakeMaterial(QueueBack);
        m_Back.color = new Color(0.02f, 0.03f, 0.06f, 0.82f);
        Wand.CreateQuad("Back", m_Root, m_Back);
        m_Title = MakeText("Title", m_Root, 0.6f);
        m_Title.color = new Color(1f, 0.85f, 0.5f);
        m_Hint = MakeText("Hint", m_Root, 0.24f);
        m_Hint.color = new Color(0.8f, 0.78f, 0.72f, 0.85f);

        // The controls: a panel under the menu, opened from its row.
        m_ControlsPanel = new GameObject("Controls").transform;
        m_ControlsPanel.SetParent(m_Root, false);
        Wand.CreateQuad("Back", m_ControlsPanel, m_Back).transform.localScale = new Vector3(Width, ControlsHeight, 1f);
        m_Controls = MakeText("Text", m_ControlsPanel, 0.28f);
        m_Controls.rectTransform.sizeDelta = new Vector2(Width - 0.06f, ControlsHeight - 0.03f);
        m_Controls.textWrappingMode = TextWrappingModes.Normal;
        m_Controls.color = new Color(0.92f, 0.9f, 0.84f);
        m_ControlsPanel.gameObject.SetActive(false);
        m_Root.gameObject.SetActive(false);
    }

    void BuildRows()
    {
        foreach (var row in m_Rows)
        {
            if (row.text != null)
                Destroy(row.text.transform.parent.gameObject);
        }
        m_Rows.Clear();
        AddRow(Kind.Language, 0);
        AddRow(Kind.Controls, 0);
        for (int room = 1; room <= s_Reached; room++)
            AddRow(Kind.Replay, room);
        AddRow(Kind.Back, 0);

        float height = (m_Rows.Count + 2.4f) * RowHeight;
        m_Root.Find("Back").localScale = new Vector3(Width, height, 1f);
        float top = height * 0.5f;
        m_Title.transform.localPosition = new Vector3(0f, top - RowHeight * 0.6f, 0f);
        for (int i = 0; i < m_Rows.Count; i++)
            m_Rows[i].text.transform.parent.localPosition = new Vector3(0f, top - RowHeight * (1.6f + i), 0f);
        m_Hint.transform.localPosition = new Vector3(0f, -top + RowHeight * 0.45f, 0f);
        m_ControlsPanel.localPosition = new Vector3(0f, -top - 0.015f - ControlsHeight * 0.5f, 0f);

        // The language names, side by side in the language row.
        var languageRow = m_Rows[0].text.transform.parent;
        for (int i = 0; i < m_Languages.Length; i++)
        {
            if (m_Languages[i] != null)
                Destroy(m_Languages[i].gameObject);
            m_Languages[i] = MakeText("Lang" + i, languageRow, 0.36f);
            m_Languages[i].isRightToLeftText = i == 1;
            m_Languages[i].text = s_LanguageNames[i];
            // The root faces away from the player: +x is their right.
            m_Languages[i].transform.localPosition = new Vector3(0.02f + (i - 1) * 0.13f, 0f, 0f);
            m_Languages[i].rectTransform.sizeDelta = new Vector2(0.13f, RowHeight);
        }
    }

    void AddRow(Kind kind, int room)
    {
        var go = new GameObject("Row" + m_Rows.Count);
        go.transform.SetParent(m_Root, false);
        var bar = MakeMaterial(QueueRow);
        var quad = Wand.CreateQuad("Bar", go.transform, bar);
        quad.transform.localScale = new Vector3(Width - 0.04f, RowHeight * 0.86f, 1f);
        var text = MakeText("Text", go.transform, 0.4f);
        m_Rows.Add(new Row { kind = kind, room = room, text = text, bar = bar });
    }

    void Refresh()
    {
        if (m_Root == null || !IsOpen)
            return;
        bool rtl = Loc.RightToLeft;
        m_Title.text = Loc.T(title);
        m_Title.isRightToLeftText = rtl;
        m_Hint.text = Loc.T(hint);
        m_Hint.isRightToLeftText = rtl;
        for (int i = 0; i < m_Rows.Count; i++)
        {
            var row = m_Rows[i];
            bool selected = i == m_Selected;
            row.bar.color = selected ? new Color(1f, 0.82f, 0.45f, 0.22f) : new Color(1f, 1f, 1f, 0.04f);
            row.text.isRightToLeftText = rtl;
            row.text.color = selected ? Color.white : new Color(0.88f, 0.86f, 0.8f, 0.85f);
            switch (row.kind)
            {
                case Kind.Language:
                    // The label at the reading start of the row, the languages in the rest of it.
                    row.text.text = Loc.T(languageLabel);
                    row.text.alignment = rtl ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
                    break;
                case Kind.Controls:
                    row.text.text = Loc.T(controlsLabel);
                    row.text.alignment = TextAlignmentOptions.Center;
                    break;
                case Kind.Replay:
                    row.text.text = string.Format(Loc.T(replayLabel), row.room);
                    row.text.alignment = TextAlignmentOptions.Center;
                    break;
                default:
                    row.text.text = Loc.T(backLabel);
                    row.text.alignment = TextAlignmentOptions.Center;
                    break;
            }
        }
        m_ControlsPanel.gameObject.SetActive(m_ShowControls);
        if (m_ShowControls)
        {
            m_Controls.text = Loc.T(controls);
            m_Controls.isRightToLeftText = rtl;
            m_Controls.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
            // The panel fits the text.
            float h = m_Controls.GetPreferredValues(m_Controls.text, Width - 0.06f, 10f).y + 0.04f;
            m_Controls.rectTransform.sizeDelta = new Vector2(Width - 0.06f, h - 0.03f);
            m_ControlsPanel.Find("Back").localScale = new Vector3(Width, h, 1f);
            var top = m_Root.Find("Back").localScale.y * 0.5f;
            m_ControlsPanel.localPosition = new Vector3(0f, -top - 0.015f - h * 0.5f, 0f);
        }

        // Label and languages never overlap: the label takes the side where reading starts.
        float shift = rtl ? -0.11f : 0.11f;
        for (int i = 0; i < m_Languages.Length; i++)
        {
            bool current = s_Languages[i] == Loc.Current;
            m_Languages[i].transform.localPosition = new Vector3(shift + (i - 1) * 0.125f, 0f, 0f);
            m_Languages[i].color = current ? new Color(1f, 0.85f, 0.5f) : new Color(0.6f, 0.6f, 0.62f, 0.8f);
            m_Languages[i].fontStyle = current ? FontStyles.Underline : FontStyles.Normal;
        }
    }

    Material MakeMaterial(int queue)
    {
        var m = panelMaterial != null ? new Material(panelMaterial) : new Material(Shader.Find("EscapeRoom/HUDPanel"));
        m.mainTexture = Texture2D.whiteTexture;
        m.renderQueue = queue;
        return m;
    }

    TextMeshPro MakeText(string name, Transform parent, float size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshPro>();
        if (font != null)
            text.font = font;
        if (fontMaterial != null)
            text.fontSharedMaterial = fontMaterial;
        text.richText = false;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta = new Vector2(Width - 0.08f, RowHeight);
        text.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return text;
    }
}
