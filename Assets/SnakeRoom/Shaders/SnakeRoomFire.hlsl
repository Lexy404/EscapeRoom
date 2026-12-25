// Fire light of Room 4, shared by the room's own shaders (SnakeRoom/FireLit, the snake's skin).
// The headset's URP has no additional lights, so (like the wand's light in WandLight.hlsl) the fire sources are passed to
// the shaders as global arrays, set every frame by SnakeRoomFireLights.cs:
//   _SRFirePos[i].xyz = position, .w = range (0 = this slot is off);   _SRFireCol[i].rgb = linear colour * intensity.
// Cheap: at most SR_FIRE_MAX lights, one dot product and one falloff each, per pixel. Writes nothing, changes no shared file.
#ifndef SNAKEROOM_FIRE_LIGHT_INCLUDED
#define SNAKEROOM_FIRE_LIGHT_INCLUDED

#define SR_FIRE_MAX 8

float4 _SRFirePos[SR_FIRE_MAX];
float4 _SRFireCol[SR_FIRE_MAX];

half3 SRFireLight(float3 positionWS, half3 normalWS)
{
    half3 sum = 0;
    [unroll]
    for (int i = 0; i < SR_FIRE_MAX; i++)
    {
        float range = _SRFirePos[i].w;
        if (range > 0.0)
        {
            float3 toLight = _SRFirePos[i].xyz - positionWS;
            float d2 = dot(toLight, toLight);
            float r = d2 / (range * range);
            float window = saturate(1.0 - r * r);
            window *= window;
            // wrapped diffuse: surfaces turned half away still catch some light (stone is rough)
            half ndl = saturate(dot(normalWS, toLight * rsqrt(max(d2, 1e-4))) * 0.7 + 0.3);
            sum += _SRFireCol[i].rgb * (window / (1.0 + d2 * 0.16)) * ndl;
        }
    }
    return sum;
}

#endif
