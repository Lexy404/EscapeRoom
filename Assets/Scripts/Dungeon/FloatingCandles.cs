using UnityEngine;

/// <summary>
/// Dead candles on the floor. When the player learns the spell from <see cref="book"/>, golden sparks fly from the book
/// to every candle; the candles rise, float under the ceiling, catch fire and light the place for good.
/// Each candle lies where its object stands; <see cref="Candle.hover"/> is where it floats.
/// </summary>
public class FloatingCandles : MonoBehaviour
{
    [System.Serializable]
    public class Candle
    {
        public Transform body;
        [Tooltip("Where it floats (local to this object).")]
        public Vector3 hover;
    }

    [SerializeField] private SpellBook book;
    [Tooltip("Vines that leave for good once the candles burn: each when the player sees it, the nearest to the book first.")]
    [SerializeField] private DevilsSnare[] frightened;
    [SerializeField] private SnareGrabber grabber;
    [Tooltip("In the order they light up.")]
    [SerializeField] private Candle[] candles;
    [Tooltip("Sparks to candles beyond this point (local x) turn there: the corner between the side passage and the corridor.")]
    [SerializeField] private Vector3 sparksVia;

    [Header("Timing (s)")]
    [SerializeField] private float stagger = 0.14f;
    [SerializeField] private float sparkSeconds = 0.5f;
    [Tooltip("Plus this much per metre from the book.")]
    [SerializeField] private float sparkSecondsPerMetre = 0.09f;
    [SerializeField] private float riseSeconds = 1.9f;
    [SerializeField] private float igniteSeconds = 0.5f;

    [Tooltip("The vines start to flee this long after the book, plus this much per metre from it.")]
    [SerializeField] private float frightenAfter = 3f;
    [SerializeField] private float frightenPerMetre = 0.25f;

    [Header("Light: shines from the line between two points (local)")]
    [SerializeField] private Vector3 lightFrom;
    [SerializeField] private Vector3 lightTo;
    [Tooltip("A second line for the side passage; it does not light anything behind sideWallZ (local z).")]
    [SerializeField] private Vector3 sideFrom;
    [SerializeField] private Vector3 sideTo;
    [SerializeField] private float sideWallZ = 3f;
    [SerializeField] private float lightRange = 4.5f;
    [SerializeField] private float lightIntensity = 1.05f;
    [Tooltip("The first line (the corridor) is this much brighter than the side passage.")]
    [SerializeField] private float corridorBoost = 1.9f;
    [SerializeField] private Color lightColor = new Color(1f, 0.84f, 0.6f);

    [Header("Look")]
    [SerializeField] private Material flameMaterial;
    [SerializeField] private Material sparkMaterial;
    [Tooltip("Middle of the flame picture above the candle's foot, and the picture's size (in the candle's own units).")]
    [SerializeField] private float flameHeight = 0.16f;
    [SerializeField] private float flameSize = 0.36f;
    [SerializeField] private Color waxGlow = new Color(0.20f, 0.11f, 0.035f);
    [SerializeField] private Color sparkColor = new Color(1f, 0.75f, 0.3f);

    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");

    struct State
    {
        public Vector3 floor;
        public Quaternion lying, upright;
        public Transform flame;
        public bool sounded;
        public float flight; // how long the sparks fly to it
    }

    State[] m_States;
    Material m_Wax;
    ParticleSystem m_Sparks;
    AudioSource m_Audio;
    readonly AudioClip[] m_LightClips = new AudioClip[4];
    AudioClip m_RiseClip;
    float m_Time = -1f, m_Emit;

    public bool IsLit { get; private set; }

    void Awake()
    {
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 0.7f;
        m_Audio.minDistance = 1.5f;
        m_RiseClip = SpellSounds.Lift();
        for (int i = 0; i < m_LightClips.Length; i++)
            m_LightClips[i] = DungeonSounds.CandleLight(i * 2);

        m_States = new State[candles.Length];
        for (int i = 0; i < candles.Length; i++)
        {
            var body = candles[i].body;
            m_States[i].floor = body.localPosition;
            m_States[i].flight = sparkSeconds + DistanceFromBook(body.position) * sparkSecondsPerMetre;
            m_States[i].lying = body.localRotation;
            m_States[i].upright = Quaternion.Euler(0f, i * 77f, 0f);
            var wax = body.Find("Wax").GetComponent<MeshRenderer>();
            if (m_Wax == null)
                m_Wax = new Material(wax.sharedMaterial);
            wax.sharedMaterial = m_Wax;
            var flame = Wand.CreateQuad("Flame", body, flameMaterial).transform;
            flame.localPosition = new Vector3(0f, flameHeight, 0f);
            flame.gameObject.SetActive(false);
            m_States[i].flame = flame;
        }
        if (book != null)
            book.Learned += Light;
    }

    void OnDestroy()
    {
        if (book != null)
            book.Learned -= Light;
        if (m_Sparks != null)
            Destroy(m_Sparks.gameObject);
        if (m_Wax != null)
            Destroy(m_Wax);
    }

    void OnDisable()
    {
        if (IsLit)
            RoomLighting.Off();
    }

    /// <summary>The candles wake up.</summary>
    public void Light()
    {
        if (IsLit)
            return;
        IsLit = true;
        m_Time = 0f;
        m_Audio.PlayOneShot(m_RiseClip, 0.7f);
        m_Sparks = Wand.CreateSparks("CandleSparks", sparkMaterial, 300);
        if (grabber != null)
            grabber.Withdraw();
    }

