using UnityEngine;

/// <summary>Stage 14: the gentle motion of the magic corridor (colours of the lights drift through the rainbow, the orbs float, the crystals breathe).
/// Very cheap: a handful of lights and transforms. No textures, no particle systems, no shadows (Quest 2 friendly).</summary>
public class SnakeRoomMagicCorridorFx : MonoBehaviour
{
    public Light[] lights;
    public Transform[] orbs;
    public Transform[] crystals;
    [Tooltip("Stage 16: flames (a small, calm flicker of their height).")]
    public Transform[] flames;
    [Tooltip("Stage 16: things that turn slowly (floating books).")]
    public Transform[] spinners;
    public float spinSpeed = 18f;
    public float colorSpeed = 0.04f;
    public float bobHeight = 0.12f;
    public float bobSpeed = 0.8f;

    Vector3[] m_OrbStart, m_CrystalScale, m_FlameScale;
    float[] m_LightHue;

    void Start()
    {
        m_OrbStart = new Vector3[orbs != null ? orbs.Length : 0];
        for (int i = 0; i < m_OrbStart.Length; i++)
            if (orbs[i] != null) m_OrbStart[i] = orbs[i].localPosition;
        m_CrystalScale = new Vector3[crystals != null ? crystals.Length : 0];
        for (int i = 0; i < m_CrystalScale.Length; i++)
            if (crystals[i] != null) m_CrystalScale[i] = crystals[i].localScale;
        m_FlameScale = new Vector3[flames != null ? flames.Length : 0];
        for (int i = 0; i < m_FlameScale.Length; i++)
            if (flames[i] != null) m_FlameScale[i] = flames[i].localScale;
        m_LightHue = new float[lights != null ? lights.Length : 0];
        for (int i = 0; i < m_LightHue.Length; i++)
            m_LightHue[i] = (float)i / Mathf.Max(1, m_LightHue.Length);
    }

    void Update()
    {
        float t = Time.time;
        for (int i = 0; i < m_LightHue.Length; i++)
            if (lights[i] != null)
                lights[i].color = Color.HSVToRGB(Mathf.Repeat(m_LightHue[i] + t * colorSpeed, 1f), 0.65f, 1f);
        for (int i = 0; i < m_OrbStart.Length; i++)
            if (orbs[i] != null)
                orbs[i].localPosition = m_OrbStart[i] + Vector3.up * (Mathf.Sin(t * bobSpeed + i * 1.7f) * bobHeight);
        for (int i = 0; i < m_FlameScale.Length; i++)
            if (flames[i] != null)
                flames[i].localScale = new Vector3(m_FlameScale[i].x, m_FlameScale[i].y * (0.93f + 0.1f * Mathf.PerlinNoise(t * 2.2f, i * 3.7f)), m_FlameScale[i].z);
        if (spinners != null)
            for (int i = 0; i < spinners.Length; i++)
                if (spinners[i] != null)
                    spinners[i].Rotate(0f, spinSpeed * (1f + 0.3f * (i % 3)) * Time.deltaTime, 0f, Space.World);
        for (int i = 0; i < m_CrystalScale.Length; i++)
            if (crystals[i] != null)
                crystals[i].localScale = m_CrystalScale[i] * (1f + 0.06f * Mathf.Sin(t * 1.3f + i));
    }
}
