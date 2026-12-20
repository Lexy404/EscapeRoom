// A screen just in front of the player's eyes (ComfortVignette.cs). It darkens the edges of the view while the
// player is carried (_Tunnel: the faster, the narrower), so riding a spirit doesn't make anyone sick, and it can dim
// the whole hall (_Dim) while the orb picker is open. Drawn after the opaque world, before anything transparent: what
// is nearer than the screen (hands) and every transparent thing (the orbs, the HUD) stays clear.
Shader "EscapeRoom/ComfortVignette"
{
    Properties
    {
        _Color ("Colour", Color) = (0, 0, 0, 1)
        _Tunnel ("Tunnel (0..1)", Range(0, 1)) = 0
        _Dim ("Dim everything (0..1)", Range(0, 1)) = 0
        _Inner ("Clear cone (cos)", Float) = 0.88
        _Outer ("Dark beyond (cos)", Float) = 0.67
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Tunnel, _Dim, _Inner, _Outer;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionVS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                o.positionVS = TransformWorldToView(ws);
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half c = -normalize(i.positionVS).z; // cos of the angle off the view's centre
                half tunnel = _Tunnel * (1.0 - smoothstep(_Outer, _Inner, c)); // (smoothstep with its edges reversed is undefined)
                return half4(_Color.rgb, saturate(max(_Dim, tunnel)));
            }
            ENDHLSL
        }
    }
}
