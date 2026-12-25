using UnityEngine;

/// <summary>
/// Stage 6c: after the Glacius book has been read, a soft cool light glows at the open gate (a gentle "this way out"). It is only light: no
/// new puzzle, no change to the gate itself (the gate opens when the basilisk turns to stone, as before). It goes out when the room starts over.
/// </summary>
public class SnakeRoomGateBeacon : MonoBehaviour
{
    public SnakeRoomController room;
    public SnakeRoomFireSource source;
    public float fadeSeconds = 2f;

    float m_Level;

    void Update()
    {
        if (room == null || source == null)
            return;
        bool want = room.BookLearned && room.PlayerInside;
        m_Level = Mathf.MoveTowards(m_Level, want ? 1f : 0f, Time.deltaTime / Mathf.Max(0.2f, fadeSeconds));
        float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 1.6f);
        source.extra = m_Level * pulse;
        source.enabled = m_Level > 0.01f;
    }
}
