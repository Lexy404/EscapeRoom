// Dry wood (roots) that burns away: lit like the dungeon's other things (main light + ambient, the wand, the room), and
// eaten by a fire that spreads as a sphere from the point where it was lit (Burnable.cs moves it). Ahead of the front the
// wood blackens, behind it glows in cracks, then it crumbles to nothing.
// SRP-Batcher compatible and single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/BurningWood"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Ember ("Embers", Color) = (2.2, 0.55, 0.08, 1)
        _Last ("Crumbles this far behind the front (m)", Float) = 0.6
        _Fire ("Fire: where it was lit (object space), radius (m)", Vector) = (0, 0, 0, -1)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _Ember;
            float _Last;
            float4 _Fire;
        CBUFFER_END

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

        // How far (m) the fire has passed this point: below 0 = not here yet. The front is ragged.
        float Burnt(float3 positionOS, out float grain)
        {
            grain = 0.5;
            if (_Fire.w < 0.0)
                return -1.0;
            grain = Noise(positionOS * 34.0);
            return _Fire.w - distance(positionOS, _Fire.xyz) + (Noise(positionOS * 5.0) - 0.5) * 0.35 + (grain - 0.5) * 0.12;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WandLight.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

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
                float grain;
                float burnt = Burnt(input.positionOS, grain);
                clip(_Last - burnt);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                albedo *= lerp(1.0, 0.07, (half)smoothstep(-0.3, 0.02, burnt));
                half3 normalWS = normalize(input.normalWS);
                half falloff, beam;
                half3 color = albedo * (input.lighting + WandLight(input.positionWS, normalWS, falloff, beam));
                color = MixFog(color, input.fogFactor);
                // Bright at the front and where it is about to crumble, veins of embers in between.
                half hot = smoothstep(-0.05, 0.02, burnt) * (1.0 - smoothstep(0.02, 0.16, burnt));
                half edge = smoothstep(_Last - 0.07, _Last, burnt);
                half veins = step(0.0, burnt) * smoothstep(0.5, 0.8, grain) * (0.35 + 0.25 * sin(_Time.y * 5.0 + grain * 20.0));
                color += _Ember.rgb * max(max(hot * (0.4 + grain), edge), veins);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float grain;
                clip(_Last - Burnt(input.positionOS, grain));
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
