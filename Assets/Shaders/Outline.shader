// A solid outline round a mesh (the rocks the queen knocks loose: "this one can be lifted"): the mesh again, its back
// faces only, pushed out along the normals by _Width metres, in one flat unlit colour that pulses gently. Drawn as a
// second renderer with the same mesh. Single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.78, 0.15, 1)
        _Width ("Width (m)", Float) = 0.014
        _Pulse ("Pulse", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                half _Pulse;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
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
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                output.positionCS = TransformWorldToHClip(positionWS + normalWS * _Width);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half pulse = 1.0h - _Pulse * (0.5h + 0.5h * sin(_Time.y * 3.0));
                return half4(_Color.rgb * pulse, 1);
            }
            ENDHLSL
        }
    }
}
