using UnityEngine;

/// <summary>
/// The wand's light as seen by our shaders (ForestLit): one global point light. Quest's URP config has
/// additional lights turned off, so a regular Light component would not light anything there.
/// </summary>
public static class WandLighting
{
    static readonly int s_Light = Shader.PropertyToID("_WandLight");
    static readonly int s_Color = Shader.PropertyToID("_WandLightColor");
    static readonly int s_Beam = Shader.PropertyToID("_WandBeam");

    // Must match WandLight.hlsl.
    const float BeamCosOuter = 0.94f, BeamCosInner = 0.985f;

    public static bool IsOn { get; private set; }
    public static Vector3 Position { get; private set; }
    public static float Range { get; private set; }
    public static Vector3 BeamDirection { get; private set; }
    public static float BeamReach { get; private set; }

    /// <summary>A narrow cone of light along <paramref name="direction"/>, reaching <paramref name="reach"/> metres (0 = none).</summary>
    public static void SetBeam(Vector3 direction, float reach)
    {
        direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.forward;
        Shader.SetGlobalVector(s_Beam, new Vector4(direction.x, direction.y, direction.z, Mathf.Max(0f, reach)));
        BeamDirection = direction;
        BeamReach = Mathf.Max(0f, reach);
    }

    /// <param name="color">Colour (sRGB, as picked in the inspector).</param>
    /// <param name="intensity">Brightness; 1 ≈ the old moonlit look at ~2 m.</param>
    /// <param name="reveals">Lumos shows hidden ink up close; the faint glow of other spells does not.</param>
    public static void Set(Vector3 position, float range, Color color, float intensity, bool reveals = true)
    {
        var c = color.linear;
        Shader.SetGlobalVector(s_Light, new Vector4(position.x, position.y, position.z, range));
        Shader.SetGlobalVector(s_Color, new Vector4(c.r * intensity, c.g * intensity, c.b * intensity, reveals ? 1f : 0f));
        IsOn = range > 0f && intensity > 0f;
        Position = position;
        Range = range;
    }

    public static void Off()
    {
        Shader.SetGlobalVector(s_Light, Vector4.zero);
        Shader.SetGlobalVector(s_Color, Vector4.zero);
        Shader.SetGlobalVector(s_Beam, Vector4.zero);
        IsOn = false;
        BeamReach = 0f;
    }

    /// <summary>How brightly a point is lit by the wand (0..1), e.g. for puzzles that react to light.</summary>
    public static float Illumination(Vector3 point)
    {
        if (!IsOn)
            return 0f;
        float dist2 = (point - Position).sqrMagnitude;
        float r = dist2 / (Range * Range);
        float window = Mathf.Clamp01(1f - r * r);
        float glow = window * window;
        if (BeamReach <= 0f || dist2 < 1e-8f)
            return glow;
        float cosAngle = Vector3.Dot((point - Position) / Mathf.Sqrt(dist2), BeamDirection);
        float cone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BeamCosOuter, BeamCosInner, cosAngle));
        float rb = dist2 / (BeamReach * BeamReach);
        float beamWindow = Mathf.Clamp01(1f - rb * rb);
        return Mathf.Max(glow, cone * beamWindow * beamWindow);
    }

    /// <summary>
    /// How strongly only the narrow beam hits a point (0..1), without the glow around the tip: for things that
    /// react when the player points the wand at them, not when they merely stand nearby.
    /// </summary>
    public static float BeamIllumination(Vector3 point)
    {
        if (!IsOn || BeamReach <= 0f)
            return 0f;
        var toPoint = point - Position;
        float dist2 = toPoint.sqrMagnitude;
        if (dist2 < 1e-8f)
            return 1f;
        float cosAngle = Vector3.Dot(toPoint / Mathf.Sqrt(dist2), BeamDirection);
        float cone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BeamCosOuter, BeamCosInner, cosAngle));
        float rb = dist2 / (BeamReach * BeamReach);
        float window = Mathf.Clamp01(1f - rb * rb);
        return cone * window * window;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reset() => Off();
}
