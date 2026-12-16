using UnityEngine;

/// <summary>
/// Stage 6c: the lighting of the basilisk's first appearance. When the snake wakes up, a warm glow flares at the statue's mouth (so the head that comes
/// out is seen clearly against the dark stone), then settles to a gentle glow while the snake is out. It goes out when the snake turns to stone or the room starts over.
/// Light only: the player's camera is never touched. (The tail's first pass is delayed by SnakeRoomController.tailDelayAfterWake, and the sound is
/// played by SnakeRoomAudio.)
/// </summary>
public class SnakeRoomEmergence : MonoBehaviour
{
    public SnakeRoomController room;
    public Basilisk basilisk;
    [Tooltip("The light at the statue's mouth (a SnakeRoomFireSource placed in front of the mouth).")]
    public SnakeRoomFireSource mouthLight;
    [Tooltip("Seconds from the wake-up until the flare has calmed down.")]
    public float flareSeconds = 6f;
    [Tooltip("Brightness multiplier at the flare's peak, and the level it settles to.")]
    public float peak = 1.8f;
    public float settle = 0.4f;

    float m_T = -1f, m_Level;
    bool m_WasAwake;

    void Update()
    {
        if (room == null || basilisk == null || mouthLight == null)
            return;
        bool active = basilisk.IsAwake && !basilisk.IsStone && !room.IsDead;
        if (active && !m_WasAwake)
            m_T = 0f;
        if (!active)
            m_T = -1f;
        m_WasAwake = active;

        float target = 0f;
        if (m_T >= 0f)
        {
            m_T += Time.deltaTime;
            const float rise = 0.8f;
            if (m_T < rise)
                target = Mathf.Lerp(0f, peak, Mathf.SmoothStep(0f, 1f, m_T / rise));
            else if (m_T < flareSeconds)
                target = Mathf.Lerp(peak, settle, Mathf.SmoothStep(0f, 1f, (m_T - rise) / Mathf.Max(0.1f, flareSeconds - rise)));
            else
                target = settle;
        }
        m_Level = Mathf.MoveTowards(m_Level, target, Time.deltaTime * 2.5f);
        mouthLight.extra = m_Level;
        mouthLight.enabled = m_Level > 0.01f;
    }
}
