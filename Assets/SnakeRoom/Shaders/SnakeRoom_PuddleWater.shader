// The water of the puddle: see-through blue-green water with gentle moving ripples, a lighter sheen at grazing angles and
// a few glints, with a soft edge. It is see-through on purpose, so the snake's reflection (drawn under it) shows through.
// Only the alpha of _Color is used (how strong the water is); the water colours are in this file.
// (uv.x is 0 in the middle of the puddle and 1 at its edge; the mesh is made by SnakeReflections.)
Shader "SnakeRoom/PuddleWater"
{
    Properties
    {
        _Color ("Water colour (alpha = strength)", Color) = (0.03, 0.07, 0.1, 0.7)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.positionWS.xz;
                float t = _Time.y;
                // gentle ripples: the slope of a few crossing waves
                float2 slope = float2(0, 0);
                slope += float2(7.0, 2.0) * cos(dot(p, float2(7.0, 2.0)) + t * 1.3);
                slope += float2(-3.0, 8.0) * cos(dot(p, float2(-3.0, 8.0)) - t * 1.1);
                slope += float2(11.0, 9.0) * cos(dot(p, float2(11.0, 9.0)) + t * 1.7);
                float3 n = normalize(float3(-slope.x * 0.012, 1.0, -slope.y * 0.012));
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                float fresnel = pow(1.0 - saturate(dot(n, v)), 3.0);

                float3 deep = float3(0.02, 0.08, 0.12);
                float3 sheen = float3(0.18, 0.32, 0.38); // 6c: calmer, less self-glow
                float3 colour = lerp(deep, sheen, 0.10 + 0.55 * fresnel);

                // a few glints (a fixed pale light above the room)
                float3 l = normalize(float3(-0.3, 1.0, 0.4));
                float glint = pow(saturate(dot(reflect(-l, n), v)), 80.0);
                colour += glint * float3(0.35, 0.43, 0.45);

                float edge = 1.0 - smoothstep(0.7, 1.0, input.uv.x);
                float wetRim = smoothstep(0.55, 0.85, input.uv.x) * edge;    // a slightly lighter wet edge
                colour += wetRim * 0.10;
                // stage 8: the glints fade out together with the water (before Lumos the water is almost invisible: _Color.a is then nearly 0)
                float glintStrength = saturate(_Color.a * 4.0);
                float alpha = _Color.a * edge * (0.75 + 0.5 * fresnel) + glint * 0.25 * edge * glintStrength;
                colour *= lerp(0.15, 1.0, glintStrength);
                return half4(colour, saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
