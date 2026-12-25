// SnakeRoom/IceReveal (stage 17): the ice picture spreads as a ROUND wave from the spot that was hit (_Center, world), with a soft, uneven, frosty edge
// (white frost at the front of the wave). Unlit and cheap: one transparent quad. Free, URP core library only.
Shader "SnakeRoom/IceReveal"
{
    Properties
    {
        _BaseMap ("Ice picture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Center ("Centre of the wave (world xyz)", Vector) = (0, 0, 0, 0)
        _Radius ("Radius of the wave (m)", Float) = 0
        _Soft ("Softness of the edge (m)", Float) = 0.5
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
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float4 _Center;
                float _Radius;
                float _Soft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half noise = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * 0.37 + 0.21).g;     // the picture itself makes the edge uneven
                float d = distance(i.positionWS.xz, _Center.xz);
                float t = (_Radius - d + (noise - 0.5) * _Soft * 1.6) / max(_Soft, 0.01);
                half a = saturate(t);
                half front = 1.0 - abs(a * 2.0 - 1.0);                                              // 1 in the middle of the soft edge
                half3 col = lerp(tex * _BaseColor.rgb, half3(0.92, 0.98, 1.0), front * 0.65);       // white frost at the front of the wave
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
