using UnityEngine;

/// <summary>
/// Stage 6c: a gentle visual hint towards the fire bowl. After the snake has woken up, the cold bowl starts to smoulder: a few embers drift up,
/// a faint red-orange glow breathes over it and a very weak light pulses on the stone around it. It is deliberately NOT a fire: nothing is lit,
/// the snake is not distracted, the puzzle does not change. The hint fades away as soon as Incendio lights the real fire, and when the snake
/// turns to stone or the room starts over.
/// </summary>
public class SnakeRoomBowlHint : MonoBehaviour
{
    public SnakeRoomController room;
    public Basilisk basilisk;
    public FireBowl fireBowl;
    [Tooltip("A few slow embers.")]
    public ParticleSystem embers;
    [Tooltip("A soft round glow (a quad with the SnakeRoom/Flame material). It turns to face the player.")]
    public Renderer glow;
    [Tooltip("A very weak light on the stone around the bowl.")]
    public SnakeRoomFireSource source;
    [Tooltip("Seconds after the snake woke up before the hint starts.")]
    public float delayAfterWake = 2.5f;
    public float fadeSeconds = 2.5f;
    [Tooltip("Brightness of the glow at its strongest.")]
    public float glowBrightness = 0.9f;

    float m_Level, m_AwakeFor, m_EmberRate;
    Material m_GlowMat;
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    void Awake()
    {
        if (embers != null) m_EmberRate = embers.emission.rateOverTimeMultiplier;
        if (glow != null) m_GlowMat = glow.material;          // own copy
    }

    void Update()
    {
        if (room == null || basilisk == null || fireBowl == null)
            return;
        bool awake = basilisk.IsAwake && !basilisk.IsEnding && !room.IsDead;
        m_AwakeFor = awake ? m_AwakeFor + Time.deltaTime : 0f;
        bool want = awake && m_AwakeFor >= delayAfterWake && !fireBowl.IsLit && room.PlayerInside;
        m_Level = Mathf.MoveTowards(m_Level, want ? 1f : 0f, Time.deltaTime / Mathf.Max(0.2f, fadeSeconds));
        float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 2.1f) + 0.1f * Mathf.PerlinNoise(Time.time * 3f, 7f);

        if (embers != null)
        {
            var em = embers.emission;
            em.rateOverTimeMultiplier = m_EmberRate * m_Level;
            if (m_Level > 0.01f && !embers.isEmitting) embers.Play(true);
            else if (m_Level <= 0.01f && embers.isEmitting) embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        if (glow != null)
        {
            glow.enabled = m_Level > 0.01f;
            if (m_GlowMat != null) m_GlowMat.SetFloat(IntensityId, glowBrightness * m_Level * pulse);
            var cam = Camera.main;
            if (cam != null)
                glow.transform.rotation = Quaternion.LookRotation(glow.transform.position - cam.transform.position);
        }
        if (source != null)
        {
            source.extra = m_Level * pulse;
            source.enabled = m_Level > 0.01f;
        }
    }
}
