using UnityEngine;

/// <summary>
/// The light from the seams of room 4's doors breathes: a very slow swell and ebb (about 7 s, a fifth up and down), as
/// if something huge behind them were breathing in its sleep. Scales the glow materials' colour on these renderers.
/// TunnelLight takes the same breath for the jade light along the doors' foot.
/// </summary>
public class GateBreath : MonoBehaviour
{
    [SerializeField] private Renderer[] glows;
    [SerializeField] private float period = 7f;
    [SerializeField] private float depth = 0.22f;

    static readonly int s_Color = Shader.PropertyToID("_Color");
    /// <summary>0..1: the glow goes out as the doors open (GateApproach).</summary>
    [HideInInspector] public float fade = 1f;

    MaterialPropertyBlock m_Block;
    Color[] m_Base;

    /// <summary>The breath now: 1 +- depth, the same for everything that breathes with the doors.</summary>
    public static float Now(float period = 7f, float depth = 0.22f)
    {
        float t = Mathf.Repeat(Time.time, period) / period;
        // in a little quicker than out
        float s = Mathf.Sin(t * Mathf.PI * 2f);
        return 1f + depth * (s > 0f ? Mathf.Pow(s, 0.8f) : -Mathf.Pow(-s, 1.2f));
    }

    void Awake()
    {
        m_Block = new MaterialPropertyBlock();
        m_Base = new Color[glows != null ? glows.Length : 0];
        for (int i = 0; i < m_Base.Length; i++)
            m_Base[i] = glows[i] != null && glows[i].sharedMaterial != null ? glows[i].sharedMaterial.GetColor(s_Color) : Color.white;
    }

    void Update()
    {
        float k = Now(period, depth) * fade;
        for (int i = 0; i < m_Base.Length; i++)
        {
            if (glows[i] == null || !glows[i].isVisible)
                continue;
            if (glows[i].enabled != (fade > 0.001f))
                glows[i].enabled = fade > 0.001f;
            m_Block.SetColor(s_Color, m_Base[i] * k);
            glows[i].SetPropertyBlock(m_Block);
        }
    }
}
