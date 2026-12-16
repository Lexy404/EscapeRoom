using UnityEngine;

/// <summary>
/// Stage 5a: the basilisk's lower jaw and tongue (cheap: two transforms, nothing is allocated).
///   - The jaw opens for a hiss (the Basilisk calls Hiss when it plays its hiss sound), when the head strikes or pulls back fast,
///     when it lowers its head towards the player, and a little while the tongue flicks. A tiny idle movement keeps it alive.
///   - The tongue flicks out now and then (twice, quickly) while the head is out of its hole.
///   - When the snake starts to turn to stone the mouth opens wide, and when it is stone everything stays exactly as it was
///     (a statue with an open mouth). The tongue is gone by then.
/// It only turns the jaw and scales the tongue: nothing here touches the snake's movement, aiming or beams.
/// </summary>
public class SnakeHeadAnimator : MonoBehaviour
{
    public Basilisk basilisk;
    [Tooltip("The jaw's hinge (the lower jaw is its child). It is turned about its X axis.")]
    public Transform jaw;
    [Tooltip("The tongue (its root is at its origin, it points along +Z; it is scaled along Z). It is switched off while it is in the mouth.")]
    public Transform tongue;
    [Tooltip("How far the jaw turns (degrees) when it is fully open.")]
    public float maxJawAngle = 30f;
    [Range(0f, 0.2f)] public float idleOpen = 0.05f;
    [Tooltip("Head speed (metres per second) at which the jaw starts to open, and at which it is open as far as it goes (strikes and pull-backs).")]
    public Vector2 strikeSpeed = new Vector2(2.5f, 6f);
    [Tooltip("Seconds between two tongue flicks (random).")]
    public Vector2 tongueInterval = new Vector2(2.2f, 5.5f);
    public float tongueSeconds = 0.6f;

    float m_Open, m_OpenVelocity, m_Speed;
    float m_HissLeft, m_HissTotal;
    float m_NextTongue = 2f, m_TongueT = -1f;
    Vector3 m_LastPosition;
    bool m_HaveLast;

    /// <summary>The snake hisses: the jaw opens and closes again over this many seconds (and the tongue is likely to flick).</summary>
    public void Hiss(float seconds)
    {
        m_HissTotal = Mathf.Max(0.3f, seconds);
        m_HissLeft = m_HissTotal;
        m_NextTongue = Mathf.Min(m_NextTongue, Time.time + 0.3f);
    }

    void OnEnable()
    {
        m_HaveLast = false;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        // how fast the head moves (a jump of more than 20 m/s is a teleport, e.g. back into its hole: ignored)
        Vector3 position = transform.position;
        float speed = m_HaveLast ? (position - m_LastPosition).magnitude / dt : 0f;
        m_LastPosition = position;
        m_HaveLast = true;
        if (speed > 20f)
            speed = 0f;
        m_Speed = Mathf.Lerp(m_Speed, speed, 1f - Mathf.Exp(-8f * dt));

        bool stone = basilisk != null && basilisk.IsStone;
        if (stone)
            return;                                          // a statue: the pose stays as it is
        bool ending = basilisk != null && basilisk.IsEnding;
        bool headOut = basilisk == null || basilisk.HeadOut;
        if (!headOut && !ending)
        {
            m_HissLeft = 0f;
            m_TongueT = -1f;
            SetTongue(0f, 0f);
            return;                                          // hidden behind its hatch: nothing to animate
        }

        float target;
        if (ending)
        {
            target = 0.85f;                                  // the mouth opens wide as it turns to stone
            m_TongueT = -1f;
            SetTongue(0f, 0f);
        }
        else
        {
            float hiss = 0f;
            if (m_HissLeft > 0f)
            {
                m_HissLeft -= dt;
                float t = 1f - Mathf.Clamp01(m_HissLeft / m_HissTotal);
                hiss = Mathf.Min(1f, Mathf.Sin(t * Mathf.PI) * 1.6f) * 0.85f;
            }
            float strike = Mathf.InverseLerp(strikeSpeed.x, Mathf.Max(strikeSpeed.x + 0.1f, strikeSpeed.y), m_Speed) * 0.9f;
            float loom = basilisk != null ? Mathf.Clamp01(basilisk.LoomAmount) * 0.6f : 0f;
            float idle = idleOpen + 0.03f * Mathf.Sin(Time.time * 1.3f);
            target = Mathf.Max(Mathf.Max(hiss, strike), Mathf.Max(loom, idle));

            // the tongue
            if (m_TongueT < 0f && Time.time >= m_NextTongue)
            {
                m_TongueT = 0f;
                m_NextTongue = Time.time + Random.Range(Mathf.Min(tongueInterval.x, tongueInterval.y), Mathf.Max(tongueInterval.x, tongueInterval.y));
            }
            float extension = 0f, wiggle = 0f;
            if (m_TongueT >= 0f)
            {
                m_TongueT += dt / Mathf.Max(0.2f, tongueSeconds);
                if (m_TongueT >= 1f)
                {
                    m_TongueT = -1f;
                }
                else
                {
                    extension = Mathf.Abs(Mathf.Sin(m_TongueT * Mathf.PI * 2f)) * (m_TongueT < 0.5f ? 1f : 0.7f);
                    wiggle = m_TongueT;
                    target = Mathf.Max(target, 0.25f);       // the mouth opens a little to let the tongue out
                }
            }
            SetTongue(extension, wiggle);
        }

        m_Open = Mathf.SmoothDamp(m_Open, target, ref m_OpenVelocity, ending ? 0.5f : 0.09f);
        if (jaw != null)
            jaw.localRotation = Quaternion.Euler(m_Open * maxJawAngle, 0f, 0f);
    }

    // extension 0 = in the mouth (switched off), 1 = fully out.
    void SetTongue(float extension, float wiggle)
    {
        if (tongue == null)
            return;
        bool show = extension > 0.03f;
        if (tongue.gameObject.activeSelf != show)
            tongue.gameObject.SetActive(show);
        if (!show)
            return;
        tongue.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.02f, 1f, extension));
        tongue.localRotation = Quaternion.Euler(Mathf.Sin(wiggle * 31f) * 3f, Mathf.Sin(wiggle * 23f) * 6f, 0f);
    }
}
