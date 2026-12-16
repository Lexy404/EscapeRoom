using UnityEngine;

/// <summary>
/// Stage 6d: WHY THERE WAS NO MUSIC IN 6c - found by reading the code (not yet confirmed in Unity): OnDisable() paused the music source and set a flag
/// "paused"; when the room was switched on again (the main scene switches rooms on and off; Unity also stops every AudioSource of a switched-off
/// object) the code called UnPause() - which does nothing on a source that was never played or was stopped by the switch-off - so the music
/// source stayed silent for good, while the one-shot sounds (which always call Play) kept working. Now the music is started with Play() whenever it
/// should be audible and is not playing, never with UnPause(). The music also has three moods (calm / tense / victory) and a Console line says what it does.
/// A second likely reason, in the music itself: nearly all of the 6c loop was below 150 Hz (drone + low chords) and quieter than the effects, which laptop
/// and headset speakers hardly play, so even a running loop would have sounded like a faint wind. The new loops sit an octave higher, are balanced
/// toward the chords and bells, and the default music volume is 0.5.
/// (Stage 6c text follows.) Stage 6c: the sound of Room 4 ("The Basilisk's Lair"), one conductor for everything the room should sound like.
/// It only LISTENS to the room (it never changes the puzzle): the snake waking up, the fire, the green flames, the shield, the tail, the
/// petrification, the book, the gate. It does not repeat what the room and the team's parts already play (the snake's hiss when it wakes and
/// appears, the wand's spell sounds, the spell book's own opening / page / writing sounds, the stone grinding of the hatches): it adds the missing layers.
///   - dark, slow, mysterious music: starts when the player enters the room, fades out when they leave; ONE audio source, so it never piles up
///     after a petrification (the room restarts, the music just keeps going)
///   - dripping water and a cave echo (an AudioReverbZone around the room, only while the player is inside)
///   - a dramatic sound when the snake first comes out, whispers and breaths that come from the snake, the tail dragging, crackling fire
///   - the green flames going out, the shield (landing, gathering the light), the basilisk turning to stone, a short success piece, the gate, Glacius
/// Every sound has a built-in version (made from maths, see SnakeRoomSynth) and an optional slot where you can put a real recording; an empty slot = built-in.
/// </summary>
public class SnakeRoomAudio : MonoBehaviour
{
    [Header("Parts (filled in by the upgrade tool)")]
    public SnakeRoomController room;
    public Basilisk basilisk;
    public FireBowl fireBowl;
    public GreenFlames flames;
    public ShieldTarget shield;
    public TailPass tailPass;
    public Transform gate;
    [Tooltip("The torches' flames (each one gets a quiet crackle while it burns).")]
    public SnakeRoomFlameFx[] torches;

