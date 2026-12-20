// A summoning circle of room 3's hall: a great disc of light under the vault (HallChandelier.cs drives it).
// _MainTex is the grayscale drawing (T_SummonCircle_*, glow baked in). Its rings turn on their own: the outer rune
// band one way, the inner band the other, the star and the beast in the middle stay still (the rings are round, so
// cutting the drawing along them shows no seam). _Draw (0..1) draws the circle in as a sweep round the centre,
// _Glow is its brightness (with the pulse) and _Fade lets the night sky swallow it.
Shader "EscapeRoom/SummonCircle"
{
    Properties
    {
        _MainTex ("Circle (grayscale)", 2D) = "black" {}
        _Color ("Colour", Color) = (0.62, 0.2, 1, 1)
        _Strength ("Strength", Float) = 1.6
        _Glow ("Glow (0..)", Float) = 0
        _Draw ("Drawn in (0..1)", Range(0, 1)) = 0
        _Fade ("Visible (0..1, the sky hides it)", Range(0, 1)) = 1
        _Phase ("Ring turn (rad, set by script)", Float) = 0
        _Dormant ("Faint glow while dark", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Circle"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Strength, _Glow, _Draw, _Fade, _Dormant;
                float _Phase;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            float2 Turn(float2 p, float a)
            {
                float s = sin(a), c = cos(a);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv - 0.5;
                float r = length(p) * 2.0;
                float t = _Phase;
                float a = r > 0.82 ? t : (r > 0.49 ? -0.35 * t : (r > 0.43 ? -1.6 * t : 0.0));
                float2 q = Turn(p, a) + 0.5;
                // nothing past the rim: the turned drawing must not drag its clamped edge across the quad's corners
                half v = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, q).r * saturate((1.0 - r) / 0.04);

                // drawn in as a sweep round the centre, the beast last
                float ang = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float sweep = saturate((_Draw * 1.25 - ang * (1.0 - 0.25 * saturate(1.0 - r))) / 0.18);
                float heart = saturate((_Draw - 0.55) / 0.45);
                float drawn = r > 0.43 ? sweep : heart;

                half k = _Dormant + _Glow * drawn;
                half hot = max(0.0, v - 0.72) * 2.6;
                half3 col = (_Color.rgb * v * 1.25 + hot * lerp(_Color.rgb, 1.0, 0.6)) * _Strength * k * _Fade;
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
}
