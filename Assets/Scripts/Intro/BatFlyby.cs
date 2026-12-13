using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Small flocks of bats that sweep over the player from one side of the forest to the other at set times.
/// Bats are procedural (body + two flapping wing meshes, one unlit dark material); a procedurally generated
/// flutter-and-squeak sound follows each flock in 3D.
/// </summary>
public class BatFlyby : MonoBehaviour
{
    [Tooltip("Seconds after start at which a flock flies by.")]
    [SerializeField] private float[] flybyTimes = { 8f, 19f };
    [SerializeField] private Material batMaterial;
    [SerializeField] private Vector2Int batsPerFlock = new Vector2Int(4, 7);
    [SerializeField] private float speed = 9f;
    [Tooltip("Wingspan in meters.")]
    [SerializeField] private float wingspan = 0.55f;
    [SerializeField] private float flapFrequency = 8f;
    [SerializeField] private bool playSound = true;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 1f;

    class Bat
    {
        public Transform body;
        public Transform leftWing;
        public Transform rightWing;
        public Vector3 offset;
        public float phase;
        public float delay;
        public float noiseSeed;
    }

    class Flock
    {
        public Vector3 start, control, end;
        public float length;
        public float time;
        public float duration;
        public readonly List<Bat> bats = new List<Bat>();
        public GameObject root;
        public AudioSource audio;
    }

    readonly List<Flock> m_Flocks = new List<Flock>();
    Mesh m_BodyMesh, m_WingMesh;
    readonly List<AudioClip> m_Clips = new List<AudioClip>();
    const int SoundVariants = 3;
    float m_StartTime;
    int m_NextFlyby;
    bool m_Started;

    [Tooltip("Flyby times count from StartFlybys() (IntroSequence calls it on the player's first step), not from OnEnable.")]
    [SerializeField] private bool waitForFirstStep = true;

    void OnEnable()
    {
        m_NextFlyby = 0;
        if (!waitForFirstStep || m_Started)
        {
            m_Started = false;
            StartFlybys();
        }
    }

    /// <summary>The scheduled flybys count their times from now.</summary>
    public void StartFlybys()
    {
        if (m_Started)
            return;
        m_Started = true;
        m_StartTime = Time.time;
        m_NextFlyby = 0;
    }

    void OnDisable()
    {
        foreach (var f in m_Flocks)
            if (f.root != null)
                Destroy(f.root);
        m_Flocks.Clear();
    }

    [ContextMenu("Fly By Now")]
    public void FlyByNow()
    {
        var cam = Camera.main;
        if (cam != null && batMaterial != null)
            SpawnFlock(cam.transform.position, cam.transform.forward);
    }

    void Update()
    {
        if (m_Started && flybyTimes != null && m_NextFlyby < flybyTimes.Length && Time.time - m_StartTime >= flybyTimes[m_NextFlyby])
        {
            m_NextFlyby++;
            FlyByNow();
        }

        for (int i = m_Flocks.Count - 1; i >= 0; i--)
        {
            if (!UpdateFlock(m_Flocks[i]))
            {
                Destroy(m_Flocks[i].root);
                m_Flocks.RemoveAt(i);
            }
        }
    }

