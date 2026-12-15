// A still puddle on the dungeon floor. It mirrors the room without a second camera: the reflected view ray is
// intersected with the room's box (_RoomMin/_RoomMax, dungeon space) and the masonry is sampled where it lands, with
// the same projection as DungeonStone, lit by the wand there. The reflection therefore has real depth, separately
// for each eye. One box of furniture (_PropMin/_PropMax) can stand in the way; anything else is not mirrored.
// The wand's tip glints in the water. WaterDrip.cs sets _DropTime: rings spread from the centre after every drop.
// _Mask: 0.5 = waterline, below it a damp rim that only darkens the stone. Put it on a horizontal quad.
Shader "EscapeRoom/DungeonPuddle"
{
    Properties
    {
        _Mask ("Shape (0.5 = waterline)", 2D) = "white" {}
        _WallMap ("Wall albedo", 2D) = "grey" {}
        _WallColor ("Wall colour", Color) = (0.85, 0.82, 0.78, 1)
        _WallTile ("Wall tile size (m)", Float) = 1.6
        _CeilingColor ("Ceiling colour", Color) = (0.55, 0.52, 0.5, 1)
        _CeilingTile ("Ceiling tile size (m)", Float) = 1.2
        _RoomMin ("Room box min (dungeon space)", Vector) = (-3, 0, -4.2, 0)
        _RoomMax ("Room box max (dungeon space)", Vector) = (3, 3.4, 2.8, 0)
        _PropMin ("Furniture box min (dungeon space)", Vector) = (0, 0, 0, 0)
        _PropMax ("Furniture box max (equal to min = none)", Vector) = (0, 0, 0, 0)
        _PropColor ("Furniture colour", Color) = (0.1, 0.06, 0.04, 1)
        _Reflect ("Reflection looking straight down", Range(0, 1)) = 0.16
        _Darken ("Floor seen through the water", Range(0, 1)) = 0.22
        _DropTime ("Time of the last drop", Float) = -100
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Blend One SrcAlpha // reflection + floor * alpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WandLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WallColor;
                half4 _CeilingColor;
                half4 _PropColor;
                float4 _RoomMin;
                float4 _RoomMax;
                float4 _PropMin;
                float4 _PropMax;
                float _WallTile;
                float _CeilingTile;
                half _Reflect;
                half _Darken;
                float _DropTime;
            CBUFFER_END
            float4x4 _DungeonWorldToLocal;
            TEXTURE2D(_Mask);
            SAMPLER(sampler_Mask);
            TEXTURE2D(_WallMap);
            SAMPLER(sampler_WallMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 centreWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.centreWS = TransformObjectToWorld(float3(0, 0, 0));
                output.uv = input.uv;
                return output;
            }

            // Slope of the rings from the last drop, and a breath of movement so the water never looks like glass.
            float2 Ripples(float2 p)
            {
                float r = length(p);
                float age = _Time.y - _DropTime;
                float front = age * 0.32;
                float ring = sin((r - front) * 95.0) * exp(-abs(r - front) * 16.0) * exp(-age * 1.5) * step(0.0, age);
                float2 slope = p / max(r, 0.01) * ring * 0.1;
                slope += 0.0025 * float2(sin(p.y * 31.0 + _Time.y * 1.3), sin(p.x * 27.0 - _Time.y * 1.1));
                return slope;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half depth = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, input.uv).r;
                half damp = smoothstep(0.12, 0.5, depth);
                half water = smoothstep(0.48, 0.56, depth);

                float2 slope = Ripples(input.positionWS.xz - input.centreWS.xz);
                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 dirWS = reflect(-v, n);
                dirWS.y = max(dirWS.y, 0.02);

                // Where the mirrored ray leaves the room.
                float3 o = mul(_DungeonWorldToLocal, float4(input.positionWS, 1.0)).xyz;
                float3 d = mul((float3x3)_DungeonWorldToLocal, dirWS);
                d = (d >= 0.0 ? 1.0 : -1.0) * max(abs(d), 1e-4);
                float3 far3 = ((d > 0.0 ? _RoomMax.xyz : _RoomMin.xyz) - o) / d;
                float t = min(far3.x, min(far3.y, far3.z));
                float3 hitN = t == far3.y ? float3(0, -1, 0) : (t == far3.x ? float3(-sign(d.x), 0, 0) : float3(0, 0, -sign(d.z)));

                // The furniture in front of the wall.
                float3 a = (_PropMin.xyz - o) / d;
                float3 b = (_PropMax.xyz - o) / d;
                float3 lo = min(a, b);
                float3 hi = min(max(a, b), t);
                float tIn = max(lo.x, max(lo.y, lo.z));
                // Soft edges: a ray that only grazes the box sees little of it.
                half prop = tIn > 0.0 ? smoothstep(0.0, 0.45, min(hi.x, min(hi.y, hi.z)) - tIn) : 0.0;

                float3 hit = o + d * t;
                bool ceiling = hitN.y < -0.5;
                float2 uv = ceiling ? hit.xz / _CeilingTile : (abs(hitN.x) > 0.5 ? hit.zy : hit.xy) / _WallTile;
                float total = t + length(GetWorldSpaceViewDir(input.positionWS));
                // Two and a half mips blurrier than sharp: murky water, not a polished mirror.
                half3 stone = SAMPLE_TEXTURE2D_LOD(_WallMap, sampler_WallMap, uv, max(0.0, log2(total * 0.7)) + 2.5).rgb;
                half3 albedo = lerp(stone * (ceiling ? _CeilingColor.rgb : _WallColor.rgb), _PropColor.rgb, prop);

                float3 hitWS = input.positionWS + dirWS * t;
                float3 hitNWS = mul(hitN, (float3x3)_DungeonWorldToLocal); // the matrix is a rotation: transpose = inverse
                half falloff, beam;
                half3 wand = WandLight(hitWS, (half3)hitNWS, falloff, beam);
                Light mainLight = GetMainLight();
                half3 mirrored = albedo * (wand + SampleSH(hitNWS) + mainLight.color * saturate(dot(hitNWS, mainLight.direction)));

                half fresnel = _Reflect + (1.0 - _Reflect) * pow(1.0 - saturate(dot(n, v)), 3.0);
                half3 color = mirrored * fresnel;

                // The wand's glowing tip in the water.
                float3 toWand = _WandLight.xyz - input.positionWS;
                half glint = saturate(dot(normalize(toWand), dirWS));
                half lit = WandFalloff(input.positionWS, total);
                color += _WandLightColor.rgb * lit * (pow(glint, 900.0) * 1.2 + pow(glint, 60.0) * 0.16 + pow(glint, 10.0) * 0.03);

                half through = lerp(lerp(1.0, 0.5, damp), _Darken, water);
                return half4(color * water, through);
            }
            ENDHLSL
        }
    }
}
