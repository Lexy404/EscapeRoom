// A purified / shadow spirit's eye: a small eyeball set into the socket of its head, its painted iris glowing.
// Alpha-blended (a black pupil stays black) and drawn after the spirit's body (alpha-test queue), depth-tested
// against it, so the socket's rim covers the back of the ball. _Color.a fades it with the spirit.
// It sways with the body: the spirit's shader moves the head's vertices (ShadowSpirit.shader: sway + breath along
// the normal), so the same offset, taken at the socket (_EyeCenter, in the body's object space), moves the whole ball.
// A long spirit (the dragon) is bent along its spine by its shader (ShadowSpirit.shader: Bend): the eye, given the same
// spine, goes through the same bend, so it stays in its socket however the body curves.
// Single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/SpiritEye"
{
    Properties
    {
        _MainTex ("Iris", 2D) = "white" {}
        _Color ("Color (a = fade)", Color) = (1, 1, 1, 1)
        _EyeCenter ("Socket (body object space, set by script)", Vector) = (0, 0, 0, 0)
        _EyeOut ("Socket outward (body object space)", Vector) = (0, 0, 1, 0)
        _Wisp ("Body wispiness at the socket", Float) = 0.05
        _Wobble ("Body sway (m), as the body's", Float) = 0.05
        _Open ("Lid (the eye's y scale)", Float) = 1
        _Solid ("Solid glow (the dark form: the painted iris left out)", Range(0, 1)) = 0
        _SpineOn ("Bent along the body's spine (set by script)", Float) = 0
        _SpineStep ("Spine: metres between its points", Float) = 0.4
        _SpineScale ("Spine: the body's scale", Float) = 1
        _HeadBow ("Spine: head bowed down (degrees, set by script)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "AlphaTest+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Eye"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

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
                float4 _EyeCenter;
                float4 _EyeOut;
                float _Wisp;
                float _Wobble;
                float _Open;
                float _SpineOn;
                float _SpineStep;
                float _SpineScale;
                float _HeadBow;
                float _Solid;
            CBUFFER_END

            // As in ShadowSpirit.shader: the body's spine in world space, set every frame by ShadowSpirit.
            #define SPINE_POINTS 24
            float4 _SpinePos[SPINE_POINTS];
            float4 _SpineFwd[SPINE_POINTS];
            float4 _SpineUp[SPINE_POINTS];

            // The head bowed down as one rigid piece (the model's head is raised in its rest pose): turned about the
            // origin (where the spine starts), the whole head with its mane; the turn fades out along the neck behind
            // it, so the mane never lags behind the face.
            void Bow(inout float3 p, inout float3 n)
            {
                float w = smoothstep(-0.85, -0.5, p.z);
                float a = radians(_HeadBow) * w;
                float s = sin(a), c = cos(a);
                p = float3(p.x, p.y * c - p.z * s, p.y * s + p.z * c);
                n = float3(n.x, n.y * c - n.z * s, n.y * s + n.z * c);
            }

            void Bend(float3 p, float3 n, out float3 positionWS, out float3 normalWS)
            {
                p *= _SpineScale;
                float s = max(-p.z, 0.0) / _SpineStep;
                float i0 = min(floor(s), SPINE_POINTS - 2.0);
                float f = saturate(s - i0);
                int i = (int)i0;
                float3 P = lerp(_SpinePos[i].xyz, _SpinePos[i + 1].xyz, f);
                float3 F = normalize(lerp(_SpineFwd[i].xyz, _SpineFwd[i + 1].xyz, f));
                float3 U = lerp(_SpineUp[i].xyz, _SpineUp[i + 1].xyz, f);
                U = normalize(U - F * dot(U, F));
                float3 R = cross(U, F);
                float along = p.z + (i0 + f) * _SpineStep;
                positionWS = P + R * p.x + U * p.y + F * along;
                normalWS = R * n.x + U * n.y + F * n.z;
            }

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
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                // The body's sway at the socket (the same formula as ShadowSpirit.shader, wings and wave left out).
                float3 pc = _EyeCenter.xyz;
                float t = _Time.y;
                float3 sway = sin(pc.zxy * 5.0 + t * float3(2.1, 1.7, 2.6) + _Wisp * 3.0) * (_Wobble * (0.25 + _Wisp));
                sway += _EyeOut.xyz * (_Wisp * _Wobble * sin(t * 3.3 + pc.z * 7.0 + pc.x * 3.0));
                sway *= _SpineOn > 0.5 ? 1.0 - smoothstep(-2.2, -1.6, pc.z) : 1.0; // as the body: the long head keeps still
                float3 positionWS, normalWS;
                if (_SpineOn > 0.5)
                {
                    // In the body's object space (the eye's mesh is laid out about its socket), then bent as the body.
                    float3 p = _EyeCenter.xyz + float3(input.positionOS.x, input.positionOS.y * _Open, input.positionOS.z) + sway;
                    float3 nb = input.normalOS;
                    Bow(p, nb);
                    Bend(p, nb, positionWS, normalWS);
                }
                else
                {
                    sway.y /= max(_Open, 0.05); // the eye's own y scale is the blink
                    positionWS = TransformObjectToWorld(input.positionOS.xyz + sway);
                    normalWS = TransformObjectToWorldNormal(input.normalOS);
                }
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.normalWS = normalWS;
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 iris = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                // A wet ball: darker towards its rim, the glint of the painted highlight on top.
                half facing = saturate(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half3 col = iris * _Color.rgb * lerp(0.45, 1.0, facing);
                // The dark form: the same eye, one solid glow of the spirit's rim colour (a touch hotter facing you).
                // A white-hot heart where it faces you: it reads as burning brighter than its colour alone can.
                half3 glow = lerp(_Color.rgb * lerp(0.85, 1.0, facing), half3(1, 1, 1), 0.28 * pow(facing, 4.0));
                col = lerp(col, glow, _Solid);
                return half4(col, _Color.a);
            }
            ENDHLSL
        }
    }
}
