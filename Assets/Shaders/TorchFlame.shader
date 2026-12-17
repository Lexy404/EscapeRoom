// The flames of a room's torches, all in one mesh: each is a quad whose four vertices lie at the foot of the flame and
// are spread here, around the upright axis, towards the viewer (uv = corner, normal.x = which flame, so no two dance
// alike; normal.y = its size, 0 = full: Burnable.cs lets them grow and die). The fire itself is noise that runs upwards; additive, with a soft halo. SRP-Batcher compatible and
// single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/TorchFlame"
{
    Properties
    {
        _Outer ("Colour at the edge", Color) = (1, 0.22, 0.03, 1)
        _Inner ("Colour inside", Color) = (1, 0.72, 0.28, 1)
        _Halo ("Halo", Color) = (0.2, 0.085, 0.025, 1)
        _Size ("Width, height (m)", Vector) = (0.62, 0.8, 0, 0)
        _Speed ("Speed", Float) = 1.7
        _Trim ("Part of the width drawn (below 1 only without a halo)", Range(0.5, 1)) = 1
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Outer;
                half4 _Inner;
                half4 _Halo;
                float4 _Size;
                float _Speed;
                float _Trim;
            CBUFFER_END

            #define FOOT 0.24 // the foot of the flame, up the quad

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
                float4 uv : TEXCOORD0; // z = which flame, w = how tall it is right now
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x * 43.7);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = p - i;
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 foot = TransformObjectToWorld(input.positionOS.xyz);
                // The same quad for both eyes: turned to the point between them.
                #if defined(USING_STEREO_MATRICES)
                    float3 eye = (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]) * 0.5;
                #else
                    float3 eye = _WorldSpaceCameraPos;
                #endif
                float2 to = eye.xz - foot.xz;
                to *= rsqrt(max(dot(to, to), 1e-4));
                float3 right = float3(-to.y, 0, to.x);
                float2 size = _Size.xy * (input.normalOS.y > 0.0 ? input.normalOS.y : 1.0);
                float across = (input.uv.x - 0.5) * _Trim;
                float3 at = foot + right * (across * size.x) + float3(0, (input.uv.y - FOOT) * size.y, 0);
                output.positionCS = TransformWorldToHClip(at);
                float seed = input.normalOS.x * 17.0;
                output.uv = float4(across + 0.5, input.uv.y, seed, 0.72 + 0.28 * Noise(float2(seed, fmod(_Time.y, 600.0) * _Speed * 1.3))); // it leaps and sinks
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float seed = input.uv.z, t = fmod(_Time.y, 600.0) * _Speed;
                float2 p = float2((input.uv.x - 0.5) * 2.0, (input.uv.y - FOOT) / (0.95 - FOOT)); // y: 0 foot .. 1 tip
                float h = saturate(p.y);
                float slow = Noise(float2(p.x * 1.4 + seed, p.y * 1.9 - t * 1.5 + seed * 3.0));
                float fast = Noise(float2(p.x * 5.0 + seed, p.y * 4.5 - t * 3.4));
                float x = p.x + (slow - 0.5) * 0.75 * h + (fast - 0.5) * 0.16 * h;
                float tall = p.y / input.uv.w;
                float width = 0.36 * sqrt(saturate(tall * 3.0 + 0.4)) * pow(saturate(1.0 - tall), 0.75);
                half fire = saturate((1.0 - abs(x) / max(width, 1e-3)) * 1.5 + (fast - 0.55) * 1.3 * h);
                fire *= smoothstep(-0.12, 0.02, p.y);
                half3 color = lerp(_Outer.rgb * fire, _Inner.rgb * 1.25, fire * fire * saturate(1.25 - tall * 0.75));
                float2 q = (input.uv.xy - float2(0.5, 0.45)) * 2.0;
                half halo = saturate(1.0 - dot(q, q));
                return half4(color * smoothstep(0.0, 0.15, fire) + _Halo.rgb * (halo * halo), 1);
            }
            ENDHLSL
        }
    }
}
