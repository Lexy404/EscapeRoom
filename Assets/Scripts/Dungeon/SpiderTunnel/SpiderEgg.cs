using System.Collections;
using UnityEngine;

/// <summary>
/// A spider egg: a leathery sac that slowly breathes. When the player's head comes near (or SpiderNest says so)
/// it twitches harder and harder, then bursts: the whole sac is replaced by its torn shell, glowing green slime sprays out and spreads
/// on the ground, and <see cref="Hatched"/> is raised (a spiderling may jump out; whoever spawns spiders listens).
/// </summary>
public class SpiderEgg : MonoBehaviour
{
    [SerializeField] private Renderer whole;
    [Tooltip("The torn shell left behind (off until it bursts).")]
    [SerializeField] private GameObject shell;
    [Tooltip("The slime spreading around it (off until it bursts).")]
    [SerializeField] private GameObject splat;
    [Tooltip("Bursts by itself when the player comes near (the loop's eggs); off = only when told (the nest, SpiderNest).")]
    [SerializeField] private bool proximity = true;
    [Tooltip("It bursts when the player's head is this close (m, on the ground).")]
    [SerializeField] private float radius = 1.5f;
    [SerializeField] private float twitchSeconds = 0.7f;
    [Tooltip("Whether a spiderling is inside (the nest's eggs: only some of them).")]
    [SerializeField] private bool hasSpider = true;
    [SerializeField] private Color slimeColor = new Color(0.45f, 1f, 0.25f);
    [Tooltip("The burst sound: the shell cracking, then the wet pop. Starts as it begins to twitch.")]
    [SerializeField] private AudioClip burstClip;
    [Tooltip("When the pop comes in the clip (s): the egg bursts right then.")]
    [SerializeField] private float popAt = 0.93f;

    /// <summary>Any egg burst: the egg (its position is where a spiderling would jump out).</summary>
    public static event System.Action<SpiderEgg> Hatched;
    static ParticleSystem s_Slime;

    Vector3 m_Scale;
    float m_Phase;
    bool m_Started;

    public bool IsBurst { get; private set; }
    public bool HasSpider { get => hasSpider; set => hasSpider = value; }

    void Awake()
    {
        m_Scale = whole.transform.localScale;
        m_Phase = transform.position.x * 3.1f + transform.position.z * 1.7f;
    }

    void Update()
    {
        if (m_Started)
            return;
        // breathing: slow, uneven
        float t = Time.time * 1.3f + m_Phase;
        float b = 1f + 0.025f * Mathf.Sin(t) + 0.012f * Mathf.Sin(t * 2.7f + 1f);
        whole.transform.localScale = new Vector3(m_Scale.x * (2f - b), m_Scale.y * b, m_Scale.z * (2f - b));
        if (!proximity || (Time.frameCount + (int)m_Phase) % 4 != 0)
            return;
        var cam = Camera.main;
        if (cam == null)
            return;
        var d = cam.transform.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < radius * radius)
            Burst();
    }

    /// <summary>Bursts on its own when the player comes close.</summary>
    public bool Proximity => proximity;

    /// <summary>Skipping the cave: lies burst already, quietly, nothing comes out.</summary>
    public void Spent()
    {
        if (m_Started)
            return;
        m_Started = true;
        IsBurst = true;
        whole.enabled = false;
        if (shell != null)
            shell.SetActive(true);
    }

    /// <summary>Makes it twitch and burst now (also for tests).</summary>
    public void Burst()
    {
        if (m_Started)
            return;
        m_Started = true;
        StartCoroutine(Twitch());
    }

    IEnumerator Twitch()
    {
        var rest = whole.transform.localRotation;
        // the crack is heard while it twitches; it bursts on the pop
        float pitch = Random.Range(0.93f, 1.07f);
        float twitch = twitchSeconds;
        if (burstClip != null)
        {
            Sound(burstClip, pitch);
            twitch = popAt / pitch;
        }
        for (float t = 0f; t < twitch; t += Time.deltaTime)
        {
            float k = t / twitch;
            float s = 1f + 0.09f * k * Mathf.Abs(Mathf.Sin(t * 31f));
            whole.transform.localScale = new Vector3(m_Scale.x * s, m_Scale.y * (1f + 0.12f * k * k), m_Scale.z * s);
            whole.transform.localRotation = rest * Quaternion.Euler(Mathf.Sin(t * 43f) * 9f * k, 0f, Mathf.Sin(t * 37f + 1f) * 9f * k);
            yield return null;
        }
        IsBurst = true;
        whole.enabled = false;
        if (shell != null)
            shell.SetActive(true);
        Spray();

        Hatched?.Invoke(this);
        if (splat != null)
        {
            splat.SetActive(true);
            var full = splat.transform.localScale;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0.2f, 1f, t / 0.6f);
                splat.transform.localScale = full * k;
                yield return null;
            }
            splat.transform.localScale = full;
        }
    }

    void Sound(AudioClip clip, float pitch)
    {
        var audio = gameObject.AddComponent<AudioSource>();
        audio.clip = clip;
        audio.spatialBlend = 1f;
        audio.rolloffMode = AudioRolloffMode.Linear;
        audio.minDistance = 1.5f;
        audio.maxDistance = 30f; // the nest is wide: heard across it
        audio.pitch = pitch;
        audio.Play();
    }

    void Spray()
    {
        if (s_Slime == null)
        {
            s_Slime = Wand.CreateSparks("EggSlime", null, 400);
            var main = s_Slime.main;
            main.gravityModifier = 1.1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            var col = s_Slime.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.Planes;
            col.dampen = 0.9f;
            col.bounce = 0.05f;
        }
        // the floor under the egg catches the slime
        var colm = s_Slime.collision;
        var plane = new GameObject("SlimeFloor").transform;
        plane.position = new Vector3(transform.position.x, transform.position.y - 0.25f, transform.position.z);
        plane.SetParent(transform, true);
        colm.SetPlane(0, plane);
        var up = transform.up;
        float size = whole.transform.localScale.y;
        // big glowing gobs first: seen from across the nest
        for (int i = 0; i < 18; i++)
        {
            var dir = (up * Random.Range(1f, 2f) + Random.insideUnitSphere).normalized;
            s_Slime.Emit(new ParticleSystem.EmitParams
            {
                position = whole.bounds.center + Random.insideUnitSphere * 0.1f,
                velocity = dir * Random.Range(1.5f, 3.8f) * size,
                startColor = slimeColor * 1.3f,
                startSize = Random.Range(0.09f, 0.17f) * size,
                startLifetime = Random.Range(0.8f, 1.3f)
            }, 1);
        }
        for (int i = 0; i < 90; i++)
        {
            var dir = (up * Random.Range(0.6f, 1.4f) + Random.insideUnitSphere).normalized;
            s_Slime.Emit(new ParticleSystem.EmitParams
            {
                position = whole.bounds.center + Random.insideUnitSphere * 0.08f,
                velocity = dir * Random.Range(0.8f, 3.2f),
                startColor = Color.Lerp(slimeColor, slimeColor * 0.5f, Random.value),
                startSize = Random.Range(0.02f, 0.06f)
            }, 1);
        }
    }
}
