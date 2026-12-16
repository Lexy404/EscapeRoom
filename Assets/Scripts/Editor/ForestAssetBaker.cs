using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Bakes the tileable noise textures and URP materials used by the procedural forest and fall chute.
/// Materials are real assets (not created at runtime) so their shaders are guaranteed to be in Android builds.
/// Menu: Tools > Dark Forest > Bake Materials
/// </summary>
public static class ForestAssetBaker
{
    const string TextureFolder = "Assets/Art/Forest/Textures";
    const string MaterialFolder = "Assets/Materials/Forest";
    const string SimpleLit = "Universal Render Pipeline/Simple Lit";
    const string Unlit = "Universal Render Pipeline/Unlit";

    [MenuItem("Tools/Dark Forest/Bake Materials")]
    public static void Bake()
    {
        Directory.CreateDirectory(TextureFolder);
        Directory.CreateDirectory(MaterialFolder);

        var bark = BakeTexture("T_Bark", 256, (x, y) =>
        {
            // Vertical streaks + knots.
            float streak = Fbm(x, y, 32, 4, 4, 0.55f);
            float knots = Fbm(x + 0.37f, y + 0.11f, 8, 8, 3, 0.5f);
            float v = Mathf.Lerp(streak, knots, 0.3f);
            v = Mathf.Pow(v, 1.4f);
            return new Color(0.55f + v * 0.45f, 0.5f + v * 0.42f, 0.45f + v * 0.4f) * (0.55f + v * 0.6f);
        });
        var ground = BakeTexture("T_ForestGround", 256, (x, y) =>
        {
            float moss = Fbm(x, y, 8, 8, 5, 0.55f);
            float dirt = Fbm(x + 0.5f, y + 0.25f, 16, 16, 4, 0.5f);
            float leaves = Mathf.Clamp01((Fbm(x + 0.2f, y + 0.7f, 64, 64, 2, 0.5f) - 0.55f) * 4f);
            var mossCol = new Color(0.28f, 0.36f, 0.24f);
            var dirtCol = new Color(0.36f, 0.3f, 0.24f);
            var leafCol = new Color(0.42f, 0.32f, 0.2f);
            var c = Color.Lerp(dirtCol, mossCol, Mathf.SmoothStep(0.35f, 0.65f, moss));
            c = Color.Lerp(c, leafCol, leaves * 0.6f);
            return c * (0.7f + dirt * 0.6f);
        });
        var rock = BakeTexture("T_Rock", 256, (x, y) =>
        {
            float v = Fbm(x, y, 8, 8, 6, 0.6f);
            float cracks = 1f - Mathf.Clamp01(Mathf.Abs(Fbm(x + 0.3f, y, 4, 4, 4, 0.5f) - 0.5f) * 12f);
            float g = 0.55f + v * 0.5f - cracks * 0.25f;
            return new Color(g, g * 0.98f, g * 1.02f);
        });
        var earth = BakeTexture("T_Earth", 256, (x, y) =>
        {
            float v = Fbm(x, y, 8, 8, 5, 0.55f);
            float pebbles = Mathf.Clamp01((Fbm(x + 0.6f, y + 0.1f, 32, 32, 2, 0.5f) - 0.6f) * 5f);
            var c = Color.Lerp(new Color(0.42f, 0.33f, 0.25f), new Color(0.3f, 0.25f, 0.2f), v);
            return Color.Lerp(c, new Color(0.55f, 0.53f, 0.5f), pebbles * 0.5f);
        });
        var foliage = BakeTexture("T_Foliage", 128, (x, y) =>
        {
            float v = Fbm(x, y, 16, 16, 4, 0.6f);
            return new Color(0.5f + v * 0.5f, 0.55f + v * 0.45f, 0.5f + v * 0.5f);
        });

        // Keep albedo bright: in Linear space dark base colours multiply with dark textures and a dim moon into black on Quest.
        // The night mood comes from the blue moon, ambient and fog instead.
        MakeForest("M_Bark", true, bark, new Color(0.85f, 0.8f, 0.76f), new Vector2(1f, 1f));
        MakeForest("M_BushTwig", true, bark, new Color(0.85f, 0.8f, 0.76f), new Vector2(1f, 1f), UndergrowthFade);
        MakeForest("M_TreeDetail", true, bark, new Color(0.85f, 0.8f, 0.76f), new Vector2(1f, 1f), UndergrowthFade);
        MakeForest("M_Foliage", true, foliage, new Color(0.11f, 0.15f, 0.12f), Vector2.one);
        MakeForest("M_ForestGround", true, ground, Color.white, Vector2.one);
        MakeForest("M_Rock", true, rock, new Color(0.5f, 0.55f, 0.46f), Vector2.one); // dark and mossy (bright rocks read as snow)
        // The chute has no lights to rely on (no additional lights on Quest): it is unlit and fades into dense fog.
        MakeUnlit("M_ChuteEarth", new Color(0.5f, 0.42f, 0.36f), earth);
        MakeUnlit("M_ChuteRoots", new Color(0.2f, 0.16f, 0.12f), bark);
        MakeLit("M_DungeonCeiling", rock, new Color(0.75f, 0.72f, 0.7f), Vector2.one);
        MakeUnlit("M_GlowFungus", new Color(0.22f, 0.62f, 0.5f));
        MakeUnlit("M_Eyes", new Color(1f, 0.72f, 0.22f));

        // Undergrowth: x = colour variation (fresh green -> dry olive), y = base (dark) -> tip (light).
        var plant = BakeTexture("T_Plant", 64, (x, y) =>
        {
            var fresh = new Color(0.2f, 0.42f, 0.38f);   // blue-green
            var dry = new Color(0.34f, 0.46f, 0.4f);
            var c = Color.Lerp(fresh, dry, x * x);
            return c * Mathf.Lerp(0.45f, 1.05f, Mathf.SmoothStep(0f, 1f, y));
        }, clamp: true);
        MakeForest("M_Grass", true, plant, new Color(0.85f, 0.9f, 0.8f), Vector2.one);
        MakeForest("M_Fern", true, plant, new Color(0.72f, 0.85f, 0.7f), Vector2.one);
        // Gradients along the mushroom (foot, stem, cap, rim, gills), see Flora.AddMushroom; drawn outside Unity.
        var mushroom = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/T_Mushroom.png");
        var mushroomGlow = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/T_MushroomGlow.png");
        MakeForest("M_MushroomCap", true, mushroom, new Color(0.95f, 0.88f, 0.8f), Vector2.one);
        MakeForest("M_MushroomStem", true, mushroom, new Color(0.95f, 0.88f, 0.8f), Vector2.one);
        MakeForest("M_GlowMushroomTeal", false, mushroomGlow, new Color(0.35f, 0.95f, 0.78f), Vector2.one);
        MakeForest("M_GlowMushroomBlue", false, mushroomGlow, new Color(0.42f, 0.62f, 1f), Vector2.one);
        MakeUnlit("M_ChuteRock", new Color(0.42f, 0.39f, 0.36f), rock);
        MakeUnlit("M_Bat", new Color(0.05f, 0.045f, 0.05f));
        MakeForest("M_BushLeaf", true, plant, new Color(0.55f, 0.75f, 0.72f), Vector2.one);
        MakeForest("M_Broadleaf", true, plant, new Color(0.7f, 0.9f, 0.82f), Vector2.one);
        MakeForest("M_GlowFlowerViolet", false, null, new Color(0.78f, 0.52f, 1f), Vector2.one);
        MakeForest("M_GlowFlowerGold", false, null, new Color(1f, 0.82f, 0.42f), Vector2.one);
        MakeForest("M_GlowFlowerPink", false, null, new Color(1f, 0.52f, 0.78f), Vector2.one);

        // Full moon (alpha) and its halo (additive); both use the fog-free EscapeRoom/SkyGlow shader.
        var moon = BakeTexture("T_Moon", 512, (x, y) =>
        {
            float dx = x - 0.5f, dy = y - 0.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 0.48f;
            float alpha = Mathf.Clamp01((1f - d) * 60f);
            float maria = Mathf.SmoothStep(0.5f, 0.62f, Fbm(x, y, 4, 4, 4, 0.5f));
            float detail = Fbm(x + 0.3f, y + 0.7f, 24, 24, 3, 0.5f);
            float limb = 0.75f + 0.25f * Mathf.Sqrt(Mathf.Max(0f, 1f - d * d));
            float v = (0.93f - maria * 0.3f + (detail - 0.5f) * 0.18f) * limb;
            return new Color(v * 0.96f, v * 0.97f, v, alpha);
        }, clamp: true, alpha: true);
        var halo = BakeTexture("T_MoonHalo", 128, (x, y) =>
        {
            float dx = x - 0.5f, dy = y - 0.5f;
            float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 2f);
            float g = Mathf.Pow(1f - r, 2.4f) * 0.5f + Mathf.Pow(1f - r, 10f) * 0.5f;
            return new Color(0.6f * g, 0.7f * g, 0.95f * g, 1f);
        }, clamp: true);
        MakeSky("M_Moon", moon, new Color(1f, 0.98f, 0.92f), additive: false, queue: 2950);
        // Moving mist: tileable wispy noise and a soft puff, both white with the shape in alpha.
        var mistNoise = BakeTexture("T_MistNoise", 128, (x, y) =>
        {
            float v = Fbm(x, y, 4, 4, 5, 0.55f);
            float wisps = Fbm(x + 0.37f, y * 0.5f + 0.1f, 8, 4, 3, 0.5f);
            return new Color(1f, 1f, 1f, Mathf.SmoothStep(0.42f, 0.85f, v * 0.7f + wisps * 0.3f));
        }, alpha: true);
        var mistPuff = BakeTexture("T_MistPuff", 128, (x, y) =>
        {
            float dx = x - 0.5f, dy = y - 0.5f;
            float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 2f);
            float n = Fbm(x, y, 4, 4, 4, 0.5f);
            float a = Mathf.Pow(1f - r, 1.6f) * Mathf.Lerp(0.5f, 1f, n);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a * 1.3f));
        }, clamp: true, alpha: true);
        MakeMist("M_GroundMist", mistNoise, mistNoise, new Color(0.7f, 0.76f, 0.88f, 0.3f), worldUV: true,
            scrollA: new Vector2(0.03f, 0.012f), scrollB: new Vector2(-0.018f, 0.03f), nearFade: new Vector2(0.3f, 1.5f));
        MakeMist("M_MistPuff", mistPuff, mistNoise, new Color(0.72f, 0.78f, 0.9f, 0.5f), worldUV: false,
            scrollA: Vector2.zero, scrollB: new Vector2(0.05f, 0.03f), nearFade: new Vector2(1.5f, 2.5f));

        MakeSky("M_MoonHalo", halo, new Color(1.6f, 1.6f, 1.6f, 1f), additive: true, queue: 2949);

        AssetDatabase.SaveAssets();
        Debug.Log("[ForestAssetBaker] Forest textures and materials baked.");
    }

    // ------------------------------------------------------------ materials

    static Material LoadOrCreate(string name, string shaderName)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find(shaderName);
        if (mat == null)
        {
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }
        return mat;
    }

    static void MakeLit(string name, Texture2D tex, Color color, Vector2 tiling, Color? emission = null)
    {
        var mat = LoadOrCreate(name, SimpleLit);
        mat.SetTexture("_BaseMap", tex);
        mat.SetTextureScale("_BaseMap", tiling);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.08f);
        // Simple Lit: _SpecularHighlights is an enum (0 = specular ON, 1 = no specular).
        // The specular path with a black _SpecColor rendered pure black on Quest (Adreno, half precision).
        mat.SetFloat("_SpecularHighlights", 1f);
        mat.SetColor("_SpecColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        mat.DisableKeyword("_SPECULAR_COLOR");
        mat.DisableKeyword("_SPECGLOSSMAP");
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", emission.Value);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }
        EditorUtility.SetDirty(mat);
    }

    /// <summary>
    /// Forest surfaces use EscapeRoom/ForestLit: Lambert like Simple Lit without specular, plus the spawn fade
    /// that lets streamed chunks emerge from the fog. lit = false: unlit glowing plants.
    /// </summary>
    // Distance fades (m): undergrowth streams in at ~16 m, trees/ground/props at ~30 m.
    static readonly Vector2 UndergrowthFade = new Vector2(10.5f, 15.5f);
    static readonly Vector2 FarFade = new Vector2(25f, 29.5f);

    static void MakeForest(string name, bool lit, Texture2D tex, Color color, Vector2 tiling)
    {
        bool far = name == "M_Bark" || name == "M_Foliage" || name == "M_ForestGround" || name == "M_Rock";
        MakeForest(name, lit, tex, color, tiling, far ? FarFade : UndergrowthFade);
    }

    static void MakeForest(string name, bool lit, Texture2D tex, Color color, Vector2 tiling, Vector2 fadeDistance)
    {
        var mat = LoadOrCreate(name, "EscapeRoom/ForestLit");
        mat.shaderKeywords = new string[0];
        mat.SetTexture("_BaseMap", tex);
        mat.SetTextureScale("_BaseMap", tiling);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Lit", lit ? 1f : 0f);
        mat.SetFloat("_FadeDuration", 2.5f);
        mat.SetVector("_FadeDistance", new Vector4(fadeDistance.x, fadeDistance.y, 0f, 0f));
        // Undergrowth fades by dithering (truly invisible against the light, misty ground);
        // far things (trees, ground, rocks) fade into the fog colour, which is what is behind them anyway.
        bool dither = fadeDistance == UndergrowthFade;
        mat.SetFloat("_DitherFade", dither ? 1f : 0f);
        mat.SetFloat("_AlphaToMask", dither ? 1f : 0f);
        if (dither)
            mat.EnableKeyword("_DITHER_FADE");
        else
            mat.DisableKeyword("_DITHER_FADE");
        EditorUtility.SetDirty(mat);
    }

    static void MakeMist(string name, Texture2D shape, Texture2D detail, Color color, bool worldUV, Vector2 scrollA, Vector2 scrollB, Vector2 nearFade)
    {
        var mat = LoadOrCreate(name, "EscapeRoom/Mist");
        mat.SetTexture("_BaseMap", shape);
        mat.SetTexture("_DetailMap", detail);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_WorldUV", worldUV ? 1f : 0f);
        mat.SetFloat("_WorldScale", 0.06f);
        mat.SetVector("_ScrollA", scrollA);
        mat.SetVector("_ScrollB", scrollB);
        mat.SetFloat("_DetailScale", worldUV ? 1.7f : 1.3f);
        mat.SetFloat("_DetailStrength", worldUV ? 0.6f : 0.5f);
        mat.SetFloat("_NearFadeStart", nearFade.x);
        mat.SetFloat("_NearFadeRange", nearFade.y);
        EditorUtility.SetDirty(mat);
    }

    static void MakeSky(string name, Texture2D tex, Color color, bool additive, int queue)
    {
        var mat = LoadOrCreate(name, "EscapeRoom/SkyGlow");
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_SrcBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.renderQueue = queue;
        EditorUtility.SetDirty(mat);
    }

    static void MakeUnlit(string name, Color color, Texture2D tex = null)
    {
        var mat = LoadOrCreate(name, Unlit);
        mat.shaderKeywords = new string[0]; // drop leftovers from an earlier Simple Lit version
        mat.SetColor("_BaseColor", color);
        mat.SetTexture("_BaseMap", tex);
        EditorUtility.SetDirty(mat);
    }

    // ------------------------------------------------------------ textures

    static Texture2D BakeTexture(string name, int size, System.Func<float, float, Color> shade, bool clamp = false, bool alpha = false)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var c = shade((float)x / size, (float)y / size);
                if (!alpha)
                    c.a = 1f;
                pixels[y * size + x] = c;
            }
        tex.SetPixels(pixels);
        tex.Apply();

        string path = $"{TextureFolder}/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.sRGBTexture = true;
        importer.alphaIsTransparency = alpha;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Tileable fractal value noise in [0,1]. periodX/Y = lattice cells across the texture.</summary>
    static float Fbm(float u, float v, int periodX, int periodY, int octaves, float persistence)
    {
        float sum = 0f, amp = 1f, norm = 0f;
        int px = periodX, py = periodY;
        for (int o = 0; o < octaves; o++)
        {
            sum += ValueNoise(u * px, v * py, px, py) * amp;
            norm += amp;
            amp *= persistence;
            px *= 2;
            py *= 2;
        }
        return sum / norm;
    }

    static float ValueNoise(float x, float y, int px, int py)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Hash(x0, y0, px, py), b = Hash(x0 + 1, y0, px, py);
        float c = Hash(x0, y0 + 1, px, py), d = Hash(x0 + 1, y0 + 1, px, py);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static float Hash(int x, int y, int px, int py)
    {
        x = ((x % px) + px) % px;
        y = ((y % py) + py) % py;
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + px * 2246822519u);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }
}
