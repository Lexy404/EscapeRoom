using UnityEngine;

/// <summary>
/// A flame that grows when it is lit and shrinks when it is put out. Used for the fire bowl, the green flames and the two torches.
/// Stage 6c: the flame is now made of PARTICLE SYSTEMS (soft billboards that always face the player, so the fire has volume from every
/// side). The old flat "tongue" cards (stage 6b) are still supported (the Tongues list) but the 6c upgrade no longer builds them.
/// What it does each frame: scales the emission of every particle system with the flame's level (0 = out, 1 = full), switches them on / off,
/// and makes the optional light (and the room's fire-light source, see SnakeRoomFireSource) follow the level with a gentle flicker.
/// Visual only: it never touches the room's logic.
/// </summary>
public class SnakeRoomFlameFx : MonoBehaviour
{
    [Tooltip("Stage 6c: the particle systems of this flame (outer fire, bright core, embers). Their Emission rate is the full-flame rate.")]
    public ParticleSystem[] systems;
    [Tooltip("Old stage 6b flat tongues (each one's pivot is its bottom). Empty in stage 6c.")]
    public Transform[] tongues;
    [Tooltip("Optional: a light that follows the flame's size and flickers gently.")]
    public Light flameLight;
    [Tooltip("Sway (degrees) and speed of the licking (old tongues only).")]
    public float swayDegrees = 9f;
    public float speed = 1.0f;
    [Tooltip("Gentle flicker of the height (fraction) (old tongues only).")]
    [Range(0f, 0.5f)] public float heightFlicker = 0.2f;
    [Tooltip("Seconds to grow / shrink when lit / put out.")]
    public float growSeconds = 0.7f;
    [Tooltip("Start burning. Off = the torches start out and Ignite() lights them.")]
    public bool burnOnStart = true;
    [Tooltip("Optional: objects switched off while the flame is out (embers, glow).")]
    public GameObject[] onlyWhileBurning;

    float m_Level, m_Target, m_BaseLight;
    Vector3[] m_BaseScale;
    Quaternion[] m_BaseRot;
    float[] m_BaseRate;
    float m_Seed;
    bool m_Inited;

    public bool IsBurning => m_Target > 0.5f;
    /// <summary>0 (out) .. 1 (full flame). Moves smoothly when the flame is lit or put out.</summary>
    public float Level => m_Level;

    void Init()
    {
        if (m_Inited) return;
        m_Inited = true;
        m_Seed = Random.value * 50f;
        int n = tongues != null ? tongues.Length : 0;
        m_BaseScale = new Vector3[n];
        m_BaseRot = new Quaternion[n];
        for (int i = 0; i < n; i++)
        {
            if (tongues[i] == null) continue;
            m_BaseScale[i] = tongues[i].localScale;
            m_BaseRot[i] = tongues[i].localRotation;
        }
        int s = systems != null ? systems.Length : 0;
        m_BaseRate = new float[s];
        for (int i = 0; i < s; i++)
            if (systems[i] != null)
                m_BaseRate[i] = systems[i].emission.rateOverTimeMultiplier;
        if (flameLight != null) m_BaseLight = flameLight.intensity;
    }

    void Awake()
    {
        Init();
        m_Target = burnOnStart ? 1f : 0f;
        m_Level = 0f;
        Apply(0f);
    }

    void OnEnable()
    {
        Init();
        // Every time the flame object is switched on (the fire bowl does that at Incendio) it grows up from nothing.
        if (burnOnStart) { m_Target = 1f; m_Level = 0f; }
    }

    public void Ignite() { Init(); m_Target = 1f; }

    public void PutOut(bool instantly = false)
    {
        Init();
        m_Target = 0f;
        if (instantly)
        {
            m_Level = 0f;
            Apply(Time.time);
            if (systems != null)
                foreach (var ps in systems)
                    if (ps != null) ps.Clear(true);
        }
    }

    void LateUpdate()
    {
        m_Level = Mathf.MoveTowards(m_Level, m_Target, Time.deltaTime / Mathf.Max(0.05f, growSeconds));
        Apply(Time.time);
    }

    void Apply(float t)
    {
        float level = Mathf.SmoothStep(0f, 1f, m_Level);
        bool show = level > 0.01f;
        if (onlyWhileBurning != null)
            foreach (var g in onlyWhileBurning)
                if (g != null && g.activeSelf != show) g.SetActive(show);

        if (systems != null)
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null) continue;
                var em = ps.emission;
                em.rateOverTimeMultiplier = m_BaseRate[i] * level;
                if (show && !ps.isEmitting) ps.Play(true);
                else if (!show && ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

        if (tongues != null)
            for (int i = 0; i < tongues.Length; i++)
            {
                var tg = tongues[i];
                if (tg == null) continue;
                if (tg.gameObject.activeSelf != show) tg.gameObject.SetActive(show);
                if (!show) continue;
                float a = t * speed * (1.3f + 0.17f * i) + m_Seed + i * 11.3f;
                float n1 = Mathf.PerlinNoise(a, i * 1.7f);              // height
                float n2 = Mathf.PerlinNoise(a * 0.8f + 40f, i * 2.3f);  // lean x
                float n3 = Mathf.PerlinNoise(a * 0.7f + 80f, i * 3.1f);  // lean z
                float h = 1f + heightFlicker * (n1 - 0.5f) * 2f;
                var b = m_BaseScale[i];
                tg.localScale = new Vector3(b.x * (0.55f + 0.45f * level), b.y * level * h, b.z * (0.55f + 0.45f * level));
                tg.localRotation = m_BaseRot[i] * Quaternion.Euler((n2 - 0.5f) * 2f * swayDegrees, 0f, (n3 - 0.5f) * 2f * swayDegrees);
            }

        if (flameLight != null)
        {
            flameLight.enabled = show;
            float f = 0.85f + 0.3f * Mathf.PerlinNoise(t * 5.5f + m_Seed, 0.5f);
            flameLight.intensity = m_BaseLight * level * f;
        }
    }
}
