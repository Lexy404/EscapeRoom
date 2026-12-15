// The slime in the cauldron: a glowing green, slowly turning brew. _FlowMap (grey swirls, e.g. the displacement map of
// a "magic energy" texture) is sampled twice, warped by itself, so the veins crawl and never repeat visibly. Bubbles
// swell up, catch the wand's light and burst. Put it on a flat disc; _Radius is its radius in object space.
Shader "EscapeRoom/CauldronBrew"
{
    Properties
    {
        _FlowMap ("Swirls (grey)", 2D) = "grey" {}
        _Deep ("Colour between the veins", Color) = (0.01, 0.07, 0.015, 1)
        _Slime ("Slime colour", Color) = (0.09, 0.42, 0.04, 1)
        _Hot ("Bright veins", Color) = (0.55, 1, 0.16, 1)
        _Glow ("Glow", Range(0, 3)) = 1
        _Speed ("Flow speed", Range(0, 3)) = 1
        _Radius ("Disc radius (m)", Float) = 0.245
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WandLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep;
                half4 _Slime;
                half4 _Hot;
                half _Glow;
                float _Speed;
                float _Radius;
            CBUFFER_END
            TEXTURE2D(_FlowMap);
            SAMPLER(sampler_FlowMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0; // on the disc, 1 = its edge
                float3 positionWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.p = input.positionOS.xz / _Radius;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float2 Hash2(float n)
            {
                return frac(sin(float2(n * 12.9898, n * 78.233)) * 43758.5453);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float time = _Time.y * _Speed;
                float2 p = input.p;

                // Bubbles: each lives at a random spot, swells, bursts into a ring, then starts elsewhere.
                float2 tilt = 0;
                half film = 0, ring = 0;
                for (int i = 0; i < 7; i++)
                {
                    float life = time * (0.22 + 0.05 * i) + i * 0.37;
                    float phase = frac(life);
                    float2 h = Hash2(fmod(floor(life), 97.0) + i * 13.7 + 1.0);
                    float angle = h.x * 6.2832;
                    float2 c = float2(cos(angle), sin(angle)) * sqrt(h.y) * 0.78;
                    float size = 0.08 + 0.1 * frac(h.x * 7.3);
                    float2 d = p - c;
                    float dist = length(d);
                    if (phase < 0.82)
                    {
                        float r = size * smoothstep(0.0, 0.75, phase);
                        float k = dist / max(r, 0.001);
                        if (k < 1.0)
                        {
                            tilt += d / max(r, 0.001) * 1.1;
                            film = max(film, k * k * k);
                        }
                    }
                    else
                    {
                        float k = (phase - 0.82) / 0.18;
                        ring += (1.0 - k) * smoothstep(0.035, 0.0, abs(dist - size * (1.0 + k * 1.2)));
                    }
                }

                // The whole pot turns slowly; the swirls crawl over each other and bend around the bubbles.
                float s, co;
                sincos(time * 0.1, s, co);
                float2 uv = float2(p.x * co - p.y * s, p.x * s + p.y * co) * 0.3 - tilt * 0.03;
                half warp = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, uv * 0.7 + time * 0.011).r;
                half a = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, uv + warp * 0.16 + time * float2(0.013, -0.009)).r;
                half b = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, uv * 1.7 - warp * 0.12 - time * float2(0.008, 0.015)).r;
                half vein = saturate(a * 0.75 + b * 0.55 - 0.12);

                half3 color = lerp(_Deep.rgb, _Slime.rgb, smoothstep(0.25, 0.95, vein));
                color += _Hot.rgb * (pow(vein, 5.0) * 0.9 + film * 0.35 + ring * 0.5);
                // Thick scum along the wall.
                half rim = smoothstep(0.8, 1.0, length(p) + (a - 0.5) * 0.12);
                color = lerp(color, _Slime.rgb * 0.45, rim * 0.8);
                color *= _Glow * (0.9 + 0.1 * sin(_Time.y * 1.7));

                // Wet: the wand glints on the swirls and the bubbles.
                float2 slope = tilt + (float2(a, b) - 0.5) * 0.35;
                float3 n = normalize(float3(slope.x, 1.0, slope.y));
                half falloff, beam;
                half3 wand = WandLight(input.positionWS, (half3)n, falloff, beam);
                color += wand * _Slime.rgb * 0.5;
                float3 l = normalize(_WandLight.xyz - input.positionWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                color += wand * pow(saturate(dot(n, normalize(l + v))), 60.0) * 0.8;
                return half4(MixFog(color, input.fogFactor), 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep;
                half4 _Slime;
                half4 _Hot;
                half _Glow;
                float _Speed;
                float _Radius;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }
            half frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
