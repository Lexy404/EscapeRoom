// The dark spirits of room 3's hall: bodies of black smoke with a dull blood-red sheen at the edges.
// Vertex colour A = how wispy a part is (0 the solid core .. 1 a ragged edge, the end of a tail or a torn wing): wispy
// parts sway more and fray first. The body is cut out of a drifting noise (alpha test, no blending, cheap on Quest):
// _Form 0..1 lets it gather out of nothing, _Burn 0..1 burns it away from the edges with a glowing rim.
// _Fear (0..1) pales the rim when Lumos drives it off. Two sided (wings are single sheets).
Shader "EscapeRoom/ShadowSpirit"
{
    Properties
    {
        _NoiseMap ("Noise (tiling)", 2D) = "gray" {}
        _Body ("Body colour", Color) = (0.012, 0.01, 0.016, 1)
        _Rim ("Rim colour", Color) = (0.24, 0.012, 0.035, 1)
        _BurnColor ("Burning edge", Color) = (1, 0.42, 0.08, 1)
        _FearColor ("Rim in the wand's light", Color) = (0.55, 0.62, 0.75, 1)
        _Form ("Formed (0..1)", Range(0, 1)) = 1
        _Burn ("Burnt away (0..1)", Range(0, 1)) = 0
        _Fear ("Afraid (0..1)", Range(0, 1)) = 0
        _Wobble ("Sway (m)", Float) = 0.05
        _Flap ("Wing angle (radians, set by script)", Float) = 0
        _FlapPivot ("Shoulder: distance from the middle (m)", Float) = 0.16
        _Undulate ("Body wave (m)", Float) = 0
        _SpineOn ("Bent along a spine (set by script)", Float) = 0
        _SpineStep ("Spine: metres between its points", Float) = 0.4
        _SpineScale ("Spine: the body's scale", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/WandLight.hlsl"

            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseMap_ST;
                half4 _Body;
                half4 _Rim;
                half4 _BurnColor;
                half4 _FearColor;
                half _Form;
                half _Burn;
                half _Fear;
                float _Wobble;
                float _Flap;
                float _FlapPivot;
                float _Undulate;
                float _SpineOn;
                float _SpineStep;
                float _SpineScale;
            CBUFFER_END

            // A long body built straight along -z (the head at the origin, looking +z) is bent along a spine of 24 points
            // in world space (set every frame by ShadowSpirit): position, forward (towards the head), up.
            #define SPINE_POINTS 24
            float4 _SpinePos[SPINE_POINTS];
            float4 _SpineFwd[SPINE_POINTS];
            float4 _SpineUp[SPINE_POINTS];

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
                float along = p.z + (i0 + f) * _SpineStep; // beyond the ends: straight on
                positionWS = P + R * p.x + U * p.y + F * along;
                normalWS = R * n.x + U * n.y + F * n.z;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half2 data : TEXCOORD3; // x = wispy, y = fog
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 p = input.positionOS.xyz;
                half wisp = input.color.a;
                float t = _Time.y;
                // Wings (vertex colour R = how much of the wing beat a point follows): turned about the shoulder,
                // further out a little more, so the wing bends as it beats.
                float side = p.x >= 0.0 ? 1.0 : -1.0;
                float out_ = max(abs(p.x) - _FlapPivot, 0.0);
                float a = _Flap * input.color.r;
                float2 sc = float2(sin(a), cos(a));
                p.x = side * (_FlapPivot + out_ * sc.y) * step(0.001, input.color.r) + p.x * (1.0 - step(0.001, input.color.r));
                p.y += out_ * sc.x * step(0.001, input.color.r);
                // A body wave (vertex colour G): the long dragon writhes as it flies.
                float g = input.color.g * _Undulate;
                p += float3(sin(t * 1.9 + p.z * 1.6 + p.y * 0.9), 0.7 * sin(t * 1.4 + p.x * 1.8), 0.5 * sin(t * 1.6 + p.x * 1.2)) * g;
                float3 sway = sin(p.zxy * 5.0 + t * float3(2.1, 1.7, 2.6) + wisp * 3.0) * (_Wobble * (0.25 + wisp));
                p += sway + input.normalOS * (wisp * _Wobble * sin(t * 3.3 + p.z * 7.0 + p.x * 3.0));
                float3 positionWS, normalWS;
                if (_SpineOn > 0.5)
                    Bend(p, input.normalOS, positionWS, normalWS);
                else
                {
                    positionWS = TransformObjectToWorld(p);
                    normalWS = TransformObjectToWorldNormal(input.normalOS);
                }
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = normalWS;
                output.data = half2(wisp, ComputeFogFactor(output.positionCS.z));
                return output;
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float t = _Time.y;
                float3 p = input.positionOS;
                half n1 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, p.xy * 1.3 + float2(0.0, t * 0.22)).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, p.zy * 1.1 + float2(t * 0.17, 0.31)).g;
                half noise = (n1 + n2) * 0.5;
                half wisp = input.data.x;
                half cut = (1.0 - _Form) * 1.05 + wisp * 0.62 - 0.12 + _Burn * 1.15;
                half d = noise - cut;
                clip(d);

                half3 n = normalize(input.normalWS) * (facing > 0 ? 1.0 : -1.0);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1.0 - saturate(abs(dot(n, v))), 3.0) * (1.0 - 0.4 * wisp);
                half falloff, beam;
                half3 wand = WandLight(input.positionWS, n, falloff, beam);
                half3 rimColor = lerp(_Rim.rgb, _FearColor.rgb, _Fear);
                // Black smoke: a faint swirl in it, a dull glow only along the outline.
                half3 color = _Body.rgb * (0.5 + 1.2 * noise) + _Body.rgb * wand * 3.0 + rimColor * rim * (0.45 + 0.9 * noise);
                color = MixFog(color, input.data.y);
                // The fraying edge glows: dark red while it gathers, fire while it burns away.
                half edge = saturate(1.0 - d * 10.0);
                half edgeOn = saturate((1.0 - _Form) * 3.0 + _Burn * 4.0);
                color += lerp(_Rim.rgb * 1.6, _BurnColor.rgb * 3.0, saturate(_Burn * 3.0)) * (edge * edgeOn);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
