using System.Collections;
using UnityEngine;

/// <summary>
/// An old iron double door with a serpent on each leaf. <see cref="Open"/>: the serpents' eyes light up, they open
/// their jaws with a hiss, the latch gives with a clunk, and the leaves swing slowly towards the player, grinding,
/// while smoke pours out of the passage; when they are half open, something whispers; they stop with a slam. <see cref="Warn"/> (wrong crystal order):
/// the eyes turn red and the serpents flick their forked tongues. Without serpents (room 2) only the latch and the leaves.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class SerpentDoor : MonoBehaviour
{
    [SerializeField] private SerpentCarving[] serpents;
    [SerializeField] private Color eyeGlow = new Color(0.55f, 1.2f, 0.4f);
    [SerializeField] private Color eyeAngry = new Color(1.4f, 0.12f, 0.05f);

    [Header("Leaves")]
    [Tooltip("Hinge of the left leaf: turns about its local Y by +openAngle to open.")]
    [SerializeField] private Transform leftLeaf;
    [Tooltip("Hinge of the right leaf: turns about its local Y by -openAngle to open.")]
    [SerializeField] private Transform rightLeaf;
    [SerializeField] private float openAngle = 84f;
    [SerializeField] private float openSeconds = 16f;
    [Tooltip("How far the leaves jolt when the latch gives, in degrees.")]
    [SerializeField] private float latchJolt = 1.8f;

    [Header("Effects")]
    [Tooltip("Dust and mist pouring out of the passage while the leaves swing open (looping systems).")]
    [SerializeField] private ParticleSystem[] dust;
    [Tooltip("The smoke keeps coming this long after the leaves are fully open...")]
    [SerializeField] private float smokeAfterOpen = 2f;
    [Tooltip("...then thins out over this many seconds; what is in the air drifts apart on its own.")]
    [SerializeField] private float smokeFade = 2.5f;
    [Tooltip("Blocks the way while the door is shut.")]
    [SerializeField] private Collider blocker;
    [Tooltip("Plays while the leaves swing; loops if the swing is longer than the clip.")]
    [SerializeField] private AudioClip swingSound;
    [Tooltip("Plays once when the leaves reach their stops.")]
    [SerializeField] private AudioClip slamSound;
    [Tooltip("Level of the swing sound while the whisper plays, so the whisper is heard over it.")]
    [SerializeField, Range(0f, 1f)] private float swingDuck = 0.4f;
    [Tooltip("Starts when the leaves are half open: something in the dark whispers.")]
    [SerializeField] private AudioClip whisper;
    [SerializeField, Range(0f, 1f)] private float whisperVolume = 1f;
    [Tooltip("The whisper plays at full volume this long, then fades out over whisperFade seconds.")]
    [SerializeField] private float whisperHold = 7.5f;
    [SerializeField] private float whisperFade = 2.5f;

    AudioSource m_Audio;
    AudioSource m_WhisperAudio;
    AudioSource m_SwingAudio;
    bool m_Whispering;
    Quaternion m_LeftClosed;
    Quaternion m_RightClosed;
    Coroutine m_Warn;
    Color m_EyeColor;

    public bool IsOpen { get; private set; }
    public bool IsOpening { get; private set; }

    /// <summary>Raised when the leaves are open and the way is free.</summary>
    public event System.Action Opened;

    void Awake()
    {
        m_Audio = GetComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 5f;
        m_Audio.maxDistance = 25f;
        // Their own sources, so their volumes can be faded.
        m_WhisperAudio = AddSource(0.6f); // partly all around the player, partly from the passage
        m_SwingAudio = AddSource(1f);
        m_SwingAudio.clip = swingSound;
        m_SwingAudio.loop = true;
        if (leftLeaf != null)
            m_LeftClosed = leftLeaf.localRotation;
        if (rightLeaf != null)
            m_RightClosed = rightLeaf.localRotation;
        m_EyeColor = eyeGlow;
        SetEyes(0f);
    }

    AudioSource AddSource(float spatialBlend)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatialBlend;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 5f;
        source.maxDistance = 25f;
        return source;
    }

    public void Open()
    {
        if (IsOpen || IsOpening)
            return;
        if (m_Warn != null)
        {
            StopCoroutine(m_Warn);
            m_Warn = null;
            ForEachSerpent(s => s.HideTongue());
        }
        m_EyeColor = eyeGlow;
        StartCoroutine(OpenRoutine());
    }

    /// <summary>The serpents are angry (wrong crystal order): red eyes, a few flicks of the tongues.</summary>
    public void Warn()
    {
        if (IsOpen || IsOpening)
            return;
        if (m_Warn != null)
            StopCoroutine(m_Warn);
        m_Warn = StartCoroutine(WarnRoutine());
    }

    IEnumerator WarnRoutine()
    {
        m_EyeColor = eyeAngry;
        const float duration = 2.4f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            SetEyes(Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((duration - t) / 0.6f));
            float time = t;
            ForEachSerpent(s => s.AnimateTongue(time, duration));
            yield return null;
        }
        ForEachSerpent(s => s.HideTongue());
        SetEyes(0f);
        m_EyeColor = eyeGlow;
        m_Warn = null;
    }

    IEnumerator OpenRoutine()
    {
        IsOpening = true;
        yield return new WaitForSeconds(0.6f); // let the last crystal's chime ring

        if (serpents != null && serpents.Length > 0)
            yield return WakeSerpents();

        // The latch gives: a heavy clunk and a small jolt of both leaves.
        m_Audio.PlayOneShot(DungeonSounds.Clunk(3), 1f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.12f)
        {
            float jolt = latchJolt * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI * 0.5f);
            SetLeaves(jolt, jolt);
            yield return null;
        }
        yield return new WaitForSeconds(0.45f);

        // The slow swing: stiff old hinges, so the speed stutters (catches and lurches), over a long iron grind.
        m_SwingAudio.volume = 1f;
        if (swingSound != null)
            m_SwingAudio.Play();
        if (dust != null)
            foreach (var d in dust)
                if (d != null)
                    d.Play();
        float progressL = 0f, progressR = 0f;
        bool whispered = false;
        const float rightLag = 0.35f;
        for (float t = 0f; progressL < 1f || progressR < 1f; t += Time.deltaTime)
        {
            progressL = Mathf.Min(1f, progressL + Stutter(t, 0f) * Time.deltaTime / openSeconds);
            if (t > rightLag)
                progressR = Mathf.Min(1f, progressR + Stutter(t, 17f) * Time.deltaTime / openSeconds);
            SetLeaves(Swing(progressL), Swing(progressR));
            if (blocker != null && Mathf.Min(progressL, progressR) > 0.55f)
                blocker.enabled = false; // wide enough to walk through
            if (!whispered && Mathf.Min(progressL, progressR) > 0.5f)
            {
                // Half open: something in the dark whispers.
                whispered = true;
                StartCoroutine(Whisper());
            }
            m_SwingAudio.volume = Mathf.MoveTowards(m_SwingAudio.volume, m_Whispering ? swingDuck : 1f, Time.deltaTime / 0.8f);
            yield return null;
        }
        if (slamSound != null)
            m_Audio.PlayOneShot(slamSound, 1f);
        StartCoroutine(FadeOutSwing());
        StartCoroutine(EndSmoke());
        FinishOpening();

        // The eyes go out slowly: the door has done its job.
        for (float t = 1f; t > 0f; t -= Time.deltaTime / 3f)
        {
            SetEyes(t);
            yield return null;
        }
        SetEyes(0f);
    }

    IEnumerator WakeSerpents()
    {
        // Eyes light up.
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
        {
            SetEyes(t);
            yield return null;
        }
        SetEyes(1f);

        // Jaws open with a hiss.
        m_Audio.PlayOneShot(DungeonSounds.Hiss(11), 0.7f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            ForEachSerpent(s => s.SetJaw(k));
            yield return null;
        }
        ForEachSerpent(s => s.SetJaw(1f));
        yield return new WaitForSeconds(0.5f);
    }

    IEnumerator EndSmoke()
    {
        if (dust == null)
            yield break;
        yield return new WaitForSeconds(smokeAfterOpen);
        var rates = new float[dust.Length];
        for (int i = 0; i < dust.Length; i++)
            if (dust[i] != null)
                rates[i] = dust[i].emission.rateOverTimeMultiplier;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, smokeFade))
        {
            for (int i = 0; i < dust.Length; i++)
            {
                if (dust[i] == null)
                    continue;
                var emission = dust[i].emission;
                emission.rateOverTimeMultiplier = rates[i] * (1f - t);
            }
            yield return null;
        }
        StopSmoke();
    }

    // No new puffs; the ones in the air live on and fade.
    void StopSmoke()
    {
        if (dust == null)
            return;
        foreach (var d in dust)
            if (d != null)
                d.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    IEnumerator FadeOutSwing()
    {
        float from = m_SwingAudio.volume;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
        {
            m_SwingAudio.volume = from * (1f - t);
            yield return null;
        }
        m_SwingAudio.Stop();
    }

    IEnumerator Whisper()
    {
        if (whisper == null)
            yield break;
        m_WhisperAudio.clip = whisper;
        m_WhisperAudio.volume = whisperVolume;
        m_WhisperAudio.Play();
        m_Whispering = true;
        yield return new WaitForSeconds(whisperHold);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, whisperFade))
        {
            m_WhisperAudio.volume = whisperVolume * (1f - Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        m_WhisperAudio.Stop();
        m_Whispering = false;
    }

    // Angle along the swing, from the latch's jolt to fully open: a slow start, a gentle stop.
    float Swing(float progress)
    {
        float k = progress < 0.5f ? 2f * progress * progress : 1f - Mathf.Pow(-2f * progress + 2f, 2f) * 0.5f;
        return Mathf.Lerp(latchJolt, openAngle, k);
    }

    // Speed factor around 1: catches and lurches of a heavy leaf on rusty hinges.
    static float Stutter(float t, float seed)
    {
        float n = Mathf.PerlinNoise(t * 2.3f + seed, seed * 0.37f);
        return Mathf.Lerp(0.25f, 1.75f, n);
    }

    void SetLeaves(float leftDeg, float rightDeg)
    {
        if (leftLeaf != null)
            leftLeaf.localRotation = m_LeftClosed * Quaternion.Euler(0f, leftDeg, 0f);
        if (rightLeaf != null)
            rightLeaf.localRotation = m_RightClosed * Quaternion.Euler(0f, -rightDeg, 0f);
    }

    /// <summary>Puts the door in the open state at once (no animation): for testing and for skipping.</summary>
    public void SetOpenNow()
    {
        StopAllCoroutines();
        m_Warn = null;
        if (m_WhisperAudio != null)
            m_WhisperAudio.Stop();
        if (m_SwingAudio != null)
            m_SwingAudio.Stop();
        m_Whispering = false;
        StopSmoke();
        ForEachSerpent(s => s.HideTongue());
        FinishOpening();
    }

    void FinishOpening()
    {
        SetLeaves(openAngle, openAngle);
        ForEachSerpent(s => s.SetJaw(1f));
        if (blocker != null)
            blocker.enabled = false;
        IsOpening = false;
        if (IsOpen)
            return;
        IsOpen = true;
        Opened?.Invoke();
    }

    void SetEyes(float k)
    {
        var color = m_EyeColor;
        ForEachSerpent(s => s.SetEyes(k, color));
    }

    void ForEachSerpent(System.Action<SerpentCarving> action)
    {
        if (serpents == null)
            return;
        foreach (var s in serpents)
            if (s != null)
                action(s);
    }
}
