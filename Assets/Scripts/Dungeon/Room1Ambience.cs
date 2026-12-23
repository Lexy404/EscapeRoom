using UnityEngine;

/// <summary>
/// The sound of room 1 around the player: the dungeon's hum from the moment they wake up, a heartbeat and an uneasy
/// drone while they are among the Devil's Snare (louder when it has them; gone once the book is open), and a short
/// "solved" signal when the crystals are right and when the spell is learned. Music, once each: when the player first
/// lights the wand down here, and when a vine first gets their hand.
/// </summary>
public class Room1Ambience : MonoBehaviour
{
    [SerializeField] private CrystalSequenceLock crystals;
    [SerializeField] private SnareGrabber grabber;
    [SerializeField] private SpellBook book;

    [SerializeField, Range(0f, 1f)] private float humVolume = 0.3f;
    [Tooltip("The passage with the snares (local): the player's head inside = tension.")]
    [SerializeField] private Bounds passage = new Bounds(new Vector3(-3.6f, 1.3f, 5.1f), new Vector3(5.4f, 2.6f, 1.8f));
    [Tooltip("The chamber behind it: the same, quieter.")]
    [SerializeField] private Bounds chamber = new Bounds(new Vector3(-7.7f, 1.3f, 5.1f), new Vector3(2.8f, 2.6f, 3f));
    [SerializeField, Range(0f, 1f)] private float tensionVolume = 0.4f;
    [SerializeField, Range(0f, 1f)] private float chamberVolume = 0.2f;
    [SerializeField, Range(0f, 1f)] private float heldVolume = 0.75f;
    [SerializeField, Range(0f, 1f)] private float solvedVolume = 0.55f;

    [Header("Music (once each)")]
    [Tooltip("When Lumos is first lit in the dungeon.")]
    [SerializeField] private AudioClip firstLightMusic;
    [SerializeField, Range(0f, 1f)] private float firstLightVolume = 0.5f;
    [Tooltip("When a vine first has the player's hand; the other music makes way for it.")]
    [SerializeField] private AudioClip firstCaptureMusic;
    [SerializeField, Range(0f, 1f)] private float firstCaptureVolume = 0.7f;
    [Tooltip("Once room 1's music has ended by itself, while the player is still in room 1: this, once.")]
    [SerializeField] private AudioClip afterMusic;
    [SerializeField, Range(0f, 1f)] private float afterVolume = 0.5f;
    [Tooltip("Room 1 ends at this (the sinking wall): past it along its parent's z the player is in room 2.")]
    [SerializeField] private Transform roomEnd;

    AudioSource m_Music, m_Capture;
    LumosSpell m_Lumos;
    bool m_LightPlayed, m_CapturePlayed, m_AfterChecked;
    AudioSource m_Hum, m_Tension, m_Signal;
    AudioClip m_Solved;
    IntroSequence m_Sequence;

    void Awake()
    {
        // All around the player, not from a spot in the room.
        m_Hum = AddSource(DungeonSounds.Hum(12f, 41));
        m_Tension = AddSource(DungeonSounds.Tension(8, 42));
        m_Signal = AddSource(null);
        m_Signal.volume = 1f;
        m_Solved = DungeonSounds.Solved();
        m_Music = AddSource(firstLightMusic);
        m_Capture = AddSource(firstCaptureMusic);
        m_Music.loop = m_Capture.loop = false;
        MusicDirector.Instance.Register(m_Music);
        MusicDirector.Instance.Register(m_Capture);
    }

    AudioSource AddSource(AudioClip loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;
        source.clip = loop;
        source.loop = loop != null;
        return source;
    }

    void OnEnable()
    {
        crystals.Solved += PlaySolved;
        book.Learned += PlaySolved;
    }

    void OnDisable()
    {
        crystals.Solved -= PlaySolved;
        book.Learned -= PlaySolved;
    }

    /// <summary>Room 1 skipped or left behind (a room played again): its music never starts later.</summary>
    public void SkipMusic()
    {
        m_LightPlayed = true;
        m_CapturePlayed = true;
        m_AfterChecked = true;
        MusicDirector.Instance.Stop();
    }

    void PlaySolved() => m_Signal.PlayOneShot(m_Solved, solvedVolume);

    void Update()
    {
        if (m_Sequence == null)
            m_Sequence = FindAnyObjectByType<IntroSequence>();
        bool awake = m_Sequence != null && m_Sequence.InDungeon;
        bool held = grabber.IsHolding;

        // Not during the fall; once there, it stays.
        Fade(m_Hum, awake || m_Hum.isPlaying ? humVolume : 0f, humVolume / 4f);

        PlayMusic(awake, held);

        float tension = 0f;
        var cam = Camera.main;
        if (held)
        {
            // The first time the music says it all.
            tension = m_Capture.isPlaying ? tensionVolume : heldVolume;
        }
        else if (awake && cam != null && !book.IsOpen)
        {
            var head = transform.InverseTransformPoint(cam.transform.position);
            tension = passage.Contains(head) ? tensionVolume : chamber.Contains(head) ? chamberVolume : 0f;
        }
        Fade(m_Tension, tension, held ? 2f : 0.25f);
        m_Tension.pitch = Mathf.MoveTowards(m_Tension.pitch, held ? 1.35f : 1f, Time.deltaTime * 0.6f);
    }

    void PlayMusic(bool awake, bool held)
    {
        if (m_Lumos == null && Wand.Instance != null)
            m_Lumos = Wand.Instance.FindSpell<LumosSpell>();
        if (!m_LightPlayed && awake && !m_CapturePlayed && m_Lumos != null && m_Lumos.IsLit)
        {
            m_LightPlayed = true;
            m_Music.volume = firstLightVolume;
            m_Music.Play();
        }
        if (!m_CapturePlayed && held)
        {
            m_CapturePlayed = true;
            if (MusicDirector.Instance.Current != null)
                MusicDirector.Instance.Stop(1.5f); // the snare's music comes at once
            m_Capture.volume = firstCaptureVolume;
            m_Capture.Play();
        }
        if (m_CapturePlayed && m_Music.isPlaying)
            Fade(m_Music, 0f, firstLightVolume / 0.6f);

        // Room 1's music over (by itself): if the player is still in room 1, its second part.
        if (!m_AfterChecked && (m_LightPlayed || m_CapturePlayed) && !m_Music.isPlaying && !m_Capture.isPlaying)
        {
            m_AfterChecked = true;
            if (afterMusic != null && InRoom1() && !MusicDirector.Instance.AnyPlaying)
                MusicDirector.Instance.Play("room1b", afterMusic, afterVolume);
        }
    }

    bool InRoom1()
    {
        var cam = Camera.main;
        if (cam == null || roomEnd == null || roomEnd.parent == null)
            return true;
        return roomEnd.parent.InverseTransformPoint(cam.transform.position).z < roomEnd.localPosition.z;
    }

    static void Fade(AudioSource source, float volume, float perSecond)
    {
        source.volume = Mathf.MoveTowards(source.volume, volume, perSecond * Time.deltaTime);
        if (source.volume > 0f && !source.isPlaying)
            source.Play();
        else if (source.volume <= 0f && source.isPlaying)
            source.Stop();
    }
}
