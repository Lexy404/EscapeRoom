// The glow drawn over a spider (a second material on its skinned mesh): an acid rim where its body and legs turn
// away from the eye, so it reads against the dark rock, and eyes glowing from a hot core to a dark red edge (an eye
// mask in the model's uv). Additive, no depth writes. _Glow (0..1, per spider) fades it as the spider burns.
// Single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/SpiderGlow"
{
    Properties
    {
        _EyeMask ("Eye mask (r)", 2D) = "black" {}
        _RimColor ("Rim colour", Color) = (0.45, 1, 0.08, 1)
        _RimPower ("Rim power", Float) = 2.6
        _RimStrength ("Rim strength", Float) = 0.55
        _EyeInner ("Eye core", Color) = (1, 0.85, 0.35, 1)
        _EyeOuter ("Eye edge", Color) = (0.85, 0.04, 0.02, 1)
        _EyeStrength ("Eye strength", Float) = 2.2
        _Glow ("Glow", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "SpiderGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_EyeMask);
            SAMPLER(sampler_EyeMask);

            CBUFFER_START(UnityPerMaterial)
                float4 _EyeMask_ST;
                half4 _RimColor;
                float _RimPower;
                float _RimStrength;
                half4 _EyeInner;
                half4 _EyeOuter;
                float _EyeStrength;
                float _Glow;
            CBUFFER_END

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
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _EyeMask);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half ndv = saturate(abs(dot(normalize(input.normalWS), v)));
                half rim = pow(1.0h - ndv, _RimPower) * _RimStrength;
                half eye = SAMPLE_TEXTURE2D(_EyeMask, sampler_EyeMask, input.uv).r;
                half pulse = 0.85h + 0.15h * sin(_Time.y * 2.3h + input.positionWS.x * 3.0h);
                half3 eyes = lerp(_EyeOuter.rgb, _EyeInner.rgb, eye * eye) * eye * _EyeStrength * pulse;
                half3 c = (_RimColor.rgb * rim + eyes) * _Glow;
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
