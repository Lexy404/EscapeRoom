using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

/// <summary>
/// The player's wand (always in the right hand) and the spells it knows.
///  - Right trigger: cast the active spell. Holding the right grip, the trigger twice: Leviosa throws what it carries.
///  - B: the spell menu opens around the wand and stays; tilt the right stick towards a spell, then press the
///    trigger (or B again) to choose it.
///    While the menu is open the right stick doesn't turn or teleport.
/// Spells are <see cref="Spell"/> components on children of this object, in menu order. Rooms reward the player
/// with new spells through <see cref="UnlockSpell"/>. In the editor: F casts, Tab opens the menu, arrow keys + F choose.
/// </summary>
public class Wand : MonoBehaviour
{
    public static Wand Instance { get; private set; }

    [SerializeField] private PlayerHands hands;
    [Tooltip("Slots in the spell menu; slots without a spell yet show as locked, hinting there is more to learn.")]
    [SerializeField] private int menuSlots = 6;
    [SerializeField] private Material glowMaterial;

    [Header("Menu look")]
    [SerializeField] private TMP_FontAsset menuFont;
    [SerializeField] private Material menuFontMaterial;
    [SerializeField] private Material menuPanelMaterial;

    [Header("Texts (Hebrew)")]
    [SerializeField] private string learnedMessage = "למדתם לחש חדש: {0}!";
    [Tooltip("Shown under the menu.")]
    [SerializeField] private string menuHint = "הטו את הג'ויסטיק הימני ולחצו על ההדק";

    [Header("While the menu is open these right-hand actions are paused")]
    [SerializeField] private string[] actionsPausedByMenu =
    {
        "XRI Right Locomotion/Snap Turn",
        "XRI Right Locomotion/Turn",
        "XRI Right Locomotion/Teleport Mode",
        "XRI Right Locomotion/Move",
    };

    readonly List<Spell> m_Spells = new List<Spell>();
    int m_Active = -1;
    bool m_InputEnabled = true;

    InputAction m_Cast, m_Menu, m_Stick, m_Grip;
    SpellMenu m_SpellMenu;
    readonly List<InputAction> m_Paused = new List<InputAction>();
    readonly List<InputAction> m_PausedCarrying = new List<InputAction>();
    readonly List<SnapTurnProvider> m_TurnAroundOff = new List<SnapTurnProvider>();
    AudioSource m_Audio;
    ParticleSystem m_Sparks;
    HapticImpulsePlayer m_Haptics;
    AudioClip m_TickClip, m_OpenClip, m_SelectClip, m_DeniedClip;

    public Transform Tip => hands != null ? hands.WandTip : null;
    public Spell ActiveSpell => m_Active >= 0 && m_Active < m_Spells.Count ? m_Spells[m_Active] : null;
    public IReadOnlyList<Spell> Spells => m_Spells;
    internal bool InputEnabled => m_InputEnabled;
    public bool MenuOpen => m_SpellMenu != null && m_SpellMenu.IsOpen;

    /// <summary>Raised after a spell is cast (puzzles can listen, e.g. a door that opens to a certain spell).</summary>
    public event System.Action<Spell> SpellCast;

    void Awake()
    {
        Instance = this;
        GetComponentsInChildren(true, m_Spells);
        foreach (var spell in m_Spells)
            spell.Wand = this;
        m_Active = m_Spells.FindIndex(s => s.Unlocked);
    }

    void Start()
    {
        m_TickClip = SpellSounds.Tick();
        m_OpenClip = SpellSounds.MenuOpen();
        m_SelectClip = SpellSounds.Select();
        m_DeniedClip = SpellSounds.Denied();
        m_SpellMenu = new SpellMenu(this, menuFont, menuFontMaterial, menuPanelMaterial, menuHint);
    }

    void OnEnable()
    {
        m_Cast = new InputAction("WandCast", InputActionType.Button);
        m_Cast.AddBinding("<XRController>{RightHand}/{TriggerButton}");
        m_Cast.AddBinding("<Keyboard>/f");
        m_Menu = new InputAction("WandMenu", InputActionType.Button);
        m_Menu.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
        m_Menu.AddBinding("<Keyboard>/tab");
        m_Stick = new InputAction("WandMenuStick", InputActionType.Value, expectedControlType: "Vector2");
        m_Stick.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
        m_Stick.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        // the right grip (middle finger) held: Leviosa's trigger twice throws what it carries
        m_Grip = new InputAction("WandGrip", InputActionType.Button);
        m_Grip.AddBinding("<XRController>{RightHand}/{GripButton}");
        m_Grip.AddBinding("<XRController>{RightHand}/gripPressed");
        m_Grip.AddBinding("<Keyboard>/g");
        m_Cast.Enable();
        m_Menu.Enable();
        m_Stick.Enable();
        m_Grip.Enable();
    }

