// Room 3's local point lights (set globally by Room3LocalLight.cs): up to 12, each a smooth window that reaches zero
// exactly at its range, so a brazier lights a warm pool around itself and nothing beyond.
// _R3Pool[i].xyz = position, .w = range (0 = off); _R3PoolColor[i].rgb = linear colour * intensity.
#ifndef ROOM3_LIGHTS_INCLUDED
#define ROOM3_LIGHTS_INCLUDED

#define ROOM3_MAX_LIGHTS 12
// Room3LocalLight.MaxUploaded: no more are ever sent.
#define ROOM3_LOOP_LIGHTS 6
float4 _R3Pool[ROOM3_MAX_LIGHTS];
half4 _R3PoolColor[ROOM3_MAX_LIGHTS];
float _R3PoolCount;

half Room3Atten(float dist2, float range)
{
    float r = dist2 / (range * range);
    float window = saturate(1.0 - r * r);
    return (half)(window * window / (1.0 + dist2 * 0.9));
}

half3 Room3Lights(float3 positionWS, half3 normalWS)
{
    half3 sum = 0;
    int count = (int)_R3PoolCount;
    for (int i = 0; i < ROOM3_LOOP_LIGHTS; i++)
    {
        if (i >= count)
            break;
        float4 l = _R3Pool[i];
        if (l.w <= 0.0)
            continue;
        float3 toLight = l.xyz - positionWS;
        float d2 = max(dot(toLight, toLight), 1e-4);
        half ndl = saturate(dot(normalWS, toLight * rsqrt(d2)) * 0.8 + 0.2);
        sum += _R3PoolColor[i].rgb * (Room3Atten(d2, l.w) * ndl);
    }
    return sum;
}

// A soft highlight of the same lights, for glass and metal (plain orbs catch the fire and the shelf light).
half3 Room3LightsGloss(float3 positionWS, half3 normalWS, float3 viewDir, half power)
{
    half3 sum = 0;
    int count = (int)_R3PoolCount;
    for (int i = 0; i < ROOM3_LOOP_LIGHTS; i++)
    {
        if (i >= count)
            break;
        float4 l = _R3Pool[i];
        if (l.w <= 0.0)
            continue;
        float3 toLight = l.xyz - positionWS;
        float d2 = max(dot(toLight, toLight), 1e-4);
        half nh = saturate(dot(normalWS, normalize(toLight * rsqrt(d2) + viewDir)));
        sum += _R3PoolColor[i].rgb * (pow(nh, power) * Room3Atten(d2, l.w));
    }
    return sum;
}

#endif
