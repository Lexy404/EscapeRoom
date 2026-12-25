// SnakeRoom/Flame (stage 6c): a soft additive flame / ember for particle systems, drawn by maths (no picture file at all, so there is
// nothing that can fail to import). Each particle is a teardrop-shaped lick of fire (wide and bright at the bottom, thin and soft at the
// tip), or, with _Round = 1, a round soft dot (embers, sparks, glow). Colour comes from the particle's colour-over-lifetime.
// Additive, no depth write, ignores fog (like the team's EscapeRoom/Glow), single-pass-instanced stereo safe (Quest).
Shader "SnakeRoom/Flame"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Brightness", Range(0, 6)) = 1.5
        _Soft ("Softness (higher = softer edge)", Range(0.3, 4)) = 1.2
        _Round ("0 = flame lick, 1 = round dot", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Flame"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _Soft;
                half _Round;
                float _ZTest;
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
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uv;

                // flame lick: widest near the bottom, a soft tip, soft at the very bottom
                float t = uv.y;
                float halfWidth = 0.5 * pow(saturate(1.0 - t), 0.7);
                float x = abs(uv.x - 0.5) / max(halfWidth, 0.0001);
                float body = saturate(1.0 - x * x);
                float vertical = smoothstep(0.0, 0.14, t) * (1.0 - smoothstep(0.5, 1.0, t));
                float lick = pow(body, _Soft) * vertical;

                // round dot
                float2 q = (uv - 0.5) * 2.0;
                float dotShape = pow(saturate(1.0 - dot(q, q)), _Soft);

                float a = lerp(lick, dotShape, _Round);
                half4 c = input.color * _Color;
                return half4(c.rgb * (a * c.a * _Intensity), 0);
            }
            ENDHLSL
        }
    }
}
