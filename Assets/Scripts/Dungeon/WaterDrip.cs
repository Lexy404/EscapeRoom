using UnityEngine;

/// <summary>Water dripping from the ceiling at this spot: a plink every few seconds, with a cave echo, and rings on the puddle.</summary>
[RequireComponent(typeof(AudioSource))]
public class WaterDrip : MonoBehaviour
{
    [SerializeField] private Vector2 interval = new Vector2(1.8f, 5.5f);
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.55f;
    [SerializeField] private int seed = 1;

    [Tooltip("Puddle under the drip (EscapeRoom/DungeonPuddle): rings spread on it after every drop.")]
    [SerializeField] private Renderer puddle;

    static readonly int s_DropTime = Shader.PropertyToID("_DropTime");

    AudioSource m_Source;
    AudioClip[] m_Clips;
    float m_Next;
    int m_Last = -1;

    void Awake()
    {
        m_Source = GetComponent<AudioSource>();
        m_Source.playOnAwake = false;
        m_Source.loop = false;
        m_Source.spatialBlend = 1f;
        m_Source.rolloffMode = AudioRolloffMode.Linear;
        m_Source.minDistance = 1f;
        m_Source.maxDistance = 14f;
        m_Clips = new AudioClip[3];
        for (int i = 0; i < m_Clips.Length; i++)
            m_Clips[i] = DungeonSounds.Drip(seed * 10 + i);
        m_Next = Random.Range(0.5f, interval.y);
    }

    void Update()
    {
        m_Next -= Time.deltaTime;
        if (m_Next > 0f)
            return;
        m_Next = Random.Range(interval.x, interval.y);
        int i = Random.Range(0, m_Clips.Length);
        if (i == m_Last)
            i = (i + 1) % m_Clips.Length;
        m_Last = i;
        m_Source.pitch = Random.Range(0.9f, 1.1f);
        m_Source.PlayOneShot(m_Clips[i], volume * Random.Range(0.7f, 1f));
        if (puddle != null)
            puddle.material.SetFloat(s_DropTime, Time.timeSinceLevelLoad); // the shader's _Time.y
    }
}
