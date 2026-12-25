using UnityEngine;

/// <summary>
/// The player's health while something in the dungeon can hurt them (room 3's spirits). Shown as a bar in the HUD
/// (<see cref="GameHUD.SetHealth"/>) only while it matters (<see cref="SetActive"/>). Every blow flushes the view red
/// and shakes the hand; at zero <see cref="Died"/> is raised once, and nothing hurts until <see cref="Restore"/>.
/// Blows that come while the player is being moved (a fall, fainting) do not count.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    public enum Blow { Claws, Fire, Burning }

    [SerializeField] private float maxHealth = 100f;
    [Tooltip("After a blow nothing else hurts for this long (s); standing in fire is not a blow.")]
    [SerializeField] private float graceSeconds = 0.6f;
    [SerializeField] private AudioClip hurtClip;
    [SerializeField] private AudioSource voice;

    public static PlayerHealth Instance { get; private set; }

    float m_Health;
    float m_Grace, m_NextBurnSound;
    bool m_Active, m_Dead;
    IntroSequence m_Intro;

    public float Health => m_Health;
    public float Fraction => m_Health / Mathf.Max(1f, maxHealth);
    public bool IsDead => m_Dead;
    public bool IsActive => m_Active;

    /// <summary>Health reached zero.</summary>
    public event System.Action Died;

    void Awake()
    {
        Instance = this;
        m_Health = maxHealth;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Health counts (and the bar shows) only while active.</summary>
    public void SetActive(bool on)
    {
        m_Active = on;
        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetHealth(Fraction);
            GameHUD.Instance.ShowHealth(on);
        }
    }

    /// <summary>Back to full, alive again.</summary>
    public void Restore()
    {
        m_Health = maxHealth;
        m_Dead = false;
        m_Grace = 0f;
        if (GameHUD.Instance != null)
            GameHUD.Instance.SetHealth(1f);
    }

    /// <summary>Some health back (not past full, not when dead).</summary>
    public void Heal(float amount)
    {
        if (m_Dead || amount <= 0f)
            return;
        m_Health = Mathf.Min(maxHealth, m_Health + amount);
        if (GameHUD.Instance != null)
            GameHUD.Instance.SetHealth(Fraction);
    }

    /// <summary>A blow (or, for Burning, a moment in the fire: amount per second times the frame). True if it counted.</summary>
    public bool Hurt(float amount, Blow blow)
    {
        if (!m_Active || m_Dead || amount <= 0f)
            return false;
        if (m_Intro == null)
            m_Intro = FindAnyObjectByType<IntroSequence>();
        if (m_Intro != null && !m_Intro.InDungeon)
            return false;
        bool burning = blow == Blow.Burning;
        if (!burning)
        {
            if (Time.time < m_Grace)
                return false;
            m_Grace = Time.time + graceSeconds;
        }
        m_Health = Mathf.Max(0f, m_Health - amount);
        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetHealth(Fraction);
            GameHUD.Instance.Hurt(burning ? 0.45f : 1f, blow == Blow.Claws);
        }
        if (Wand.Instance != null)
            Wand.Instance.Haptic(burning ? 0.35f : 0.9f, burning ? 0.08f : 0.3f);
        if (voice != null && hurtClip != null && (!burning || Time.time >= m_NextBurnSound))
        {
            voice.PlayOneShot(hurtClip, burning ? 0.5f : 1f);
            m_NextBurnSound = Time.time + 0.7f;
        }
        if (m_Health <= 0f)
        {
            m_Dead = true;
            Died?.Invoke();
        }
        return true;
    }
}
