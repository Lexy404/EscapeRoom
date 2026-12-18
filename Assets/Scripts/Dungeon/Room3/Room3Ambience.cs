using UnityEngine;

/// <summary>
/// The quiet background of the Prophecy Laboratory: the dungeon's low hum all around the player (2D), soft enough for
/// the orbs' spoken prophecies to sit on top of it. It fades in while the player is inside room 3 and out when they
/// leave. Where room 1's ambience already hums through the dungeon (the full game) this bed plays even softer, so the
/// two do not pile up. It never mutes or changes any other sound.
/// </summary>
public class Room3Ambience : MonoBehaviour
{
    [SerializeField] private Room3Bounds bounds;
    [Tooltip("Hum volume inside the room (the dev scene, or the game when room 1's hum is gone).")]
    [SerializeField, Range(0f, 1f)] private float humVolume = 0.14f;
    [Tooltip("Hum volume when room 1's ambience is in the scene too.")]
    [SerializeField, Range(0f, 1f)] private float humVolumeWithRoom1 = 0.06f;
    [SerializeField] private float fadeSeconds = 2.5f;

    AudioSource m_Hum;
    float m_Level;
    bool m_Room1;

    public AudioSource Hum => m_Hum;

    void Awake()
    {
        m_Hum = gameObject.AddComponent<AudioSource>();
        m_Hum.clip = DungeonSounds.Hum(12f, 43);
        m_Hum.loop = true;
        m_Hum.playOnAwake = false;
        m_Hum.spatialBlend = 0f;
        m_Hum.volume = 0f;
        m_Room1 = FindAnyObjectByType<Room1Ambience>() != null;
    }

    void Start()
    {
        m_Hum.Play();
    }

    void Update()
    {
        var cam = Camera.main;
        bool inside = cam != null && (bounds == null || bounds.Contains(cam.transform.position));
        m_Level = Mathf.MoveTowards(m_Level, inside ? 1f : 0f, Time.deltaTime / Mathf.Max(0.1f, fadeSeconds));
        m_Hum.volume = m_Level * (m_Room1 ? humVolumeWithRoom1 : humVolume);
    }
}
