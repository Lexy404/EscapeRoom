using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The iron seal on room 3's exit door. It counts the beams that end on it (<see cref="OrbSocket.IsBeamOnLock"/>).
/// Nothing is judged before all three arrive (deferred validation: one orb at a time tells the player nothing). With
/// three beams on it, it weighs the three orbs that sent them:
///  - all three are true prophecies: it glows white-hot, melts and runs <see cref="onSolved"/> (wired to the exit
///    door's Open); the three orbs stay where they are for good;
///  - even one is false: the three orbs scream together and flash red, every brazier goes out and the three orbs fly
///    back to their shelves - without showing which one was wrong.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class ProphecyDoorLock : MonoBehaviour
{
    [SerializeField] private OrbSocket[] sockets;
    [SerializeField] private int beamsRequired = 3;
    [Tooltip("Where the beams end (the front face of the seal).")]
    [SerializeField] private Transform beamTarget;
    [Tooltip("Parent of the seal's meshes; it is squashed while melting (pivot at its bottom).")]
    [SerializeField] private Transform visual;
    [SerializeField] private Renderer lockBody;
    [SerializeField] private Renderer runes;
    [SerializeField] private ParticleSystem meltFx;
    [SerializeField] private float meltSeconds = 3.5f;
    [Tooltip("Seconds the three beams rest on the seal (it hums, the runes rise) before it gives its verdict.")]
    [SerializeField] private float judgeSeconds = 1.2f;
    [SerializeField] private Color runesDark = new Color(0.25f, 0.12f, 0.03f);
    [SerializeField] private Color runesLit = new Color(1.6f, 1.2f, 0.6f);
    [SerializeField] private Color hot = new Color(2.2f, 0.9f, 0.3f);
    [SerializeField] private AudioClip meltSound;
    [SerializeField] private UnityEvent onSolved;

    static readonly int s_Color = Shader.PropertyToID("_Color");
    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");

    AudioSource m_Audio, m_Hum;
    Material m_Body, m_Runes;
    Color m_BodyBase;
    float m_Shown;

    public Transform BeamTarget => beamTarget != null ? beamTarget : transform;
    public int BeamCount { get; private set; }
    public int BeamsRequired => beamsRequired;
    public bool IsSolved { get; private set; }
    public bool IsMelted { get; private set; }
    /// <summary>Three beams are on the seal and it is weighing them.</summary>
    public bool IsJudging { get; private set; }
    /// <summary>How many times a wrong set of three was thrown back.</summary>
    public int Failures { get; private set; }
    /// <summary>For editor wiring (the door's Open).</summary>
    public UnityEvent OnSolvedEvent => onSolved;

    public event System.Action<int> BeamCountChanged;
    public event System.Action Solved;
    /// <summary>A wrong set of three: they screamed and went home, the braziers went out.</summary>
    public event System.Action Failed;

    void Awake()
    {
        m_Audio = GetComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 1.5f;
        m_Audio.maxDistance = 18f;
        var hum = new GameObject("Hum");
        hum.transform.SetParent(transform, false);
        m_Hum = hum.AddComponent<AudioSource>();
        m_Hum.playOnAwake = false;
        m_Hum.loop = true;
        m_Hum.spatialBlend = 1f;
        m_Hum.rolloffMode = AudioRolloffMode.Linear;
        m_Hum.minDistance = 1f;
        m_Hum.maxDistance = 10f;
        m_Hum.volume = 0f;
        if (lockBody != null)
        {
            m_Body = lockBody.material;
            m_BodyBase = m_Body.HasProperty(s_SelfLight) ? m_Body.GetColor(s_SelfLight) : Color.black;
        }
        if (runes != null)
            m_Runes = runes.material;
    }

    void OnEnable()
    {
        if (sockets == null)
            return;
        foreach (var s in sockets)
            if (s != null)
                s.BeamChanged += OnBeamChanged;
    }

    void OnDisable()
    {
        if (sockets == null)
            return;
        foreach (var s in sockets)
            if (s != null)
                s.BeamChanged -= OnBeamChanged;
    }

    void OnDestroy()
    {
        if (m_Body != null)
            Destroy(m_Body);
        if (m_Runes != null)
            Destroy(m_Runes);
    }

    void OnBeamChanged(OrbSocket _) => Recount();

    void Recount()
    {
        int count = 0;
        foreach (var s in sockets)
            if (s != null && s.IsBeamOnLock)
                count++;
        if (count == BeamCount)
            return;
        bool more = count > BeamCount;
        BeamCount = count;
        BeamCountChanged?.Invoke(count);
        if (!IsSolved)
        {
            if (more)
                m_Audio.PlayOneShot(DungeonSounds.CrystalChime(Mathf.Clamp(count, 0, 3)), 0.7f);
            if (m_Hum.clip == null)
                m_Hum.clip = DungeonSounds.Hum(4f, 3);
            if (count > 0 && !m_Hum.isPlaying)
                m_Hum.Play();
            m_Hum.volume = 0.25f * count / Mathf.Max(1, beamsRequired);
        }
        if (count >= beamsRequired && !IsSolved && !IsJudging)
            StartCoroutine(Judge());
    }

    /// <summary>The orbs whose beams end on the seal right now.</summary>
    System.Collections.Generic.List<ProphecyOrb> OrbsOnSeal()
    {
        var list = new System.Collections.Generic.List<ProphecyOrb>();
        foreach (var s in sockets)
            if (s != null && s.IsBeamOnLock && s.Occupant != null)
                list.Add(s.Occupant);
        return list;
    }

    IEnumerator Judge()
    {
        IsJudging = true;
        // A held breath: the three beams rest on the seal, its runes rise and it hums...
        for (float t = 0f; t < judgeSeconds; t += Time.deltaTime)
        {
            if (BeamCount < beamsRequired) // a beam was taken away meanwhile: no verdict
            {
                IsJudging = false;
                yield break;
            }
            yield return null;
        }
        var orbs = OrbsOnSeal();
        bool allTrue = orbs.Count >= beamsRequired;
        foreach (var o in orbs)
            allTrue &= o.IsCorrect;
        IsJudging = false;
        if (allTrue)
            Solve();
        else
            Fail(orbs);
    }

    /// <summary>A wrong set: all three scream at once and go home, and every brazier goes out. Which was wrong stays hidden.</summary>
    void Fail(System.Collections.Generic.List<ProphecyOrb> orbs)
    {
        Failures++;
        foreach (var o in orbs)
            o.Reject();
        var braziers = new System.Collections.Generic.HashSet<Brazier>();
        foreach (var s in sockets)
            if (s != null && s.Brazier != null)
                braziers.Add(s.Brazier);
        foreach (var b in braziers)
            b.SetLit(false);
        m_Hum.Stop();
        m_Hum.volume = 0f;
        Failed?.Invoke();
    }

    /// <summary>Melts the lock now (also for testing and skipping).</summary>
    public void Solve()
    {
        if (IsSolved)
            return;
        IsSolved = true;
        if (sockets != null)
            foreach (var s in sockets)
                if (s != null && s.Occupant != null)
                    s.Occupant.Lock();
        StartCoroutine(Melt());
    }

    IEnumerator Melt()
    {
        m_Audio.PlayOneShot(meltSound != null ? meltSound : ProphecySounds.Melt(), 1f);
        if (meltFx != null)
            meltFx.Play(true);
        var scale = visual != null ? visual.localScale : Vector3.one;
        for (float t = 0f; t < meltSeconds; t += Time.deltaTime)
        {
            float k = t / meltSeconds;
            if (m_Body != null)
            {
                // Dark iron -> deep red -> white-hot.
                var glow = k < 0.5f ? Color.Lerp(Color.black, hot * 0.5f, k * 2f) : Color.Lerp(hot * 0.5f, hot * 1.4f, (k - 0.5f) * 2f);
                m_Body.SetColor(s_SelfLight, m_BodyBase + glow);
            }
            if (visual != null && k > 0.3f)
            {
                float melt = Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.7f);
                visual.localScale = new Vector3(scale.x * (1f + 0.25f * melt), scale.y * (1f - 0.95f * melt), scale.z);
            }
            m_Hum.volume = Mathf.Lerp(m_Hum.volume, 0f, Time.deltaTime);
            yield return null;
        }
        m_Hum.Stop();
        if (visual != null)
            visual.gameObject.SetActive(false);
        if (meltFx != null)
            meltFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        m_Audio.PlayOneShot(DungeonSounds.Solved(), 0.9f);
        IsMelted = true;
        onSolved?.Invoke();
        Solved?.Invoke();
    }

    void Update()
    {
        if (m_Runes == null)
            return;
        float target = IsSolved ? 1.4f : (float)BeamCount / Mathf.Max(1, beamsRequired);
        m_Shown = Mathf.MoveTowards(m_Shown, target, Time.deltaTime * 1.5f);
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * (3f + 4f * m_Shown));
        m_Runes.SetColor(s_Color, Color.Lerp(runesDark, runesLit, Mathf.Clamp01(m_Shown)) * pulse * Mathf.Max(1f, m_Shown));
    }
}
