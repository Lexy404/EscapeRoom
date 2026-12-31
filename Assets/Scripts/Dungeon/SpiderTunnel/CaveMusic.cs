using UnityEngine;

/// <summary>
/// The spider cave's sound bed and music: past room 3's north door the cave's air hums quietly (its own source, under
/// any music) and, the first time in, the dark mystical piece starts (<see cref="MusicDirector"/>, fading out room 3's
/// quiet piece). The queen calls <see cref="Battle"/> once she is down from the ceiling (a loop, until she dies:
/// <see cref="Victory"/>). Positions in this object's space (the tunnel's, = the dungeon's).
/// </summary>
public class CaveMusic : MonoBehaviour
{
    [SerializeField] private AudioClip air;
    [SerializeField, Range(0f, 1f)] private float airVolume = 0.22f;
    [SerializeField] private AudioClip enterMusic;
    [SerializeField, Range(0f, 1f)] private float enterVolume = 0.7f;
    [SerializeField] private AudioClip battleMusic;
    [SerializeField, Range(0f, 1f)] private float battleVolume = 0.5f;
    [Tooltip("The cave starts past this z (room 3's north door sill).")]
    [SerializeField] private float caveStartZ = 70.4f;

    AudioSource m_Air;
    bool m_Entered;

    void Update()
    {
        var cam = Camera.main;
        if (cam == null)
            return;
        bool inside = transform.InverseTransformPoint(cam.transform.position).z > caveStartZ;
        if (air != null)
        {
            if (m_Air == null)
            {
                m_Air = gameObject.AddComponent<AudioSource>();
                m_Air.clip = air;
                m_Air.loop = true;
                m_Air.spatialBlend = 0f;
                m_Air.playOnAwake = false;
                m_Air.volume = 0f;
            }
            m_Air.volume = Mathf.MoveTowards(m_Air.volume, inside ? airVolume : 0f, Time.deltaTime * airVolume / 2f);
            if (m_Air.volume > 0f && !m_Air.isPlaying)
                m_Air.Play();
            else if (m_Air.volume <= 0f && m_Air.isPlaying)
                m_Air.Pause();
        }
        if (inside && !m_Entered)
        {
            m_Entered = true;
            MusicDirector.Instance.Play("caveEnter", enterMusic, enterVolume);
        }
    }

    /// <summary>The queen is down: the battle loop (goes on over a faint, as room 3's battle music).</summary>
    public void Battle() => MusicDirector.Instance.Play("caveBattle", battleMusic, battleVolume, true);

    /// <summary>The queen is dead: the battle music fades away, the cave's air stays.</summary>
    public void Victory()
    {
        if (MusicDirector.Instance.IsPlaying("caveBattle"))
            MusicDirector.Instance.Stop(5f);
    }
}