    void SpawnFlock(Vector3 head, Vector3 viewForward)
    {
        EnsureAssets();
        var flock = new Flock();

        // Cross the player's field of view from one side to the other (alternating), swooping down in front
        // of them: the curve passes through M, a few meters ahead and a bit above eye level.
        var forward = Vector3.ProjectOnPlane(viewForward, Vector3.up);
        forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
        float lateral = m_NextFlyby % 2 == 0 ? 1f : -1f;
        var across = Vector3.Cross(Vector3.up, forward) * lateral;
        var mid = head + forward * Random.Range(4f, 7f) + Vector3.up * Random.Range(1.2f, 2.2f);
        flock.start = mid - across * 24f + forward * Random.Range(2f, 8f) + Vector3.up * Random.Range(2f, 4f);
        flock.end = mid + across * 24f + forward * Random.Range(-2f, 6f) + Vector3.up * Random.Range(2f, 5f);
        flock.control = 2f * mid - 0.5f * (flock.start + flock.end);
        flock.length = Vector3.Distance(flock.start, mid) + Vector3.Distance(mid, flock.end);
        Debug.Log($"[BatFlyby] Flock flying past {mid:F1} (head {head:F1}).");
        flock.duration = flock.length / speed;

        flock.root = new GameObject("BatFlock");
        flock.root.transform.SetParent(transform, false);
        int count = Random.Range(batsPerFlock.x, batsPerFlock.y + 1);
        for (int i = 0; i < count; i++)
            flock.bats.Add(CreateBat(flock.root.transform, i));
        flock.duration += 1f; // let the stragglers finish

        if (playSound && m_Clips.Count > 0)
        {
            var audioGo = new GameObject("BatSound");
            audioGo.transform.SetParent(flock.root.transform, false);
            var src = audioGo.AddComponent<AudioSource>();
            // A different recording-like variant, pitch and start point for every flyby.
            src.clip = m_Clips[m_NextFlyby % m_Clips.Count];
            src.loop = true;
            src.pitch = Random.Range(0.9f, 1.12f);
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f;
            src.maxDistance = 35f;
            src.dopplerLevel = 0.5f;
            src.volume = volume;
            src.time = Random.Range(0f, src.clip.length * 0.8f);
            src.Play();
            flock.audio = src;
            if (Application.isPlaying)
                StartCoroutine(LogAudio(src));
        }

        m_Flocks.Add(flock);
    }

    Bat CreateBat(Transform parent, int index)
    {
        var bat = new Bat
        {
            offset = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(-0.8f, 0.8f), 0f),
            phase = Random.Range(0f, Mathf.PI * 2f),
            delay = index * Random.Range(0.08f, 0.25f),
            noiseSeed = Random.Range(0f, 100f),
        };
        bat.body = new GameObject("Bat").transform;
        bat.body.SetParent(parent, false);
        bat.body.localScale = Vector3.one * Random.Range(0.85f, 1.15f);
        AddRenderer(bat.body.gameObject, m_BodyMesh);

        bat.rightWing = new GameObject("WingR").transform;
        bat.rightWing.SetParent(bat.body, false);
        bat.rightWing.localPosition = new Vector3(0.012f, 0.005f, 0.005f);
        AddRenderer(bat.rightWing.gameObject, m_WingMesh);

