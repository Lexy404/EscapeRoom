using System;
using System.Collections;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Opening slideshow shown in VR before the game starts: a few pictures with captions floating in front of
/// the player in darkness (slow zoom, cross-fades through black). A slide advances by itself, or earlier with
/// the trigger / A / X (Space on the keyboard). The forest is switched off while it runs; at the end the
/// <see cref="IntroSequence"/> takes over (fade into the forest, first thought, first objective).
/// </summary>
[DefaultExecutionOrder(-1000)] // must switch the forest off before it generates itself
public class IntroSlideshow : MonoBehaviour
{
    [Serializable]
    public class Slide
    {
        public Texture2D image;
        [TextArea(2, 5)] public string caption;
        [Tooltip("Seconds on screen if the player doesn't skip.")]
        public float seconds = 9f;
    }

    [Tooltip("Off: skip straight to the forest (handy for testing).")]
    [SerializeField] private bool playSlideshow = true;
    [SerializeField] private Slide[] slides;

    [Header("Scene")]
    [SerializeField] private GameObject forestZone;
    [SerializeField] private IntroSequence intro;

    [Header("Look")]
    [SerializeField] private TMP_FontAsset captionFont;
    [SerializeField] private Material captionFontMaterial;
    [SerializeField] private Material panelMaterial;
    [SerializeField] private float distance = 2.6f;
    [SerializeField] private float imageHeight = 1.8f;
    [SerializeField] private float imageRaise = 0.12f;
    [SerializeField] private float captionFontSize = 0.85f;
    [SerializeField] private float captionWidth = 2.4f;
    [SerializeField] private Color captionColor = new Color(1f, 0.95f, 0.82f);
    [Tooltip("How much the picture slowly zooms in over a slide (Ken Burns).")]
    [SerializeField] private float zoom = 0.07f;

    [Header("Music")]
    [Tooltip("Music for the slideshow. Empty: an original procedural waltz (IntroMusic) is played instead.")]
    [SerializeField] private AudioClip music;
    [Tooltip("Where to start in the music clip (seconds), e.g. to skip a quiet intro.")]
    [SerializeField] private float musicStartTime;
    [Range(0f, 1f)]
    [SerializeField] private float musicVolume = 0.6f;
    [SerializeField] private float musicFadeIn = 2f;
    [Tooltip("The music fades out over this long after the last picture, into the forest's fade-in.")]
    [SerializeField] private float musicFadeOut = 4f;

    [Header("Language")]
    [Tooltip("Before the first picture the player picks the game's language (English, Hebrew, Russian).")]
    [SerializeField] private bool chooseLanguage = true;

    [Header("Timing")]
    [SerializeField] private float startDelay = 1f;
    [SerializeField] private float fadeSeconds = 1f;
    [SerializeField] private float captionDelay = 0.7f;
    [SerializeField] private float minSecondsBeforeSkip = 1.5f;
    [SerializeField] private float endBlackSeconds = 1f;

    public bool IsPlaying { get; private set; }

    Transform m_Root;
    Material m_Image, m_Band;
    TextMeshPro m_Caption;
    InputAction m_Skip;
    bool m_SkipPressed;
    AudioSource m_Music;
    AudioClip m_GeneratedClip;
    Task<float[]> m_MusicTask;

    void Awake()
    {
        if (!playSlideshow || slides == null || slides.Length == 0)
            return;
        IsPlaying = true;
        if (forestZone != null)
            forestZone.SetActive(false);
        if (music == null)
            m_MusicTask = Task.Run(() => IntroMusic.Render()); // synthesised off the main thread
    }

    void Start()
    {
        if (IsPlaying)
            StartCoroutine(Run());
    }

    void OnDestroy()
    {
        DisposeSkip();
        if (m_Root != null)
            Destroy(m_Root.gameObject);
        if (m_Music != null)
            Destroy(m_Music.gameObject);
        if (m_GeneratedClip != null)
            Destroy(m_GeneratedClip);
    }

    IEnumerator Run()
    {
        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }
        Build();
        SetupSkip();

        StartCoroutine(PlayMusic());
        // Let tracking settle so the first picture appears straight ahead.
        yield return new WaitForSeconds(startDelay);
        if (chooseLanguage)
            yield return ChooseLanguage(cam);

        foreach (var slide in slides)
        {
            if (slide == null || slide.image == null)
                continue;
            yield return ShowSlide(slide, cam);
        }

        StartCoroutine(FadeOutMusic());
        yield return new WaitForSeconds(endBlackSeconds);
        DisposeSkip();
        Destroy(m_Root.gameObject);
        m_Root = null;
        IsPlaying = false;

