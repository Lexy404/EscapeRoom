// The great chandeliers of room 3's hall: a tarnished bronze frame hung with smoky crystal drops. Vertex colour R marks
// a crystal (1) or the frame (0; the leaf ornaments of the arms 0.6), G a random phase per drop.
// _Glow (0..1, set per chandelier by HallChandelier.cs) lights the crystals with a cold sea-green fire: it spreads from
// the middle outwards as it rises, and every drop then breathes on its own. Lit like the rest of the room (the wand,
// the room's own pool lights) and fogged; the fire itself shines through the fog.
Shader "EscapeRoom/HallChandelier"
{
    Properties
    {
        _Frame ("Frame colour (tarnished bronze)", Color) = (0.2, 0.15, 0.09, 1)
        _Crystal ("Crystal colour (unlit, smoky)", Color) = (0.07, 0.1, 0.1, 1)
        _GlowColor ("Fire colour", Color) = (0.2, 0.95, 0.85, 1)
        _Glow ("Lit (0..1)", Range(0, 1)) = 0
        _GlowStrength ("Fire strength", Float) = 1.6
        _Radius ("Radius of the crystal rings (object space, m)", Float) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Frame;
            half4 _Crystal;
            half4 _GlowColor;
            half _Glow;
            half _GlowStrength;
            float _Radius;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/WandLight.hlsl"
            #include "Room3Lights.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 data : TEXCOORD2; // x = crystal, y = phase, z = how far out (0 middle .. 1 rim), w = fog
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.data = half4(input.color.r, input.color.g, saturate(length(input.positionOS.xz) / _Radius), ComputeFogFactor(pos.positionCS.z));
                return output;
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 n = normalize(input.normalWS) * (facing > 0 ? 1.0 : -1.0);
                half crystal = input.data.x;
                half3 albedo = lerp(_Frame.rgb, _Crystal.rgb, saturate(crystal));
                half falloff, beam;
                half3 light = SampleSH(n) + WandLight(input.positionWS, n, falloff, beam) + Room3Lights(input.positionWS, n);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 color = albedo * light + Room3LightsGloss(input.positionWS, n, v, 24) * lerp(0.35, 0.9, crystal);

                // The fire: from the middle out as _Glow rises, then each drop breathes on its own.
                half reach = saturate((_Glow * 1.35 - input.data.z) * 3.0);
                // Every drop its own: some burn bright, most only smoulder, and each breathes at its own pace.
                half bright = 0.18 + 0.82 * pow(frac(input.data.y * 7.31), 2.2);
                half breath = 0.6 + 0.4 * sin(_Time.y * (1.3 + input.data.y * 2.1) + input.data.y * 40.0);
                half fresnel = 1.0 - abs(dot(n, v));
                half fire = reach * (crystal * breath * bright * (0.2 + 1.1 * fresnel * fresnel) + (1.0 - saturate(crystal)) * 0.04);
                color = MixFog(color, input.data.w);
                color += _GlowColor.rgb * (fire * _GlowStrength * _Glow);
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
            Cull Off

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
