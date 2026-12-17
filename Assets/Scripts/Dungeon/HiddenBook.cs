using UnityEngine;

/// <summary>
/// A <see cref="SpellBook"/> somebody has walled in: only its spine shows, level with the stones, and thick moss hides it.
/// The moss curls away from the beam of Lumos and, once it has let the spine go, does not come back. The book sits too deep
/// for a hand; Wingardium Leviosa on the spine draws it out slowly (let go too early and it slips back), then it opens.
/// </summary>
public class HiddenBook : MonoBehaviour
{
    [SerializeField] private SpellBook spellBook;
    [Tooltip("The closed book inside the wall (moved by this script until it opens).")]
    [SerializeField] private Transform book;
    [Tooltip("What Leviosa takes hold of: a collider just in front of the spine.")]
    [SerializeField] private Levitatable grip;
    [Tooltip("The middle of the spine; its forward points out of the wall.")]
    [SerializeField] private Transform spine;

    [Header("The moss")]
    [SerializeField] private MeshFilter moss;
    [Tooltip("Where each tuft grows, in the mesh's space: every tuft has the same number of vertices, in this order.")]
    [SerializeField, HideInInspector] private Vector3[] roots;
    [SerializeField, Range(0f, 1f)] private float beamThreshold = 0.5f;
    [SerializeField] private float beamDistance = 6f;
    [Tooltip("Seconds in the beam until the spine is free; without it the moss creeps back, slower.")]
    [SerializeField] private float curlSeconds = 1.4f;
    [Tooltip("How much of a tuft over the spine is left.")]
    [SerializeField, Range(0f, 1f)] private float left = 0.12f;
    [Tooltip("Tufts this close to the spine's middle line pull back fully, those beyond twice that hardly (m).")]
    [SerializeField] private Vector2 clears = new Vector2(0.06f, 0.16f);

    [Header("Too deep")]
    [Tooltip("The player's head is this near (along the floor) or they touch the spine.")]
    [SerializeField] private float nearDistance = 1.35f;
    [SerializeField] private float nearSeconds = 0.8f;
    [TextArea(2, 4)]
    [SerializeField] private string tooDeep = "יש כאן ספר! אבל הוא תקוע עמוק מדי בתוך הקיר, אי אפשר להוציא אותו ביד.";

    [Header("Drawing it out")]
    [Tooltip("How far it has to come (m).")]
    [SerializeField] private float outDistance = 0.36f;
    [SerializeField] private float outSeconds = 2.2f;

    AudioSource m_Audio;
    AudioClip m_Rustle, m_Reveal, m_Scrape, m_Pop;
    Mesh m_Mesh;
    Vector3[] m_Rest, m_Now;
    float m_Curl, m_Shown = -1f, m_Near, m_Out, m_NextTold;
    Vector3 m_Inside; // in this object's space: the dungeon is moved and turned after Awake, under the falling player

    /// <summary>The spine can be seen.</summary>
    public bool IsRevealed { get; private set; }
    /// <summary>The player knows that a hand cannot get it out.</summary>
    public bool IsTooDeepTold { get; private set; }
    /// <summary>It is out of the wall.</summary>
    public bool IsOut { get; private set; }

    void Awake()
    {
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 1f;
        m_Audio.maxDistance = 12f;
        m_Rustle = DungeonSounds.VineRustle(1.3f, 91);
        m_Reveal = DungeonSounds.CrystalChime(1);
        m_Scrape = DungeonSounds.StoneGrind(outSeconds, 92);
        m_Pop = DungeonSounds.Thud(true, 93);

        m_Rest = moss.sharedMesh.vertices;
        m_Now = (Vector3[])m_Rest.Clone();
        m_Mesh = Instantiate(moss.sharedMesh);
        m_Mesh.MarkDynamic();
        moss.sharedMesh = m_Mesh;

        spellBook.Locked = true;
        m_Inside = transform.InverseTransformPoint(book.position);
        grip.Lifted += OnLifted;
        grip.Released += OnReleased;
    }

    void Start()
    {
        grip.CanLift = false;
        grip.Body.constraints = RigidbodyConstraints.FreezeAll;
    }

    void OnDestroy()
    {
        if (m_Mesh != null)
            Destroy(m_Mesh);
    }

    void OnLifted(Levitatable item)
    {
        // It is the book that moves; the grip stays where it is.
        item.Body.constraints = RigidbodyConstraints.FreezeAll;
        m_Audio.clip = m_Scrape;
        m_Audio.pitch = 1.25f;
        m_Audio.volume = 0.55f;
        m_Audio.time = Mathf.Clamp01(m_Out) * m_Scrape.length * 0.9f;
        m_Audio.Play();
    }

