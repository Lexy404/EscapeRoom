using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Night-forest soundscape while the forest is active:
///  - a soft procedural wind bed (2D loop);
///  - real cricket recordings, played by a few 3D sources scattered in the grass around the player
///    (they follow the player as they walk, so the chorus never runs out);
///  - an owl hooting now and then from the trees, each time from another direction;
///  - wolves howling in the distance at set moments.
/// Recordings: see Assets/Audio/Nature/CREDITS.txt.
/// </summary>
public class ForestAmbience : MonoBehaviour
{
    [Tooltip("Only the wind and the crickets play until StartAnimals() is called (IntroSequence calls it on the player's first step); then the owl and wolves join.")]
    [SerializeField] private bool waitForFirstStep = true;

    [Header("Wind")]
    [Range(0f, 1f)]
    [SerializeField] private float windVolume = 0.35f;
    [SerializeField] private float windLoopSeconds = 8f;

    [Header("Crickets")]
    [SerializeField] private AudioClip[] cricketClips;
    [SerializeField] private int cricketSources = 4;
    [Range(0f, 1f)]
    [SerializeField] private float cricketVolume = 0.35f;
    [SerializeField] private Vector2 cricketDistance = new Vector2(3f, 9f);

    [Header("Owl")]
    [SerializeField] private AudioClip[] owlClips;
    [Range(0f, 1f)]
    [SerializeField] private float owlVolume = 0.9f;
    [SerializeField] private float firstOwlAt = 7f;
    [SerializeField] private Vector2 owlInterval = new Vector2(16f, 30f);

    [Header("Wolves")]
    [SerializeField] private AudioClip[] wolfClips;
    [Tooltip("Seconds after the forest appears when wolves howl (one clip each, in order).")]
    [SerializeField] private float[] wolfTimes = { 18f, 55f };
    [Tooltip("Where in each wolf clip to start (s), to skip quiet lead-ins.")]
    [SerializeField] private float[] wolfClipStart = { 0f, 60f };
    [Range(0f, 1f)]
    [SerializeField] private float wolfVolume = 0.8f;

    AudioSource m_Wind;
    readonly List<AudioSource> m_Crickets = new List<AudioSource>();
    AudioSource m_Owl;
    AudioSource m_Wolves;
    float m_Started;
    float m_NextOwl;
    int m_LastOwlClip = -1;
    int m_NextWolf;
    Transform m_Listener;
    bool m_AnimalsStarted;

    public bool AnimalsStarted => m_AnimalsStarted;

    void OnEnable()
    {
        if (!Application.isPlaying)
            return;
        m_Started = Time.time;
        m_NextOwl = firstOwlAt;
        m_NextWolf = 0;

        if (m_Wind == null)
        {
            m_Wind = gameObject.AddComponent<AudioSource>();
            m_Wind.clip = BuildWindClip(windLoopSeconds);
            m_Wind.loop = true;
            m_Wind.spatialBlend = 0f;
            m_Wind.playOnAwake = false;
        }
        m_Wind.volume = windVolume;
        m_Wind.Play();

        var cam = Camera.main;
        m_Listener = cam != null ? cam.transform : transform;

        if (m_Crickets.Count == 0 && cricketClips != null && cricketClips.Length > 0)
        {
            for (int i = 0; i < cricketSources; i++)
            {
                var src = CreateSource("Cricket_" + i, 1.5f, 14f);
                src.clip = cricketClips[i % cricketClips.Length];
                src.loop = true;
                src.pitch = Random.Range(0.93f, 1.07f);
                src.volume = cricketVolume * Random.Range(0.7f, 1f);
                m_Crickets.Add(src);
            }
        }
        foreach (var src in m_Crickets)
        {
            PlaceAround(src.transform, cricketDistance, 0.1f, 0.4f, null);
            src.time = Random.Range(0f, src.clip.length * 0.9f);
            src.Play();
        }

        if (m_Owl == null)
            m_Owl = CreateSource("Owl", 6f, 60f);
        if (m_Wolves == null)
        {
            m_Wolves = CreateSource("Wolves", 25f, 120f);
            m_Wolves.spatialBlend = 0.75f; // far away and diffuse, but still from one side
        }

        if (!waitForFirstStep || m_AnimalsStarted)
        {
            m_AnimalsStarted = false;
            StartAnimals();
        }
    }

    /// <summary>The owl and wolves count their times from now.</summary>
    public void StartAnimals()
    {
        if (m_AnimalsStarted || !isActiveAndEnabled)
            return;
        m_AnimalsStarted = true;
        m_Started = Time.time;
        m_NextOwl = firstOwlAt;
        m_NextWolf = 0;
    }

