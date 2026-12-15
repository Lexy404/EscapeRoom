using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Opens something when its crystals are lit in the right order. A crystal lit out of turn makes the whole set
/// hiss and go dark, and the player starts again. When solved, all crystals stay lit and <see cref="onSolved"/> runs
/// (in room 1: the serpent door opens); a wrong crystal runs <see cref="onFailed"/>.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class CrystalSequenceLock : MonoBehaviour
{
    [Tooltip("The crystals of this lock (any order).")]
    [SerializeField] private LightCrystal[] crystals;
    [Tooltip("The order to light them in (room 1: as on the hidden inscription, top to bottom).")]
    [SerializeField] private RuneGlyph[] order = { RuneGlyph.Eye, RuneGlyph.Serpent, RuneGlyph.Lightning, RuneGlyph.Moon };
    [Tooltip("How long the wrong crystal stays lit before everything goes dark.")]
    [SerializeField] private float wrongDelay = 0.5f;
    [SerializeField] private UnityEvent onSolved;
    [Tooltip("Runs when a crystal is lit out of turn (in room 1: the serpent gets angry).")]
    [SerializeField] private UnityEvent onFailed;

    AudioSource m_Audio;
    AudioClip m_Hiss;
    int m_Progress;
    bool m_Resetting;

    public bool IsSolved { get; private set; }
    /// <summary>How many crystals are lit in the right order so far.</summary>
    public int Progress => m_Progress;

    /// <summary>Raised when the order is right (after <see cref="onSolved"/>).</summary>
    public event System.Action Solved;
    /// <summary>Raised when a crystal was lit out of turn.</summary>
    public event System.Action Failed;

    void Awake()
    {
        m_Audio = GetComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 1.5f;
        m_Audio.maxDistance = 16f;
        m_Hiss = DungeonSounds.Hiss(7);
    }

    void OnEnable()
    {
        foreach (var c in crystals)
            if (c != null)
                c.Lit += OnCrystalLit;
    }

    void OnDisable()
    {
        foreach (var c in crystals)
            if (c != null)
                c.Lit -= OnCrystalLit;
    }

    void OnCrystalLit(LightCrystal crystal)
    {
        if (IsSolved || m_Resetting)
            return;
        if (m_Progress < order.Length && crystal.Glyph == order[m_Progress])
        {
            m_Progress++;
            if (m_Progress == order.Length)
                Solve();
            return;
        }
        StartCoroutine(WrongOrder());
    }

    IEnumerator WrongOrder()
    {
        m_Resetting = true;
        SetLocked(true);
        yield return new WaitForSeconds(wrongDelay);
        if (m_Hiss != null)
            m_Audio.PlayOneShot(m_Hiss, 0.9f);
        onFailed?.Invoke();
        foreach (var c in crystals)
            if (c != null)
                c.Extinguish();
        m_Progress = 0;
        Failed?.Invoke();
        yield return new WaitForSeconds(1.2f); // let the hiss finish before the beam counts again
        SetLocked(false);
        m_Resetting = false;
    }

    /// <summary>Solves the lock now (all crystals lit, door opens): for testing and for skipping.</summary>
    public void Solve()
    {
        if (IsSolved)
            return;
        IsSolved = true;
        foreach (var c in crystals)
            if (c != null)
            {
                c.Light();
                c.Locked = true;
            }
        onSolved?.Invoke();
        Solved?.Invoke();
    }

    void SetLocked(bool locked)
    {
        foreach (var c in crystals)
            if (c != null)
                c.Locked = locked;
    }
}
