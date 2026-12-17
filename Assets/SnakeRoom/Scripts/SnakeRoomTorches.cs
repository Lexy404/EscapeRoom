using UnityEngine;

/// <summary>
/// Stage 6b: the two old torches either side of the Slytherin statue. Purely decorative:
///  - they have no colliders and nothing in the puzzle reads them (the snake is distracted by the fire bowl only);
///  - they start out (the dark opening is kept), and light up one after the other shortly after the first Lumos, just before the snake comes out;
///  - they go out again when the player is petrified and the room starts over (so every attempt begins in the dark).
/// No camera or head movement is forced; it is only light.
/// </summary>
public class SnakeRoomTorches : MonoBehaviour
{
    public SnakeRoomController room;
    public Basilisk basilisk;
    public SnakeRoomFlameFx[] torches;
    [Tooltip("Lumos has to be on this long (seconds) before the first torch lights. The snake wakes at Wake Delay (2 s) of Lumos, so 0.9 lights them just before it.")]
    public float lumosSeconds = 0.9f;
    [Tooltip("NOT USED since stage 12: both torches light at the same moment. (Kept so the scene's saved value does not break.)")]
    public float stagger = 0f;

    float m_LumosTime;
    bool m_Lit;
    float m_LitAt;

    void Update()
    {
        if (room == null || basilisk == null || torches == null)
            return;
        if (room.IsDead)
        {
            if (m_Lit) Extinguish();
            return;
        }
        if (m_Lit)
            return;
        if (!room.PlayerInside)
        {
            m_LumosTime = 0f;
            return;
        }
        m_LumosTime = SnakeRoomUtil.LumosOn() ? m_LumosTime + Time.deltaTime : 0f;
        if (m_LumosTime >= lumosSeconds || basilisk.IsAwake)
            LightTorches();
    }

    void LightTorches()
    {
        m_Lit = true;
        m_LitAt = Time.time;
        // stage 12: both torches are lit in the same frame (before, the second one waited "stagger" seconds). The flames grow together,
        // and the fire lights follow the flames, so the light grows together too. (Colours, sizes and brightness are not touched.)
        for (int i = 0; i < torches.Length; i++)
            if (torches[i] != null)
                torches[i].Ignite();
    }

    System.Collections.IEnumerator IgniteLater(SnakeRoomFlameFx torch, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (m_Lit && torch != null)
            torch.Ignite();
    }

    void Extinguish()
    {
        m_Lit = false;
        m_LumosTime = 0f;
        StopAllCoroutines();
        foreach (var t in torches)
            if (t != null) t.PutOut(true);
    }
}
