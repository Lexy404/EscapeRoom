using UnityEngine;

/// <summary>
/// A mark in invisible ink (EscapeRoom/RevealInk) that only the Lumos beam shows. When the beam leaves it, it goes on
/// glowing for a moment and dies away: the player has to remember it. <see cref="Flare"/> lights it up by itself.
/// </summary>
public class HiddenRune : MonoBehaviour
{
    [Tooltip("The same mark on each side of the stone that can be up (each one's local y points out of the stone).")]
    [SerializeField] private Renderer[] faces;
    [Tooltip("Beam strength (0..1) that counts as 'lit'.")]
    [SerializeField, Range(0f, 1f)] private float threshold = 0.6f;
    [Tooltip("Not from farther away, e.g. by a beam that happens to pass through the doorway (m).")]
    [SerializeField] private float maxDistance = 5f;
    [Tooltip("How brightly it glows by itself when the beam leaves it...")]
    [SerializeField, Range(0f, 1f)] private float afterglow = 0.8f;
    [Tooltip("...and after how long nothing is left of that (s).")]
    [SerializeField] private float afterglowSeconds = 2f;
    [SerializeField] private float flareGlow = 1.2f;
    [SerializeField] private float flareSeconds = 2f;

    static readonly int s_Afterglow = Shader.PropertyToID("_Afterglow");

    MaterialPropertyBlock m_Block;
    float m_Left, m_Glow, m_Flare; // m_Left: 1 in the beam, then down to 0

    void Awake() => m_Block = new MaterialPropertyBlock();

    /// <summary>It lights up and dies away.</summary>
    public void Flare() => m_Flare = 1f;

    void Update()
    {
        m_Left = IsInBeam() ? 1f : Mathf.Max(0f, m_Left - Time.deltaTime / afterglowSeconds);
        m_Flare = Mathf.Max(0f, m_Flare - Time.deltaTime / flareSeconds);
        float glow = Mathf.Max(afterglow * Mathf.SmoothStep(0f, 1f, m_Left), flareGlow * Mathf.SmoothStep(0f, 1f, m_Flare * 1.5f));
        if (Mathf.Approximately(glow, m_Glow))
            return;
        m_Glow = glow;
        m_Block.SetFloat(s_Afterglow, m_Glow);
        foreach (var face in faces)
            face.SetPropertyBlock(m_Block);
    }

    bool IsInBeam()
    {
        if (!WandLighting.IsOn || WandLighting.BeamReach <= 0f)
            return false;
        foreach (var face in faces)
        {
            var at = face.transform.position;
            var toWand = WandLighting.Position - at;
            if (toWand.sqrMagnitude < maxDistance * maxDistance && Vector3.Dot(toWand, face.transform.up) > 0f
                && WandLighting.BeamIllumination(at) >= threshold && !LightBarrier.Hides(at)
                // Nor through another stone, which is no barrier for the light. Layer 2 = the player.
                && !Physics.Linecast(WandLighting.Position, at + face.transform.up * 0.04f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                return true;
        }
        return false;
    }
}
