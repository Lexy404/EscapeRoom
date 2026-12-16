// The basilisk's skin (stage 5a): scales with a normal map, light from the wand and the room's candles, fog, and the turn to stone.
// Built from the same pieces as the team's DungeonStone / ForestLit shaders (per-vertex main light + ambient, per-pixel wand light
// from WandLight.hlsl, fog), so the snake is lit like the rest of the room. It does not change any shared file.
//  - _BaseMap / _BumpMap: the scales (made by SnakeRoom > Upgrade Room (Stage 5a)). _Tint multiplies the scales' colour.
//  - Second UV: x = how far along the snake this point is (0 = head, 1 = tail tip), y = what the surface is made of:
//        0 = scales (texture + normal map)   1 = the inside of the mouth and the tongue (flesh)   2 = teeth (bone)
//  - _Gloss: a highlight of the wand's light on the scales (wet, shiny where the texture's alpha is high).
//  - _StoneAmount / _StoneSpread / _StoneFloor: the petrify. The snake script sets them (the grey spreads from the head to the tail
//    like the other parts); the colour fades to grey stone and the shine fades out.
//  - Stage 5b, "shed layout" (_ShedMode = 1): the scales picture is the team's own snake-skin texture (the shed skin in the other room, T_SnakeSkin),
//    used as it is, and wrapped round the body so that the scales keep the same shape and about the same physical size, and the belly plates
//    (the two light strips at the edges of that picture) run along the belly. The picture is one flat strip: the belly plates at its two
//    edges, the scales between them. To go round a thicker body than the shed, a window of 3 columns of scales in the middle is repeated
//    (_Shed = window start, window width, number of copies, picture width; all in pixels). The relief is worked out from the picture itself.
//  - _BaseColor is NOT used for the picture: it is the flat colour the puddle / shield reflections draw the snake with
//    (the snake script and SnakeReflections read it, as they do for the old snake material).
// SRP-Batcher compatible and single-pass-instanced stereo safe (Quest).
Shader "SnakeRoom/SnakeSkin"
{
    Properties
    {
        _BaseMap ("Scales (albedo, alpha = shine)", 2D) = "white" {}
        [Normal] _BumpMap ("Scales (normal map)", 2D) = "bump" {}
        _BumpScale ("Relief strength", Range(0, 2)) = 1
        [Toggle] _ShedMode ("Use the shed skin layout (stage 5b)", Float) = 0
        _Shed ("Shed layout: window start, window width, copies, picture width (pixels)", Vector) = (128, 85, 4, 512)
        _VRepeat ("Shed layout: pictures per texture length of snake", Float) = 4.3
        _ShedBump ("Shed layout: relief strength", Range(0, 3)) = 1
        _DetailNorm ("Brightness of the picture for the mouth and teeth", Float) = 1
        _Tint ("Scales tint", Color) = (1, 1, 1, 1)
        _BaseColor ("Reflection colour (puddle / shield)", Color) = (0.12, 0.28, 0.12, 1)
        _SelfLight ("Self light (a little fill)", Color) = (0.05, 0.09, 0.05, 1)
        _BoneColor ("Teeth colour", Color) = (0.62, 0.57, 0.42, 1)
        _FleshColor ("Mouth and tongue colour", Color) = (0.2, 0.035, 0.05, 1)
        _Gloss ("Shine of the wand's light", Range(0, 2)) = 0.5
        _GlossPower ("Shine sharpness", Range(2, 128)) = 28
        _StoneColor ("Stone colour", Color) = (0.5, 0.5, 0.52, 1)
        _StoneAmount ("Turn to stone (0..1)", Range(0, 1)) = 0
        _StoneSpread ("Stone spreads from the head (0 = all at once)", Range(0, 1.5)) = 0
        _StoneFloor ("Stone minimum", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half _BumpScale;
            half _ShedMode;
            float4 _Shed;
            float _VRepeat;
            half _ShedBump;
            half _DetailNorm;
            half4 _Tint;
            half4 _BaseColor;
            half4 _SelfLight;
            half4 _BoneColor;
            half4 _FleshColor;
            half _Gloss;
            half _GlossPower;
            half4 _StoneColor;
            half _StoneAmount;
            half _StoneSpread;
            half _StoneFloor;
        CBUFFER_END

        // The wand's light and the room's candles (a shared file of the team; it only declares globals, it changes nothing).
        #include "Assets/Shaders/WandLight.hlsl"
        // stage 6c: the room's own fire light (bowl, torches, green flames), see SnakeRoomFire.hlsl
        #include "Assets/SnakeRoom/Shaders/SnakeRoomFire.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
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
                half4 tangentWS : TEXCOORD5;
                half2 info : TEXCOORD6;       // x = distance along the snake, y = surface kind
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Stage 5b: round the body (a: 0 = the back, 0.5 = the belly) -> the horizontal place in the flat shed picture (0..1).
            // Belly plates at the picture's edges come first (from the belly's middle), then the scales; the window of scales is repeated to be long enough.
            float ShedX(float a, float total)
            {
                float p = frac(a + 0.5) * total;
                float start = _Shed.x;
                float width = _Shed.y;
                float copies = _Shed.z;
                float x = p;
                if (p >= start)
                    x = p < start + copies * width ? start + fmod(p - start, width) : p - (copies - 1.0) * width;
                return x / _Shed.w;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = (half3)normalWS;
                output.tangentWS = half4((half3)tangentWS, (half)(input.tangentOS.w * unity_WorldTransformParams.w));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.info = (half2)input.uv2;

                Light mainLight = GetMainLight();
                output.lighting = mainLight.color * saturate(dot(normalWS, mainLight.direction)) + SampleSH(normalWS);
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 map;
                half3 shedNormal = half3(0, 0, 1);
                float2 duvdx = ddx(input.uv);
                float2 duvdy = ddy(input.uv);
                bool shed = _ShedMode > 0.5;
                if (shed)
                {
                    float total = _Shed.w + (_Shed.z - 1.0) * _Shed.y;            // the width of the whole way round, in pixels of the picture
                    float2 k = float2(total / _Shed.w, _VRepeat);
                    float2 suv = float2(ShedX(frac(input.uv.x), total), input.uv.y * _VRepeat);
                    float2 gx = duvdx * k;
                    float2 gy = duvdy * k;
                    map = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, suv, gx, gy);
                    float e = 1.5 / _Shed.w;
                    half h0 = map.g;
                    half hx = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, suv + float2(e, 0), gx, gy).g;
                    half hy = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, suv + float2(0, e), gx, gy).g;
                    shedNormal = normalize(half3(-(hx - h0) * 4.0 * _ShedBump, -(hy - h0) * 4.0 * _ShedBump, 1.0));
                    map.a = smoothstep(0.22, 0.55, dot(map.rgb, half3(0.333, 0.333, 0.333)));       // shiny on the middle of a scale, dull in the seams
                }
                else
                {
                    map = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                }
                half3 scales = map.rgb * _Tint.rgb;
                half gloss = map.a;
                half detail = map.g * _DetailNorm;

                // what the surface is made of
                half flesh = smoothstep(0.35, 0.65, min(input.info.y, 1.0));
                half bone = smoothstep(1.4, 1.8, input.info.y);
                half3 albedo = lerp(scales, _FleshColor.rgb * (0.8 + 0.5 * detail * 4.0), flesh);
                albedo = lerp(albedo, _BoneColor.rgb * (0.75 + 0.6 * detail * 3.0), bone);
                gloss = lerp(gloss, 0.8, flesh);
                gloss = lerp(gloss, 0.55, bone);

                // the relief of the scales (only on scales)
                half3 normalWS = normalize(input.normalWS);
                half3 bumped = normalWS;
                if (_BumpScale > 0.001 || shed)
                {
                    half3 tangentWS = normalize(input.tangentWS.xyz);
                    half3 bitangentWS = cross(normalWS, tangentWS) * input.tangentWS.w;
                    half3 nTS = shed ? shedNormal : UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                    bumped = normalize(nTS.x * tangentWS + nTS.y * bitangentWS + nTS.z * normalWS);
                }
                normalWS = normalize(lerp(bumped, normalWS, saturate(flesh + bone)));

                // the turn to stone: the grey spreads from the head (second UV x) to the tail
                half stone = saturate(max(_StoneFloor, _StoneAmount * (1.0 + _StoneSpread) - _StoneSpread * input.info.x));
                half luma = dot(albedo, half3(0.3, 0.59, 0.11));
                half3 stoneAlbedo = _StoneColor.rgb * saturate(0.45 + luma * 5.5);
                albedo = lerp(albedo, stoneAlbedo, stone);
                gloss *= (1.0 - stone);

                half falloff, beam;
                half3 wand = WandLight(input.positionWS, normalWS, falloff, beam);
                half3 fire = SRFireLight(input.positionWS, normalWS);
                half3 color = albedo * (input.lighting + wand + fire + _SelfLight.rgb * (1.0 - stone));

                if (_Gloss > 0.001)
                {
                    // a highlight of the wand's light: the wet scales glint
                    float3 toLight = _WandLight.xyz - input.positionWS;
                    float d2 = max(dot(toLight, toLight), 1e-4);
                    float3 l = toLight * rsqrt(d2);
                    float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                    half nh = saturate(dot(normalWS, normalize(l + v)));
                    color += _WandLightColor.rgb * (_Gloss * gloss * pow(nh, _GlossPower) * (falloff / (1.0 + d2 * 0.3) + beam));
                }

                color = lerp(MixFog(color, input.fogFactor), color, saturate(beam * 2.0) * 0.6);
                color += _WandLightColor.rgb * (falloff * 0.12 * (1.0 - ComputeFogIntensity(input.fogFactor)));
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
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
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
