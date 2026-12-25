// A small health bar in the world (over a spider): one quad, _Fill (0..1, per object) of it in the fill colour,
// the rest dark, a thin dark frame, slightly rounded ends. Unlit, alpha blended, hidden behind walls.
// _Flash (0..1) whitens the fill for a moment after a hit. Single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/WorldBar"
{
    Properties
    {
        _FillColor ("Fill", Color) = (0.55, 1, 0.1, 1)
        _LowColor ("Fill when low", Color) = (1, 0.25, 0.05, 1)
        _BackColor ("Back", Color) = (0.03, 0.04, 0.02, 0.75)
        _Fill ("Fill", Range(0, 1)) = 1
        _Flash ("Flash", Range(0, 1)) = 0
        _Aspect ("Width / height", Float) = 6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "WorldBar"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FillColor;
                half4 _LowColor;
                half4 _BackColor;
                float _Fill;
                float _Flash;
                float _Aspect;
            CBUFFER_END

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uv;
                // rounded ends: distance to the bar's centre line, in units of its height
                float2 p = float2((uv.x - 0.5) * _Aspect, uv.y - 0.5);
                float2 q = float2(max(abs(p.x) - (_Aspect * 0.5 - 0.5), 0.0), p.y);
                float d = length(q);
                clip(0.5 - d);
                float frame = 0.5 - 0.17;
                half4 c = _BackColor;
                // inside the frame, up to the fill
                float inner = (uv.x - 0.5) * (_Aspect / (_Aspect - 0.34)) + 0.5;
                if (d < frame && inner <= _Fill)
                {
                    half3 fill = lerp(_LowColor.rgb, _FillColor.rgb, saturate(_Fill * 1.6 - 0.2));
                    fill *= 0.8 + 0.4 * (1.0 - abs(uv.y - 0.6) * 2.0); // a little shine along the top
                    fill = lerp(fill, half3(1, 1, 1), _Flash);
                    c = half4(fill, 0.95);
                }
                return c;
            }
            ENDHLSL
        }
    }
}
