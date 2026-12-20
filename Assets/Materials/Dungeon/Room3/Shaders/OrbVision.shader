// The vision inside a prophecy orb (VisionOrb.cs): a picture (or the live mirror's render) on a quad that always faces
// the eye, in the middle of the glass. A soft round mask; while _Reveal rises the mist inside clears from the middle
// and the picture stops swirling. Additive: the dark of the picture is just the dark of the glass.
Shader "EscapeRoom/OrbVision"
{
    Properties
    {
        _MainTex ("Vision", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Reveal ("Revealed (0..1)", Range(0, 1)) = 0
        _Mist ("Mist colour", Color) = (0.3, 0.4, 0.6, 1)
        _Mirror ("Flip horizontally (mirror)", Float) = 0
        _Zoom ("Zoom out (picture fills 1/zoom of the orb)", Float) = 2
        _Hole ("Mirror: clear window round the middle, picture uv radius (0 = off)", Float) = 0
        _Body ("Mirror: the player's body, picture uv (x of axis, top y, bottom y, half width)", Vector) = (0.5, 2, 2, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color, _Mist;
                half _Reveal, _Mirror, _Zoom;
                float4 _Body;
                half _Hole;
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
            half Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float a = frac(sin(dot(i, float2(127.1, 311.7))) * 43758.5453);
                float b = frac(sin(dot(i + float2(1, 0), float2(127.1, 311.7))) * 43758.5453);
                float c = frac(sin(dot(i + float2(0, 1), float2(127.1, 311.7))) * 43758.5453);
                float d = frac(sin(dot(i + float2(1, 1), float2(127.1, 311.7))) * 43758.5453);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv - 0.5;
                float r = length(p) * 2.0;
                float t = _Time.y;
                // swirl that unwinds as it is revealed
                float swirl = (1.0 - _Reveal) * 2.5 * (1.0 - r);
                float s = sin(swirl + t * 0.3 * (1.0 - _Reveal)), c = cos(swirl + t * 0.3 * (1.0 - _Reveal));
                float2 pr = float2(c * p.x - s * p.y, s * p.x + c * p.y);
                // Seen through a ball of glass: the picture sits small in the middle (zoomed out), swelling a little at
                // its heart and squeezed towards the rim, as a lens would.
                float2 q = pr * _Zoom * (0.8 + 0.55 * r * r) + 0.5;
                if (_Mirror > 0.5) q.x = 1.0 - q.x;
                half3 pic = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(q)).rgb * _Color.rgb;
                // Drifting mist: two layers turning against each other.
                half mist = Noise(p * 6.0 + t * 0.4) * 0.6 + Noise(p * 13.0 - t * 0.7) * 0.4;
                float wa = t * 0.12;
                float2 pw = float2(p.x * cos(wa) - p.y * sin(wa), p.x * sin(wa) + p.y * cos(wa));
                half wisp = Noise(pw * 5.0 + r * 3.0 - t * 0.2) * 0.65 + Noise(pw * 11.0 + t * 0.3) * 0.35;
                // The picture melts into the mist well before the edge of the glass: a ragged, slowly moving rim.
                half edge = 1.0 - smoothstep(0.42, 0.7, r + (wisp - 0.5) * 0.22);
                half inside = step(abs(q.x - 0.5), 0.5) * step(abs(q.y - 0.5), 0.5);
                // Mirror: whatever is where the player's body would be is drowned in mist (only his hands show dimly).
                half body = 0.0;
                if (_Body.w > 0.0)
                {
                    half across = 1.0 - smoothstep(_Body.w * 0.75, _Body.w * 1.35, abs(q.x - _Body.x) + (mist - 0.5) * 0.08);
                    half along = smoothstep(_Body.y + 0.06, _Body.y - 0.04, q.y + (wisp - 0.5) * 0.06) * smoothstep(_Body.z - 0.08, _Body.z + 0.04, q.y);
                    body = across * along * 0.97;
                }
                // Mirror: only the wand hand in the middle shows; mist all round it.
                if (_Hole > 0.0)
                    body = max(body, smoothstep(_Hole * 0.55, _Hole * 1.1, length(q - 0.5) + (wisp - 0.5) * 0.12) * 0.97);
                half clear = saturate((_Reveal * 1.4 - r) / 0.35);
                half seen = clear * edge * inside * (1.0 - body);
                half mask = saturate((1.0 - r) / 0.18);
                half fog = saturate((1.0 - edge) * 0.9 + body) * (0.15 + 1.1 * mist * wisp) * saturate(_Reveal * 3.0);
                half3 col = pic * seen + _Mist.rgb * (mist * (1.0 - clear) * 0.35 * saturate(_Reveal * 3.0) + fog * 0.3 + body * (0.4 + 0.8 * mist * wisp) * saturate(_Reveal * 3.0));
                return half4(col * mask, 0);
            }
            ENDHLSL
        }
    }
}
