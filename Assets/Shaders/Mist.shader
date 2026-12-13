// Soft, drifting mist: alpha-blended, two scrolling noise layers, fades out near the camera and into the scene fog.
// Used for low-lying ground mist (world-space UVs on a horizontal disc) and for floating mist puffs (billboards).
// Single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/Mist"
{
    Properties
    {
        _BaseMap ("Shape (alpha)", 2D) = "white" {}
        _DetailMap ("Detail noise (alpha)", 2D) = "white" {}
        _BaseColor ("Color", Color) = (0.6, 0.65, 0.75, 0.3)
        _ScrollA ("Shape scroll (xy, units/s)", Vector) = (0, 0, 0, 0)
        _ScrollB ("Detail scroll (xy, units/s)", Vector) = (0.02, 0.01, 0, 0)
        _DetailScale ("Detail scale", Float) = 1.7
        _DetailStrength ("Detail strength", Range(0, 1)) = 0.6
        _WorldUV ("World-space UV (0/1)", Float) = 0
        _WorldScale ("World UV scale", Float) = 0.05
        _NearFadeStart ("Near fade start", Float) = 1
        _NearFadeRange ("Near fade range", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Mist"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WandLight.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _DetailMap_ST;
                half4 _BaseColor;
                float4 _ScrollA;
                float4 _ScrollB;
                float _DetailScale;
                half _DetailStrength;
                float _WorldUV;
                float _WorldScale;
                float _NearFadeStart;
                float _NearFadeRange;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 color : COLOR;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = _WorldUV > 0.5 ? positionWS.xz * _WorldScale : input.uv;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float t = _Time.y;
                half shape = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + _ScrollA.xy * t).a;
                half detail = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, input.uv * _DetailScale + _ScrollB.xy * t).a;
                float dist = distance(input.positionWS, GetCameraPositionWS());
                half nearFade = saturate((dist - _NearFadeStart) / max(_NearFadeRange, 0.001));
                half alpha = shape * lerp(1.0h, detail, _DetailStrength) * _BaseColor.a * input.color.a * nearFade;
                // Lit like the forest: ambient and the moon (soft, from all around), plus the wand's light nearby,
                // so the mist is barely there in the dark and glows around a lit wand.
                half3 light = SampleSH(half3(0, 1, 0)) + GetMainLight().color * 0.6 + WandLightVolume(input.positionWS) * 0.45;
                half3 rgb = MixFog(_BaseColor.rgb * input.color.rgb * light, input.fogFactor);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
