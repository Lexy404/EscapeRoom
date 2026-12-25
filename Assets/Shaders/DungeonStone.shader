// Dungeon surfaces (walls, floor, ceiling, stone props). Like ForestLit (Lambert from the main light + ambient SH,
// the wand's light and beam, fog) but without the forest's streaming fades, and with box-projected texture
// coordinates in the object's own space, scaled by the object's size: a plain Unity cube stretched to any size
// keeps square stone blocks of _TileSize metres. So anyone can add or resize walls in the editor without
// touching UVs, and the texture stays put when the whole dungeon is moved or rotated.
// _UseMeshUV = 1 uses the mesh's own UVs instead (custom meshes such as the carved serpent).
// _Triplanar = 1 blends three projections in the dungeon's space by the surface's direction, for the albedo and the
// grime (uneven cave rock such as the spider tunnel: no seams or streaks where the surface turns). Costs 6 samples.
// _DungeonSpace = 1 projects in the dungeon's space instead of the object's (the global matrix
// _DungeonWorldToLocal, set by DungeonSpace.cs on Dungeon_Zone): walls made of several boxes then share one
// continuous masonry, joints line up across them.
// _Gloss adds a highlight of the wand's light (metal). _SrcBlend/_DstBlend/_ZWrite allow a see-through material
// (alpha = texture alpha * colour alpha), e.g. the shed snake skin.
// _WearMap (R = exposed raw wood, G = darkening) adds cuts, chips, scratches, grime and stains on top of any albedo,
// box-projected in the object's space in metres (_WearTile), so it needs no UVs: old furniture.
// _BumpMap (needs mesh UVs) adds relief, _GlossMask = 1 takes the gloss from the albedo's alpha: bare iron and
// scratches shine, rust stays matt (wrought iron, the cauldron).
// _GrimeMap (R cracks, G dirt, B moss height, A light/dark detail, 0.5 = neutral) ages walls, floor and ceiling. It is
// projected in the dungeon's space with a tile of its own (_GrimeTile) and shifted from wall to wall, so it does not
// repeat with the masonry (with _UseMeshUV it follows the mesh's UVs, taken as metres). _MossLevel = how much moss, _MossLow = how much more of it near the floor.
// _MossGlow: luminous moss, in the patches the next room's glow map marks (WandLight.hlsl, RoomGlow.cs).
// _Dust lays a layer of dust on whatever faces up (furniture), patchy after the dirt of _GrimeMap (box-projected in the
// object's space with _GrimeTile, so it stays put on things that move).
// _Abyss: below the dungeon's floor everything fades to black within this many metres, whatever shines on it (the pit).
// SRP-Batcher compatible and single-pass-instanced stereo safe (Quest).
Shader "EscapeRoom/DungeonStone"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _TileSize ("Texture tile size (m)", Float) = 1.6
        [Toggle] _UseMeshUV ("Use mesh UVs instead of box projection", Float) = 0
        _SelfLight ("Self light (glow without any light)", Color) = (0, 0, 0, 0)
        _SelfLightTex ("Self light follows the texture (crystals glow from inside)", Range(0, 1)) = 0
        _EmissionMap ("Glow map (uses the same UVs as the albedo)", 2D) = "black" {}
        _EmissionStrength ("Glow map strength", Float) = 0
        [Toggle] _DungeonSpace ("Box projection in the dungeon's space (continuous masonry)", Float) = 0
        [Toggle] _Triplanar ("Triplanar in the dungeon's space (caves: no seams or streaks on uneven rock)", Float) = 0
        _Gloss ("Gloss (wand light highlight)", Range(0, 2)) = 0
        _GlossPower ("Gloss sharpness", Range(2, 128)) = 24
        [Toggle] _GlossMask ("Gloss from the albedo alpha", Float) = 0
        [Normal] _BumpMap ("Relief (normal map, mesh UVs)", 2D) = "bump" {}
        _BumpScale ("Relief strength", Range(0, 2)) = 0
        _WearMap ("Wear map (R raw wood, G dirt)", 2D) = "black" {}
        _WearTile ("Wear tile size (m)", Float) = 1.2
        _WearStrength ("Wear strength", Range(0, 1)) = 0
        _WearColor ("Raw wood colour", Color) = (0.36, 0.26, 0.17, 1)
        _WearDark ("Dirt darkening", Range(0, 1)) = 0.7
        [NoScaleOffset] _GrimeMap ("Grime map (R cracks, G dirt, B moss, A detail)", 2D) = "black" {}
        _GrimeStrength ("Grime strength (0 = clean)", Range(0, 1)) = 0
        _GrimeTile ("Grime tile size (m)", Float) = 3.7
        _DirtColor ("Dirt colour", Color) = (0.3, 0.24, 0.17, 1)
        _MossDark ("Moss colour, dark", Color) = (0.06, 0.1, 0.03, 1)
        _MossLight ("Moss colour, light", Color) = (0.3, 0.42, 0.14, 1)
        _MossLevel ("Moss amount", Range(0, 1)) = 0.35
        _MossLow ("More moss near the floor", Range(0, 1)) = 0
        _MossGlow ("Glowing moss (where the next room's glow map says so)", Color) = (0, 0, 0, 0)
        _Dust ("Dust on surfaces facing up (needs the grime map)", Range(0, 1)) = 0
        _DustAbove ("No dust below this height (m), e.g. inside a cupboard", Float) = -100
        [Toggle] _DustFlat ("Dust only on level surfaces", Float) = 0
        _DustFilm ("Thin film of dust on all sides (bottles)", Range(0, 1)) = 0
        _DustColor ("Dust colour", Color) = (0.5, 0.47, 0.42, 1)
        _Abyss ("Black this far below the floor (m, 0 = off)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _TileSize;
            half _UseMeshUV;
            half4 _SelfLight;
            half _DungeonSpace;
            half _Gloss;
            half _GlossPower;
            half _SrcBlend;
            half _DstBlend;
            half _ZWrite;
            half _EmissionStrength;
            float _WearTile;
            half _WearStrength;
            half4 _WearColor;
            half _WearDark;
            half _GlossMask;
            half _BumpScale;
            half _SelfLightTex;
            half _GrimeStrength;
            float _GrimeTile;
            half4 _DirtColor;
            half4 _MossDark;
            half4 _MossLight;
            half _MossLevel;
            half _MossLow;
            half4 _MossGlow;
            half _Dust;
            float _DustAbove;
            half _DustFlat;
            half _DustFilm;
            half4 _DustColor;
            float _Abyss;
            half _Triplanar;
        CBUFFER_END
        float4x4 _DungeonWorldToLocal;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WandLight.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            TEXTURE2D(_WearMap);
            SAMPLER(sampler_WearMap);
            TEXTURE2D(_GrimeMap);
            SAMPLER(sampler_GrimeMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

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
                float2 wearUV : TEXCOORD5;
                float3 grimeUV : TEXCOORD6; // z = height above the floor (m)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Box projection in object space, in metres: pick the plane the face is most aligned with.
            float2 BoxUV(float3 positionOS, float3 normalOS, float tile)
            {
                float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21),
                    length(UNITY_MATRIX_M._m02_m12_m22));
                float3 p = positionOS * scale;
                float3 n = abs(normalOS);
                float2 uv = n.x >= n.y && n.x >= n.z ? p.zy : (n.y >= n.z ? p.xz : p.xy);
                return uv / max(tile, 0.01);
            }

            // The same in the dungeon's space: all boxes share one grid of blocks.
            float2 DungeonUV(float3 positionWS, float3 normalWS)
            {
                float3 p = mul(_DungeonWorldToLocal, float4(positionWS, 1.0)).xyz;
                float3 n = abs(mul((float3x3)_DungeonWorldToLocal, normalWS));
                float2 uv = n.x >= n.y && n.x >= n.z ? p.zy : (n.y >= n.z ? p.xz : p.xy);
                return uv / max(_TileSize, 0.01);
            }

            // The grime's own projection; the distance of the wall from the origin shifts it, so no two walls look alike.
            float3 GrimeUV(float3 positionWS, float3 normalWS)
            {
                float3 p = mul(_DungeonWorldToLocal, float4(positionWS, 1.0)).xyz;
                float3 n = abs(mul((float3x3)_DungeonWorldToLocal, normalWS));
                float3 uv = n.x >= n.y && n.x >= n.z ? p.zyx : (n.y >= n.z ? p.xzy : p.xyz);
                return float3(uv.xy / max(_GrimeTile, 0.01) + float2(0.37, 0.0) * round(uv.z * 5.0), p.y);
            }

            half3 GrimeFrom(half3 albedo, half4 grime, float height, half patch, out half3 glow)
            {
                half cut = 0.95 - 0.55 * _MossLevel - 0.3 * _MossLow * saturate(1.0 - height * 0.8) - 0.2 * patch;
                half moss = smoothstep(cut - 0.05, cut + 0.06, grime.b) * _GrimeStrength;
                half detail = grime.a * 2.0;
                half3 c = lerp(albedo, albedo * _DirtColor.rgb, grime.g * _GrimeStrength);
                c *= lerp(1.0, detail, 0.45 * _GrimeStrength);
                c *= 1.0 - 0.93 * grime.r * _GrimeStrength;
                // Thin at the edge of a patch, thick and lighter in the middle.
                half3 green = lerp(_MossDark.rgb, _MossLight.rgb, saturate(grime.a * 1.5 - 0.5 + (grime.b - cut) * 1.6)) * lerp(0.7, 1.3, grime.a);
                // Ragged patches; dark gaps between the leaves, bright tips.
                half tips = saturate(grime.a * 2.2 - 0.6);
                glow = _MossGlow.rgb * (moss * smoothstep(0.25, 1.0, patch * (0.35 + 1.3 * grime.b)) * (0.08 + 0.92 * tips * tips));
                return lerp(c, green, moss * 0.94);
            }

            // Triplanar weights in the dungeon's space: sharp, so mostly one projection shows and the blend zones stay narrow.
            float3 TriWeights(float3 normalWS)
            {
                float3 n = abs(mul((float3x3)_DungeonWorldToLocal, normalWS));
                float3 w = n * n * n * n;
                return w / (w.x + w.y + w.z);
            }

            half4 Triplanar(TEXTURE2D_PARAM(tex, smp), float3 p, float3 w, float tile)
            {
                p /= max(tile, 0.01);
                return SAMPLE_TEXTURE2D(tex, smp, p.zy) * w.x + SAMPLE_TEXTURE2D(tex, smp, p.xz + 0.31) * w.y
                    + SAMPLE_TEXTURE2D(tex, smp, p.xy + 0.67) * w.z;
            }

            // patch = a patch of glowing moss (0..1): more of it grows there; glow = its light.
            half3 Grime(half3 albedo, float3 grimeUV, half patch, out half3 glow)
            {
                half4 grime = SAMPLE_TEXTURE2D(_GrimeMap, sampler_GrimeMap, grimeUV.xy);
                return GrimeFrom(albedo, grime, grimeUV.z, patch, glow);
            }

            // Normal map without mesh tangents: the tangent frame comes from how position and UV change on screen.
            half3 BumpedNormal(float3 normalWS, float3 positionWS, float2 uv)
            {
                float3 dpx = ddx(positionWS), dpy = ddy(positionWS);
                float2 dux = ddx(uv), duy = ddy(uv);
                half3 map = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                float3 px = cross(dpy, normalWS), py = cross(normalWS, dpx);
                float3 t = px * dux.x + py * duy.x;
                float3 b = px * dux.y + py * duy.y;
                // px, py keep the screen's handedness: the sign makes t and b point along +u and +v.
                float s = dot(dpx, px) < 0.0 ? -1.0 : 1.0;
                float inv = s * rsqrt(max(max(dot(t, t), dot(b, b)), 1e-20));
                return normalize(t * inv * map.x + b * inv * map.y + normalWS * map.z);
            }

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
                float2 uv = _UseMeshUV > 0.5 ? input.uv
                    : (_DungeonSpace > 0.5 ? DungeonUV(pos.positionWS, normalWS) : BoxUV(input.positionOS.xyz, input.normalOS, _TileSize));
                output.uv = uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                output.wearUV = BoxUV(input.positionOS.xyz, input.normalOS, _WearTile);
                output.grimeUV = GrimeUV(pos.positionWS, normalWS);
                if (_UseMeshUV > 0.5) // custom meshes: their UVs are in metres
                    output.grimeUV.xy = input.uv / max(_GrimeTile, 0.01);
                if (_Dust > 0.001)
                    output.grimeUV.xy = BoxUV(input.positionOS.xyz, input.normalOS, _GrimeTile);

                Light mainLight = GetMainLight();
                output.lighting = mainLight.color * saturate(dot(normalWS, mainLight.direction)) + SampleSH(normalWS);
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 albedo;
                half4 triGrime = 0.5;
                if (_Triplanar > 0.5)
                {
                    float3 p = mul(_DungeonWorldToLocal, float4(input.positionWS, 1.0)).xyz;
                    float3 w = TriWeights(normalize(input.normalWS));
                    albedo = Triplanar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), p, w, _TileSize) * _BaseColor;
                    triGrime = Triplanar(TEXTURE2D_ARGS(_GrimeMap, sampler_GrimeMap), p * 1.0 + 3.7, w, _GrimeTile);
                }
                else
                    albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                if (_WearStrength > 0.001)
                {
                    half2 wear = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, input.wearUV).rg * _WearStrength;
                    albedo.rgb *= 1.0 - wear.g * _WearDark;
                    albedo.rgb = lerp(albedo.rgb, _WearColor.rgb, wear.r);
                }
                half3 mossGlow = 0.0;
                if (_GrimeStrength > 0.001)
                {
                    half patch = 0.0;
                    if (_MossGlow.a > 0.0 && _NextGlowLevel > 0.0)
                        patch = GlowMap(input.positionWS).a;
                    albedo.rgb = _Triplanar > 0.5 ? GrimeFrom(albedo.rgb, triGrime, input.grimeUV.z, patch, mossGlow)
                        : Grime(albedo.rgb, input.grimeUV, patch, mossGlow);
                }
                half3 normalWS = normalize(input.normalWS);
                half dust = 0.0;
                if (_Dust > 0.001)
                {
                    half2 patches = _Triplanar > 0.5 ? triGrime.ga : SAMPLE_TEXTURE2D(_GrimeMap, sampler_GrimeMap, input.grimeUV.xy).ga;
                    half up = normalWS.y;
                    half lies = (_DustFlat > 0.5 ? smoothstep(0.94, 0.98, up) : smoothstep(0.35, 0.95, up)) * (1.0 - 0.8 * patches.x) * lerp(0.55, 1.2, patches.y) + (_DustFlat > 0.5 ? 0.0 : 0.08 * saturate(up + 0.6));
                    lies += _DustFilm * (1.0 - 0.6 * patches.x) * lerp(0.5, 1.3, patches.y);
                    dust = saturate(lies * _Dust) * step(_DustAbove, input.grimeUV.z);
                    albedo.rgb = lerp(albedo.rgb, _DustColor.rgb * lerp(0.75, 1.25, patches.y), dust);
                    albedo.a = lerp(albedo.a, 1.0, dust); // dusty glass is less clear
                }
                if (_BumpScale > 0.001)
                    normalWS = BumpedNormal(normalWS, input.positionWS, input.uv);
                half falloff, beam;
                half3 wand = WandLight(input.positionWS, normalWS, falloff, beam);
                half3 color = albedo.rgb * (input.lighting + wand)
                    + (1.0 - dust) * _SelfLight.rgb * lerp(1.0, (albedo.r + albedo.g + albedo.b) * 1.5, _SelfLightTex);
                if (_EmissionStrength > 0.001)
                    color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, input.uv).rgb * (_EmissionStrength * (1.0 - dust));
                if (_Gloss > 0.001)
                {
                    // A highlight of the wand's light, for metal.
                    float3 toLight = _WandLight.xyz - input.positionWS;
                    float d2 = max(dot(toLight, toLight), 1e-4);
                    float3 l = toLight * rsqrt(d2);
                    float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                    half nh = saturate(dot(normalWS, normalize(l + v)));
                    color += _WandLightColor.rgb * (_Gloss * (1.0 - dust) * lerp(1.0, albedo.a, _GlossMask) * pow(nh, _GlossPower) * (falloff / (1.0 + d2 * 0.3) + beam));
                }
                // Vines and wrought iron hang in the middle of the candles: they catch the light from all sides.
                if (_GlossMask > 0.5)
                    color += albedo.rgb * RoomLightVolume(input.positionWS) * 0.7;
                color = lerp(MixFog(color, input.fogFactor), color, saturate(beam * 2.0) * 0.6);
                color += _WandLightColor.rgb * (falloff * 0.12 * (1.0 - ComputeFogIntensity(input.fogFactor)));
                if (_Abyss > 0.001)
                {
                    half depth = saturate(1.0 + input.grimeUV.z / _Abyss);
                    color *= depth * depth;
                    mossGlow *= depth; // it shines by itself: seen deeper down than the stone
                }
                color += mossGlow;
                return half4(color, _GlossMask > 0.5 ? 1.0 : albedo.a);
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
