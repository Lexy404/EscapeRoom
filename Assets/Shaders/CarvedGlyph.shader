// A symbol inlaid in stone (the crystal plaques by the serpent door). One glyph out of a horizontal atlas
// (_GlyphIndex of _GlyphCount), drawn over the plaque with alpha. Lit like DungeonStone (wand light, ambient, fog),
// plus _Glow (set per object with a MaterialPropertyBlock) when its crystal is lit.
// Single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/CarvedGlyph"
{
    Properties
    {
        _BaseMap ("Glyph atlas (alpha = symbol)", 2D) = "white" {}
        _BaseColor ("Inlay colour", Color) = (0.75, 0.72, 0.6, 1)
        _GlyphIndex ("Glyph index", Float) = 0
        _GlyphCount ("Glyphs in the atlas", Float) = 4
        _Glow ("Glow", Color) = (0, 0, 0, 0)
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
            Offset -1, -1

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
                float _GlyphIndex;
                float _GlyphCount;
                half4 _Glow;
            CBUFFER_END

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
                output.normalWS = (half3)normalWS;
                float count = max(_GlyphCount, 1.0);
                output.uv = float2((saturate(input.uv.x) + floor(_GlyphIndex + 0.5)) / count, input.uv.y);
                Light mainLight = GetMainLight();
                output.lighting = mainLight.color * saturate(dot(normalWS, mainLight.direction)) + SampleSH(normalWS);
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a;
                half falloff, beam;
                half3 wand = WandLight(input.positionWS, normalize(input.normalWS), falloff, beam);
                half3 color = _BaseColor.rgb * (input.lighting + wand);
                color = lerp(MixFog(color, input.fogFactor), color, saturate(beam * 2.0) * 0.6);
                color += _Glow.rgb;
                return half4(color, a);
            }
            ENDHLSL
        }
    }
}
