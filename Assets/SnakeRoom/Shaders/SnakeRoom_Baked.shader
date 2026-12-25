// SnakeRoom/Baked (stage 16): a very cheap surface shader for the lobby and the corridor. The light is BAKED into the textures and into one fixed
// light direction, so nothing depends on where the player looks or on how many fire lights are near (no flicker, no brightness jumps),
// and it costs almost nothing on the headset. Free, no packages needed (URP core library only).
Shader "SnakeRoom/Baked"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _Color ("Unused (other scripts read it)", Color) = (1, 1, 1, 1)
        _Ambient ("Ambient (0..1)", Range(0, 1.5)) = 0.62
        _Diffuse ("Fixed light strength (0..1.5)", Range(0, 1.5)) = 0.4
        _LightDir ("Fixed light direction (world)", Vector) = (0.35, 0.8, 0.45, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Ambient;
                half _Diffuse;
                float4 _LightDir;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float3 n = normalize(i.normalWS);
                half nl = saturate(dot(n, normalize(_LightDir.xyz)));
                half3 c = t.rgb * _BaseColor.rgb * (_Ambient + _Diffuse * nl);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
