using UnityEngine;

/// <summary>
/// Stage 6 visual helpers (no puzzle logic). Added by SnakeRoom > Upgrade Room (Stage 6 - Chamber of Secrets).
///  - Puffs of steam when Aguamenti puts the green flames out (it only watches GreenFlames.Extinguished).
///  - Gentle flicker of the fire / flame lights.
/// It never changes the spells, timers or colliders.
/// </summary>
public class SnakeRoomStage6Fx : MonoBehaviour
{
    public GreenFlames flames;
    public ParticleSystem steam;
    public Light[] flickerLights;
    public float[] baseIntensity;

    bool m_WasOut;

    void Update()
    {
        if (flames != null && steam != null)
        {
            bool out_ = flames.Extinguished;
            if (out_ && !m_WasOut)
                steam.Play();
            else if (!out_ && m_WasOut)
            {
                steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            m_WasOut = out_;
        }
        if (flickerLights != null && baseIntensity != null)
        {
            for (int i = 0; i < flickerLights.Length && i < baseIntensity.Length; i++)
            {
                if (flickerLights[i] == null) continue;
                float n = Mathf.PerlinNoise(Time.time * 7f + i * 13.7f, i * 3.1f);
                flickerLights[i].intensity = baseIntensity[i] * (0.8f + 0.4f * n);
            }
        }
    }
}

/// <summary>Keeps a decoration at a fixed offset from another object (used so the gate's ornaments rise with the gate).</summary>
public class SnakeRoomFollow6 : MonoBehaviour
{
    public Transform target;
    public Vector3 offset;

    void LateUpdate()
    {
        if (target != null)
            transform.position = target.position + offset;
    }
}
