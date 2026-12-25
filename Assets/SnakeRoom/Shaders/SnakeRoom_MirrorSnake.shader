// The snake's mirror copy. It is drawn only where the stencil number matches (inside the puddle / on the shield).
// Simple on purpose (cheap on Quest 2): a flat dark colour, a soft edge shading, fading with the distance from the mirror.
// Parts of the copy whose real snake would be inside a wall (outside the room box) are cut away, so nothing "shines through".
Shader "SnakeRoom/MirrorSnake"
{
    Properties
    {
        [IntRange] _StencilRef ("Stencil number", Range(1, 255)) = 1
        _Color ("Colour", Color) = (0.2, 0.4, 0.2, 1)
        _Plane ("Mirror plane (normal.xyz, d)", Vector) = (0, 1, 0, 0)
        _ClipMin ("Room box min", Vector) = (-100, -100, -100, 0)
        _ClipMax ("Room box max", Vector) = (100, 100, 100, 0)
        _FadeDistance ("Fade distance", Float) = 6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+2" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Mirror"
            Tags { "LightMode"="UniversalForward" }
            Stencil
            {
                Ref [_StencilRef]
                Comp Equal
                Pass Keep
            }
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _Plane;
                float4 _ClipMin;
                float4 _ClipMax;
                float _FadeDistance;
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
                float3 original : TEXCOORD0;     // where this point is on the real snake
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
                float dist : TEXCOORD3;          // how far the real point is in front of the mirror
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                float signedDistance = dot(_Plane.xyz, positionWS) + _Plane.w;     // negative: behind the mirror
                output.original = positionWS - 2.0 * signedDistance * _Plane.xyz;  // reflect it back
                output.dist = -signedDistance;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // The real point must be in front of the mirror, and inside the room (not in a wall or behind it).
                clip(input.dist);
                float3 above = _ClipMax.xyz - input.original;
                float3 below = input.original - _ClipMin.xyz;
                clip(min(min(above.x, min(above.y, above.z)), min(below.x, min(below.y, below.z))));

                float3 n = normalize(input.normalWS);
                float3 v = normalize(input.viewWS);
                float rim = 1.0 - abs(dot(n, v));
                float fade = saturate(1.0 - input.dist / max(0.01, _FadeDistance));
                float3 colour = _Color.rgb * (0.55 + 0.9 * rim) * lerp(0.3, 1.0, fade);
                colour = MixFog(colour, input.fogFactor);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
