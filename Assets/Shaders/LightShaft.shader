// A shaft of light through dusty air (light through cracks): additive, on a cone or tube mesh whose uv.y runs from
// the source (0) to the far end (1). Soft at its edges (where the surface turns away from the eye), fading along its
// length and near the camera, with slow drifting dust. Ignores the fog, writes no depth.
// Single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/LightShaft"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.7, 0.4, 1)
        _Intensity ("Intensity", Float) = 0.35
        _EdgePower ("Edge softness", Float) = 2.5
        _Length ("Fade along (power)", Float) = 1.6
        _NearFade ("Near camera fade (m)", Float) = 1.5
        _Dust ("Dust drift", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "LightShaft"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _EdgePower;
                float _Length;
                float _NearFade;
                float _Dust;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half4 color : COLOR;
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
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 toEye = GetWorldSpaceViewDir(input.positionWS);
                float dist = length(toEye);
                half facing = abs(dot(normalize(input.normalWS), toEye / max(dist, 1e-4)));
                half edge = pow(facing, _EdgePower);
                float v = input.uv.y;
                half along = pow(saturate(1.0 - v), _Length) * smoothstep(0.0, 0.06, v);
                half nearFade = saturate((dist - 0.3) / max(_NearFade, 0.01));
                // slow dust drifting through the beam: two layers of soft bands
                float t = _Time.y;
                half dust = 0.5 + 0.25 * sin(v * 23.0 - t * 0.35 + input.uv.x * 6.2832 * 2.0)
                                + 0.25 * sin(v * 41.0 + t * 0.21 + input.uv.x * 6.2832 * 3.0 + 1.7);
                half k = edge * along * nearFade * lerp(1.0, dust, _Dust) * _Intensity * input.color.a;
                return half4(_Color.rgb * input.color.rgb * k, 0);
            }
            ENDHLSL
        }
    }
}
