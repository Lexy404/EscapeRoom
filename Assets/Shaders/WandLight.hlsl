// The wand's light (Lumos), shared by the forest shaders. Set globally by WandLighting.cs:
// _WandLight.xyz = position, .w = range (0 = off); _WandLightColor.rgb = linear colour * intensity.
// _WandBeam.xyz = direction the wand points, .w = beam reach (0 = no beam): a narrow cone that carries the
// light much further than the glow around the tip, like a torch.
#ifndef ESCAPEROOM_WAND_LIGHT_INCLUDED
#define ESCAPEROOM_WAND_LIGHT_INCLUDED

float4 _WandLight;
half4 _WandLightColor;
float4 _WandBeam;

#define WAND_BEAM_COS_OUTER 0.94  // ~20 degrees off the axis: dark
#define WAND_BEAM_COS_INNER 0.985 // ~10 degrees: full brightness

// Smooth window that reaches zero exactly at the range.
half WandFalloff(float3 positionWS, out float dist2)
{
    float3 toLight = _WandLight.xyz - positionWS;
    dist2 = dot(toLight, toLight);
    float range = max(_WandLight.w, 1e-3);
    float r = dist2 / (range * range);
    float window = saturate(1.0 - r * r);
    return (half)(window * window);
}

// The beam's strength at a point (0..1 shape times a gentle distance attenuation).
half WandBeam(float3 positionWS, float dist2)
{
    float reach = _WandBeam.w;
    if (reach <= 0.0 || _WandLight.w <= 0.0)
        return 0;
    float3 fromTip = positionWS - _WandLight.xyz;
    float cosAngle = dot(fromTip * rsqrt(max(dist2, 1e-4)), _WandBeam.xyz);
    half cone = smoothstep(WAND_BEAM_COS_OUTER, WAND_BEAM_COS_INNER, cosAngle);
    float r = dist2 / (reach * reach);
    half window = saturate(1.0 - r * r);
    return cone * window * window / (1.0 + dist2 * 0.012);
}

// Light from the wand on a surface: falloff with distance, wrapped diffuse (foliage is thin).
// beam = how strongly the beam hits this point (for letting it cut through the fog).
half3 WandLight(float3 positionWS, half3 normalWS, out half falloff, out half beam)
{
    float dist2;
    falloff = WandFalloff(positionWS, dist2);
    beam = WandBeam(positionWS, dist2);
    half atten = falloff / (1.0 + dist2 * 0.3) + beam;
    float3 toLight = _WandLight.xyz - positionWS;
    half ndl = saturate(dot(normalWS, toLight * rsqrt(max(dist2, 1e-4))) * 0.7 + 0.3);
    return _WandLightColor.rgb * atten * ndl;
}

// Light from the wand in the air (mist): no surface direction.
half3 WandLightVolume(float3 positionWS)
{
    float dist2;
    half falloff = WandFalloff(positionWS, dist2);
    return _WandLightColor.rgb * (falloff / (1.0 + dist2 * 0.3) + WandBeam(positionWS, dist2) * 0.35);
}

#endif
