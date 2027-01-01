// The wand's light (Lumos), shared by the forest shaders. Set globally by WandLighting.cs:
// _WandLight.xyz = position, .w = range (0 = off); _WandLightColor.rgb = linear colour * intensity.
// _WandBeam.xyz = direction the wand points, .w = beam reach (0 = no beam): a narrow cone that carries the
// light much further than the glow around the tip, like a torch.
#ifndef ESCAPEROOM_WAND_LIGHT_INCLUDED
#define ESCAPEROOM_WAND_LIGHT_INCLUDED

float4 _WandLight;
half4 _WandLightColor;
float4 _WandBeam;

// The light of a room (candles), set globally by RoomLighting.cs: it shines from a line between two points, so one
// cheap light fills a whole corridor. _RoomLightA.xyz, _RoomLightB.xyz = the ends, _RoomLightA.w = range (0 = off).
// _RoomLightB.w = how much brighter A-B is than C-D.
// C-D is a second line for a side passage; it lights only the front side of _RoomLightPlane (xyz = normal, w =
// distance), so it does not shine through the wall of the room next to it.
float4 _RoomLightA;
float4 _RoomLightB;
float4 _RoomLightC;
float4 _RoomLightD;
float4 _RoomLightPlane;
half4 _RoomLightColor;

// The next room has a light of its own: a line A-B (A.w = range, 0 = off) that counts only beyond the entrance plane
// (xyz = normal, w = distance) and takes over from the first room's light within _NextRoomB.w metres.
float4 _NextRoomA;
float4 _NextRoomB;
float4 _NextRoomPlane;
half4 _NextRoomColor;

// Its torches: warm pools of light on the walls around them. The room is symmetrical, so they all fold onto two points
// (|x|, y, |z| from its middle, the .w = range, 0 = none): one on the side walls, one on the end walls.
float4x4 _NextRoomFold; // world -> the room, from its middle
float4 _NextTorchSide;
float4 _NextTorchEnd;
half4 _NextTorchColor;

// The fungi and the glowing moss of the next room: their light baked into a box of points (rgb = its square root, a = how
// much the moss glows there), so any number of them costs one texture sample. _NextGlowLevel = 0: none.
TEXTURE3D(_NextGlowMap);
SAMPLER(sampler_NextGlowMap);
float4x4 _NextGlowBox; // world -> 0..1 in the box
float _NextGlowLevel;

half4 GlowMap(float3 positionWS)
{
    return SAMPLE_TEXTURE3D_LOD(_NextGlowMap, sampler_NextGlowMap, mul(_NextGlowBox, float4(positionWS, 1.0)).xyz, 0);
}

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

// Way from a point to the nearest point of a light line a-b.
float3 ToLine(float3 positionWS, float3 a, float3 b)
{
    float3 ab = b - a;
    float3 ap = positionWS - a;
    return ab * saturate(dot(ap, ab) / max(dot(ab, ab), 1e-4)) - ap;
}

half RoomFalloff(float dist2, float range)
{
    float r = dist2 / (range * range);
    float window = saturate(1.0 - r * r);
    return (half)(window * window / (1.0 + dist2 * 0.3));
}

bool InSidePassage(float3 positionWS)
{
    return _RoomLightC.w > 0.0 && dot(positionWS, _RoomLightPlane.xyz) > _RoomLightPlane.w;
}

half RoomLineLight(float3 positionWS, half3 normalWS, float3 a, float3 b, float range)
{
    float3 toLight = ToLine(positionWS, a, b);
    float dist2 = dot(toLight, toLight);
    half ndl = saturate(dot(normalWS, toLight * rsqrt(max(dist2, 1e-4))) * 0.85 + 0.15);
    return RoomFalloff(dist2, range) * ndl;
}

// One more line that counts everywhere (RoomLighting.SetExtra): w = range, 0 = off.
float4 _ExtraLightA;
float4 _ExtraLightB;
half4 _ExtraLightColor;

// 0 = in the first room, 1 = in the next one.
half InNextRoom(float3 positionWS)
{
    if (_NextRoomA.w <= 0.0)
        return 0;
    return (half)smoothstep(0.0, 1.0, (dot(positionWS, _NextRoomPlane.xyz) - _NextRoomPlane.w) / max(_NextRoomB.w, 0.01));
}

