// The enchanted ceiling of room 3's hall: a flat surface under the stone vault that shows the night sky as if the
// roof were gone. The sky is looked up by the direction from the eye (the upper half of an equirectangular panorama),
// so it lies infinitely far away whatever the surface's own height. _Reveal 0 -> 1 dissolves it in from the middle
// of the hall outwards (_Center, _Radius in metres, world xz) with a ragged glowing edge; at 0 nothing is drawn and the
// stone ceiling above shows. Opaque (alpha-tested), no fog. Single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/EnchantedSky"
{
    Properties
    {
        _MainTex ("Sky (upper half of an equirectangular panorama)", 2D) = "black" {}
        _NoiseMap ("Noise", 2D) = "gray" {}
        _Brightness ("Brightness", Float) = 1.1
        _Reveal ("Reveal", Range(0, 1)) = 0
        _Center ("Centre of the reveal (world)", Vector) = (0, 0, 0, 0)
        _Radius ("Radius of the reveal (m)", Float) = 22
        _EdgeColor ("Edge glow", Color) = (0.45, 0.9, 1, 1)
        _Drift ("Drift (turns per second)", Float) = 0.002
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseMap_ST;
                half _Brightness;
                half _Reveal;
                float4 _Center;
                float _Radius;
                half4 _EdgeColor;
                float _Drift;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 flat = input.positionWS.xz - _Center.xz;
                float d = length(flat) / _Radius;
                half n = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.positionWS.xz * 0.06).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.positionWS.xz * 0.21 + 0.37).r;
                float front = _Reveal * 1.45 - (d + (n * 0.7 + n2 * 0.3) * 0.42);
                clip(front);

                float3 dir = normalize(input.positionWS - _WorldSpaceCameraPos);
                float2 uv;
                uv.x = frac(atan2(dir.x, dir.z) * (0.5 / PI) + 0.5 + _Time.y * _Drift);
                uv.y = saturate(asin(saturate(dir.y)) * (2.0 / PI));
                // A fixed level of detail: no seam where the longitude wraps round.
                half3 sky = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb * _Brightness;

                half edge = saturate(1.0 - front * 7.0);
                sky = lerp(sky, _EdgeColor.rgb * 2.2, edge * edge);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
