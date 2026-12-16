// Dust and mist particles in the dungeon: soft alpha-blended puffs that are dark on their own and lit by the wand
// (Lumos) like everything else down there, so a cloud of dust shows up grey where the light reaches it.
Shader "EscapeRoom/DungeonDust"
{
    Properties
    {
        _BaseMap ("Puff texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (0.6, 0.58, 0.55, 0.5)
        _Ambient ("Ambient (visible without light)", Range(0, 1)) = 0.12
        _FloorFade ("Fades out over this height above the floor (m), 0 = off", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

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
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WandLight.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Ambient;
                float _FloorFade;
            CBUFFER_END
            float4x4 _DungeonWorldToLocal; // set by DungeonSpace.cs; the floor is at y = 0

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                half3 light : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float height : TEXCOORD3; // above the floor (m)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.color = input.color;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                // Per vertex is enough for soft puffs, and cheap for overlapping particles on Quest.
                output.light = WandLightVolume(pos.positionWS) + _Ambient;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                output.height = mul(_DungeonWorldToLocal, float4(pos.positionWS, 1.0)).y;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 c = tex * _BaseColor * input.color;
                // Without this the floor cuts the puffs off along a straight line.
                if (_FloorFade > 0.0)
                    c.a *= smoothstep(0.0, _FloorFade, input.height);
                c.rgb *= input.light;
                c.rgb = MixFog(c.rgb, input.fogFactor);
                return c;
            }
            ENDHLSL
        }
    }
}