    void OnDisable()
    {
        CloseMenu(choose: false);
        foreach (var action in new[] { m_Cast, m_Menu, m_Stick, m_Grip })
        {
            action?.Disable();
            action?.Dispose();
        }
        m_Cast = m_Menu = m_Stick = m_Grip = null;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        m_SpellMenu?.Destroy();
    }

    // ---------------------------------------------------------------- public API

    /// <summary>Turns the wand's controls off (cutscenes, slideshow) or back on.</summary>
    public void SetInputEnabled(bool enabled)
    {
        m_InputEnabled = enabled;
        if (!enabled)
            CloseMenu(choose: false);
    }

    public Spell FindSpell(string id) => m_Spells.Find(s => s.Id == id);

    public T FindSpell<T>() where T : Spell => m_Spells.Find(s => s is T) as T;

    /// <summary>The player learns a spell (e.g. as the reward for a room). announce: tell them in the HUD.</summary>
    public void UnlockSpell(string id, bool announce = true, bool makeActive = true)
    {
        var spell = FindSpell(id);
        if (spell == null || spell.Unlocked)
            return;
        spell.Unlocked = true;
        if (makeActive)
            SetActive(m_Spells.IndexOf(spell));
        if (announce && GameHUD.Instance != null)
            GameHUD.Instance.ShowMessage(string.Format(Loc.T(learnedMessage), spell.DisplayName));
        PlaySound(m_SelectClip, 0.8f);
        Sparkle(spell.Color, 30);
    }

    public void SetActive(int index)
    {
        if (index < 0 || index >= m_Spells.Count || !m_Spells[index].Unlocked || index == m_Active)
            return;
        ActiveSpell?.OnDeselected();
        m_Active = index;
        ActiveSpell.OnSelected();
    }

    // ---------------------------------------------------------------- input

    void Update()
    {
        if (!m_InputEnabled || m_SpellMenu == null)
            return;

        if (MenuOpen)
        {
            m_SpellMenu.Steer(m_Stick.ReadValue<Vector2>());
            if (m_Cast.WasPressedThisFrame() || m_Menu.WasPressedThisFrame())
                ChooseHighlighted();
            return;
        }
        if (m_Menu.WasPressedThisFrame())
        {
            OpenMenu();
            return;
        }

        if (m_Cast.WasPressedThisFrame())
            CastActive();
    }

    void LateUpdate()
    {
        if (MenuOpen)
            m_SpellMenu.Follow();
    }

    void ChooseHighlighted()
    {
        int slot = m_SpellMenu.Highlighted;
        // A locked slot: say no, but leave the menu open for another try.
        if (slot >= 0 && (slot >= m_Spells.Count || !m_Spells[slot].Unlocked))
        {
            PlaySound(m_DeniedClip, 0.6f);
            Haptic(0.2f, 0.05f);
            return;
        }
        CloseMenu(choose: true);
    }

    void CastActive()
    {
        var spell = ActiveSpell;
        if (spell == null || Tip == null)
        {
            PlaySound(m_DeniedClip, 0.6f);
            return;
        }
        spell.Cast();
        SpellCast?.Invoke(spell);
    }

    void OpenMenu()
    {
        if (MenuOpen || Tip == null)
            return;
        PauseRightStick(true);
        m_SpellMenu.Open(m_Active);
        PlaySound(m_OpenClip, 0.6f);
        Haptic(0.15f, 0.04f);
    }

    void CloseMenu(bool choose)
    {
        if (!MenuOpen)
            return;
        int chosen = m_SpellMenu.Close();
        PauseRightStick(false);
        if (!choose || chosen < 0 || chosen >= m_Spells.Count)
            return;
        SetActive(chosen);
        PlaySound(m_SelectClip, 0.7f);
        Sparkle(m_Spells[chosen].Color, 12);
        Haptic(0.3f, 0.06f);
    }

    /// <summary>Called by the menu when the highlighted slot changes.</summary>
    internal void OnMenuHighlight()
    {
        PlaySound(m_TickClip, 0.45f);
        Haptic(0.1f, 0.02f);
    }

    internal int MenuSlotCount => Mathf.Max(menuSlots, m_Spells.Count);

    /// <summary>Right stick; spells may use it while they are active (not while the menu is open).</summary>
    internal bool GripHeld => m_InputEnabled && m_Grip != null && m_Grip.IsPressed();