    void Update()
    {
        if (!IsLit)
            return;
        m_Time += Time.deltaTime;
        m_Emit += Time.deltaTime * 80f;
        int emit = (int)m_Emit;
        m_Emit -= emit;

        foreach (var vines in frightened)
            if (vines != null && m_Time > frightenAfter + frightenPerMetre * DistanceFromBook(vines.transform.position))
                vines.WithdrawWhenSeen();

        var cam = Camera.main;
        float sum = 0f;
        for (int i = 0; i < candles.Length; i++)
            sum += UpdateCandle(i, m_Time - i * stagger, emit, cam);
        float level = sum / Mathf.Max(1, candles.Length);

        float flicker = 1f + 0.10f * (Mathf.PerlinNoise(m_Time * 2.6f, 0.4f) - 0.5f) + 0.05f * (Mathf.PerlinNoise(m_Time * 9f, 3.1f) - 0.5f);
        m_Wax.SetColor(s_SelfLight, waxGlow * level);
        RoomLighting.Set(transform.TransformPoint(lightFrom), transform.TransformPoint(lightTo), lightRange, lightColor,
            lightIntensity * level * flicker, corridorBoost);
        RoomLighting.SetSidePassage(transform.TransformPoint(sideFrom), transform.TransformPoint(sideTo),
            new Plane(transform.forward, transform.TransformPoint(0f, 0f, sideWallZ)));
    }

    /// <returns>How brightly it burns, 0..1.</returns>
    float UpdateCandle(int i, float time, int emit, Camera cam)
    {
        if (time < 0f)
            return 0f;
        var body = candles[i].body;
        float flight = m_States[i].flight;
        if (time < flight)
        {
            Spark(SparkPath(i, time / flight), emit);
            return 0f;
        }
        time -= flight;

        // It rises, stands up on the way and then hangs in the air, never quite still.
        float k = Mathf.SmoothStep(0f, 1f, time / riseSeconds);
        float sway = Mathf.Clamp01(time / riseSeconds - 0.5f) * 2f;
        sway = Mathf.Min(sway, 1f);
        float phase = i * 1.9f;
        var bob = new Vector3(Mathf.Sin(time * 0.5f + phase) * 0.015f, Mathf.Sin(time * 0.9f + phase) * 0.03f, Mathf.Cos(time * 0.43f + phase) * 0.015f);
        body.localPosition = Vector3.Lerp(m_States[i].floor, candles[i].hover, k) + bob * sway;
        var tilt = Quaternion.Euler(Mathf.Sin(time * 0.8f + phase) * 2.5f, 0f, Mathf.Cos(time * 0.7f + phase) * 2.5f);
        body.localRotation = Quaternion.Slerp(m_States[i].lying, tilt * m_States[i].upright, Mathf.SmoothStep(0f, 1f, time / (riseSeconds * 0.7f)));
        if (time < riseSeconds && (Time.frameCount + i) % 3 == 0)
            Spark(body.position, 1);

        float burning = Mathf.Clamp01((time - riseSeconds * 0.7f) / igniteSeconds);
        if (burning <= 0f)
            return 0f;
        var flame = m_States[i].flame;
        if (!m_States[i].sounded)
        {
            m_States[i].sounded = true;
            flame.gameObject.SetActive(true);
            m_Audio.PlayOneShot(m_LightClips[i % m_LightClips.Length], 0.55f);
            Spark(flame.position, 8);
        }
        // Flares up, then settles and flickers; turns to the player around its upright axis.
        float size = flameSize * burning * (1f + 0.5f * Mathf.Sin(burning * Mathf.PI));
        float dance = Mathf.PerlinNoise(time * 5f, phase) - 0.5f;
        flame.localScale = new Vector3(size * (1f - dance * 0.12f), size * (1f + dance * 0.25f), 1f);
        if (cam != null)
        {
            var away = flame.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-4f)
                flame.rotation = Quaternion.LookRotation(away);
        }
        return burning;
    }

    float DistanceFromBook(Vector3 position) => book != null ? Vector3.Distance(book.transform.position, position) : 0f;

    Vector3 SparkPath(int i, float t)
    {
        var from = book != null ? book.transform.TransformPoint(0f, 1.2f, 0f) : transform.TransformPoint(sparksVia);
        var to = transform.TransformPoint(m_States[i].floor);
        var via = m_States[i].floor.x < sparksVia.x - 0.5f ? (from + to) * 0.5f + Vector3.up * 0.5f : transform.TransformPoint(sparksVia);
        return Vector3.Lerp(Vector3.Lerp(from, via, t), Vector3.Lerp(via, to, t), t);
    }

    void Spark(Vector3 position, int count)
    {
        for (int n = 0; n < count; n++)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = position + Random.insideUnitSphere * 0.03f,
                velocity = Random.insideUnitSphere * 0.18f,
                startColor = sparkColor,
            };
            m_Sparks.Emit(emit, 1);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = lightColor;
        Gizmos.DrawLine(lightFrom, lightTo);
        Gizmos.DrawLine(sideFrom, sideTo);
        if (candles == null)
            return;
        foreach (var candle in candles)
            Gizmos.DrawWireSphere(candle.hover, 0.06f);
    }
}