    [Header("Volumes")]
    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Range(0f, 1.5f)] public float sfxVolume = 1f;
    [Range(0f, 1.5f)] public float ambienceVolume = 0.8f;
    [Tooltip("Seconds for the music to fade in on entering and out on leaving.")]
    public float musicFadeSeconds = 4f;
    public bool playMusic = true;
    [Tooltip("Stage 6d: seconds to cross-fade between the calm, tense and victory music.")]
    public float moodFadeSeconds = 3.5f;
    [Tooltip("Stage 6d: write what the music is doing in the Console (to check it works).")]
    public bool musicLog = true;
    [Tooltip("A cave echo around the room while the player is inside.")]
    public bool caveReverb = true;

    [Header("Real recordings (optional). Empty = the built-in sound.")]
    public AudioClip musicClip;
    [Tooltip("Stage 6d: music after the basilisk appears (empty = the built-in tense music).")]
    public AudioClip musicTenseClip;
    [Tooltip("Stage 6d: music after the basilisk turned to stone (empty = the built-in calm victory music).")]
    public AudioClip musicVictoryClip;
    public AudioClip torchIgniteClip;
    public AudioClip[] dripClips;
    public AudioClip emergeClip;
    public AudioClip[] whisperClips;
    public AudioClip breathClip;
    public AudioClip tailLoopClip;
    public AudioClip fireLoopClip;
    public AudioClip igniteClip;
    public AudioClip extinguishClip;
    public AudioClip shieldLandClip;
    public AudioClip rayReturnClip;
    public AudioClip petrifyClip;
    public AudioClip successClip;
    public AudioClip gateClip;
    public AudioClip glaciusClip;

    const int PoolSize = 8;
    AudioSource[] m_Pool;
    int m_Next;
    AudioSource m_Success, m_FireBowlSrc, m_TailSrc;
    // stage 6d: one looping source per mood (calm, tense, victory)
    readonly AudioSource[] m_MusicSrc = new AudioSource[3];
    readonly SnakeRoomSynth.MusicBuilder[] m_MusicBuild = new SnakeRoomSynth.MusicBuilder[3];
    bool[] m_PTorchLit;
    int m_MoodNow = -1;
    bool m_LoggedStart, m_WarnedListener;
    AudioSource[] m_TorchSrc;
    AudioReverbZone m_Zone;
    bool m_Inside;

    // edges (a sound plays when something becomes true)
    bool m_PAwake, m_PLit, m_POut, m_PPlaced, m_PAim, m_PEnding, m_PStone, m_PBook;
    float m_DripAt, m_WhisperAt, m_BreathAt;
    float m_DuckUntil;
    float m_DuckLevel = 1f;

    void Awake()
    {
        m_Pool = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++)
            m_Pool[i] = MakeSource("SR_Sfx_" + i, transform, true, false, 1.5f, 30f);
        string[] musicNames = { "SR_Music_Calm", "SR_Music_Tense", "SR_Music_Victory" };
        for (int i = 0; i < 3; i++)
        {
            m_MusicSrc[i] = MakeSource(musicNames[i], transform, false, true, 1f, 500f);   // 2D (spatialBlend 0): music is not "in" the room
            m_MusicSrc[i].volume = 0f;
            m_MusicSrc[i].priority = 20;                                                   // important: never dropped when many sounds play
            m_MusicSrc[i].bypassReverbZones = true;                                        // the cave echo is for the room's sounds, not the score
        }
        m_Success = MakeSource("SR_Success", transform, false, false, 1f, 500f);
        if (fireBowl != null)
            m_FireBowlSrc = MakeSource("SR_FireBowl", fireBowl.transform, true, true, 2f, 22f);
        m_TailSrc = MakeSource("SR_Tail", transform, true, true, 2f, 22f);
        int t = torches != null ? torches.Length : 0;
        m_PTorchLit = new bool[t];
        m_TorchSrc = new AudioSource[t];
        for (int i = 0; i < t; i++)
            if (torches[i] != null)
                m_TorchSrc[i] = MakeSource("SR_Torch_" + i, torches[i].transform, true, true, 1.5f, 14f);
        if (caveReverb)
        {
            var go = new GameObject("SR_ReverbZone");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, room != null ? room.roomCenterHeight : 3.5f, 0f);
            m_Zone = go.AddComponent<AudioReverbZone>();
            m_Zone.reverbPreset = AudioReverbPreset.Cave;
            m_Zone.minDistance = 9f;
            m_Zone.maxDistance = 12f;
            m_Zone.enabled = false;
        }
    }

    static AudioSource MakeSource(string name, Transform parent, bool spatial, bool loop, float minDist, float maxDist)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = spatial ? 1f : 0f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = minDist;
        s.maxDistance = maxDist;
        s.dopplerLevel = 0f;
        return s;
    }

    void OnDisable()
    {
        // the room is switched off (e.g. by the main scene): everything goes quiet and nothing is left playing.
        // (Stage 6d: the music is just stopped and its volume set to 0; UpdateMusic starts it again with Play() when it should be heard.)
        for (int i = 0; i < 3; i++)
            if (m_MusicSrc[i] != null) { m_MusicSrc[i].Stop(); m_MusicSrc[i].volume = 0f; }
        m_MoodNow = -1;
        if (m_Pool != null) foreach (var s in m_Pool) if (s != null) s.Stop();
        Stop(m_Success); Stop(m_FireBowlSrc); Stop(m_TailSrc);
        if (m_TorchSrc != null) foreach (var s in m_TorchSrc) Stop(s);
        if (m_Zone != null) m_Zone.enabled = false;
        m_Inside = false;
    }

    static void Stop(AudioSource s) { if (s != null) s.Stop(); }

    // ---------------------------------------------------------------- clips (a recording if given, else the built-in sound)

    static AudioClip PickOne(AudioClip[] list, System.Func<int, AudioClip> fallback, int variants)
    {
        if (list != null)
        {
            int count = 0;
            foreach (var c in list) if (c != null) count++;
            if (count > 0)
            {
                int pick = Random.Range(0, count);
                foreach (var c in list)
                    if (c != null && pick-- == 0) return c;
            }
        }
        return fallback(Random.Range(0, variants));
    }

    void PlayAt(AudioClip clip, Vector3 position, float volume, float pitch = 1f)
    {
        if (clip == null || m_Pool == null) return;
        var s = m_Pool[m_Next];
        m_Next = (m_Next + 1) % PoolSize;
        s.Stop();
        s.transform.position = position;
        s.clip = clip;
        s.volume = Mathf.Clamp01(volume * sfxVolume);
        s.pitch = pitch;
        s.Play();
    }

    void StartLoop(AudioSource s, AudioClip clip)
    {
        if (s == null || clip == null) return;
        if (s.clip != clip) { s.clip = clip; s.time = Random.value * Mathf.Max(0.1f, clip.length - 0.1f); }
    }

    // fades a looping source towards a target volume; plays it only while it is audible
    void Fade(AudioSource s, float target, float dt, float speed = 1.2f)
    {
        if (s == null || s.clip == null) return;
        s.volume = Mathf.MoveTowards(s.volume, target, dt * speed);
        if (s.volume > 0.001f && !s.isPlaying) s.Play();
        else if (s.volume <= 0.001f && s.isPlaying) s.Pause();
    }

    static bool Rise(ref bool previous, bool now, bool allowed)
    {
        bool rose = now && !previous;
        previous = now;
        return rose && allowed;
    }

    // ---------------------------------------------------------------- every frame

    void Update()
    {
        if (room == null)
            return;
        float dt = Time.deltaTime;
        bool inside = room.PlayerInside;
        m_Inside = inside;
        if (m_Zone != null) m_Zone.enabled = inside;

        UpdateMusic(inside, dt);

        // --- events (a sound at the moment something happens; only while the player is in the room)
        Vector3 headPos = basilisk != null && basilisk.head != null ? basilisk.head.position : transform.position;
        if (basilisk != null)
        {
            if (Rise(ref m_PAwake, basilisk.IsAwake, inside))
                PlayAt(emergeClip != null ? emergeClip : SnakeRoomSynth.Emerge(), headPos, 1f);
            if (Rise(ref m_PEnding, basilisk.IsEnding, inside))
            {
                PlayAt(petrifyClip != null ? petrifyClip : SnakeRoomSynth.Petrify(), headPos, 1f);
                m_DuckUntil = Time.time + 5f;
            }
            if (Rise(ref m_PStone, basilisk.IsStone, inside))
            {
                var ok = successClip != null ? successClip : SnakeRoomSynth.Success();
                m_Success.clip = ok;
                m_Success.volume = Mathf.Clamp01(0.75f * sfxVolume);
                m_Success.Play();
                m_DuckUntil = Time.time + ok.length;
                if (gate != null)
                {
                    PlayAt(gateClip != null ? gateClip : SnakeRoomSynth.GateGroan(), gate.position, 0.9f);
                    SnakeRoomSound.PlayGrind(gate.position, 0.8f, 0.85f);      // the room's own stone-scraping sound, lower
                }
            }
        }
        if (fireBowl != null && Rise(ref m_PLit, fireBowl.IsLit, inside))
            PlayAt(igniteClip != null ? igniteClip : SnakeRoomSynth.Ignite(), fireBowl.transform.position + Vector3.up * 1f, 0.9f);
        if (flames != null && Rise(ref m_POut, flames.Extinguished, inside))
            PlayAt(extinguishClip != null ? extinguishClip : SnakeRoomSynth.Extinguish(), flames.transform.position, 1f);
        if (shield != null)
        {
            if (Rise(ref m_PPlaced, shield.IsPlaced, inside))
                PlayAt(shieldLandClip != null ? shieldLandClip : SnakeRoomSynth.ShieldClang(), shield.transform.position, 0.9f);
            if (Rise(ref m_PAim, shield.IsAiming, inside))
                PlayAt(rayReturnClip != null ? rayReturnClip : SnakeRoomSynth.RayReturn(), shield.transform.position, 0.8f);
        }
        if (Rise(ref m_PBook, room.BookLearned, inside) && room.book != null)
            PlayAt(glaciusClip != null ? glaciusClip : SnakeRoomSynth.GlaciusChime(), room.book.position + Vector3.up * 0.3f, 0.9f);

        // --- a torch catching fire (stage 6d)
        if (torches != null && m_PTorchLit != null)
            for (int i = 0; i < torches.Length && i < m_PTorchLit.Length; i++)
            {
                if (torches[i] == null) continue;
                if (Rise(ref m_PTorchLit[i], torches[i].IsBurning, inside))
                    PlayAt(torchIgniteClip != null ? torchIgniteClip : SnakeRoomSynth.TorchIgnite(), torches[i].transform.position, 0.8f);
            }

        // --- ambience: drips, whispers, breaths
        if (inside && !room.IsDead)
        {
            m_DripAt -= dt;
            if (m_DripAt <= 0f)
            {
                m_DripAt = Random.Range(1.6f, 5.5f);
                var cam = Camera.main;
                Vector3 p = room.transform.TransformPoint(new Vector3(Random.Range(-7f, 7f), 0.05f, Random.Range(-7f, 7f)));
                if (cam == null || (cam.transform.position - p).sqrMagnitude > 2.5f * 2.5f)
                    PlayAt(PickOne(dripClips, SnakeRoomSynth.Drip, 4), p, 0.55f * ambienceVolume, Random.Range(0.92f, 1.08f));
            }
            if (basilisk != null && basilisk.IsAwake && !basilisk.IsEnding)
            {
                m_WhisperAt -= dt;
                if (m_WhisperAt <= 0f)
                {
                    m_WhisperAt = Random.Range(7f, 14f);
                    PlayAt(PickOne(whisperClips, SnakeRoomSynth.Whisper, 3), headPos, 0.5f * ambienceVolume);
                }
                m_BreathAt -= dt;
                if (m_BreathAt <= 0f)
                {
                    m_BreathAt = Random.Range(13f, 24f);
                    PlayAt(breathClip != null ? breathClip : SnakeRoomSynth.Breath(), headPos, 0.5f * ambienceVolume);
                }
            }
            else
            {
                m_WhisperAt = Mathf.Max(m_WhisperAt, 5f);
                m_BreathAt = Mathf.Max(m_BreathAt, 9f);
            }
        }

        UpdateLoops(inside, dt);
    }

    void UpdateLoops(bool inside, float dt)
    {
        // fire bowl
        if (m_FireBowlSrc != null && fireBowl != null)
        {
            StartLoop(m_FireBowlSrc, fireLoopClip != null ? fireLoopClip : SnakeRoomSynth.FireLoop());
            m_FireBowlSrc.transform.position = fireBowl.transform.position + Vector3.up * 1f;
            Fade(m_FireBowlSrc, inside && fireBowl.IsLit ? 0.75f * ambienceVolume : 0f, dt, 1.0f);
        }
        // torches
        if (m_TorchSrc != null)
            for (int i = 0; i < m_TorchSrc.Length; i++)
            {
                var s = m_TorchSrc[i];
                if (s == null || torches[i] == null) continue;
                StartLoop(s, fireLoopClip != null ? fireLoopClip : SnakeRoomSynth.FireLoop());
                Fade(s, inside ? 0.3f * ambienceVolume * torches[i].Level : 0f, dt, 0.6f);
            }
        // tail
        if (m_TailSrc != null && tailPass != null)
        {
            StartLoop(m_TailSrc, tailLoopClip != null ? tailLoopClip : SnakeRoomSynth.TailLoop());
            Transform tip = null;
            if (tailPass.IsPlaying && tailPass.Parts != null)
                foreach (var part in tailPass.Parts)
                    if (part != null) { tip = part; break; }
            if (tip != null) m_TailSrc.transform.position = tip.position;
            Fade(m_TailSrc, inside && tip != null ? 0.85f * sfxVolume : 0f, dt, 1.5f);
        }
    }

    // ---------------------------------------------------------------- music (stage 6d)

    /// <summary>0 = calm, 1 = tense (the basilisk is out and the fight is on), 2 = victory (it turned to stone).</summary>
    int WantedMood()
    {
        if (basilisk == null || room == null) return 0;
        if (room.IsDead) return 0;
        if (basilisk.IsStone) return 2;
        if (basilisk.IsAwake) return 1;
        return 0;
    }

    AudioClip ClipFor(int mood)
    {
        AudioClip given = mood == 0 ? musicClip : (mood == 1 ? musicTenseClip : musicVictoryClip);
        if (given != null) return given;
        var b = m_MusicBuild[mood];
        return b != null && b.Done ? b.Result : null;
    }

    // Builds the built-in clips a little at a time (calm first, because it is needed first), a few thousand samples per frame.
    void BuildMusicStep()
    {
        for (int mood = 0; mood < 3; mood++)
        {
            AudioClip given = mood == 0 ? musicClip : (mood == 1 ? musicTenseClip : musicVictoryClip);
            if (given != null) continue;
            if (m_MusicBuild[mood] == null) m_MusicBuild[mood] = new SnakeRoomSynth.MusicBuilder((SnakeRoomSynth.Mood)mood);
            if (!m_MusicBuild[mood].Done) { m_MusicBuild[mood].Step(); return; }
        }
    }

    void UpdateMusic(bool inside, float dt)
    {
        if (!playMusic)
            return;
        // the clips are made in the background (a little every frame) from the moment the room exists, so they are ready when needed
        BuildMusicStep();
        if (!m_WarnedListener && inside && Time.timeSinceLevelLoad > 2f)
        {
            m_WarnedListener = true;
            if (FindFirstObjectByType<AudioListener>() == null)
                Debug.LogWarning("[SnakeRoom] There is no AudioListener in the scene: nothing can be heard. The player's camera normally has one.");
            else if (AudioListener.volume < 0.05f || AudioListener.pause)
                Debug.LogWarning("[SnakeRoom] The global audio is muted (AudioListener.volume = " + AudioListener.volume + ", pause = " + AudioListener.pause + "): another script has silenced all sound.");
        }

        int wanted = WantedMood();
        if (wanted != m_MoodNow)
        {
            if (musicLog && inside)
                Debug.Log("[SnakeRoom] Music mood: " + new[] { "calm", "tense", "victory" }[wanted] + (ClipFor(wanted) == null ? " (the clip is still being made)" : ""));
            m_MoodNow = wanted;
        }

        // the music steps back a little while a big moment plays (the petrification, the success piece)
        float duckTarget = Time.time < m_DuckUntil ? 0.35f : 1f;
        m_DuckLevel = Mathf.MoveTowards(m_DuckLevel, duckTarget, dt * 0.5f);
        float speed = Mathf.Max(0.05f, musicVolume) / Mathf.Max(0.5f, moodFadeSeconds);
        float fadeIn = musicVolume / Mathf.Max(0.5f, musicFadeSeconds);

        for (int mood = 0; mood < 3; mood++)
        {
            var src = m_MusicSrc[mood];
            if (src == null) continue;
            var clip = ClipFor(mood);
            if (clip != null && src.clip != clip)
            {
                bool wasPlaying = src.isPlaying;
                src.clip = clip;
                if (wasPlaying) src.Play();
            }
            if (src.clip == null) continue;
            float target = inside && mood == wanted ? musicVolume * m_DuckLevel * (mood == 2 ? 0.9f : 1f) : 0f;
            src.volume = Mathf.MoveTowards(src.volume, target, dt * Mathf.Max(mood == wanted ? Mathf.Min(speed, fadeIn) : speed, 0.02f));
            if (src.volume > 0.001f)
            {
                if (!src.isPlaying)
                {
                    src.Play();
                    if (musicLog && !m_LoggedStart)
                    {
                        m_LoggedStart = true;
                        Debug.Log("[SnakeRoom] Music started (" + src.clip.name + ", " + src.clip.length.ToString("0") + " s loop, volume " + musicVolume.ToString("0.00") + ").");
                    }
                }
            }
            else if (src.isPlaying)
            {
                src.Stop();                      // silent: stop it (it is started again with Play() when it is needed)
            }
        }
    }
}