half TorchPool(float3 p, float3 n, float4 torch)
{
    float3 toLight = torch.xyz - p;
    float dist2 = dot(toLight, toLight);
    float window = saturate(1.0 - dist2 / (torch.w * torch.w));
    half ndl = saturate(dot(n, toLight * rsqrt(max(dist2, 1e-4))) * 0.8 + 0.2);
    return (half)(window * window / (0.25 + dist2)) * ndl;
}

half3 TorchLight(float3 positionWS, half3 normalWS)
{
    if (_NextTorchSide.w <= 0.0)
        return 0;
    float3 p = mul(_NextRoomFold, float4(positionWS, 1.0)).xyz;
    float3 n = mul((float3x3)_NextRoomFold, normalWS);
    float2 side = p.xz < 0.0 ? -1.0 : 1.0;
    p.xz *= side;
    n.xz *= side;
    return _NextTorchColor.rgb * (TorchPool(p, n, _NextTorchSide) + TorchPool(p, n, _NextTorchEnd));
}

// The stronger of the two lines counts, not their sum: no bright spot where they meet.
half3 RoomLight(float3 positionWS, half3 normalWS)
{
    half next = InNextRoom(positionWS);
    half3 color = 0;
    if (_ExtraLightA.w > 0.0)
        color = _ExtraLightColor.rgb * RoomLineLight(positionWS, normalWS, _ExtraLightA.xyz, _ExtraLightB.xyz, _ExtraLightA.w);
    if (next > 0.0)
        color += next * (_NextRoomColor.rgb * RoomLineLight(positionWS, normalWS, _NextRoomA.xyz, _NextRoomB.xyz, _NextRoomA.w)
            + TorchLight(positionWS, normalWS));
    if (next > 0.0 && _NextGlowLevel > 0.0)
    {
        // Taken a little off the surface: what faces the light gets more of it.
        half3 glow = GlowMap(positionWS + normalWS * 0.15).rgb;
        color += glow * glow * (next * _NextGlowLevel);
    }
    if (_RoomLightA.w <= 0.0 || next >= 1.0)
        return color;
    half light = RoomLineLight(positionWS, normalWS, _RoomLightA.xyz, _RoomLightB.xyz, _RoomLightA.w) * _RoomLightB.w;
    if (InSidePassage(positionWS))
        light = max(light, RoomLineLight(positionWS, normalWS, _RoomLightC.xyz, _RoomLightD.xyz, _RoomLightA.w));
    return color + _RoomLightColor.rgb * (light * (1.0 - next));
}

half3 RoomLightVolume(float3 positionWS)
{
    half next = InNextRoom(positionWS);
    half3 color = 0;
    float3 toLight;
    if (next > 0.0)
    {
        toLight = ToLine(positionWS, _NextRoomA.xyz, _NextRoomB.xyz);
        color = _NextRoomColor.rgb * (next * RoomFalloff(dot(toLight, toLight), _NextRoomA.w));
    }
    if (_RoomLightA.w <= 0.0 || next >= 1.0)
        return color;
    toLight = ToLine(positionWS, _RoomLightA.xyz, _RoomLightB.xyz);
    half light = RoomFalloff(dot(toLight, toLight), _RoomLightA.w) * _RoomLightB.w;
    if (InSidePassage(positionWS))
    {
        toLight = ToLine(positionWS, _RoomLightC.xyz, _RoomLightD.xyz);
        light = max(light, RoomFalloff(dot(toLight, toLight), _RoomLightA.w));
    }
    return color + _RoomLightColor.rgb * (light * (1.0 - next));
}

// Light from the wand (and the room's candles) on a surface: falloff with distance, wrapped diffuse (foliage is thin).
// beam = how strongly the beam hits this point (for letting it cut through the fog).
half3 WandLight(float3 positionWS, half3 normalWS, out half falloff, out half beam)
{
    float dist2;
    falloff = WandFalloff(positionWS, dist2);
    beam = WandBeam(positionWS, dist2);
    half atten = falloff / (1.0 + dist2 * 0.3) + beam;
    float3 toLight = _WandLight.xyz - positionWS;
    half ndl = saturate(dot(normalWS, toLight * rsqrt(max(dist2, 1e-4))) * 0.7 + 0.3);
    return _WandLightColor.rgb * atten * ndl + RoomLight(positionWS, normalWS);
}

// Light from the wand in the air (mist): no surface direction.
half3 WandLightVolume(float3 positionWS)
{
    float dist2;
    half falloff = WandFalloff(positionWS, dist2);
    return _WandLightColor.rgb * (falloff / (1.0 + dist2 * 0.3) + WandBeam(positionWS, dist2) * 0.35) + RoomLightVolume(positionWS);
}

#endif
