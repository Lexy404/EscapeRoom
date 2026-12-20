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
        _RimPower ("Rim falloff (lower = a wider outline)", Float) = 3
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
        _HeadBow ("Spine: head bowed down (degrees, set by script)", Float) = 0
        _Tame ("Purified: shaded in its colour (0..1, set by script)", Range(0, 1)) = 0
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
                float _HeadBow;
                half _RimPower;
                half _Tame;
            CBUFFER_END

            // A long body built straight along -z (the head at the origin, looking +z) is bent along a spine of 24 points
            // in world space (set every frame by ShadowSpirit): position, forward (towards the head), up.
            #define SPINE_POINTS 24
            float4 _SpinePos[SPINE_POINTS];
            float4 _SpineFwd[SPINE_POINTS];
            float4 _SpineUp[SPINE_POINTS];
            float4 _ManeLag; // the mane tips' trail behind a turning head (x sideways, y up), set with the spine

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
                // The long body's head and mane (the model runs from z 0 back) keep still: they move only with the head,
                // or the wispy mane would wave on its own; the sway comes back along the body.
                float still = _SpineOn > 0.5 ? smoothstep(-2.2, -1.6, p.z) : 0.0;
                float wob = _Wobble * (1.0 - still);
                // The mane moves as hair does: fixed at its roots on the head, freer towards its tips, all of it in one
                // wave running from the head back (not each lock on its own), and the tips trail a turning head.
                if (_SpineOn > 0.5)
                {
                    // Its roots: where it leaves the neck (near the neck's axis) it holds, out towards the tips it is free.
                    float out_ = smoothstep(0.2, 0.75, length(p.xy));
                    float hair = smoothstep(0.32, 0.55, wisp) * smoothstep(-0.45, -1.3, p.z) * out_ * max(still, 0.35);
                    float ph = t * 2.2 - p.z * 2.6;
                    float lateral = sin(ph) + 0.4 * sin(t * 1.25 - p.z * 1.7 + 2.0);
                    float lift = 0.45 * sin(ph * 0.8 + 1.3);
                    p.xy += (float2(lateral, lift) * 0.16 + _ManeLag.xy) * hair;
                    // The head's own ruff and whiskers (vertex colour G, baked: 0 held at the skull .. 1 a strand's
                    // tip): a light stir, one slow wave over the whole head, the tips trailing a turn a little.
                    float free_ = pow(saturate(input.color.g), 1.4);
                    float hp = t * 2.3 + p.z * 3.0 + p.y * 1.5;
                    float3 stir = float3(sin(hp), 0.5 * sin(hp * 0.85 + 1.7), 0.3 * sin(hp * 0.7 + 0.6));
                    p += (stir * 0.045 + float3(_ManeLag.xy * 0.5, 0.0)) * free_;
                }
                float3 sway = sin(p.zxy * 5.0 + t * float3(2.1, 1.7, 2.6) + wisp * 3.0) * (wob * (0.25 + wisp));
                p += sway + input.normalOS * (wisp * wob * sin(t * 3.3 + p.z * 7.0 + p.x * 3.0));
                float3 positionWS, normalWS;
                if (_SpineOn > 0.5)
                {
                    float3 nb = input.normalOS;
                    Bow(p, nb);
                    Bend(p, nb, positionWS, normalWS);
                }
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
                float3 p = input.positionOS;
                // The long body's head and mane: the smoke pattern holds still on them (as their sway, in vert), or the
                // mane's frayed holes would drift over it and it would seem to move on its own.
                float t = _Time.y;
                half n1 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, p.xy * 1.3 + float2(0.0, t * 0.22)).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, p.zy * 1.1 + float2(t * 0.17, 0.31)).g;
                half noise = (n1 + n2) * 0.5;
                if (_SpineOn > 0.5)
                {
                    half still = smoothstep(-2.2, -1.6, p.z);
                    half s1 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, p.xy * 1.3).r;
                    half s2 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, p.zy * 1.1 + float2(0.0, 0.31)).g;
                    noise = lerp(noise, (s1 + s2) * 0.5, still);
                }
                half wisp = input.data.x;
                half cut = (1.0 - _Form) * 1.05 + wisp * 0.62 - 0.12 + _Burn * 1.15;
                half d = noise - cut;
                clip(d);

                half3 n = normalize(input.normalWS) * (facing > 0 ? 1.0 : -1.0);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1.0 - saturate(abs(dot(n, v))), _RimPower) * (1.0 - 0.4 * wisp);
                half falloff, beam;
                half3 wand = WandLight(input.positionWS, n, falloff, beam);
                half3 rimColor = lerp(_Rim.rgb, _FearColor.rgb, _Fear);
                // Black smoke: a faint swirl in it, a dull glow only along the outline.
                half3 color = _Body.rgb * (0.5 + 1.2 * noise) + _Body.rgb * wand * 3.0 + rimColor * rim * (0.45 + 0.9 * noise);
                if (_Tame > 0.001)
                {
                    // Purified: no flat plastic fill but a body in light and shade. A soft light from above and in
                    // front, its underside and the folds turned away sinking into a deep shade of the same colour,
                    // a smoky mottling over it, the bright outline on top.
                    float3 L = normalize(float3(0.25, 1.0, 0.35));
                    half lit = saturate(dot(n, L) * 0.65 + 0.35);
                    lit = pow(lit, 2.2);
                    // Darker towards its belly and the far end of the body, as if lit from the vault.
                    float originY = unity_ObjectToWorld._m13;
                    half belly = saturate(0.6 + (input.positionWS.y - originY) * 1.2);
                    lit *= lerp(0.45, 1.0, belly);
                    half toward = saturate(dot(n, v));
                    half3 deep = _Body.rgb * 0.04;
                    half3 mid = _Body.rgb * 0.35;
                    half3 shade = lit < 0.5 ? lerp(deep, mid, lit * 2.0) : lerp(mid, _Body.rgb * 1.7, lit * 2.0 - 1.0);
                    shade *= 0.6 + 0.8 * noise;
                    shade *= lerp(0.75, 1.0, toward);
                    // Only a thin bright edge: a wide one washed the shading out into flat colour.
                    half edgeRim = pow(1.0 - saturate(abs(dot(n, v))), 5.0) * (1.0 - 0.4 * wisp);
                    half3 tame = shade + _Body.rgb * wand * 2.0 + rimColor * edgeRim * (0.3 + 0.6 * noise);
                    color = lerp(color, tame, _Tame);
                }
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