    internal Vector2 Stick => m_InputEnabled && m_Stick != null ? m_Stick.ReadValue<Vector2>() : Vector2.zero;

    /// <summary>
    /// While a spell carries something, the right stick's up / down moves it nearer or farther, so teleporting and
    /// the 180° turn on the same stick pause. Turning left and right still works.
    /// </summary>
    internal void SetCarrying(bool carrying)
    {
        if (carrying)
        {
            PauseActions(m_PausedCarrying, "XRI Right Locomotion/Teleport Mode");
            foreach (var turn in FindObjectsByType<SnapTurnProvider>())
            {
                if (!turn.enableTurnAround)
                    continue;
                turn.enableTurnAround = false;
                m_TurnAroundOff.Add(turn);
            }
        }
        else
        {
            ResumeActions(m_PausedCarrying);
            foreach (var turn in m_TurnAroundOff)
                if (turn != null)
                    turn.enableTurnAround = true;
            m_TurnAroundOff.Clear();
        }
    }

    /// <summary>Stops the right stick from turning / teleporting while it steers the menu.</summary>
    void PauseRightStick(bool pause)
    {
        if (pause)
            PauseActions(m_Paused, actionsPausedByMenu);
        else
            ResumeActions(m_Paused);
    }

    static void PauseActions(List<InputAction> paused, params string[] names)
    {
        ResumeActions(paused);
        var manager = FindAnyObjectByType<InputActionManager>();
        if (manager == null)
            return;
        foreach (var asset in manager.actionAssets)
        {
            if (asset == null)
                continue;
            foreach (var name in names)
            {
                var action = asset.FindAction(name);
                if (action != null && action.enabled)
                {
                    action.Disable();
                    paused.Add(action);
                }
            }
        }
    }

    static void ResumeActions(List<InputAction> paused)
    {
        foreach (var action in paused)
            action.Enable();
        paused.Clear();
    }

    // ---------------------------------------------------------------- effects

    public void PlaySound(AudioClip clip, float volume)
    {
        if (clip == null || Tip == null)
            return;
        if (m_Audio == null)
        {
            var go = new GameObject("WandAudio");
            go.transform.SetParent(Tip, false);
            m_Audio = go.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0.6f;
            m_Audio.minDistance = 0.5f;
        }
        m_Audio.PlayOneShot(clip, volume);
    }

    /// <summary>Vibrates the right controller (the wand's hand). Returns whether the controller took it.</summary>
    public bool Haptic(float amplitude, float duration)
    {
        // Looked for when needed, switched-off objects included: the rig keeps a sleeping controller's object off,
        // so a game started while the controllers sleep would otherwise never vibrate.
        if (m_Haptics == null && hands != null && hands.RightController != null)
            m_Haptics = hands.RightController.GetComponentInParent<HapticImpulsePlayer>(true);
        return m_Haptics != null && m_Haptics.SendHapticImpulse(amplitude, duration);
    }

    /// <summary>A burst of sparks from the tip.</summary>
    public void Sparkle(Color color, int count)
    {
        if (Tip == null)
            return;
        if (m_Sparks == null)
            m_Sparks = CreateSparks("WandSparks", glowMaterial, 200);
        m_Sparks.transform.SetPositionAndRotation(Tip.position, Tip.rotation);
        var emit = new ParticleSystem.EmitParams { startColor = color, applyShapeToPosition = true };
        m_Sparks.Emit(emit, count);
    }

    /// <summary>An empty particle system for magic sparks; use Emit.</summary>
    public static ParticleSystem CreateSparks(string name, Material template, int maxParticles)
    {
        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.018f);
        main.gravityModifier = -0.02f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.005f;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        if (template == null)
            template = new Material(Shader.Find("EscapeRoom/Glow"));
        renderer.sharedMaterial = new Material(template) { mainTexture = GlowTexture() };
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    // ---------------------------------------------------------------- shared helpers

    static Texture2D s_Glow;

    /// <summary>A soft round glow (white, alpha falls off from the centre).</summary>
    public static Texture2D GlowTexture()
    {
        if (s_Glow != null)
            return s_Glow;
        const int size = 64;
        s_Glow = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "WandGlow" };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (0.6f + 0.4f * a);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        s_Glow.SetPixels(pixels);
        s_Glow.Apply(false, true);
        return s_Glow;
    }

    static Mesh s_Quad;

    public static MeshRenderer CreateQuad(string name, Transform parent, Material material)
    {
        if (s_Quad == null)
        {
            s_Quad = new Mesh { name = "WandQuad" };
            s_Quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            s_Quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            s_Quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            s_Quad.RecalculateBounds();
        }
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = s_Quad;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }
}
