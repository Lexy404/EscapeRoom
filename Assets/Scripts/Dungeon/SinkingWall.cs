using System.Collections;
using UnityEngine;

/// <summary>
/// A wall that hides the way to the next room. Once the player has learned the spell from <see cref="book"/> and comes
/// back through the vines (half way out of their tunnel), it grinds down into the floor; its top ends up level with the floor, so the player walks over it. The next
/// room sleeps until the spell is learned, so it costs nothing while room 1 is being played (and during the fall, when
/// the chute runs through the place where it stands).
/// </summary>
public class SinkingWall : MonoBehaviour
{
    [SerializeField] private SpellBook book;
    [SerializeField] private GameObject nextRoom;
    [Tooltip("The player's head in here (in the parent's space) = near.")]
    [SerializeField] private Bounds near = new Bounds(new Vector3(-1.8f, 1.3f, 5.4f), new Vector3(5.2f, 2.6f, 4.4f));

    [Header("Movement")]
    [SerializeField] private float depth = 2.6f;
    [Tooltip("The player is near for this long before it moves.")]
    [SerializeField] private float delay = 0f;
    [SerializeField] private float seconds = 3f;
    [Tooltip("How far it shakes sideways while it grinds (m).")]
    [SerializeField] private float shake = 0.005f;
    [Tooltip("Grinds for exactly as long as the wall moves, then slams.")]
    [SerializeField] private AudioClip grind;

    [Header("Cobwebs that hang on it: they tear off when it starts")]
    [SerializeField] private Transform[] cobwebs;
    [SerializeField] private float tearSeconds = 0.5f;

    AudioSource m_Audio;
    AudioClip m_Grind;
    float m_Near;

    public bool IsOpen { get; private set; }
    public bool IsOpening { get; private set; }
    public event System.Action Opened;

    void Awake()
    {
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 0.55f; // the whole dungeon booms with it; still heard from where it stands
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 7f; // as far as the middle of the tunnel
        m_Audio.maxDistance = 30f;
        m_Audio.priority = 10;
        m_Grind = grind != null ? grind : DungeonSounds.StoneGrind(seconds, 5); // now: making it takes a moment
    }

    void Start()
    {
        // Not in Awake: everything in the next room wakes up together with this one, behind the black screen before
        // the game, and makes its sounds then.
        if (nextRoom != null)
            nextRoom.SetActive(false);
    }

    void Update()
    {
        if (IsOpen || IsOpening || book == null || !book.IsLearned)
            return;
        if (nextRoom != null && !nextRoom.activeSelf)
            nextRoom.SetActive(true); // still behind the wall
        var cam = Camera.main;
        bool isNear = cam != null && near.Contains(transform.parent.InverseTransformPoint(cam.transform.position));
        m_Near = isNear ? m_Near + Time.deltaTime : 0f;
        if (isNear && m_Near >= delay)
            StartCoroutine(Open());
    }

    /// <summary>Skipping the room: the wall is down at once, wherever the player is.</summary>
    public void OpenNow()
    {
        if (IsOpen || IsOpening)
            return;
        if (nextRoom != null && !nextRoom.activeSelf)
            nextRoom.SetActive(true);
        // At once and silently: the room is skipped (the player is moved while the screen is black).
        transform.localPosition += Vector3.down * depth;
        foreach (var web in cobwebs)
            web.gameObject.SetActive(false);
        IsOpen = true;
        Opened?.Invoke();
    }

    IEnumerator Open()
    {
        IsOpening = true;
        m_Audio.PlayOneShot(m_Grind);
        var closed = transform.localPosition;
        var sizes = new Vector3[cobwebs.Length];
        for (int i = 0; i < cobwebs.Length; i++)
            sizes[i] = cobwebs[i].localScale;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            // Stone on stone: it catches and slips a little on the way, and arrives exactly with the thud.
            float way = Mathf.Clamp01(k + 0.012f * Mathf.Sin(k * 47f) * Mathf.Sin(k * Mathf.PI));
            float side = shake * Mathf.Sin(t * 71f) * Mathf.PerlinNoise(t * 6f, 0.3f);
            transform.localPosition = closed + new Vector3(side, -depth * way * (0.75f + 0.25f * way), 0f);
            float torn = Mathf.Clamp01(t / tearSeconds);
            for (int i = 0; i < cobwebs.Length; i++)
                cobwebs[i].localScale = sizes[i] * (1f - torn);
            yield return null;
        }
        transform.localPosition = closed + Vector3.down * depth;
        foreach (var web in cobwebs)
            web.gameObject.SetActive(false);
        IsOpening = false;
        IsOpen = true;
        Opened?.Invoke();
    }

    void OnDrawGizmosSelected()
    {
        if (transform.parent == null)
            return;
        Gizmos.matrix = transform.parent.localToWorldMatrix;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(near.center, near.size);
    }
}
