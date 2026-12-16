// The player's hands: plain skin lit like ForestLit (main light + ambient SH, the wand's light, the room's candles, fog,
// a little self light), with a painted map of its creases, wrinkles and pinker places.
// The map is laid on by the skin's place on the open hand (PlayerHands, ThumbShape), so it has no seams and bends with the
// fingers: one picture for the palm side, one for the back, blended where the skin turns from one to the other, and the
// same again for the thumb, which faces another way. All four are in one texture:
// RG = the relief's slopes (0.5 = flat), B = colour (0 = pale, 0.4 = the base colour, 1 = pink), A = darkness of creases.
// SRP-Batcher compatible and single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/Skin"
{
    Properties
    {
        [NoScaleOffset] _SkinMap ("Skin map (RG = slopes, B = pinkness, A = creases; linear)", 2D) = "gray" {}
        _BaseColor ("Colour", Color) = (0.86, 0.66, 0.55, 1)
        _PaleColor ("Pale places", Color) = (0.87, 0.71, 0.59, 1)
        _PinkColor ("Pink places", Color) = (0.87, 0.55, 0.48, 1)
        _CreaseColor ("Creases (multiplies)", Color) = (0.66, 0.42, 0.36, 1)
        _Relief ("Relief strength", Range(0, 3)) = 1
        _SelfLight ("Self light (a little fill in the dark)", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _PaleColor;
            half4 _PinkColor;
            half4 _CreaseColor;
            half4 _SelfLight;
            half _Relief;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WandLight.hlsl"

            TEXTURE2D(_SkinMap);
            SAMPLER(sampler_SkinMap);

            // Where the pictures are in the map (made by the same numbers): texture units per metre, then where the middle
            // of the hand (x 0, z 0) or of the thumb (its tip joint) is.
            static const float2 kHandScale = float2(7000.0 / 2048.0, 7000.0 / 2048.0);
            static const float2 kPalm = float2(442.0 / 2048.0, 1324.0 / 2048.0);
            static const float2 kBack = float2(1418.0 / 2048.0, 1324.0 / 2048.0);
            static const float2 kThumbScale = float2(8500.0 / 2048.0, 8500.0 / 2048.0);
            static const float2 kThumbPad = float2(150.0 / 2048.0, 299.0 / 2048.0);
            static const float2 kThumbBack = float2(450.0 / 2048.0, 299.0 / 2048.0);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 onHand : TEXCOORD0;  // across, along (m), facing up (-1..1)
                float4 onThumb : TEXCOORD1; // across, along (m), facing up (-1..1), weight
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 onHand : TEXCOORD0;
                float4 onThumb : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                half fogFactor : TEXCOORD4;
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
                output.onHand = input.onHand.xyz;
                output.onThumb = input.onThumb;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 SkinMap(float2 place, float facing, float2 scale, float2 down, float2 up)
            {
                half4 a = SAMPLE_TEXTURE2D(_SkinMap, sampler_SkinMap, place * scale + down);
                half4 b = SAMPLE_TEXTURE2D(_SkinMap, sampler_SkinMap, place * scale + up);
                half4 map = lerp(a, b, (half)smoothstep(-0.35, 0.35, facing));
                // On the sides the pictures are stretched, and so would be the relief: it fades there.
                map.rg = (map.rg * 2.0 - 1.0) * (half)smoothstep(0.1, 0.75, abs(facing));
                return map;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 hand = SkinMap(input.onHand.xy, input.onHand.z, kHandScale, kPalm, kBack);
                half4 thumb = SkinMap(input.onThumb.xy, input.onThumb.z, kThumbScale, kThumbPad, kThumbBack);
                half w = (half)saturate(input.onThumb.w);

                // The relief: how the skin's height changes across the screen turns the normal (Mikkelsen, "Bump Mapping
                // Unparametrized Surfaces on the GPU"), so the bent and mirrored hands need no tangents.
                float3 n = normalize(input.normalWS);
                float3 px = ddx(input.positionWS), py = ddy(input.positionWS);
                float hx = lerp(dot(hand.rg, ddx(input.onHand.xy)), dot(thumb.rg, ddx(input.onThumb.xy)), w);
                float hy = lerp(dot(hand.rg, ddy(input.onHand.xy)), dot(thumb.rg, ddy(input.onThumb.xy)), w);
                float3 rx = cross(py, n), ry = cross(n, px);
                float det = dot(px, rx);
                float3 gradient = (hx * rx + hy * ry) * (_Relief / (abs(det) > 1e-14 ? det : 1e-14));
                gradient *= min(1.0, 0.8 * rsqrt(max(dot(gradient, gradient), 1e-8)));
                half3 normal = (half3)normalize(n - gradient);

                half pink = lerp(hand.b, thumb.b, w), crease = lerp(hand.a, thumb.a, w);
                half3 albedo = pink < 0.4 ? lerp(_PaleColor.rgb, _BaseColor.rgb, pink / 0.4)
                                          : lerp(_BaseColor.rgb, _PinkColor.rgb, (pink - 0.4) / 0.6);
                albedo *= lerp(half3(1, 1, 1), _CreaseColor.rgb, crease);

                Light moon = GetMainLight();
                half falloff, beam;
                half3 light = moon.color * saturate(dot(normal, moon.direction)) + SampleSH(normal)
                              + WandLight(input.positionWS, normal, falloff, beam) + _SelfLight.rgb;
                half3 color = albedo * light;
                color = lerp(MixFog(color, input.fogFactor), color, saturate(beam * 2.0) * 0.6);
                color += _WandLightColor.rgb * (falloff * 0.12 * (1.0 - ComputeFogIntensity(input.fogFactor)));
                return half4(color, 1);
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
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
