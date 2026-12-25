// Spider silk that burns away, the see-through sister of BurningWood: lit like the dungeon's webs (main light + ambient,
// the wand, the room's line light), eaten by a fire that spreads as a sphere from where it was lit (Burnable.cs moves
// _Fire). Ahead of the front the silk browns and curls, at the front a ragged ring of embers runs, behind it the silk
// is gone with glowing frayed ends.
// SRP-Batcher compatible and single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/BurningSilk"
{
    Properties
    {
        _BaseMap ("Albedo (alpha = silk)", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _SelfLight ("Self light", Color) = (0.05, 0.05, 0.048, 1)
        _Ember ("Embers", Color) = (2.6, 0.75, 0.12, 1)
        _Last ("Gone this far behind the front (m)", Float) = 0.3
        _Fire ("Fire: where it was lit (object space), radius (m)", Vector) = (0, 0, 0, -1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WandLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _SelfLight;
                half4 _Ember;
                float _Last;
                float4 _Fire;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 x)
            {
                float3 i = floor(x), f = x - i;
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + 1.0), f.x), f.y), f.z);
            }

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
                half3 lighting : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                half3 normalWS : TEXCOORD4;
                float3 positionOS : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = (half3)normalWS;
                output.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                Light mainLight = GetMainLight();
                output.lighting = mainLight.color * saturate(dot(normalWS, mainLight.direction)) + SampleSH(normalWS);
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                // how far (m) the fire has passed this point (below 0 = not yet); the front is ragged, finer than wood
                float burnt = -1.0, grain = 0.5;
                if (_Fire.w >= 0.0)
                {
                    grain = Noise(input.positionOS * 41.0);
                    burnt = _Fire.w - distance(input.positionOS, _Fire.xyz) + (Noise(input.positionOS * 4.0) - 0.5) * 0.5 + (grain - 0.5) * 0.14;
                }
                clip(_Last - burnt);
                // ahead of the front the silk browns and blackens
                half scorch = (half)smoothstep(-0.45, 0.0, burnt);
                albedo.rgb *= lerp(half3(1, 1, 1), half3(0.28, 0.17, 0.08), scorch);
                albedo.rgb *= lerp(1.0, 0.15, (half)smoothstep(-0.05, 0.08, burnt));
                half3 normalWS = normalize(input.normalWS);
                half falloff, beam;
                half3 color = albedo.rgb * (input.lighting + WandLight(input.positionWS, normalWS, falloff, beam)) + _SelfLight.rgb * (1.0 - scorch);
                color = MixFog(color, input.fogFactor);
                // the ring of embers at the front, glowing frayed ends just before it is gone
                half silk = saturate(albedo.a * 1.6);
                half ring = smoothstep(-0.08, 0.0, burnt) * (1.0 - smoothstep(0.0, 0.12, burnt));
                half fray = smoothstep(_Last - 0.1, _Last, burnt);
                half flicker = 0.75 + 0.25 * sin(_Time.y * 17.0 + grain * 30.0);
                half hot = max(ring * (0.55 + grain), fray * 0.8) * flicker;
                color += _Ember.rgb * hot * silk;
                // the silk thins out behind the front
                half alpha = albedo.a * (1.0 - 0.55 * (half)smoothstep(0.02, _Last, burnt));
                alpha = max(alpha, hot * silk * 0.9);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
