using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One piece of music at a time. A new piece cuts the one playing only after fading it out for
/// <see cref="CutSeconds"/>; a piece that ends by itself is followed by nothing unless a cue asks for the next one.
/// Other music players (room 1's own pieces) register their sources, so they are faded out the same way.
/// Made on first use, in the scene (a reload starts it afresh).
/// </summary>
public class MusicDirector : MonoBehaviour
{
    public const float CutSeconds = 2.5f;

    static MusicDirector s_Instance;

    public static MusicDirector Instance
    {
        get
        {
            if (s_Instance == null)
                s_Instance = new GameObject("MusicDirector").AddComponent<MusicDirector>();
            return s_Instance;
        }
    }

    readonly List<AudioSource> m_Others = new List<AudioSource>();
    AudioSource m_Source;
    Coroutine m_Change;
    bool m_Changing; // set in the coroutine itself: it may end before StartCoroutine returns
    string m_Pending;

    /// <summary>The piece last started here (null after a stop).</summary>
    public string Current { get; private set; }

    /// <summary>Any music sounding, here or in a registered source, or about to.</summary>
    public bool AnyPlaying
    {
        get
        {
            if (m_Changing || m_Source.isPlaying)
                return true;
            foreach (var s in m_Others)
                if (s != null && s.isPlaying)
                    return true;
            return false;
        }
    }

    public bool IsPlaying(string id) => id != null && (m_Pending == id || Current == id && m_Source.isPlaying);

    void Awake()
    {
        if (s_Instance != null && s_Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        s_Instance = this;
        m_Source = gameObject.AddComponent<AudioSource>();
        m_Source.playOnAwake = false;
        m_Source.spatialBlend = 0f;
        m_Source.loop = false;
        m_Source.priority = 0;
    }

    void OnDestroy()
    {
        if (s_Instance == this)
            s_Instance = null;
    }

    public void Register(AudioSource source)
    {
        if (source != null && !m_Others.Contains(source))
            m_Others.Add(source);
    }

    /// <summary>Plays a piece once (or over and over, loop); whatever sounds now is faded out first.</summary>
    public void Play(string id, AudioClip clip, float volume, bool loop = false)
    {
        if (clip == null || IsPlaying(id))
            return;
        if (m_Change != null)
            StopCoroutine(m_Change);
        m_Changing = false;
        m_Pending = id;
        m_Change = StartCoroutine(Change(id, clip, volume, CutSeconds, loop));
    }

    /// <summary>Fades out whatever sounds (a room skipped, played again).</summary>
    public void Stop(float seconds = CutSeconds)
    {
        if (m_Change != null)
            StopCoroutine(m_Change);
        m_Changing = false;
        m_Pending = null;
        m_Change = StartCoroutine(Change(null, null, 0f, seconds, false));
    }

    IEnumerator Change(string id, AudioClip clip, float volume, float seconds, bool loop)
    {
        m_Changing = true;
        var fading = new List<AudioSource>();
        var from = new List<float>();
        if (m_Source.isPlaying)
        {
            fading.Add(m_Source);
            from.Add(m_Source.volume);
        }
        foreach (var s in m_Others)
            if (s != null && s.isPlaying)
            {
                fading.Add(s);
                from.Add(s.volume);
            }
        if (fading.Count > 0)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = 1f - t / seconds;
                for (int i = 0; i < fading.Count; i++)
                    if (fading[i] != null)
                        fading[i].volume = from[i] * k * k; // falls fast, then trails off
                yield return null;
            }
            foreach (var s in fading)
                if (s != null)
                    s.Stop();
        }
        Current = id;
        m_Pending = null;
        m_Changing = false;
        if (clip != null)
        {
            m_Source.clip = clip;
            m_Source.loop = loop;
            m_Source.volume = volume;
            m_Source.Play();
        }
    }
}
