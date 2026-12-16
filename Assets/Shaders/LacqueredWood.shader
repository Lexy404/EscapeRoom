// Lacquered wood (the player's wand): the albedo lit like ForestLit (main light + ambient SH, the wand's light, the
// room's candles, fog), under a clear coat that mirrors each of those lights and, towards its edges, the surroundings.
// The albedo's alpha says how glossy the coat is (pores and grooves are duller).
// _SelfLight is a little fill, as on the hands, so the wand doesn't turn into a black stick in the dark.
// SRP-Batcher compatible and single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/LacqueredWood"
{
    Properties
    {
        _BaseMap ("Albedo (A = gloss)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _SelfLight ("Self light (a little fill in the dark)", Color) = (0, 0, 0, 0)
        _Coat ("Lacquer strength", Range(0, 2)) = 1
        _CoatPower ("Lacquer sharpness", Range(8, 256)) = 70
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _SelfLight;
            half _Coat;
            half _CoatPower;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WandLight.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // The coat's mirror image of a light in direction l (unit vectors).
            half Shine(half3 n, half3 v, half3 l, half power)
            {
                return pow(saturate(dot(n, normalize(l + v))), power) * saturate(dot(n, l) * 4.0);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 wood = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 n = normalize(input.normalWS);
                half3 v = (half3)normalize(_WorldSpaceCameraPos - input.positionWS);
                Light moon = GetMainLight();

                half falloff, beam;
                half3 ambient = SampleSH(n);
                half3 light = moon.color * saturate(dot(n, moon.direction)) + ambient
                              + WandLight(input.positionWS, n, falloff, beam) + _SelfLight.rgb;
                half3 color = wood.rgb * _BaseColor.rgb * light;

                // The clear coat. Every light leaves a highlight in it ...
                half3 shine = moon.color * Shine(n, v, moon.direction, _CoatPower);
                float3 toTip = _WandLight.xyz - input.positionWS;
                float tip2 = max(dot(toTip, toTip), 1e-4);
                shine += _WandLightColor.rgb * (falloff / (1.0 + tip2 * 0.3) * Shine(n, v, (half3)(toTip * rsqrt(tip2)), _CoatPower));
                if (_RoomLightA.w > 0.0)
                {
                    float3 toRoom = ToLine(input.positionWS, _RoomLightA.xyz, _RoomLightB.xyz);
                    float room2 = max(dot(toRoom, toRoom), 1e-4);
                    shine += _RoomLightColor.rgb * (RoomFalloff(room2, _RoomLightA.w) * Shine(n, v, (half3)(toRoom * rsqrt(room2)), _CoatPower));
                }
                // ... the light from above a soft one along the wand, and at its edges it mirrors the surroundings.
                half3 fill = ambient + _SelfLight.rgb;
                shine += fill * (0.5 * Shine(n, v, half3(0, 1, 0), _CoatPower * 0.35));
                half rim = 1.0 - saturate(dot(n, v));
                shine += fill * (rim * rim * rim * rim * 0.6);
                color += shine * (_Coat * 0.55 * wood.a);

                return half4(MixFog(color, input.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half frag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
