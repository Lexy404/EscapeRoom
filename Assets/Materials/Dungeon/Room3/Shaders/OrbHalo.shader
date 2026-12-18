// Soft halos round the prophecy orbs of room 3's hall, all of them in one mesh (HallOrbGlow builds it): every halo is
// a quad whose four corners sit at the orb's centre; the vertex shader opens it towards the eye, so it always faces
// the viewer and costs one draw call. Vertex colour: R = size, G = when it lights up (0..1 along the wave), B = a
// phase for its flicker. _Wake runs 0 -> 1.2 as the wave passes. Additive, occluded, no depth written, no fog.
// Single-pass-instanced stereo safe (Quest): the quad opens in each eye's own view space.
Shader "EscapeRoom/OrbHalo"
{
    Properties
    {
        _MainTex ("Glow", 2D) = "white" {}
        _Color ("Color", Color) = (0.25, 0.6, 0.75, 1)
        _Size ("Halo size (m)", Float) = 0.3
        _Wake ("Wake (0 = dark, 1.2 = all lit)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Halo"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _Size;
                float _Wake;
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
                float3 centre = TransformWorldToView(TransformObjectToWorld(input.positionOS.xyz));
                float2 corner = input.uv * 2.0 - 1.0;
                float wake = saturate((_Wake - input.color.g) * 2.5);
                float size = _Size * input.color.r * (0.6 + 0.4 * wake);
                centre.xy += corner * size;
                // A little towards the eye, so the orb's own glass does not cut the halo in half.
                centre.z += size * 0.5;
                output.positionCS = TransformWViewToHClip(centre);
                output.uv = input.uv;
                float t = _Time.y * (0.9 + input.color.b * 1.3) + input.color.b * 37.0;
                float flicker = 0.82 + 0.1 * sin(t) + 0.08 * sin(t * 2.7 + 1.3);
                output.color = _Color * (wake * flicker);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                return half4(t.rgb * t.a * input.color.rgb, 0);
            }
            ENDHLSL
        }
    }
}