    void OnReleased(Levitatable item)
    {
        item.Body.constraints = RigidbodyConstraints.FreezeAll;
        m_Audio.Stop();
        m_Audio.pitch = 1f;
        m_Audio.volume = 1f;
    }

    void Update()
    {
        if (IsOut || spellBook.IsOpen)
            return;
        if (!IsRevealed)
            Reveal();
        else
        {
            TellTooDeep();
            Draw();
        }
        spellBook.LockedGlow = IsRevealed ? 0.22f + 0.08f * Mathf.Sin(Time.time * 2f) + 0.6f * grip.Highlight : 0f;
    }

    // ---------------------------------------------------------------- the moss

    void Reveal()
    {
        bool lit = InBeam();
        float before = m_Curl;
        m_Curl = Mathf.Clamp01(m_Curl + Time.deltaTime / (lit ? curlSeconds : -2.5f * curlSeconds));
        if (lit && before <= 0f)
            m_Audio.PlayOneShot(m_Rustle, 0.7f);
        if (m_Curl >= 1f)
        {
            IsRevealed = true;
            grip.CanLift = true;
            m_Audio.PlayOneShot(m_Reveal, 0.5f);
            if (Wand.Instance != null)
                Wand.Instance.Haptic(0.3f, 0.12f);
        }
        if (!Mathf.Approximately(m_Curl, m_Shown))
            Curl(m_Curl);
    }

    bool InBeam()
    {
        if (!WandLighting.IsOn || WandLighting.BeamReach <= 0f)
            return false;
        var at = spine.position + spine.forward * 0.05f;
        var toWand = WandLighting.Position - at;
        return toWand.sqrMagnitude < beamDistance * beamDistance && Vector3.Dot(toWand, spine.forward) > 0f
            && WandLighting.BeamIllumination(at) >= beamThreshold && !LightBarrier.Hides(at)
            && !Physics.Linecast(WandLighting.Position, spine.position + spine.forward * 0.16f, ~(1 << 2), QueryTriggerInteraction.Ignore);
    }

    /// <summary>The tufts shrink to their roots, the ones in the middle first.</summary>
    void Curl(float curl)
    {
        m_Shown = curl;
        var middle = moss.transform.InverseTransformPoint(spine.position);
        int per = m_Rest.Length / roots.Length;
        for (int i = 0; i < roots.Length; i++)
        {
            var off = roots[i] - middle;
            off.y = Mathf.Max(0f, Mathf.Abs(off.y) - 0.17f); // along the spine
            off.z = 0f;
            float far = Mathf.InverseLerp(clears.x, clears.y, off.magnitude);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(curl * 1.6f - far * 0.6f));
            float size = Mathf.Lerp(1f, Mathf.Lerp(left, 1f, far), k);
            for (int v = i * per; v < (i + 1) * per; v++)
                m_Now[v] = roots[i] + (m_Rest[v] - roots[i]) * size;
        }
        m_Mesh.vertices = m_Now;
    }

    // ---------------------------------------------------------------- the book

    void TellTooDeep()
    {
        var cam = Camera.main;
        var hud = GameHUD.Instance;
        if (grip.IsCarried || cam == null || hud == null)
            return;
        var way = cam.transform.position - spine.position;
        way.y = 0f;
        bool touched = spellBook.IsTouchedNow;
        m_Near = way.magnitude < nearDistance ? m_Near + Time.deltaTime : 0f;
        // Once when they come up to it, again whenever they reach for it.
        if (Time.time < m_NextTold || hud.IsShowingMessage || !touched && (IsTooDeepTold || m_Near < nearSeconds))
            return;
        IsTooDeepTold = true;
        m_NextTold = Time.time + 12f;
        hud.ShowMessage(tooDeep, 8f, GameHUD.MessageStyle.Thought);
    }

    void Draw()
    {
        m_Out = Mathf.Clamp01(m_Out + Time.deltaTime / (grip.IsCarried ? outSeconds : -0.7f * outSeconds));
        // It jams and gives, like everything that has been stuck for years.
        float way = Mathf.Clamp01(m_Out + 0.035f * Mathf.Sin(m_Out * 25f) * Mathf.Sin(m_Out * Mathf.PI));
        book.position = transform.TransformPoint(m_Inside) + spine.forward * (outDistance * way);
        if (m_Out < 1f)
            return;
        IsOut = true;
        grip.CanLift = false;
        GameHUD.Instance?.DismissMessage(tooDeep);
        var wand = Wand.Instance;
        var leviosa = wand != null ? wand.FindSpell<LeviosaSpell>() : null;
        if (leviosa != null)
            leviosa.Release();
        grip.gameObject.SetActive(false);
        m_Audio.PlayOneShot(m_Pop, 0.5f);
        spellBook.Locked = false;
        spellBook.Open();
    }
}