        if (intro != null)
            intro.OnSlideshowFinished();
        else if (forestZone != null)
            forestZone.SetActive(true);
    }

    IEnumerator ShowSlide(Slide slide, Camera cam)
    {
        FaceViewer(cam);
        m_Image.mainTexture = slide.image;
        float aspect = slide.image.height > 0 ? (float)slide.image.width / slide.image.height : 4f / 3f;
        var imageQuad = m_Root.Find("Image");
        imageQuad.localScale = new Vector3(imageHeight * aspect, imageHeight, 1f);
        imageQuad.localPosition = new Vector3(0f, imageRaise, distance);

        var caption = Loc.T(slide.caption);
        m_Caption.isRightToLeftText = Loc.RightToLeft;
        m_Caption.text = caption;
        m_Caption.rectTransform.sizeDelta = new Vector2(captionWidth, 0.6f);
        m_Caption.ForceMeshUpdate();
        var size = m_Caption.GetPreferredValues(caption, captionWidth, 10f);
        var band = m_Root.Find("CaptionBand");
        float bandHeight = size.y + 0.14f;
        float bandY = imageRaise - imageHeight * 0.5f - 0.06f - bandHeight * 0.5f;
        band.localScale = new Vector3(Mathf.Min(size.x, captionWidth) + 0.5f, bandHeight, 1f);
        band.localPosition = new Vector3(0f, bandY, distance + 0.001f);
        m_Caption.rectTransform.sizeDelta = new Vector2(captionWidth, bandHeight);
        m_Caption.transform.localPosition = new Vector3(0f, bandY, distance - 0.001f);

        float duration = Mathf.Max(slide.seconds, minSecondsBeforeSkip + fadeSeconds);
        float drift = UnityEngine.Random.Range(-1f, 1f);
        m_SkipPressed = false;
        float t = 0f;
        float shownFor = 0f;
        bool leaving = false;
        float leaveStart = 0f;
        while (true)
        {
            float dt = Time.deltaTime;
            t += dt;
            shownFor += dt;

            // Slow zoom towards a slightly off-centre point.
            float s = 1f - zoom * Mathf.Clamp01(t / (duration + fadeSeconds));
            m_Image.mainTextureScale = new Vector2(s, s);
            m_Image.mainTextureOffset = new Vector2((1f - s) * (0.5f + 0.35f * drift), (1f - s) * 0.55f);

            if (!leaving && (t >= duration || (m_SkipPressed && shownFor >= minSecondsBeforeSkip)))
            {
                leaving = true;
                leaveStart = t;
            }
            m_SkipPressed = false;

            float imageAlpha = Mathf.Clamp01(t / fadeSeconds);
            float captionAlpha = Mathf.Clamp01((t - captionDelay) / (fadeSeconds * 0.8f));
            if (leaving)
            {
                float k = 1f - Mathf.Clamp01((t - leaveStart) / fadeSeconds);
                imageAlpha = Mathf.Min(imageAlpha, k);
                captionAlpha = Mathf.Min(captionAlpha, k);
            }
            SetAlpha(imageAlpha, captionAlpha);
            if (leaving && t - leaveStart >= fadeSeconds)
                break;
            yield return null;
        }
        SetAlpha(0f, 0f);
        yield return new WaitForSeconds(0.35f); // a breath of darkness between pictures
    }

    IEnumerator PlayMusic()
    {
        var clip = music;
        if (clip == null && m_MusicTask != null)
        {
            while (!m_MusicTask.IsCompleted)
                yield return null;
            if (m_MusicTask.IsFaulted)
            {
                Debug.LogException(m_MusicTask.Exception);
                yield break;
            }
            var data = m_MusicTask.Result;
            m_GeneratedClip = AudioClip.Create("IntroMusic", data.Length / IntroMusic.Channels, IntroMusic.Channels, IntroMusic.Rate, false);
            m_GeneratedClip.SetData(data, 0);
            clip = m_GeneratedClip;
        }
        if (clip == null)
            yield break;

        var go = new GameObject("SlideshowMusic");
        m_Music = go.AddComponent<AudioSource>();
        m_Music.clip = clip;
        m_Music.spatialBlend = 0f;
        m_Music.playOnAwake = false;
        m_Music.volume = 0f;
        if (clip == music && musicStartTime > 0f && musicStartTime < clip.length)
            m_Music.time = musicStartTime;
        m_Music.Play();
        for (float t = 0f; t < musicFadeIn && m_Music != null; t += Time.deltaTime)
        {
            if (!IsPlaying)
                yield break; // already fading out
            m_Music.volume = musicVolume * t / musicFadeIn;
            yield return null;
        }
        if (m_Music != null && IsPlaying)
            m_Music.volume = musicVolume;
    }

    IEnumerator FadeOutMusic()
    {
        if (m_Music == null)
            yield break;
        float from = m_Music.volume;
        for (float t = 0f; t < musicFadeOut && m_Music != null; t += Time.deltaTime)
        {
            m_Music.volume = from * (1f - t / musicFadeOut);
            yield return null;
        }
        if (m_Music != null)
            Destroy(m_Music.gameObject);
        m_Music = null;
        if (m_GeneratedClip != null)
            Destroy(m_GeneratedClip);
        m_GeneratedClip = null;
    }

    void SetAlpha(float image, float caption)
    {
        m_Image.color = new Color(1f, 1f, 1f, image);
        m_Band.color = new Color(0f, 0f, 0f, 0.7f * caption);
        var c = captionColor;
        c.a = caption;
        m_Caption.color = c;
    }

    /// <summary>Centres the slideshow on where the player is looking (yaw only), at their eye height.</summary>
    void FaceViewer(Camera cam)
    {
        if (cam == null)
            return;
        var forward = cam.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f)
            forward = cam.transform.up;
        forward.y = 0f;
        m_Root.SetPositionAndRotation(cam.transform.position, Quaternion.LookRotation(forward.normalized, Vector3.up));
    }

    void Build()
    {
        m_Root = new GameObject("Slideshow").transform;

        m_Image = panelMaterial != null ? new Material(panelMaterial) : new Material(Shader.Find("EscapeRoom/HUDPanel"));
        m_Image.renderQueue = 4000;
        CreateQuad("Image", m_Image);

        m_Band = new Material(m_Image) { mainTexture = GameHUD.SoftPanelTexture(), renderQueue = 4001 };
        m_Band.mainTextureScale = Vector2.one;
        m_Band.mainTextureOffset = Vector2.zero;
        CreateQuad("CaptionBand", m_Band);

        var go = new GameObject("Caption");
        go.transform.SetParent(m_Root, false);
        m_Caption = go.AddComponent<TextMeshPro>();
        if (captionFont != null)
            m_Caption.font = captionFont;
        if (captionFontMaterial != null)
            m_Caption.fontSharedMaterial = captionFontMaterial;
        m_Caption.isRightToLeftText = true;
        m_Caption.textWrappingMode = TextWrappingModes.Normal;
        m_Caption.alignment = TextAlignmentOptions.Center;
        m_Caption.fontSize = captionFontSize;
        m_Caption.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        m_Caption.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        SetAlpha(0f, 0f);
    }

    Transform CreateQuad(string name, Material material, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : m_Root, false);
        var mesh = new Mesh { name = "SlideQuad" };
        mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    void SetupSkip()
    {
        m_Skip = new InputAction("SkipSlide", InputActionType.Button);
        m_Skip.AddBinding("<XRController>{RightHand}/{TriggerButton}");
        m_Skip.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        m_Skip.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        m_Skip.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
        m_Skip.AddBinding("<Keyboard>/space");
        m_Skip.performed += OnSkip;
        m_Skip.Enable();
    }

    void OnSkip(InputAction.CallbackContext _) => m_SkipPressed = true;

    // ---------------------------------------------------------------- the language

    InputAction m_Move;

    /// <summary>The player skips the opening (RoomSkipper): the pictures and the music stop, nothing else follows.</summary>
    public void Abort()
    {
        if (!IsPlaying)
            return;
        StopAllCoroutines();
        DisposeSkip();
        if (m_Move != null)
        {
            m_Move.Disable();
            m_Move.Dispose();
            m_Move = null;
        }
        if (m_Root != null)
            Destroy(m_Root.gameObject);
        m_Root = null;
        IsPlaying = false;
        StartCoroutine(FadeOutMusic());
    }

    static readonly string[] s_LanguageNames = { "English", "עברית", "Русский" };
    static readonly Loc.Language[] s_Languages = { Loc.Language.English, Loc.Language.Hebrew, Loc.Language.Russian };

    /// <summary>
    /// Three cards in the dark: English, Hebrew, Russian. Either joystick moves between them, the trigger (or A / X)
    /// chooses. The language chosen last time is the one lit at first.
    /// </summary>
    IEnumerator ChooseLanguage(Camera cam)
    {
        FaceViewer(cam);
        var root = new GameObject("LanguageChoice").transform;
        root.SetParent(m_Root, false);
        const float cardW = 0.62f, cardH = 0.3f, gap = 0.12f, dist = 2.2f;
        var cards = new Material[3];
        var labels = new TextMeshPro[3];
        var holders = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            var holder = new GameObject("Card" + i).transform;
            holder.SetParent(root, false);
            holder.localPosition = new Vector3((i - 1) * (cardW + gap), 0f, dist);
            holders[i] = holder;
            cards[i] = new Material(m_Image) { mainTexture = GameHUD.SoftPanelTexture(), renderQueue = 4001 };
            cards[i].mainTextureScale = Vector2.one;
            cards[i].mainTextureOffset = Vector2.zero;
            var quad = CreateQuad("Card", cards[i], holder);
            quad.localScale = new Vector3(cardW, cardH, 1f);
            labels[i] = MakeLabel(holder, s_LanguageNames[i], 0.72f, i == 1);
        }
        MakeLabel(root, "Choose a language  ·  Выбери язык", 0.42f, false).transform.localPosition = new Vector3(0f, 0.42f, dist);
        MakeLabel(root, "בחר שפה", 0.42f, true).transform.localPosition = new Vector3(0f, 0.31f, dist);

        int chosen = System.Array.IndexOf(s_Languages, Loc.Current);
        if (chosen < 0)
            chosen = 1;
        var move = m_Move = new InputAction("LanguageMove", InputActionType.Value);
        move.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        move.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
        move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
        move.Enable();
        bool held = false;
        float shown = 0f, done = -1f;
        m_SkipPressed = false;
        while (true)
        {
            float dt = Time.deltaTime;
            shown += dt;
            float x = 0f;
            var control = move.activeControl;
            if (control != null)
                x = control.valueType == typeof(Vector2) ? ((Vector2)control.ReadValueAsObject()).x : (float)control.ReadValueAsObject();
            if (done < 0f)
            {
                if (Mathf.Abs(x) > 0.6f && !held)
                {
                    chosen = Mathf.Clamp(chosen + (x > 0f ? 1 : -1), 0, 2);
                    held = true;
                }
                else if (Mathf.Abs(x) < 0.3f)
                    held = false;
                if (m_SkipPressed && shown > 0.6f)
                {
                    done = 0f;
                    Loc.Current = s_Languages[chosen];
                }
            }
            m_SkipPressed = false;
            float fade = Mathf.Clamp01(shown / 0.6f);
            if (done >= 0f)
            {
                done += dt;
                fade = Mathf.Min(fade, 1f - Mathf.Clamp01((done - 0.25f) / 0.6f));
            }
            for (int i = 0; i < 3; i++)
            {
                bool on = i == chosen;
                float scale = Mathf.Lerp(holders[i].localScale.x, on ? 1.12f : 1f, dt * 12f);
                holders[i].localScale = Vector3.one * scale;
                cards[i].color = on ? new Color(0.55f, 0.4f, 0.12f, 0.85f * fade) : new Color(0.1f, 0.1f, 0.12f, 0.7f * fade);
                labels[i].color = on ? new Color(1f, 0.95f, 0.8f, fade) : new Color(0.75f, 0.72f, 0.65f, fade);
            }
            foreach (var t in root.GetComponentsInChildren<TextMeshPro>())
                if (System.Array.IndexOf(labels, t) < 0)
                    t.color = new Color(captionColor.r, captionColor.g, captionColor.b, 0.85f * fade);
            if (done > 0.9f)
                break;
            yield return null;
        }
        move.Disable();
        move.Dispose();
        m_Move = null;
        foreach (var m in cards)
            Destroy(m);
        Destroy(root.gameObject);
        yield return new WaitForSeconds(0.3f);
    }

    TextMeshPro MakeLabel(Transform parent, string text, float size, bool rightToLeft)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.002f);
        var t = go.AddComponent<TextMeshPro>();
        if (captionFont != null)
            t.font = captionFont;
        if (captionFontMaterial != null)
            t.fontSharedMaterial = captionFontMaterial;
        t.isRightToLeftText = rightToLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.alignment = TextAlignmentOptions.Center;
        t.fontSize = size;
        t.rectTransform.sizeDelta = new Vector2(2.4f, 0.3f);
        t.text = text;
        t.color = Color.clear;
        t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return t;
    }

    void DisposeSkip()
    {
        if (m_Skip == null)
            return;
        m_Skip.performed -= OnSkip;
        m_Skip.Disable();
        m_Skip.Dispose();
        m_Skip = null;
    }
}
