using UnityEngine;

/// <summary>Something that hangs from the vault on a chain (pivot = where it hangs): the draught out of the pit moves it a little, and old iron creaks.</summary>
public class HangingSway : MonoBehaviour
{
    [SerializeField] private float degrees = 1.6f;
    [Tooltip("Seconds for one swing.")]
    [SerializeField] private float period = 4f;
    [Tooltip("How far it turns about its chain (degrees).")]
    [SerializeField] private float turn = 8f;
    [Tooltip("Pause between creaks (s); 0 = silent.")]
    [SerializeField] private Vector2 creakEvery;
    [SerializeField, Range(0f, 1f)] private float creakVolume = 0.3f;
    [Tooltip("Where it creaks (local).")]
    [SerializeField] private Vector3 creakAt;

    Quaternion m_Rest;
    float m_Phase, m_NextCreak;
    AudioSource m_Audio;
    AudioClip[] m_Creaks;

    void Awake()
    {
        m_Rest = transform.localRotation;
        m_Phase = transform.localPosition.x * 2.1f + transform.localPosition.z * 1.3f; // never in step
        if (creakEvery.y <= 0f)
            return;
        var go = new GameObject("Creak");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = creakAt;
        m_Audio = go.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 1.5f;
        m_Audio.maxDistance = 12f;
        m_Creaks = new[] { DungeonSounds.IronCreak(71), DungeonSounds.IronCreak(72), DungeonSounds.IronCreak(73) };
    }

    void OnEnable() => m_NextCreak = Time.time + Random.Range(creakEvery.x, creakEvery.y);

    void Update()
    {
        float t = Time.time * 2f * Mathf.PI / Mathf.Max(0.1f, period) + m_Phase;
        float breath = 0.6f + 0.4f * Mathf.Sin(t * 0.23f);
        transform.localRotation = Quaternion.Euler(degrees * breath * Mathf.Sin(t), 0f, degrees * 0.7f * breath * Mathf.Sin(t * 0.83f + 1.7f))
            * m_Rest * Quaternion.Euler(0f, turn * Mathf.Sin(t * 0.31f), 0f);
        if (m_Audio == null || Time.time < m_NextCreak)
            return;
        m_NextCreak = Time.time + Random.Range(creakEvery.x, creakEvery.y);
        m_Audio.pitch = Random.Range(0.8f, 1.05f);
        m_Audio.PlayOneShot(m_Creaks[Random.Range(0, m_Creaks.Length)], creakVolume * Random.Range(0.6f, 1f));
    }
}
