// Invisible ink: glowing writing that shows only where the wand's beam (Lumos) falls on it, plus a faint trace
// right next to the wand's tip. The texture's alpha is the ink; the colour is the glow. Additive, so it reads as
// magic light on the stone and needs no sorting. Put it on a quad a few millimetres in front of a wall.
// SRP-Batcher compatible and single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/RevealInk"
{
    Properties
    {
        _BaseMap ("Ink (alpha)", 2D) = "white" {}
        _BaseColor ("Glow colour", Color) = (0.55, 1, 0.7, 1)
        _BeamGain ("How readily the beam reveals it", Float) = 1.8
        _NearReveal ("Reveal right next to the tip (0..1)", Range(0, 1)) = 0.25
        _Shimmer ("Shimmer", Range(0, 1)) = 0.25
        _Afterglow ("Glows by itself (set by HiddenRune)", Range(0, 2)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Ink"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _BeamGain;
                half _NearReveal;
                half _Shimmer;
                half _Afterglow;
            CBUFFER_END

            #include "WandLight.hlsl"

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float dist2;
                half falloff = WandFalloff(input.positionWS, dist2);
                half beam = WandBeam(input.positionWS, dist2);
                // Only right at the tip (within ~0.8 m), so standing nearby never gives it away.
                half near = saturate(1.0 - sqrt(dist2) / 0.8) * _NearReveal * step(0.001, falloff) * _WandLightColor.a;
                half reveal = max(saturate(beam * _BeamGain + near), _Afterglow);
                half ink = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                half shimmer = 1.0 - _Shimmer * 0.5 + _Shimmer * 0.5 * sin(_Time.y * 3.0 + input.positionWS.y * 9.0 + input.positionWS.x * 7.0);
                return half4(_BaseColor.rgb * ink * reveal * shimmer, 1);
            }
            ENDHLSL
        }
    }
}
