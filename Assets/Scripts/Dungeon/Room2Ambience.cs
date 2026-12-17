using System.Collections;
using UnityEngine;

/// <summary>
/// The sound of the collapsed hall: wind out of the pit, and now and then the vault gives a little: dust and pebbles
/// come down over the pit and knock against its walls on the way into the dark, or stone groans somewhere in the walls.
/// Once, when the player stands on the right piece in the second place of the bridge, the dungeon itself answers: a moan
/// wells up out of the pit, and in it something big hisses below, behind them; later once more, further off.
/// The dungeon's hum is room 1's and goes on here; torches, drips, the bridge and the cage sound by themselves.
/// </summary>
public class Room2Ambience : MonoBehaviour
{
    [SerializeField] private SpellBook book;
    [SerializeField, Range(0f, 1f)] private float solvedVolume = 0.55f;

    [Header("The pit")]
    [SerializeField] private Vector3 windAt = new Vector3(0f, -2.5f, 15f);
    [SerializeField, Range(0f, 1f)] private float windVolume = 0.5f;

    [Header("The vault gives a little")]
    [Tooltip("Pause between two times (s).")]
    [SerializeField] private Vector2 every = new Vector2(16f, 34f);
    [Tooltip("Where pebbles come down from (local); never over the bridge or the floor.")]
    [SerializeField] private Vector3[] looseSpots;
    [SerializeField] private ParticleSystem dust;
    [SerializeField] private ParticleSystem pebbles;
    [SerializeField, Range(0f, 1f)] private float pebblesVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float groanVolume = 0.22f;

    [Header("The voice of the pit (hall echo is in the clips)")]
    [SerializeField] private StoneBridge bridge;
    [Tooltip("The place of the bridge that wakes it (0 = the nearest).")]
    [SerializeField] private int voicePlace = 1;
    [SerializeField] private AudioClip pitEcho;
    [Tooltip("The hiss itself, heard from where the snake is...")]
    [SerializeField] private AudioClip hiss;
    [Tooltip("...and the hall's answer to it, all around.")]
    [SerializeField] private AudioClip hissEcho;
    [SerializeField, Range(0f, 1f)] private float pitEchoVolume = 0.85f;
    [SerializeField, Range(0f, 1f)] private float hissVolume = 0.9f;
    [Tooltip("Seconds after the step: the first hiss, close; the second one, far.")]
    [SerializeField] private Vector2 hissAt = new Vector2(2.8f, 10.5f);

    AudioSource m_Wind, m_Stone, m_Signal, m_Voice, m_Hall, m_Snake;
    bool m_Spoken;
    AudioClip[] m_Pebbles;
    AudioClip m_Groan, m_Solved;
    float m_Next;
    int m_Count;

    void Awake()
    {
        m_Wind = AddSource("PitWind", 3f, 13f);
        m_Wind.transform.localPosition = windAt;
        m_Wind.clip = DungeonSounds.PitWind(9f, 81);
        m_Wind.loop = true;
        m_Wind.volume = windVolume;
        m_Stone = AddSource("LooseStone", 2.5f, 18f);
        m_Signal = AddSource("Signal", 1f, 2f);
        m_Signal.spatialBlend = 0f;
        m_Voice = AddSource("PitVoice", 1f, 2f);
        m_Voice.spatialBlend = 0f;
        m_Hall = AddSource("HissEcho", 1f, 2f);
        m_Hall.spatialBlend = 0f;
        m_Snake = AddSource("Hiss", 4f, 24f);
        m_Voice.priority = m_Hall.priority = m_Snake.priority = 20;
        m_Pebbles = new[] { DungeonSounds.PebblesDown(82), DungeonSounds.PebblesDown(83), DungeonSounds.PebblesDown(84) };
        m_Groan = DungeonSounds.StoneGrind(2.4f, 85);
        m_Solved = DungeonSounds.Solved();
    }

    AudioSource AddSource(string called, float near, float far)
    {
        var go = new GameObject(called);
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = near;
        source.maxDistance = far;
        return source;
    }

    void OnEnable()
    {
        book.Learned += PlaySolved;
        bridge.SteppedOnRight += OnStep;
        m_Wind.Play();
        m_Next = Time.time + every.x;
    }

    void OnDisable()
    {
        book.Learned -= PlaySolved;
        bridge.SteppedOnRight -= OnStep;
    }

    void OnStep(int place)
    {
        if (place != voicePlace || m_Spoken)
            return;
        m_Spoken = true;
        StartCoroutine(Speak());
    }

    IEnumerator Speak()
    {
        m_Next = Mathf.Max(m_Next, Time.time + 16f); // nothing else falls or groans meanwhile
        m_Voice.PlayOneShot(pitEcho, pitEchoVolume);
        yield return new WaitForSeconds(hissAt.x);
        yield return Hiss(1f, 1f, -1.7f, -1.4f, 1.6f);
        yield return new WaitForSeconds(Mathf.Max(0f, hissAt.y - hissAt.x - hiss.length));
        yield return Hiss(0.4f, 0.9f, 2.4f, -4f, -2.5f);
    }

    /// <summary>It starts behind the player, down in the pit, and crawls along under the bridge.</summary>
    IEnumerator Hiss(float loud, float pitch, float x, float y, float behind)
    {
        var cam = Camera.main;
        float z = cam != null ? transform.InverseTransformPoint(cam.transform.position).z : windAt.z;
        float from = Mathf.Clamp(z - behind, 12.8f, 17.2f), to = Mathf.Clamp(z + behind, 12.8f, 17.2f);
        m_Snake.clip = hiss;
        m_Snake.volume = hissVolume * loud;
        m_Snake.pitch = m_Hall.pitch = pitch;
        m_Snake.Play();
        m_Hall.PlayOneShot(hissEcho, hissVolume * loud * 0.75f);
        float seconds = hiss.length / pitch;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            m_Snake.transform.localPosition = new Vector3(x * (1f + 0.3f * Mathf.Sin(k * 9f)), y - 0.5f * k, Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k)));
            yield return null;
        }
    }

    void PlaySolved() => m_Signal.PlayOneShot(m_Solved, solvedVolume);

    void Update()
    {
        if (Time.time < m_Next || looseSpots.Length == 0)
            return;
        m_Next = Time.time + Random.Range(every.x, every.y);
        var spot = looseSpots[Random.Range(0, looseSpots.Length)];
        m_Stone.transform.localPosition = spot;
        if (++m_Count % 3 == 0)
        {
            m_Stone.pitch = Random.Range(0.6f, 0.75f);
            m_Stone.PlayOneShot(m_Groan, groanVolume);
            return;
        }
        m_Stone.pitch = Random.Range(0.9f, 1.1f);
        m_Stone.PlayOneShot(m_Pebbles[Random.Range(0, m_Pebbles.Length)], pebblesVolume);
        dust.transform.localPosition = pebbles.transform.localPosition = spot;
        dust.Emit(3);
        pebbles.Emit(5);
    }
}