        bat.leftWing = new GameObject("WingL").transform;
        bat.leftWing.SetParent(bat.body, false);
        bat.leftWing.localPosition = new Vector3(-0.012f, 0.005f, 0.005f);
        bat.leftWing.localScale = new Vector3(-1f, 1f, 1f); // mirrored (the wing mesh is two-sided)
        AddRenderer(bat.leftWing.gameObject, m_WingMesh);
        return bat;
    }

    System.Collections.IEnumerator LogAudio(AudioSource src)
    {
        var cfg = AudioSettings.GetConfiguration();
        var listener = FindAnyObjectByType<AudioListener>();
        Debug.Log($"[BatFlyby] Audio: playing={src.isPlaying} clip={src.clip.name} rate={AudioSettings.outputSampleRate} " +
                  $"speakers={cfg.speakerMode} dsp={cfg.dspBufferSize} listener={(listener ? listener.name + "/" + listener.isActiveAndEnabled : "none")} " +
                  $"listenerVolume={AudioListener.volume} paused={AudioListener.pause}");
        yield return new WaitForSeconds(1f);
        if (src != null && listener != null)
            Debug.Log($"[BatFlyby] Audio after 1 s: playing={src.isPlaying} time={src.time:F2} virtual={src.isVirtual} " +
                      $"distance={Vector3.Distance(src.transform.position, listener.transform.position):F1}");
    }

    void AddRenderer(GameObject go, Mesh mesh)
    {
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = batMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    bool UpdateFlock(Flock flock)
    {
        flock.time += Time.deltaTime;
        Vector3 center = Vector3.zero;
        foreach (var bat in flock.bats)
        {
            float t = Mathf.Clamp01((flock.time - bat.delay) * speed / flock.length);
            var p = Bezier(flock.start, flock.control, flock.end, t);
            var tangent = BezierTangent(flock.start, flock.control, flock.end, t).normalized;
            var right = Vector3.Cross(Vector3.up, tangent).normalized;
            // Erratic, jittery bat flight around a loose formation.
            float n1 = Mathf.PerlinNoise(bat.noiseSeed, flock.time * 1.7f) - 0.5f;
            float n2 = Mathf.PerlinNoise(bat.noiseSeed + 31f, flock.time * 2.3f) - 0.5f;
            p += right * (bat.offset.x + n1 * 1.6f) + Vector3.up * (bat.offset.y + n2 * 1.2f);

            var velocity = p - bat.body.position;
            bat.body.position = p;
            if (velocity.sqrMagnitude > 1e-6f)
            {
                float bank = Mathf.Clamp(Vector3.Dot(velocity / Time.deltaTime, right) * -8f, -40f, 40f);
                bat.body.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, bank);
            }

            float flap = Mathf.Sin((flock.time * flapFrequency + bat.phase) * Mathf.PI * 2f);
            float angle = flap * 50f + 10f;
            bat.rightWing.localRotation = Quaternion.Euler(0f, 0f, angle);
            bat.leftWing.localRotation = Quaternion.Euler(0f, 0f, -angle);
            center += p;
        }

        if (flock.audio != null && flock.bats.Count > 0)
            flock.audio.transform.position = center / flock.bats.Count;
        return flock.time < flock.duration;
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    static Vector3 BezierTangent(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        return 2f * (1f - t) * (b - a) + 2f * t * (c - b);
    }

    // ------------------------------------------------------------------ assets

    void EnsureAssets()
    {
        if (m_BodyMesh == null)
            m_BodyMesh = BuildBodyMesh();
        if (m_WingMesh == null)
            m_WingMesh = BuildWingMesh(wingspan * 0.5f);
        if (m_Clips.Count == 0 && playSound)
            for (int i = 0; i < SoundVariants; i++)
                m_Clips.Add(BuildFlockClip(i));
    }

    static Mesh BuildBodyMesh()
    {
        var mb = new MeshBuilder();
        mb.AddBlob(Vector3.zero, new Vector3(0.022f, 0.02f, 0.045f), Quaternion.identity, 0.1f, 1, 4, 6);
        mb.AddBlob(new Vector3(0f, 0.006f, 0.045f), new Vector3(0.015f, 0.014f, 0.016f), Quaternion.identity, 0.05f, 2, 3, 6);
        // Ears.
        foreach (float x in new[] { -0.008f, 0.008f })
        {
            int s = mb.VertexCount;
            mb.vertices.Add(new Vector3(x - 0.004f, 0.016f, 0.048f));
            mb.vertices.Add(new Vector3(x + 0.004f, 0.016f, 0.048f));
            mb.vertices.Add(new Vector3(x * 1.3f, 0.032f, 0.044f));
            for (int i = 0; i < 3; i++) { mb.normals.Add(Vector3.forward); mb.uvs.Add(Vector2.zero); }
            mb.triangles.Add(s); mb.triangles.Add(s + 2); mb.triangles.Add(s + 1);
            mb.triangles.Add(s); mb.triangles.Add(s + 1); mb.triangles.Add(s + 2);
        }
        return mb.ToMesh("BatBody");
    }

    /// <summary>Right wing in the XZ plane (x = span, z = forward), scalloped trailing edge, two-sided.</summary>
    static Mesh BuildWingMesh(float span)
    {
        var outline = new[]
        {
            new Vector3(0f, 0f, 0.03f),
            new Vector3(0.35f, 0.02f, 0.07f),
            new Vector3(0.7f, 0.03f, 0.06f),
            new Vector3(1f, 0.01f, -0.02f),     // wing tip
            new Vector3(0.78f, 0f, -0.1f),
            new Vector3(0.7f, 0f, -0.06f),       // scallop
            new Vector3(0.55f, 0f, -0.16f),
            new Vector3(0.45f, 0f, -0.1f),       // scallop
            new Vector3(0.28f, 0f, -0.17f),
            new Vector3(0f, 0f, -0.06f),
        };
        var mb = new MeshBuilder();
        mb.vertices.Add(new Vector3(0.05f * span, 0f, 0f));
        mb.normals.Add(Vector3.up);
        mb.uvs.Add(Vector2.zero);
        foreach (var o in outline)
        {
            mb.vertices.Add(new Vector3(o.x * span, o.y * span, o.z * span));
            mb.normals.Add(Vector3.up);
            mb.uvs.Add(Vector2.zero);
        }
        for (int i = 1; i < outline.Length; i++)
        {
            mb.triangles.Add(0); mb.triangles.Add(i); mb.triangles.Add(i + 1);
            mb.triangles.Add(0); mb.triangles.Add(i + 1); mb.triangles.Add(i);
        }
        return mb.ToMesh("BatWing");
    }

    /// <summary>
    /// A flock's sound: wing flutter (noise pulsing at the flap rate) plus trains of shrill squeaks
    /// (fast down-sweeping chirps with a harmonic, in bursts of 2-5, like bat social calls).
    /// Every variant gets its own seed, so two flybys never sound the same.
    /// </summary>
    AudioClip BuildFlockClip(int variant)
    {
        const int rate = 44100;
        float seconds = 2.4f + variant * 0.35f;
        int n = Mathf.RoundToInt(rate * seconds);
        var flutter = new float[n];
        var squeak = new float[n];
        var rng = new System.Random(7 + variant * 7919);

        // Wing flutter: several bats flapping slightly out of sync, with a slightly different rate per variant.
        float lp = 0f;
        float flapRate = flapFrequency * (0.85f + 0.3f * (float)rng.NextDouble());
        int flappers = 3 + rng.Next(2);
        var flapOffsets = new float[flappers];
        for (int k = 0; k < flappers; k++)
            flapOffsets[k] = (float)rng.NextDouble();
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / rate;
            float white = (float)rng.NextDouble() * 2f - 1f;
            lp += (white - lp) * 0.25f; // soft low-pass: papery flutter
            float env = 0f;
            for (int k = 0; k < flappers; k++)
            {
                float w = Mathf.Sin((t * flapRate * (1f + k * 0.13f) + flapOffsets[k]) * Mathf.PI * 2f);
                env += Mathf.Pow(Mathf.Max(0f, w), 3f);
            }
            flutter[i] = lp * env;
        }

        // Squeak trains.
        float time = 0.1f + 0.3f * (float)rng.NextDouble();
        while (time < seconds - 0.3f)
        {
            int count = 2 + rng.Next(4);
            float baseFreq = 3800f + 2400f * (float)rng.NextDouble();
            float gap = 0.045f + 0.04f * (float)rng.NextDouble();
            for (int c = 0; c < count; c++)
            {
                float start = time + c * gap;
                float length = 0.022f + 0.02f * (float)rng.NextDouble();
                float f0 = baseFreq * (0.94f + 0.12f * (float)rng.NextDouble());
                float sweep = 0.35f + 0.25f * (float)rng.NextDouble(); // falls by 35-60 %
                float amp = 0.6f + 0.4f * (float)rng.NextDouble();
                int i0 = Mathf.RoundToInt(start * rate);
                int len = Mathf.RoundToInt(length * rate);
                double phase = 0.0;
                for (int k = 0; k < len && i0 + k < n; k++)
                {
                    float u = (float)k / len;
                    float f = f0 * (1f - sweep * u);
                    phase += f / rate;
                    float e = Mathf.Sin(u * Mathf.PI);
                    e *= e;
                    // The harmonic only where it stays below Nyquist of the 24 kHz mix Quest uses (no aliasing).
                    float harmonic = f * 2f < 11000f ? 0.35f : 0f;
                    float s = Mathf.Sin((float)(phase * Mathf.PI * 2.0)) + harmonic * Mathf.Sin((float)(phase * Mathf.PI * 4.0));
                    squeak[i0 + k] += s * e * amp;
                }
            }
            time += count * gap + 0.18f + 0.45f * (float)rng.NextDouble();
        }

        // Mix: normalise each layer, then squeaks clearly on top of the flutter.
        Normalize(flutter, 0.55f);
        Normalize(squeak, 0.6f);
        var data = new float[n];
        for (int i = 0; i < n; i++)
            data[i] = Mathf.Clamp(flutter[i] + squeak[i], -1f, 1f);

        // Fade the loop seam.
        int fade = rate / 50;
        for (int i = 0; i < fade; i++)
        {
            float k = (float)i / fade;
            data[i] *= k;
            data[n - 1 - i] *= k;
        }
        Normalize(data, 0.9f);

        var clip = AudioClip.Create("BatFlock_" + variant, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static void Normalize(float[] data, float target)
    {
        float peak = 1e-4f;
        foreach (var v in data)
            peak = Mathf.Max(peak, Mathf.Abs(v));
        for (int i = 0; i < data.Length; i++)
            data[i] *= target / peak;
    }
}