    void OnDisable()
    {
        if (m_Wind != null)
            m_Wind.Stop();
        foreach (var src in m_Crickets)
            if (src != null)
                src.Stop();
        if (m_Owl != null)
            m_Owl.Stop();
        if (m_Wolves != null)
            m_Wolves.Stop();
    }

    AudioSource CreateSource(string name, float minDistance, float maxDistance)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = minDistance;
        src.maxDistance = maxDistance;
        src.dopplerLevel = 0f;
        return src;
    }

    /// <summary>Puts a source at a random direction around the listener (horizontal distance range, height range).</summary>
    void PlaceAround(Transform t, Vector2 distance, float minHeight, float maxHeight, Vector3? avoidDirection)
    {
        var head = m_Listener != null ? m_Listener.position : transform.position;
        float angle = Random.Range(0f, Mathf.PI * 2f);
        var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        if (avoidDirection.HasValue && Vector3.Dot(dir, avoidDirection.Value) > 0.5f)
            dir = -dir;
        float ground = head.y - 1.6f;
        t.position = new Vector3(head.x, ground, head.z) + dir * Random.Range(distance.x, distance.y)
                     + Vector3.up * Random.Range(minHeight, maxHeight);
    }

    void Update()
    {
        if (m_Listener == null)
            return;
        float elapsed = Time.time - m_Started;
        var head = m_Listener.position;

        // Crickets the player has walked away from fall silent and start up again somewhere nearby.
        foreach (var src in m_Crickets)
        {
            var d = src.transform.position - head;
            d.y = 0f;
            if (d.magnitude > cricketDistance.y + 4f)
            {
                PlaceAround(src.transform, cricketDistance, 0.1f, 0.4f, null);
                src.pitch = Random.Range(0.93f, 1.07f);
            }
        }

        if (m_AnimalsStarted && owlClips != null && owlClips.Length > 0 && elapsed >= m_NextOwl && !m_Owl.isPlaying)
        {
            m_NextOwl = elapsed + Random.Range(owlInterval.x, owlInterval.y);
            // Up in the trees, away from where the last hoot came from.
            var last = m_Owl.transform.position - head;
            last.y = 0f;
            PlaceAround(m_Owl.transform, new Vector2(10f, 20f), 6f, 10f, last.sqrMagnitude > 1f ? last.normalized : (Vector3?)null);
            int clip = Random.Range(0, owlClips.Length);
            if (clip == m_LastOwlClip && owlClips.Length > 1)
                clip = (clip + 1) % owlClips.Length;
            m_LastOwlClip = clip;
            m_Owl.clip = owlClips[clip];
            m_Owl.pitch = Random.Range(0.95f, 1.05f);
            m_Owl.volume = owlVolume;
            m_Owl.Play();
        }

        if (m_AnimalsStarted && wolfClips != null && wolfTimes != null && m_NextWolf < wolfTimes.Length && elapsed >= wolfTimes[m_NextWolf])
        {
            var clip = wolfClips.Length > 0 ? wolfClips[m_NextWolf % wolfClips.Length] : null;
            if (clip != null)
            {
                PlaceAround(m_Wolves.transform, new Vector2(35f, 45f), 2f, 4f, null);
                m_Wolves.clip = clip;
                m_Wolves.volume = wolfVolume;
                m_Wolves.pitch = 1f;
                float start = wolfClipStart != null && m_NextWolf < wolfClipStart.Length ? wolfClipStart[m_NextWolf] : 0f;
                m_Wolves.time = Mathf.Clamp(start, 0f, clip.length - 1f);
                m_Wolves.Play();
                Debug.Log($"[ForestAmbience] Wolves howling ({clip.name}).");
            }
            m_NextWolf++;
        }
    }

    static AudioClip BuildWindClip(float seconds)
    {
        const int rate = 22050;
        int n = Mathf.RoundToInt(rate * seconds);
        var data = new float[n];
        var rng = new System.Random(11);

        // Wind: low-passed noise with a slow swell (period = loop length, so the loop is seamless).
        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float white = (float)rng.NextDouble() * 2f - 1f;
            lp1 += (white - lp1) * 0.04f;
            lp2 += (lp1 - lp2) * 0.1f;
            float swell = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 2f) * Mathf.Sin(t * Mathf.PI * 6f + 1f);
            data[i] = lp2 * swell;
        }

        // Cross-fade the seam.
        int fade = rate / 10;
        for (int i = 0; i < fade; i++)
        {
            float k = (float)i / fade;
            int j = n - fade + i;
            data[i] = data[i] * k + data[j] * (1f - k);
        }
        System.Array.Resize(ref data, n - fade);

        float peak = 1e-4f;
        foreach (var s in data)
            peak = Mathf.Max(peak, Mathf.Abs(s));
        for (int i = 0; i < data.Length; i++)
            data[i] *= 0.8f / peak;

        var clip = AudioClip.Create("ForestWind", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
