// Forest surfaces (trees, ground, rocks, undergrowth, glowing plants).
// Lambert lighting from the main light + ambient SH, like Simple Lit without specular, plus fades that hide
// the streaming of forest chunks:
//  - spawn fade: streamed chunks store the time they appeared in UV2.x (as Time.time, which URP feeds into
//    _Time.y); for _FadeDuration seconds after that they fade in. Meshes without UV2 are simply visible.
//  - distance fade: beyond _FadeDistance.y things are fully hidden, and they emerge down to _FadeDistance.x.
// Two ways to fade:
//  - default: blend into the fog colour. Right for trees/ground/rocks at the far edge (~25-30 m), where the
//    scene is fog-coloured anyway.
//  - _DITHER_FADE: alpha-to-coverage (MSAA samples) plus a fine ordered dither. Used for the undergrowth and
//    tree roots/twigs at ~11-15 m: there the misty ground is lighter than the fog colour, so fog-coloured plants
//    would show as dark silhouettes; these really become transparent, against anything.
// _Lit = 0 makes the material unlit (glowing plants).
// Wand light (Lumos): one global point light set from script (_WandLight / _WandLightColor), lit per pixel,
// which also glows a little in the fog around it. Quest's URP config has no additional lights, so this is
// how the wand lights the forest.
// SRP-Batcher compatible (no per-renderer properties) and single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/ForestLit"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Lit ("Lit (1) / Unlit (0)", Range(0, 1)) = 1
        _SelfLight ("Self light (a little fill, e.g. so the player's hands still read at night)", Color) = (0, 0, 0, 0)
        _FadeDuration ("Spawn fade duration (s)", Float) = 2.5
        _FadeDistance ("Distance fade (x = fully visible within, y = hidden beyond)", Vector) = (1000, 1001, 0, 0)
        [Toggle(_DITHER_FADE)] _DitherFade ("Dithered fade (instead of fading into the fog colour)", Float) = 0
        [HideInInspector] _AlphaToMask ("Alpha to coverage (with the dithered fade)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Lit;
            half4 _SelfLight;
            float _FadeDuration;
            float4 _FadeDistance;
        CBUFFER_END

        #include "WandLight.hlsl"

        // 0 = hidden, 1 = fully visible.
        float ForestFade(float3 positionWS, float spawnTime)
        {
            float timeFade = smoothstep(0.0, max(_FadeDuration, 0.01), _Time.y - spawnTime);
            float dist = length(positionWS.xz - _WorldSpaceCameraPos.xz);
            float distanceFade = 1.0 - smoothstep(_FadeDistance.x, _FadeDistance.y, dist);
            return timeFade * distanceFade;
        }

        static const float kBayer4[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        // Ordered 4x4 Bayer threshold in (0, 1) for a pixel position.
        float BayerThreshold(float2 pixel)
        {
            uint2 p = uint2(pixel) & 3u;
            return (kBayer4[p.y * 4 + p.x] + 0.5) / 16.0;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma shader_feature_local _DITHER_FADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 spawn : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 lighting : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                half fade : TEXCOORD3;
                float3 positionWS : TEXCOORD4;
                half3 normalWS : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = (half3)normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

                // Per-vertex lighting: the forest is lit by a single directional moon and flat ambient.
                Light mainLight = GetMainLight();
                half3 lit = mainLight.color * saturate(dot(normalWS, mainLight.direction)) + SampleSH(normalWS);
                output.lighting = lerp(half3(1, 1, 1), lit, _Lit);

                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                output.fade = (half)ForestFade(pos.positionWS, input.spawn.x);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half alpha = 1;
            #if defined(_DITHER_FADE)
                // With 4x MSAA, alpha-to-coverage turns alpha into 0-4 covered samples per pixel, which the resolve
                // blends into real partial transparency. A small ordered-dither offset between neighbouring pixels
                // adds in-between levels, so the plant dissolves smoothly instead of showing a coarse grid.
                // The ramp is stretched so alpha is exactly 0 / 1 at the ends of the fade (no holes, no ghosts).
                clip(input.fade - 0.001);
                alpha = saturate(input.fade * 1.25 - 0.125 + (BayerThreshold(input.positionCS.xy) - 0.5) * 0.25);
            #endif
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half falloff, beam;
                half3 wand = WandLight(input.positionWS, normalize(input.normalWS), falloff, beam);
                half3 color = albedo.rgb * (input.lighting + wand * _Lit + _SelfLight.rgb);
                // Like a torch, the beam picks things out of the mist: less fog where it lands.
                color = lerp(MixFog(color, input.fogFactor), color, saturate(beam * 2.0) * 0.6 * _Lit);
                // The fog in front of a lit surface glows a little with the wand's light.
                color += _WandLightColor.rgb * (falloff * 0.12 * (1.0 - ComputeFogIntensity(input.fogFactor)));
            #if !defined(_DITHER_FADE)
                color = lerp(unity_FogColor.rgb, color, input.fade);
            #endif
                return half4(color, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _DITHER_FADE

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 spawn : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fade : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.fade = (half)ForestFade(positionWS, input.spawn.x);
                return output;
            }

            half frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #if defined(_DITHER_FADE)
                clip(input.fade - BayerThreshold(input.positionCS.xy));
            #endif
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
