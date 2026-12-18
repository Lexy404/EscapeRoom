using System.Collections;
using UnityEngine;

/// <summary>
/// Room 3's exit: a heavy, plain double door of dark oak and iron bands (no serpents - those belong to room 1),
/// built from primitives by Room3Builder, so it never depends on the meshes in EscapeRoom_models.zip.
/// <see cref="Open"/> (wired to the melted seal): the bar gives with a low clunk, the leaves swing slowly away from
/// the player into the dark exit corridor, and the blocker goes. Sounds are kept low on purpose.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class Room3ExitDoor : MonoBehaviour
{
    [Tooltip("Hinge of the left leaf (turns about its local Y by -openAngle to open, away from the room).")]
    [SerializeField] private Transform leftLeaf;
    [Tooltip("Hinge of the right leaf (turns about its local Y by +openAngle).")]
    [SerializeField] private Transform rightLeaf;
    [SerializeField] private float openAngle = 82f;
    [SerializeField] private float openSeconds = 6f;
    [Tooltip("Blocks the way while the door is shut.")]
    [SerializeField] private Collider blocker;
    [SerializeField] private AudioClip swingSound;
    [SerializeField] private AudioClip slamSound;
    [Tooltip("Door sounds are quiet: a distant groan, not a blast.")]
    [SerializeField, Range(0f, 1f)] private float swingVolume = 0.16f;
    [SerializeField, Range(0f, 1f)] private float slamVolume = 0.12f;
    [SerializeField, Range(0f, 1f)] private float clunkVolume = 0.2f;

    AudioSource m_Audio;
    Quaternion m_LeftShut, m_RightShut;

    public bool IsOpen { get; private set; }
    public bool IsOpening { get; private set; }

    void Awake()
    {
        m_Audio = GetComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 1f;
        m_Audio.maxDistance = 12f;
        m_Audio.dopplerLevel = 0f;
        if (leftLeaf != null)
            m_LeftShut = leftLeaf.localRotation;
        if (rightLeaf != null)
            m_RightShut = rightLeaf.localRotation;
    }

    public void Open()
    {
        if (IsOpen || IsOpening)
            return;
        StartCoroutine(OpenRoutine());
    }

    IEnumerator OpenRoutine()
    {
        IsOpening = true;
        m_Audio.PlayOneShot(DungeonSounds.Solved(), clunkVolume * 0.6f);
        yield return new WaitForSeconds(0.4f);
        if (blocker != null)
            blocker.enabled = false;
        if (swingSound != null)
        {
            m_Audio.clip = swingSound;
            m_Audio.loop = swingSound.length < openSeconds;
            m_Audio.volume = swingVolume;
            m_Audio.Play();
        }
        for (float t = 0f; t < openSeconds; t += Time.deltaTime)
        {
            // Slow start (heavy), slow stop.
            float k = Mathf.SmoothStep(0f, 1f, t / openSeconds);
            Swing(k);
            if (swingSound != null && t > openSeconds - 1f)
                m_Audio.volume = swingVolume * (openSeconds - t);
            yield return null;
        }
        Swing(1f);
        m_Audio.Stop();
        m_Audio.loop = false;
        m_Audio.volume = 1f;
        if (slamSound != null)
            m_Audio.PlayOneShot(slamSound, slamVolume);
        IsOpening = false;
        IsOpen = true;
    }

    void Swing(float k)
    {
        if (leftLeaf != null)
            leftLeaf.localRotation = m_LeftShut * Quaternion.Euler(0f, -openAngle * k, 0f);
        if (rightLeaf != null)
            rightLeaf.localRotation = m_RightShut * Quaternion.Euler(0f, openAngle * k, 0f);
    }
}
