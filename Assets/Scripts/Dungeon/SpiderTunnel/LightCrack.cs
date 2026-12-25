using UnityEngine;

/// <summary>
/// Warm light through the cracks of the nest's far wall (room 4 lies behind it): the glowing crack flickers a little,
/// as fire would behind the stone, and dust drifts slowly through the shafts of light in front of it.
/// </summary>
public class LightCrack : MonoBehaviour
{
    [Tooltip("The glowing crack and its shafts (Glow / LightShaft materials, tinted by _Color).")]
    [SerializeField] private Renderer[] glows;
    [SerializeField] private Color color = new Color(1f, 0.62f, 0.3f);
    [Tooltip("How much the light flickers (0..1).")]
    [SerializeField, Range(0f, 1f)] private float flicker = 0.18f;
    [Tooltip("Where the dust drifts (local space; the box turned by dustRotation).")]
    [SerializeField] private Bounds dustBox = new Bounds(new Vector3(0f, 2f, 3.5f), new Vector3(4f, 3.5f, 7f));
    [SerializeField] private Quaternion dustRotation = Quaternion.identity;
    [SerializeField] private int dustCount = 90;

    static readonly int s_Color = Shader.PropertyToID("_Color");
    MaterialPropertyBlock m_Block;
    ParticleSystem m_Dust;
    float m_Seed;

    public void Setup(Renderer[] renderers, Color tint, Bounds box, Quaternion boxRotation)
    {
        glows = renderers;
        color = tint;
        dustBox = box;
        dustRotation = boxRotation;
    }

    void Start()
    {
        m_Block = new MaterialPropertyBlock();
        m_Seed = Random.value * 100f;
        m_Dust = Wand.CreateSparks("CrackDust", null, dustCount);
        m_Dust.transform.SetParent(transform, false);
        m_Dust.transform.localPosition = dustBox.center;
        m_Dust.transform.localRotation = dustRotation;
        var main = m_Dust.main;
        main.loop = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.06f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startColor = new Color(color.r, color.g, color.b, 0.45f);
        var shape = m_Dust.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = dustBox.size;
        shape.angle = 0f;
        var emission = m_Dust.emission;
        emission.rateOverTime = dustCount / 8f;
        var noise = m_Dust.noise;
        noise.enabled = true;
        noise.strength = 0.04f;
        noise.frequency = 0.3f;
        m_Dust.Play();
    }

    void Update()
    {
        if (glows == null || glows.Length == 0)
            return;
        float t = Time.time + m_Seed;
        float k = 1f - flicker * (0.6f * Mathf.PerlinNoise(t * 1.1f, 0.3f) + 0.4f * Mathf.PerlinNoise(t * 4.3f, 1.7f));
        m_Block.SetColor(s_Color, color * k);
        foreach (var r in glows)
            if (r != null)
                r.SetPropertyBlock(m_Block);
    }
}
