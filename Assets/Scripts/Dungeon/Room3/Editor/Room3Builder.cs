#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds room 3 ("The Prophecy Laboratory") from code: its materials and textures, the Aguamenti lectern variant,
/// Room3.prefab and the dev scene Room3_Dev.unity. It writes ONLY to the new room 3 paths (see <see cref="Allowed"/>)
/// and never saves any other asset or scene. EscapeRoom_Main is opened additively and read-only, only to copy the
/// player rig, and is closed again without saving.
/// </summary>
public static class Room3Builder
{
    const string MatDir = "Assets/Materials/Dungeon/Room3";
    const string TexDir = MatDir + "/Textures";
    const string RoomPrefabPath = "Assets/Prefabs/Dungeon/Room3.prefab";
    const string VariantPath = "Assets/Prefabs/Dungeon/Puzzle/SpellBookLectern_Aguamenti.prefab";
    const string DevScenePath = "Assets/Scenes/Room3_Dev.unity";
    const string MainScenePath = "Assets/Scenes/EscapeRoom_Main.unity";
    const string AudioDir = "Assets/Audio/Dungeon/Room3";

    static readonly string[] Allowed = { MatDir + "/", AudioDir + "/", RoomPrefabPath, VariantPath, DevScenePath };

    static void Guard(string path)
    {
        foreach (var a in Allowed)
            if (path == a || (a.EndsWith("/") && path.StartsWith(a)))
                return;
        throw new System.InvalidOperationException("[Room3Builder] Refusing to write outside the room 3 paths: " + path);
    }

    // ================================================================ menu

    [MenuItem("EscapeRoom/Room 3/Build Everything")]
    public static void BuildEverything()
    {
        foreach (var s in OpenScenes())
            if (s.isDirty)
            {
                EditorUtility.DisplayDialog("Room 3", "Save or discard the changes in the open scene first.", "OK");
                throw new System.InvalidOperationException("[Room3Builder] An open scene has unsaved changes: " + s.path);
            }
        BuildAssets();
        BuildLecternVariant();
        BuildRoomAndDevScene();
        Debug.Log("[Room3Builder] Done: " + RoomPrefabPath + ", " + VariantPath + ", " + DevScenePath);
    }

    [MenuItem("EscapeRoom/Room 3/Build Assets Only")]
    public static void BuildAssetsMenu() => BuildAssets();

    static IEnumerable<Scene> OpenScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            yield return SceneManager.GetSceneAt(i);
    }

    // ================================================================ assets

    static Material s_Glass, s_Mist, s_Decor, s_Beam, s_BrazierFire, s_IncendioFlame, s_Water, s_ThickWeb, s_Runes,
        s_Gesture, s_Parchment, s_Ember, s_NotesHalo;
    static Material[] s_NotesInks = new Material[3];
    static Material s_Wall, s_Floor, s_Ceiling, s_DoorFrame, s_Stone, s_Iron, s_Rusty, s_Wood, s_Coal, s_DoorGlow, s_Shard;

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        var parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static T Load<T>(string path) where T : Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null)
            Debug.LogWarning("[Room3Builder] Missing asset: " + path);
        return a;
    }

    public static void BuildAssets()
    {
        EnsureFolder(MatDir);
        EnsureFolder(TexDir);

        var flame = Load<Texture2D>("Assets/Art/Dungeon/Textures/T_CandleFlame.png");
        var soft = Load<Texture2D>("Assets/Art/Dungeon/Textures/T_SoftGlow.png");
        var gestureTex = SaveTexture("T_Gesture_Aguamenti", 256, 256, GesturePixels);
        var runesTex = SaveTexture("T_LockRunes", 256, 256, RunesPixels);
        var beamTex = SaveTexture("T_BeamStrip", 64, 32, BeamPixels);
        var parchmentTex = SaveTexture("T_Parchment", 256, 192, ParchmentPixels);

        var glow = Shader.Find("EscapeRoom/Glow");
        var stone = Shader.Find("EscapeRoom/DungeonStone");

        var potion = Load<Material>("Assets/Materials/Dungeon/Potions/M_Potion_Glass.mat");
        s_Glass = SaveMaterial("M_ProphecyOrb_Glass", potion != null ? new Material(potion) : new Material(stone), m =>
        {
            m.SetColor("_BaseColor", new Color(0.75f, 0.85f, 0.95f, 0.45f));
            // Only the 8 prophecy orbs use this real transparent glass shell. No self light: from afar it does not glow
            // at all; only the core inside lights up when the player's head comes close (ProphecyOrb.Proximity).
            m.SetColor("_SelfLight", new Color(0f, 0f, 0f, 0f));
            if (m.HasProperty("_Gloss"))
                m.SetFloat("_Gloss", 1.4f);
        });
        // The glowing core of a prophecy orb (ProphecyOrb drives the same colour at runtime: coreIdle).
        // Off (black on the additive glow) until ProphecyOrb drives it by proximity.
        s_Mist = SaveMaterial("M_ProphecyOrb_Mist", new Material(glow), m => SetGlow(m, soft, new Color(0f, 0f, 0f)));
        // Plain orbs: smoky silver-slate glass (#6C7884), clearly visible on the shelves by the room's fill light, yet
        // never glowing: self light 0, no emission, no light of their own; the wand light gives them a glossy glint.
        s_Decor = SaveMaterial("M_ProphecyOrb_Decor", new Material(stone), m =>
        {
            m.SetColor("_BaseColor", new Color(0x6C / 255f, 0x78 / 255f, 0x84 / 255f, 1f));
            m.SetColor("_SelfLight", new Color(0f, 0f, 0f, 0f));
            m.SetFloat("_SelfLightTex", 0f);
            m.SetFloat("_EmissionStrength", 0f);
            m.SetFloat("_Gloss", 1.2f);
            m.SetFloat("_GlossPower", 48f);
            m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        });
        s_Beam = SaveMaterial("M_ProphecyBeam", new Material(glow), m => SetGlow(m, beamTex, new Color(0.65f, 0.85f, 1f)));
        // Brazier flames: brighter than a candle (HDR colour on the additive glow), so they read as real fire.
        s_BrazierFire = SaveMaterial("M_BrazierFire", new Material(glow), m => SetGlow(m, flame, new Color(2.2f, 1.05f, 0.35f)));
        s_IncendioFlame = SaveMaterial("M_IncendioFlame", new Material(glow), m => SetGlow(m, flame, new Color(1f, 0.55f, 0.2f)));
        s_Ember = SaveMaterial("M_Ember", new Material(glow), m => SetGlow(m, soft, new Color(1f, 0.45f, 0.12f)));
        s_Water = SaveMaterial("M_AguamentiWater", new Material(glow), m => SetGlow(m, soft, new Color(0.3f, 0.6f, 1f)));
        var cobweb = Load<Material>("Assets/Materials/Dungeon/Props/M_Cobweb.mat");
        s_ThickWeb = SaveMaterial("M_ThickCobweb", cobweb != null ? new Material(cobweb) : new Material(stone), m =>
        {
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", new Color(0.78f, 0.78f, 0.74f, 0.95f));
        });
        s_Runes = SaveMaterial("M_LockRunes", new Material(glow), m => SetGlow(m, runesTex, new Color(0.25f, 0.12f, 0.03f)));
        var ink = Load<Material>("Assets/Materials/Dungeon/Crystal/M_HiddenInk.mat");
        // Each note carries its own line of Voldemort's riddle in real Hebrew type (right to left), in hidden ink
        // that Lumos brings out: bright emerald (additive) over the warm, darker paper.
        for (int i = 0; i < NoteTexts.Length; i++)
        {
            string text = NoteTexts[i];
            var noteTex = SaveTexture("T_VoldemortNote_" + (i + 1), 1024, 768, (w, h) => HebrewNotePixels(text, w, h));
            s_NotesInks[i] = SaveMaterial("M_HiddenInk_Note_" + (i + 1), ink != null ? new Material(ink) : new Material(Shader.Find("EscapeRoom/RevealInk")), m =>
            {
                m.SetTexture("_BaseMap", noteTex);
                m.SetTextureScale("_BaseMap", Vector2.one);
                m.SetTextureOffset("_BaseMap", Vector2.zero);
                // Bright green-gold ink: additive, so it stands out clearly on the darker aged parchment under Lumos.
                m.SetColor("_BaseColor", new Color(0.9f, 1.9f, 1.05f, 1f));
            });
        }
        s_Gesture = SaveMaterial("M_Gesture_Aguamenti", new Material(glow), m => SetGlow(m, gestureTex, new Color(0.35f, 0.7f, 1f)));
        // Aged, mid-brown paper: still catches the eye from the entrance in the room's fill light (a soft warm glow
        // from inside the texture), yet dark enough that the revealed ink reads with strong contrast under Lumos.
        s_Parchment = SaveMaterial("M_Parchment", new Material(stone), m =>
        {
            m.SetTexture("_BaseMap", parchmentTex);
            m.SetFloat("_UseMeshUV", 1f);
            m.SetColor("_BaseColor", new Color(0.58f, 0.47f, 0.33f, 1f));
            m.SetColor("_SelfLight", new Color(0.24f, 0.17f, 0.09f, 0f));
            m.SetFloat("_SelfLightTex", 1f);
            m.SetFloat("_Gloss", 0.15f);
        });
        // A faint warm pool of light on the wall around the notes (as if from the candles below), so the eye finds
        // them in the dark. The dungeon shaders take no Unity point lights (Quest), so it is a soft additive glow.
        s_NotesHalo = SaveMaterial("M_NotesHalo", new Material(glow), m => SetGlow(m, soft, new Color(0.30f, 0.17f, 0.05f)));

        // Room 3's own copies of the dungeon's surface materials, on EscapeRoom/Room3Stone (DungeonStone + the room's
        // local point lights: brazier fire, notes, shelves). The shared materials are only read, never changed.
        var room3Stone = Shader.Find("EscapeRoom/Room3Stone");
        Material Room3Copy(string name, string sharedPath, System.Action<Material> extra = null)
        {
            var shared = Load<Material>(sharedPath);
            return SaveMaterial(name, shared != null ? new Material(shared) : new Material(stone), m =>
            {
                if (room3Stone != null && m.shader != null && (m.shader.name == "EscapeRoom/DungeonStone" || shared == null))
                    m.shader = room3Stone;
                extra?.Invoke(m);
            });
        }
        Room3Copy("M_R3_Wall", "Assets/Materials/Dungeon/M_DungeonWall.mat");
        Room3Copy("M_R3_Floor", "Assets/Materials/Dungeon/M_DungeonFloor.mat");
        Room3Copy("M_R3_Ceiling", "Assets/Materials/Dungeon/M_DungeonCeiling.mat");
        Room3Copy("M_R3_DoorFrame", "Assets/Materials/Dungeon/Door/M_DoorFrame.mat");
        Room3Copy("M_R3_Stone", "Assets/Materials/Dungeon/M_PlainStone.mat");
        Room3Copy("M_R3_Iron", "Assets/Materials/Dungeon/M_DungeonIron.mat");
        Room3Copy("M_R3_Rusty", "Assets/Materials/Dungeon/M_RustyIron.mat");
        Room3Copy("M_R3_Wood", "Assets/Materials/Dungeon/M_DungeonWood.mat", m =>
        {
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", new Color(0.36f, 0.25f, 0.16f, 1f));
        });
        // The braziers' bed of coals: near black, its glow (_SelfLight) breathes with the fire (Brazier.bowl).
        Room3Copy("M_R3_Coals", "Assets/Materials/Dungeon/M_PlainStone.mat", m =>
        {
            m.SetColor("_BaseColor", new Color(0.09f, 0.07f, 0.06f, 1f));
            m.SetColor("_SelfLight", new Color(0f, 0f, 0f, 0f));
            m.SetFloat("_SelfLightTex", 1f);
        });
        // Broken prophecy glass on the floor: the same smoky glass as the plain orbs.
        s_Shard = SaveMaterial("M_R3_Shard", new Material(room3Stone != null ? room3Stone : stone), m =>
        {
            m.SetColor("_BaseColor", new Color(0.55f, 0.62f, 0.70f, 1f));
            m.SetFloat("_Gloss", 2.2f);
            m.SetFloat("_GlossPower", 60f);
        });
        // A cold, faint glow around the corner of the exit corridor: something lies further on (room 4).
        s_DoorGlow = SaveMaterial("M_R3_CorridorGlow", new Material(glow), m => SetGlow(m, soft, new Color(0.05f, 0.09f, 0.16f)));
        // Plain orbs: OPAQUE (cheap on Quest 2), styled as dusty smoked blue-grey / slate glass. Never glowing (no self
        // light, no emission, no proximity glow, no text, no sound): a tight, strong specular sheen catches the warm shelf
        // and fire lights, so from a distance they read as glass.
        if (room3Stone != null)
            s_Decor = SaveMaterial("M_ProphecyOrb_Decor", new Material(room3Stone), m =>
            {
                m.SetColor("_BaseColor", new Color(0x6E / 255f, 0x7E / 255f, 0x90 / 255f, 1f));
                m.SetColor("_SelfLight", new Color(0f, 0f, 0f, 0f));
                m.SetFloat("_SelfLightTex", 0f);
                m.SetFloat("_EmissionStrength", 0f);
                m.SetFloat("_Gloss", 3.2f);
                m.SetFloat("_GlossPower", 64f);
                m.DisableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            });
        AssetDatabase.SaveAssets();
        ConfigureProphecyAudio();
        LoadExisting();
    }

    /// <summary>The recorded Hebrew prophecies: mono, Vorbis, kept compressed in memory (small on Quest).</summary>
    static void ConfigureProphecyAudio()
    {
        if (!AssetDatabase.IsValidFolder(AudioDir))
            return;
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            Guard(path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.8f;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
            importer.loadInBackground = false;
            importer.SaveAndReimport();
        }
    }

    static AudioClip ProphecyClip(string orbName)
    {
        var path = AudioDir + "/Prophecy_" + orbName + ".wav";
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null)
            Debug.LogWarning("[Room3Builder] Missing prophecy recording: " + path);
        return clip;
    }

    static void LoadExisting()
    {
        s_Wall = Load<Material>("Assets/Materials/Dungeon/M_DungeonWall.mat");
        s_Floor = Load<Material>("Assets/Materials/Dungeon/M_DungeonFloor.mat");
        s_Ceiling = Load<Material>("Assets/Materials/Dungeon/M_DungeonCeiling.mat");
        s_DoorFrame = Load<Material>("Assets/Materials/Dungeon/Door/M_DoorFrame.mat");
        s_Stone = Load<Material>("Assets/Materials/Dungeon/M_PlainStone.mat");
        s_Iron = Load<Material>("Assets/Materials/Dungeon/M_DungeonIron.mat");
        s_Rusty = Load<Material>("Assets/Materials/Dungeon/M_RustyIron.mat");
    }

    static void SetGlow(Material m, Texture tex, Color c)
    {
        m.SetTexture("_MainTex", tex);
        m.SetColor("_Color", c);
    }

    static Material SaveMaterial(string name, Material fresh, System.Action<Material> setup)
    {
        var path = MatDir + "/" + name + ".mat";
        Guard(path);
        fresh.name = name;
        setup(fresh);
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.shader = fresh.shader;
            existing.CopyPropertiesFromMaterial(fresh);
            existing.renderQueue = fresh.renderQueue;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(fresh);
            return existing;
        }
        AssetDatabase.CreateAsset(fresh, path);
        return fresh;
    }

    delegate float PixelFn(float u, float v);

    static Texture2D SaveTexture(string name, int w, int h, System.Func<int, int, Color32[]> make)
    {
        var path = TexDir + "/" + name + ".png";
        Guard(path);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(make(w, h));
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Alpha = coverage; RGB white (the shaders tint it).</summary>
    class Canvas
    {
        public readonly int W, H;
        public readonly float[] A;
        public Canvas(int w, int h) { W = w; H = h; A = new float[w * h]; }

        public void Dot(float x, float y, float r, float strength = 1f)
        {
            int x0 = Mathf.Max(0, (int)(x - r - 1)), x1 = Mathf.Min(W - 1, (int)(x + r + 1));
            int y0 = Mathf.Max(0, (int)(y - r - 1)), y1 = Mathf.Min(H - 1, (int)(y + r + 1));
            for (int j = y0; j <= y1; j++)
                for (int i = x0; i <= x1; i++)
                {
                    float d = Mathf.Sqrt((i - x) * (i - x) + (j - y) * (j - y));
                    float a = Mathf.Clamp01(r + 0.5f - d) * strength;
                    int k = j * W + i;
                    A[k] = Mathf.Max(A[k], a);
                }
        }

        public void Line(Vector2 a, Vector2 b, float r, float strength = 1f)
        {
            int steps = Mathf.Max(2, (int)(Vector2.Distance(a, b) / Mathf.Max(0.5f, r * 0.5f)));
            for (int s = 0; s <= steps; s++)
            {
                var p = Vector2.Lerp(a, b, s / (float)steps);
                Dot(p.x, p.y, r, strength);
            }
        }

        public Color32[] ToPixels()
        {
            var px = new Color32[W * H];
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(A[i]) * 255));
            return px;
        }
    }

    /// <summary>Three scraps of hurried, slanted scrawl (one per note quad; each quad shows the whole sheet).</summary>
    static Color32[] NotesPixels(int w, int h)
    {
        var c = new Canvas(w, h);
        var rnd = new System.Random(1931);
        int rows = 6;
        for (int row = 0; row < rows; row++)
        {
            float y = h * (0.86f - row * 0.14f);
            float x = w * 0.08f + (float)rnd.NextDouble() * 20f;
            float end = w * (0.92f - (row == rows - 1 ? 0.35f : 0f));
            var prev = new Vector2(x, y);
            while (x < end)
            {
                // A "word": a few jagged loops, then a gap.
                int letters = 2 + rnd.Next(5);
                for (int l = 0; l < letters && x < end; l++)
                {
                    x += 6f + (float)rnd.NextDouble() * 8f;
                    float up = (float)(rnd.NextDouble() * 2 - 1) * 14f + (rnd.Next(5) == 0 ? 18f : 0f);
                    var p = new Vector2(x, y + up);
                    c.Line(prev, p, 2.8f);
                    prev = p;
                }
                x += 10f + (float)rnd.NextDouble() * 12f;
                prev = new Vector2(x, y + (float)(rnd.NextDouble() * 2 - 1) * 4f);
            }
            if (rnd.Next(3) == 0)
                c.Line(new Vector2(w * 0.1f, y - 16f), new Vector2(w * 0.6f, y - 12f), 2.2f, 0.9f); // an angry underline
        }
        // A crossed-out triangle of question marks in the corner.
        c.Line(new Vector2(w * 0.7f, h * 0.08f), new Vector2(w * 0.9f, h * 0.2f), 3f);
        c.Line(new Vector2(w * 0.7f, h * 0.2f), new Vector2(w * 0.9f, h * 0.08f), 3f);
        return c.ToPixels();
    }

    /// <summary>Old paper: warm, mottled, with darker scorched edges, a few stains and faint ruled lines (opaque).</summary>
    static Color32[] ParchmentPixels(int w, int h)
    {
        var px = new Color32[w * h];
        var rnd = new System.Random(77);
        var stains = new Vector3[6];
        for (int i = 0; i < stains.Length; i++)
            stains[i] = new Vector3((float)rnd.NextDouble() * w, (float)rnd.NextDouble() * h, 10f + (float)rnd.NextDouble() * 28f);
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float u = (i + 0.5f) / w, v = (j + 0.5f) / h;
                float mottle = Mathf.PerlinNoise(u * 7f, v * 7f) * 0.6f + Mathf.PerlinNoise(u * 23f + 5f, v * 23f) * 0.4f;
                var c = Color.Lerp(new Color(0.74f, 0.63f, 0.45f), new Color(0.90f, 0.82f, 0.64f), mottle);
                // Scorched, ragged edges.
                float edge = Mathf.Min(Mathf.Min(u, 1f - u) * w / h, Mathf.Min(v, 1f - v));
                edge += (Mathf.PerlinNoise(u * 18f, v * 18f + 3f) - 0.5f) * 0.05f;
                c = Color.Lerp(new Color(0.28f, 0.18f, 0.09f), c, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge - 0.01f) / 0.09f)));
                foreach (var s in stains)
                {
                    float d = Vector2.Distance(new Vector2(i, j), new Vector2(s.x, s.y));
                    if (d < s.z)
                        c = Color.Lerp(c, c * new Color(0.82f, 0.74f, 0.62f), 0.5f * (1f - d / s.z));
                }
                // Faint ruled lines.
                float line = Mathf.Abs(Mathf.Repeat(v * 9f, 1f) - 0.5f);
                if (line < 0.025f && edge > 0.08f)
                    c *= 0.93f;
                px[j * w + i] = new Color(c.r, c.g, c.b, 1f);
            }
        return px;
    }

    /// <summary>The Aguamenti gesture: a wave with a falling drop.</summary>
    static Color32[] GesturePixels(int w, int h)
    {
        var c = new Canvas(w, h);
        Vector2 prev = Vector2.zero;
        for (int i = 0; i <= 80; i++)
        {
            float t = i / 80f;
            var p = new Vector2(w * (0.12f + 0.76f * t), h * (0.55f + 0.16f * Mathf.Sin(t * Mathf.PI * 3f)));
            if (i > 0)
                c.Line(prev, p, 4f);
            prev = p;
        }
        for (int i = 0; i < 24; i++)
        {
            float a = i / 24f * Mathf.PI * 2f;
            c.Dot(w * 0.5f + Mathf.Cos(a) * 14f, h * 0.22f + Mathf.Sin(a) * 14f - Mathf.Max(0f, Mathf.Sin(a)) * 8f, 3f);
        }
        c.Line(new Vector2(w * 0.5f, h * 0.48f), new Vector2(w * 0.5f, h * 0.36f), 3f, 0.7f);
        return c.ToPixels();
    }

    /// <summary>A ring of eight runes around an eye: the seal on the door.</summary>
    static Color32[] RunesPixels(int w, int h)
    {
        var c = new Canvas(w, h);
        var center = new Vector2(w * 0.5f, h * 0.5f);
        for (int i = 0; i < 96; i++)
        {
            float a0 = i / 96f * Mathf.PI * 2f, a1 = (i + 1) / 96f * Mathf.PI * 2f;
            c.Line(center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * w * 0.45f, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * w * 0.45f, 2.5f);
            c.Line(center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * w * 0.3f, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * w * 0.3f, 1.8f);
        }
        var rnd = new System.Random(8);
        for (int r = 0; r < 8; r++)
        {
            float a = r / 8f * Mathf.PI * 2f;
            var p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * w * 0.375f;
            var prev = p + new Vector2((float)rnd.NextDouble() * 12 - 6, (float)rnd.NextDouble() * 12 - 6);
            for (int s = 0; s < 3; s++)
            {
                var next = p + new Vector2((float)rnd.NextDouble() * 16 - 8, (float)rnd.NextDouble() * 16 - 8);
                c.Line(prev, next, 2f);
                prev = next;
            }
        }
        for (int i = 0; i <= 40; i++)
        {
            float t = i / 40f * Mathf.PI;
            c.Dot(center.x + Mathf.Cos(t) * w * 0.15f, center.y + Mathf.Sin(t) * h * 0.07f, 2f);
            c.Dot(center.x + Mathf.Cos(t) * w * 0.15f, center.y - Mathf.Sin(t) * h * 0.07f, 2f);
        }
        c.Dot(center.x, center.y, w * 0.04f);
        return c.ToPixels();
    }

    /// <summary>A soft strip: bright core across V, fading to the edges (Glow multiplies rgb by alpha).</summary>
    static Color32[] BeamPixels(int w, int h)
    {
        var px = new Color32[w * h];
        for (int j = 0; j < h; j++)
        {
            float v = (j + 0.5f) / h * 2f - 1f;
            float a = Mathf.Exp(-v * v * 5f) * 0.6f + Mathf.Exp(-v * v * 40f) * 0.4f;
            for (int i = 0; i < w; i++)
                px[j * w + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
        }
        return px;
    }

    // ================================================================ helpers

    static void SetProps(Object target, params (string name, object value)[] props)
    {
        var so = new SerializedObject(target);
        foreach (var (name, value) in props)
        {
            var p = so.FindProperty(name);
            if (p == null)
            {
                Debug.LogWarning($"[Room3Builder] {target.GetType().Name} has no field '{name}'.");
                continue;
            }
            switch (value)
            {
                case null: p.objectReferenceValue = null; break;
                case float f: p.floatValue = f; break;
                case int i: p.intValue = i; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Color c: p.colorValue = c; break;
                case Vector3 v: p.vector3Value = v; break;
                case Object o: p.objectReferenceValue = o; break;
                case string[] texts:
                    p.arraySize = texts.Length;
                    for (int k = 0; k < texts.Length; k++)
                        p.GetArrayElementAtIndex(k).stringValue = texts[k];
                    break;
                case System.Collections.IList list:
                    p.arraySize = list.Count;
                    for (int k = 0; k < list.Count; k++)
                        p.GetArrayElementAtIndex(k).objectReferenceValue = (Object)list[k];
                    break;
                default: Debug.LogWarning("[Room3Builder] Unsupported value for " + name); break;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Rec(Object o)
    {
        if (o != null && PrefabUtility.IsPartOfPrefabInstance(o))
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }

    static GameObject Group(string name, Transform parent, Vector3 pos = default, Vector3 euler = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        return go;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat,
        bool keepCollider, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        if (!keepCollider)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        var r = go.GetComponent<MeshRenderer>();
        if (mat != null)
            r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static GameObject MeshObject(string name, Transform parent, string meshPath, Material mat, Vector3 pos, bool collider)
    {
        var go = Group(name, parent, pos);
        var mesh = Load<Mesh>(meshPath);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (collider && mesh != null)
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    static GameObject Place(string prefabPath, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f, string name = null)
    {
        var prefab = Load<GameObject>(prefabPath);
        if (prefab == null)
            return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.localRotation;
        go.transform.localScale *= scale;
        if (name != null)
            go.name = name;
        Rec(go.transform);
        Rec(go);
        return go;
    }

    static AudioSource Audio(GameObject go, float min, float max)
    {
        var a = go.GetComponent<AudioSource>();
        if (a == null)
            a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = 1f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = min;
        a.maxDistance = max;
        return a;
    }

    struct FxSpec
    {
        public float rate, life0, life1, speed0, speed1, size0, size1, gravity;
        public Color color;
        public ParticleSystemShapeType shape;
        public Vector3 shapeScale;
        public float radius, angle;
        public int max;
        public float noise, endSize;
    }

    static ParticleSystem Fx(string name, Transform parent, Vector3 pos, Vector3 euler, Material mat, FxSpec s)
    {
        var go = Group(name, parent, pos, euler);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(s.life0, s.life1);
        main.startSpeed = new ParticleSystem.MinMaxCurve(s.speed0, s.speed1);
        main.startSize = new ParticleSystem.MinMaxCurve(s.size0, s.size1);
        main.startColor = s.color;
        main.gravityModifier = s.gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = s.max;
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        var em = ps.emission;
        em.rateOverTime = s.rate;
        var shape = ps.shape;
        shape.shapeType = s.shape;
        shape.radius = s.radius;
        shape.angle = s.angle;
        shape.scale = s.shapeScale == Vector3.zero ? Vector3.one : s.shapeScale;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.6f, 0.4f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, s.endSize > 0f ? s.endSize : 0.3f));
        if (s.noise > 0f)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = s.noise;
            noise.frequency = 1.6f;
            noise.scrollSpeed = 0.8f;
            noise.quality = ParticleSystemNoiseQuality.Low;
        }
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    static void Box(Transform parent, string name, Vector3 pos, Vector3 size)
    {
        var go = Group(name, parent, pos);
        go.AddComponent<BoxCollider>().size = size;
    }

    static Mesh s_Sphere;
    static Mesh Sphere => s_Sphere != null ? s_Sphere : (s_Sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx"));

    static GameObject Ball(string name, Transform parent, Vector3 pos, float diameter, Material mat)
    {
        var go = Group(name, parent, pos);
        // The built-in "Sphere.fbx" resource is 2 m across (not 1 m like the primitive): scale by its real size.
        go.transform.localScale = Vector3.one * (diameter / Mathf.Max(1e-4f, Sphere.bounds.size.x));
        go.AddComponent<MeshFilter>().sharedMesh = Sphere;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // ================================================================ lectern variant

    public static void BuildLecternVariant()
    {
        Guard(VariantPath);
        if (s_Gesture == null)
            s_Gesture = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Gesture_Aguamenti.mat");
        var basePrefab = Load<GameObject>("Assets/Prefabs/Dungeon/Puzzle/SpellBookLectern.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        try
        {
            var book = go.GetComponentInChildren<SpellBook>(true);
            SetProps(book,
                ("spellId", "aguamenti"),
                ("hint", "כוונו את השרביט ולחצו על ההדק: זרם מים יפרוץ מקצהו. מים מכבים אש.\nכדי להחליף לחש לחצו על B."),
                ("snare", null));
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Vines": t.gameObject.SetActive(false); Rec(t.gameObject); break;
                    case "Title": SetText(t, "Aguamenti"); break;
                    case "HebrewName": SetText(t, "אגואמנטי"); break;
                    case "Description": SetText(t, "כוונו את השרביט, לחשו את המילים, וזרם של מים צלולים יפרוץ מקצהו."); break;
                    case "MarginNote": SetText(t, "מים מכבים כל אש, ומראים את מה שאסור לראות ישירות."); break;
                    case "Gesture":
                        var r = t.GetComponent<Renderer>();
                        if (r != null && s_Gesture != null)
                        {
                            r.sharedMaterial = s_Gesture;
                            Rec(r);
                        }
                        break;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(go, VariantPath);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static void SetText(Transform t, string text)
    {
        var tmp = t.GetComponent<TMP_Text>();
        if (tmp == null)
            return;
        tmp.text = text;
        EditorUtility.SetDirty(tmp);
        Rec(tmp);
    }

    // ================================================================ room

    // The shelves (props): one per 1.6 m on each long wall, boards with their tops at these heights, depth x 3.00..3.30.
    static readonly float[] ShelfCenters = { 2.4f, 4.0f, 5.6f };
    static readonly float[] BoardTops = { 0.92f, 1.42f, 1.92f };
    static readonly float[] Slots = { -0.6f, -0.3f, 0f, 0.3f, 0.6f };
    const float ShelfX = 3.15f, OrbDiameter = 0.18f, OrbRadius = OrbDiameter * 0.5f;

    struct OrbDef
    {
        public string name;
        public int side, shelf, slot, board;
        public bool correct;
        public string line;
        public OrbDef(string n, int side, int shelf, int slot, int board, bool c, string l)
        {
            name = n; this.side = side; this.shelf = shelf; this.slot = slot; this.board = board; correct = c; line = l;
        }
        /// <summary>Resting on its board: the bottom of the glass touches the wood.</summary>
        public Vector3 Pos => SlotPosition(side, shelf, slot, board);
    }

    static Vector3 SlotPosition(int side, int shelf, int slot, int board) =>
        new Vector3(ShelfX * side, BoardTops[board] + OrbRadius + 0.001f, ShelfCenters[shelf] + Slots[slot]);

    // Each prophecy orb takes one slot on a shelf board, among plain orbs that look exactly the same.
    static readonly OrbDef[] Orbs =
    {
        // True (match a detail of Voldemort's notes): W2 = the gaze (note 1), W4 = what has no body or form (note 2),
        // E2 = the uninvited guest who fell from the shadows (note 3). Every true line has a decoy twin that differs
        // only in that detail (E3: the serpent's voice, not its gaze; W1: blood, not joy; E4: invited, walked down).
        new OrbDef("Orb_West_1", -1, 0, 1, 1, false, "יצורים עטויי גלימות ירחפו במסדרונות הקרים, וישתו את דמו של כל עובר אורח עד הטיפה האחרונה."),
        new OrbDef("Orb_West_2", -1, 1, 0, 0, true, "נחש ענק ישוטט בצינורות האבן; מי שיביט ישירות בעיניו, יקפא במקומו לעד. רק בהשתקפות המים אפשר לראותו ולחיות."),
        new OrbDef("Orb_West_3", -1, 1, 4, 2, false, "מבט אחד במראה העתיקה יראה לך את משאלת לבך העמוקה, אך לא ייתן לך לא ידע ולא אמת."),
        new OrbDef("Orb_West_4", -1, 2, 3, 1, true, "יצורים עטויי גלימות ירחפו במסדרונות הקרים, וישאבו מכל עובר אורח את שמחתו ואת זיכרונותיו הטובים."),
        new OrbDef("Orb_East_1", 1, 0, 2, 2, false, "יצור אפל יסתתר בארון החשוך, וכשתפתח את דלתו ילבש את צורת הדבר שממנו אתה חושש יותר מכול."),
        new OrbDef("Orb_East_2", 1, 1, 1, 1, true, "אורח שלא הוזמן ייפול מבין הצללים אל תוך המעמקים, ויגלה את הסוד שהוסתר בלב האבן."),
        new OrbDef("Orb_East_3", 1, 1, 4, 0, false, "נחש ענק ישוטט בצינורות האבן; מי שישמע את לחישתו, יירדם ולא יתעורר עוד."),
        new OrbDef("Orb_East_4", 1, 2, 2, 2, false, "אורח שהוזמן יירד לאטו במדרגות אל תוך המעמקים, ויגלה את הסוד שהוסתר בלב האבן."),
    };

    struct SocketDef
    {
        public string name;
        public Vector3 pos, euler;
        public bool lockAim;
        public SocketDef(string n, Vector3 p, Vector3 e, bool l) { name = n; pos = p; euler = e; lockAim = l; }
    }

    const float SocketDistance = 0.40f, FireHeight = 1.10f;

    /// <summary>
    /// Three identical claws per brazier, all at the same distance from the fire and the same upward tilt (the tilt
    /// that reaches the lock from this brazier), fanned towards the door wall 36° apart. Exactly one lies on the line
    /// fire -> lock; which one (east-most, middle, west-most) differs per brazier, so no position gives it away.
    /// offsets: degrees of yaw from the lock direction; 0 = the lock claw.
    /// </summary>
    static SocketDef[] SocketFan(string prefix, Vector3 brazierPos, Vector3 lockTarget, float[] offsets)
    {
        var fire = brazierPos + new Vector3(0f, FireHeight, 0f);
        var toLock = lockTarget - fire;
        float yaw = Mathf.Atan2(toLock.x, toLock.z) * Mathf.Rad2Deg;
        float pitch = Mathf.Asin(toLock.y / toLock.magnitude) * Mathf.Rad2Deg;
        var list = new SocketDef[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            var rot = Quaternion.Euler(-pitch, yaw + offsets[i], 0f);
            var local = new Vector3(0f, FireHeight, 0f) + rot * Vector3.forward * SocketDistance;
            list[i] = new SocketDef(prefix + (char)('A' + i), local, rot.eulerAngles, Mathf.Approximately(offsets[i], 0f));
        }
        return list;
    }

    static GameObject s_Root;

    static void BuildRoomAndDevScene()
    {
        Guard(RoomPrefabPath);
        Guard(DevScenePath);
        LoadExisting();
        LoadOwnMaterials();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);

        var zone = new GameObject("Dungeon_Zone");
        zone.AddComponent<DungeonSpace>();

        var root = new GameObject("Room3");
        root.transform.SetParent(zone.transform, false);
        s_Root = root;
        var bounds = root.AddComponent<Room3Bounds>();
        SetProps(bounds, ("center", new Vector3(0f, 1.7f, 6.4f)), ("size", new Vector3(7f, 3.4f, 12.8f)));
        // The room's soft background hum (2D, inside the room only); the orbs' voices sit on top of it.
        SetProps(root.AddComponent<Room3Ambience>(), ("bounds", bounds));
        // Moody, not pitch black: a soft slate ambient lift and thinner fog while the player is inside (restored outside).
        SetProps(root.AddComponent<Room3Atmosphere>(), ("bounds", bounds), ("ambient", new Color(0.2f, 0.18f, 0.165f)), ("fogDensity", 0.03f));

        BuildArchitecture(root.transform);
        var webs = BuildEntranceWebs(root.transform);
        var notes = BuildNotes(root.transform);
        var exitDoor = BuildExitDoor(root.transform);
        BuildExitCorridor(root.transform);
        var doorLock = BuildLock(root.transform);
        var orbs = BuildOrbs(root.transform, bounds);
        var braziers = BuildBraziers(root.transform, doorLock, out var sockets);
        SetProps(doorLock, ("sockets", sockets));
        UnityEventTools.AddVoidPersistentListener(doorLock.OnSolvedEvent, new UnityAction(exitDoor.Open));
        // At the alcove's west wall, facing into it: the way north stays free for the exit corridor.
        var lectern = Place(VariantPath, root.transform, new Vector3(-0.78f, 0f, 11.5f), -90f, 1f, "SpellBookLectern_Aguamenti");
        var book = lectern != null ? lectern.GetComponentInChildren<SpellBook>(true) : null;
        BuildProps(root.transform);
        // No ribs under the vault: the night sky opens over the hall unbroken (EnchantedCeiling).
        BuildLabStory(root.transform);
        var notesRoot = root.transform.Find("VoldemortNotes");
        BuildLocalLights(root.transform, notesRoot);
        // The HUD's task list glides aside whenever it would cover Voldemort's notes.
        SetProps(root.AddComponent<Room3TaskPanelGuard>(), ("bounds", bounds), ("notes", notesRoot));

        // Hand tracking: the wand follows the hands and pinches cast (see HandTrackingWandBridge).
        var handSupport = Group("HandTrackingSupport", root.transform).AddComponent<HandTrackingWandBridge>();
        SetProps(handSupport, ("arcMaterial", s_Beam));

        var story = root.AddComponent<Room3Story>();
        SetProps(story, ("entranceWebs", webs), ("notes", notes), ("orbs", orbs), ("braziers", braziers),
            ("doorLock", doorLock), ("door", exitDoor), ("book", book), ("bounds", bounds), ("noteLines", NoteTexts));

        EditorUtility.SetDirty(doorLock);
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, RoomPrefabPath, InteractionMode.AutomatedAction);

        BuildDevScene(scene, zone.transform, root.transform, webs, braziers, orbs, sockets, doorLock, book);
        EditorSceneManager.SaveScene(scene, DevScenePath);
        AssetDatabase.SaveAssets();
    }

    static void LoadOwnMaterials()
    {
        Material L(string n) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + n + ".mat");
        s_Glass = L("M_ProphecyOrb_Glass");
        s_Mist = L("M_ProphecyOrb_Mist");
        s_Decor = L("M_ProphecyOrb_Decor");
        s_Beam = L("M_ProphecyBeam");
        s_BrazierFire = L("M_BrazierFire");
        s_IncendioFlame = L("M_IncendioFlame");
        s_Ember = L("M_Ember");
        s_Water = L("M_AguamentiWater");
        s_ThickWeb = L("M_ThickCobweb");
        s_Runes = L("M_LockRunes");
        for (int i = 0; i < s_NotesInks.Length; i++)
            s_NotesInks[i] = L("M_HiddenInk_Note_" + (i + 1));
        s_Gesture = L("M_Gesture_Aguamenti");
        s_Parchment = L("M_Parchment");
        s_NotesHalo = L("M_NotesHalo");
        Material Own(string n, Material fallback) { var m = L(n); return m != null ? m : fallback; }
        s_Wall = Own("M_R3_Wall", s_Wall);
        s_Floor = Own("M_R3_Floor", s_Floor);
        s_Ceiling = Own("M_R3_Ceiling", s_Ceiling);
        s_DoorFrame = Own("M_R3_DoorFrame", s_DoorFrame);
        s_Stone = Own("M_R3_Stone", s_Stone);
        s_Iron = Own("M_R3_Iron", s_Iron);
        s_Rusty = Own("M_R3_Rusty", s_Rusty);
        s_Wood = Own("M_R3_Wood", s_Stone);
        s_Coal = Own("M_R3_Coals", s_Stone);
        s_Shard = Own("M_R3_Shard", s_Decor);
        s_DoorGlow = L("M_R3_CorridorGlow");
    }

    static void BuildArchitecture(Transform root)
    {
        var arch = Group("Architecture", root).transform;

        var floor = Group("Floor", arch);
        floor.AddComponent<LightBarrier>();
        Prim(PrimitiveType.Cube, "Floor_Hall", floor.transform, new Vector3(0f, -0.15f, 5f), new Vector3(7.4f, 0.3f, 10.4f), s_Floor, true);
        Prim(PrimitiveType.Cube, "Floor_Alcove", floor.transform, new Vector3(0f, -0.15f, 11.6f), new Vector3(3.4f, 0.3f, 2.8f), s_Floor, true);

        var walls = Group("Walls", arch);
        walls.AddComponent<LightBarrier>();
        var w = walls.transform;
        Prim(PrimitiveType.Cube, "Wall_West", w, new Vector3(-3.5f, 1.7f, 5f), new Vector3(0.4f, 3.4f, 10.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_East", w, new Vector3(3.5f, 1.7f, 5f), new Vector3(0.4f, 3.4f, 10.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_South_L", w, new Vector3(-2.35f, 1.7f, 0f), new Vector3(2.7f, 3.4f, 0.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_South_R", w, new Vector3(2.35f, 1.7f, 0f), new Vector3(2.7f, 3.4f, 0.4f), s_Wall, true);
        MeshObject("Wall_South_ArchHead", w, "Assets/Art/Dungeon/Meshes/Room/Wall_ArchHead.asset", s_Wall, new Vector3(0f, 0f, -3f), true);
        Prim(PrimitiveType.Cube, "Wall_North_L", w, new Vector3(-2.35f, 1.7f, 10f), new Vector3(2.7f, 3.4f, 0.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_North_R", w, new Vector3(2.35f, 1.7f, 10f), new Vector3(2.7f, 3.4f, 0.4f), s_Wall, true);
        MeshObject("Wall_North_ArchHead", w, "Assets/Art/Dungeon/Meshes/Room/Wall_ArchHead.asset", s_Wall, new Vector3(0f, 0f, 7f), true);

        var ceiling = Group("Ceiling", arch);
        ceiling.AddComponent<LightBarrier>();
        Prim(PrimitiveType.Cube, "Ceiling_Hall", ceiling.transform, new Vector3(0f, 3.55f, 5f), new Vector3(7.4f, 0.3f, 10.4f), s_Ceiling, true);

        var alcove = Group("Alcove", arch);
        alcove.AddComponent<LightBarrier>();
        var a = alcove.transform;
        Prim(PrimitiveType.Cube, "Alcove_Wall_W", a, new Vector3(-1.5f, 1.3f, 11.6f), new Vector3(0.4f, 2.6f, 2.8f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Alcove_Wall_E", a, new Vector3(1.5f, 1.3f, 11.6f), new Vector3(0.4f, 2.6f, 2.8f), s_Wall, true);
        // North wall with a 1.4 m opening into the dark exit corridor (towards room 4).
        Prim(PrimitiveType.Cube, "Alcove_Wall_N_L", a, new Vector3(-1.2f, 1.3f, 13f), new Vector3(1.0f, 2.6f, 0.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Alcove_Wall_N_R", a, new Vector3(1.2f, 1.3f, 13f), new Vector3(1.0f, 2.6f, 0.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Alcove_Wall_N_Lintel", a, new Vector3(0f, 2.45f, 13f), new Vector3(1.4f, 0.3f, 0.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Alcove_Ceiling", a, new Vector3(0f, 2.75f, 11.6f), new Vector3(3.4f, 0.3f, 2.8f), s_Ceiling, true);

        var frames = Group("DoorFrames", arch).transform;
        MeshObject("DoorFrame_South", frames, "Assets/Art/Dungeon/Meshes/Door/DoorFrame_Reveal.asset", s_DoorFrame, new Vector3(0f, 0f, -3f), false);
        MeshObject("DoorFrame_North", frames, "Assets/Art/Dungeon/Meshes/Door/DoorFrame_Reveal.asset", s_DoorFrame, new Vector3(0f, 0f, 7f), false);
    }

    static BurningWeb BuildEntranceWebs(Transform root)
    {
        var go = Group("ThickCobwebs_Entrance", root);
        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1.3f, 0f);
        box.size = new Vector3(2.0f, 2.6f, 0.3f);
        var burn = go.AddComponent<BurningWeb>();
        Audio(go, 1f, 14f);
        var renderers = new List<Renderer>();
        float[] zs = { -0.08f, 0f, 0.08f }, rots = { 4f, -7f, 11f };
        for (int i = 0; i < 3; i++)
        {
            var q = Prim(PrimitiveType.Quad, "WebLayer_" + (i + 1), go.transform, new Vector3(0f, 1.31f, zs[i]),
                new Vector3(2.05f, 2.62f, 1f), s_ThickWeb, false, new Vector3(0f, 0f, rots[i]));
            renderers.Add(q.GetComponent<Renderer>());
        }
        // Corner webs (they burn with the rest).
        var corners = new[] { ("Cobweb_A", new Vector3(-0.85f, 2.35f, 0f), 0f), ("Cobweb_B", new Vector3(0.85f, 2.35f, 0f), 90f),
            ("Cobweb_C", new Vector3(-0.85f, 0.3f, 0f), 270f), ("Cobweb_A", new Vector3(0.85f, 0.3f, 0f), 180f) };
        foreach (var (prefab, pos, roll) in corners)
        {
            var c = Place("Assets/Prefabs/Dungeon/Props/" + prefab + ".prefab", go.transform, pos, 0f, 0.5f);
            if (c == null)
                continue;
            c.transform.localRotation = Quaternion.Euler(0f, 0f, roll) * c.transform.localRotation;
            Rec(c.transform);
            foreach (var r in c.GetComponentsInChildren<Renderer>(true))
                renderers.Add(r);
            foreach (var col in c.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
                Rec(col);
            }
        }
        var fx = Fx("BurnFX", go.transform, new Vector3(0f, 1.3f, 0f), Vector3.zero, s_Ember, new FxSpec
        {
            rate = 90, life0 = 0.6f, life1 = 1.4f, speed0 = 0.1f, speed1 = 0.5f, size0 = 0.03f, size1 = 0.09f, gravity = -0.15f,
            color = new Color(1f, 0.55f, 0.2f), shape = ParticleSystemShapeType.Box, shapeScale = new Vector3(2f, 2.6f, 0.1f), max = 300
        });
        var flames = Fx("BurnFlames", go.transform, new Vector3(0f, 1.3f, 0f), Vector3.zero, s_BrazierFire, new FxSpec
        {
            rate = 35, life0 = 0.4f, life1 = 0.8f, speed0 = 0.2f, speed1 = 0.6f, size0 = 0.15f, size1 = 0.35f, gravity = -0.3f,
            color = new Color(1f, 0.6f, 0.25f), shape = ParticleSystemShapeType.Box, shapeScale = new Vector3(1.9f, 2.4f, 0.05f), max = 120
        });
        SetProps(burn, ("blocker", box), ("burnRenderers", renderers), ("burnFx", new List<Object> { fx, flames }));
        return burn;
    }

    /// <summary>Voldemort's notes (Hebrew, logical order): written on the sheets and shown when read.</summary>
    static readonly string[] NoteTexts =
    {
        "...המבט שאסור לפגוש בו פנים אל פנים, פן יקפא הדם בעורקים.",
        "...אותם יצורים אפלים הניזונים ממה שאין לו גוף או צורה.",
        "...האורח הבלתי קרוא שנפל מבין הצללים אל לב הסוד.",
    };

    /// <summary>
    /// The note's text set in a real Hebrew font (TextMeshPro, right to left), rendered in an isolated preview scene
    /// into the texture's alpha (white ink; the reveal shader tints it). The lines are broken here, word by word in
    /// reading order, and each line is laid out on its own, so the words and the lines always read in the right order.
    /// </summary>
    static Color32[] HebrewNotePixels(string text, int w, int h)
    {
        var font = Load<TMP_FontAsset>("Assets/Fonts/Hebrew/DavidLibre-Bold SDF.asset");
        var fallback = Load<TMP_FontAsset>("Assets/Fonts/Hebrew/Alef-Regular SDF.asset");
        uint[] missing;
        if (font == null || !font.HasCharacters(text, out missing, false, true))
            font = fallback;
        // Word wrap (reading order), at most ~19 letters a line.
        var lines = new List<string>();
        string current = "";
        foreach (var word in text.Split(' '))
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > 19)
            {
                lines.Add(current);
                current = word;
            }
            else
                current = current.Length == 0 ? word : current + " " + word;
        }
        if (current.Length > 0)
            lines.Add(current);

        var scene = EditorSceneManager.NewPreviewScene();
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var pixels = new Color32[w * h];
        try
        {
            float worldH = 3f, worldW = worldH * w / h, usableW = worldW - 0.7f;
            var camGo = new GameObject("NoteCam");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.orthographic = true;
            cam.orthographicSize = worldH * 0.5f;
            cam.aspect = (float)w / h;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 20f;
            camGo.transform.position = new Vector3(0f, 0f, -5f);

            float lineH = Mathf.Min(0.62f, (worldH - 0.6f) / lines.Count);
            var texts = new List<TextMeshPro>();
            float size = 100f;
            foreach (var line in lines)
            {
                var go = new GameObject("Line");
                SceneManager.MoveGameObjectToScene(go, scene);
                var t = go.AddComponent<TextMeshPro>();
                t.font = font;
                t.isRightToLeftText = true;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.alignment = TextAlignmentOptions.Right;
                t.color = Color.white;
                t.fontSize = 10f;
                t.text = line;
                var pref = t.GetPreferredValues(line, 1000f, 1000f);
                size = Mathf.Min(size, 10f * usableW / Mathf.Max(0.01f, pref.x), 10f * lineH * 0.92f / Mathf.Max(0.01f, pref.y));
                texts.Add(t);
            }
            for (int i = 0; i < texts.Count; i++)
            {
                var t = texts[i];
                t.fontSize = size;
                t.rectTransform.sizeDelta = new Vector2(usableW, lineH);
                t.rectTransform.position = new Vector3(0f, (texts.Count - 1) * 0.5f * lineH - i * lineH, 0f);
                t.ForceMeshUpdate();
            }
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            read.Apply();
            RenderTexture.active = prev;
            var src = read.GetPixels32();
            for (int i = 0; i < src.Length; i++)
            {
                byte a = (byte)Mathf.Max(src[i].r, Mathf.Max(src[i].g, src[i].b));
                pixels[i] = new Color32(255, 255, 255, a);
            }
            Object.DestroyImmediate(read);
        }
        finally
        {
            RenderTexture.ReleaseTemporary(rt);
            EditorSceneManager.ClosePreviewScene(scene);
        }
        return pixels;
    }

    static List<HiddenInscription> BuildNotes(Transform root)
    {
        // Pinned to the west wall above the table, between the entrance corner and the first shelf (clear of every
        // orb), facing into the room (local -Z, the quads' front, points to +X). Two sheets side by side and one under
        // them, big enough to see from the entrance, in a faint warm glow; Lumos shows the ink.
        var notesRoot = Group("VoldemortNotes", root, new Vector3(-3.287f, 1.50f, 0.84f), new Vector3(0f, -90f, 0f));
        Prim(PrimitiveType.Quad, "WarmGlow", notesRoot.transform, new Vector3(0f, -0.02f, 0.009f), new Vector3(1.9f, 1.35f, 1f), s_NotesHalo, false);
        var list = new List<HiddenInscription>();
        float[] xs = { -0.33f, 0.33f, 0.02f }, ys = { 0.24f, 0.21f, -0.29f };
        float[] rolls = { -2.5f, 3f, -1f };
        var lines = NoteTexts;
        for (int i = 0; i < 3; i++)
        {
            Prim(PrimitiveType.Quad, "Parchment_" + (i + 1), notesRoot.transform, new Vector3(xs[i], ys[i], 0.005f),
                new Vector3(0.62f, 0.47f, 1f), s_Parchment, false, new Vector3(0f, 0f, rolls[i]));
            // A nail at the top of each sheet.
            Prim(PrimitiveType.Sphere, "Nail_" + (i + 1), notesRoot.transform, new Vector3(xs[i], ys[i] + 0.205f, -0.003f),
                Vector3.one * 0.018f, s_Iron, false);
            var note = Place("Assets/Prefabs/Dungeon/Props/HiddenInscription.prefab", notesRoot.transform, new Vector3(xs[i], ys[i], 0f), 0f, 1f, "Note_" + (i + 1));
            if (note == null)
                continue;
            note.transform.localRotation = Quaternion.Euler(0f, 0f, rolls[i]);
            note.transform.localScale = new Vector3(0.56f, 0.42f, 1f);
            Rec(note.transform);
            var r = note.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = s_NotesInks[i];
                Rec(r);
            }
            var hi = note.GetComponent<HiddenInscription>();
            SetProps(hi, ("height", 0.3f), ("samplePoints", 2), ("threshold", 0.45f), ("secondsToRead", 0.8f), ("maxDistance", 4f), ("readMessage", ""));
            list.Add(hi);
        }
        return list;
    }

    static ProphecyDoorLock BuildLock(Transform root)
    {
        var go = Group("ProphecyDoorLock", root, new Vector3(0f, 2.2f, 9.85f));
        var dl = go.AddComponent<ProphecyDoorLock>();
        Audio(go, 1.5f, 18f);
        var visual = Group("Visual", go.transform, new Vector3(0f, -0.18f, 0f));
        var body = Prim(PrimitiveType.Cylinder, "LockBody", visual.transform, new Vector3(0f, 0.18f, -0.07f), new Vector3(0.36f, 0.07f, 0.36f), s_Rusty, false, new Vector3(90f, 0f, 0f));
        var runes = Prim(PrimitiveType.Quad, "LockRunes", visual.transform, new Vector3(0f, 0.18f, -0.142f), Vector3.one * 0.30f, s_Runes, false);
        var target = Group("BeamTarget", go.transform, new Vector3(0f, 0f, -0.14f));
        var melt = Fx("MeltFX", go.transform, new Vector3(0f, -0.05f, -0.15f), new Vector3(90f, 0f, 0f), s_Ember, new FxSpec
        {
            rate = 40, life0 = 0.5f, life1 = 1.2f, speed0 = 0.2f, speed1 = 0.6f, size0 = 0.02f, size1 = 0.05f, gravity = 0.8f,
            color = new Color(1f, 0.7f, 0.3f), shape = ParticleSystemShapeType.Cone, radius = 0.12f, angle = 25f, max = 150
        });
        SetProps(dl, ("beamTarget", target.transform), ("visual", visual.transform), ("lockBody", body.GetComponent<Renderer>()),
            ("runes", runes.GetComponent<Renderer>()), ("meltFx", melt));
        return dl;
    }

    static List<ProphecyOrb> BuildOrbs(Transform root, Room3Bounds bounds)
    {
        var group = Group("ProphecyOrbs", root);
        var list = new List<ProphecyOrb>();
        for (int i = 0; i < Orbs.Length; i++)
        {
            var d = Orbs[i];
            var go = Group(d.name, group.transform, d.Pos);
            var body = go.AddComponent<Rigidbody>();
            body.mass = 0.4f;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = go.AddComponent<SphereCollider>();
            col.radius = OrbRadius;
            var lev = go.AddComponent<Levitatable>();
            SetProps(lev, ("heaviness", 0.15f), ("keepLevel", false));
            var orb = go.AddComponent<ProphecyOrb>();
            var core = OrbLook(go.transform);
            // Text only: no spoken voice, no whisper audio source on the orb.
            SetProps(orb, ("isCorrect", d.correct), ("line", d.line), ("core", core.GetComponent<Renderer>()));
            list.Add(orb);
        }
        var director = group.AddComponent<OrbWhisperDirector>();
        // One soft cool light that sits inside whichever orb glows (proximity only; off from afar).
        var glowGo = Group("OrbInnerLight", group.transform, Orbs[0].Pos);
        var glowLight = glowGo.AddComponent<Room3LocalLight>();
        SetProps(glowLight, ("color", new Color(0.55f, 0.75f, 1f)), ("intensity", 0.9f), ("range", 0.9f), ("flicker", 0f),
            ("startOn", false), ("fadeInSeconds", 0.15f), ("fadeOutSeconds", 0.15f));
        SetProps(director, ("orbs", list), ("bounds", bounds), ("orbLight", glowLight), ("glowRadius", 1.3f), ("fullAt", 0.3f),
            ("textRadius", 1.2f));
        return list;
    }

    /// <summary>Glass shell and glowing misty core: the same for all 8 prophecy orbs. Returns the core.</summary>
    static GameObject OrbLook(Transform orb)
    {
        Ball("Shell", orb, Vector3.zero, OrbDiameter, s_Glass);
        return Ball("Core", orb, Vector3.zero, 0.11f, s_Mist);
    }

    static List<Brazier> BuildBraziers(Transform root, ProphecyDoorLock doorLock, out List<OrbSocket> allSockets)
    {
        var group = Group("Braziers", root).transform;
        allSockets = new List<OrbSocket>();
        var list = new List<Brazier>();
        var target = doorLock.BeamTarget.position;
        Vector3 p1 = new Vector3(-2.10f, 0f, 7.60f), p2 = new Vector3(0.45f, 0f, 7.20f), p3 = new Vector3(2.25f, 0f, 8.00f);
        var defs = new[]
        {
            // Lock claw east-most (A), middle (B), west-most (C).
            ("Brazier_1_West", p1, SocketFan("Socket_1", p1, target, new[] { 0f, -36f, -72f })),
            ("Brazier_2_Center", p2, SocketFan("Socket_2", p2, target, new[] { 36f, 0f, -36f })),
            ("Brazier_3_East", p3, SocketFan("Socket_3", p3, target, new[] { 72f, 36f, 0f })),
        };
        foreach (var (name, pos, sockets) in defs)
        {
            var go = Group(name, group, pos);
            var cap = go.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.55f, 0f);
            cap.radius = 0.3f;
            cap.height = 1.1f;
            var brazier = go.AddComponent<Brazier>();
            Prim(PrimitiveType.Cylinder, "Pedestal", go.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.30f, 0.45f, 0.30f), s_Stone, false);
            Prim(PrimitiveType.Cylinder, "Foot", go.transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.46f, 0.04f, 0.46f), s_Stone, false);
            // An iron bowl: a deep rim with a crown of prongs, and a bed of coals sunk inside it (no flat disc on top).
            Prim(PrimitiveType.Cylinder, "Bowl", go.transform, new Vector3(0f, 0.97f, 0f), new Vector3(0.58f, 0.075f, 0.58f), s_Iron, false);
            Prim(PrimitiveType.Cylinder, "BowlBase", go.transform, new Vector3(0f, 0.91f, 0f), new Vector3(0.40f, 0.03f, 0.40f), s_Iron, false);
            for (int k = 0; k < 8; k++)
            {
                float ang = k * Mathf.PI / 4f;
                var prong = Prim(PrimitiveType.Cube, "Prong_" + k, go.transform, new Vector3(Mathf.Sin(ang) * 0.285f, 1.07f, Mathf.Cos(ang) * 0.285f),
                    new Vector3(0.035f, 0.09f, 0.02f), s_Iron, false);
                prong.transform.localRotation = Quaternion.Euler(-14f, ang * Mathf.Rad2Deg, 0f);
            }
            var coals = Prim(PrimitiveType.Cylinder, "Coals", go.transform, new Vector3(0f, 1.035f, 0f), new Vector3(0.48f, 0.012f, 0.48f), s_Coal, false);
            var lumpRnd = new System.Random(name.GetHashCode());
            for (int k = 0; k < 9; k++)
            {
                float ang = (float)lumpRnd.NextDouble() * Mathf.PI * 2f, r = 0.04f + (float)lumpRnd.NextDouble() * 0.15f;
                var lump = Prim(PrimitiveType.Cube, "Coal_" + k, coals.transform.parent, new Vector3(Mathf.Sin(ang) * r, 1.05f, Mathf.Cos(ang) * r),
                    Vector3.one * (0.028f + (float)lumpRnd.NextDouble() * 0.022f), s_Rusty, false);
                lump.transform.localRotation = Quaternion.Euler((float)lumpRnd.NextDouble() * 360f, (float)lumpRnd.NextDouble() * 360f, 0f);
            }
            var fire = Group("FirePoint", go.transform, new Vector3(0f, 1.10f, 0f));
            // Flames in three layers: a small bright core, tall licking flames, and sparks drifting up.
            var core = Fx("FlameCoreFX", go.transform, new Vector3(0f, 1.05f, 0f), new Vector3(-90f, 0f, 0f), s_BrazierFire, new FxSpec
            {
                rate = 40, life0 = 0.35f, life1 = 0.6f, speed0 = 0.4f, speed1 = 0.75f, size0 = 0.24f, size1 = 0.36f, gravity = -0.15f,
                color = new Color(1f, 0.85f, 0.5f), shape = ParticleSystemShapeType.Cone, radius = 0.07f, angle = 4f, max = 50, noise = 0.15f, endSize = 0.25f
            });
            var flames = Fx("FireFX", go.transform, new Vector3(0f, 1.04f, 0f), new Vector3(-90f, 0f, 0f), s_BrazierFire, new FxSpec
            {
                rate = 38, life0 = 0.55f, life1 = 1.0f, speed0 = 0.35f, speed1 = 0.7f, size0 = 0.34f, size1 = 0.58f, gravity = -0.2f,
                color = new Color(1f, 0.5f, 0.17f), shape = ParticleSystemShapeType.Cone, radius = 0.15f, angle = 9f, max = 80, noise = 0.3f, endSize = 0.2f
            });
            var embers = Fx("EmberFX", go.transform, new Vector3(0f, 1.08f, 0f), new Vector3(-90f, 0f, 0f), s_Ember, new FxSpec
            {
                rate = 12, life0 = 1.0f, life1 = 2.2f, speed0 = 0.5f, speed1 = 1.2f, size0 = 0.012f, size1 = 0.03f, gravity = -0.05f,
                color = new Color(1f, 0.55f, 0.18f), shape = ParticleSystemShapeType.Cone, radius = 0.18f, angle = 22f, max = 40, noise = 0.6f, endSize = 0.4f
            });
            // Its warm light on the room (fades in when lit; a shader light on Quest + a Unity Point Light).
            var lightGo = Group("FireLight", go.transform, new Vector3(0f, 1.45f, 0f));
            var pointLight = lightGo.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.color = new Color(1f, 0.55f, 0.22f);
            pointLight.range = 3.6f;
            pointLight.intensity = 0f;
            pointLight.shadows = LightShadows.None;
            pointLight.enabled = false;
            var fireLight = lightGo.AddComponent<Room3LocalLight>();
            SetProps(fireLight, ("color", new Color(1f, 0.55f, 0.22f)), ("intensity", 2.8f), ("range", 3.6f), ("flicker", 0.6f),
                ("startOn", false), ("unityLight", pointLight));
            var loopGo = Group("FireLoop", go.transform, new Vector3(0f, 1.1f, 0f));
            var loop = Audio(loopGo, 0.6f, 9f);
            loop.loop = true;

            var socketComps = new List<OrbSocket>();
            foreach (var s in sockets)
            {
                var sg = Group(s.name, go.transform, s.pos, s.euler);
                var socket = sg.AddComponent<OrbSocket>();
                // Claw: a small iron ring under the orb and an arm back to the bowl's rim.
                var clawLocal = s.pos - new Vector3(0f, 0.095f, 0f);
                Prim(PrimitiveType.Cylinder, s.name + "_Claw", go.transform, clawLocal, new Vector3(0.12f, 0.012f, 0.12f), s_Iron, false);
                var flat = new Vector3(s.pos.x, 0f, s.pos.z);
                var rim = flat.normalized * 0.27f + new Vector3(0f, 1.0f, 0f);
                var dir = clawLocal - rim;
                var arm = Prim(PrimitiveType.Cube, s.name + "_Arm", go.transform, (clawLocal + rim) * 0.5f, new Vector3(0.022f, 0.022f, dir.magnitude + 0.02f), s_Iron, false);
                arm.transform.localRotation = Quaternion.LookRotation(dir);
                var beamGo = Group("Beam", sg.transform);
                var lr = beamGo.AddComponent<LineRenderer>();
                lr.sharedMaterial = s_Beam;
                lr.textureMode = LineTextureMode.Stretch;
                lr.alignment = LineAlignment.View;
                lr.numCapVertices = 2;
                lr.useWorldSpace = true;
                lr.positionCount = 3;
                lr.enabled = false;
                SetProps(socket, ("brazier", brazier), ("aimsAtLock", s.lockAim), ("doorLock", doorLock), ("beam", lr));
                socketComps.Add(socket);
                allSockets.Add(socket);
            }
            SetProps(brazier, ("firePoint", fire.transform), ("fireFx", new List<Object> { core, flames, embers }), ("sockets", socketComps),
                ("fireLoop", loop), ("bowl", coals.GetComponent<Renderer>()), ("bowlGlow", new Color(0.9f, 0.28f, 0.04f)), ("fireLight", fireLight));
            list.Add(brazier);
        }
        return list;
    }

    static void BuildProps(Transform root)
    {
        var props = Group("Props", root).transform;
        const string P = "Assets/Prefabs/Dungeon/Props/";

        var shelves = Group("Shelves", props).transform;
        // The shelf prefab is one solid box collider: an orb resting on a board would sit inside it, out of Leviosa's
        // sight. Here (instance override, the prefab itself is untouched) that box is off and every board and side
        // gets its own collider.
        var shelfColliders = Group("ShelfColliders", props).transform;
        foreach (float z in ShelfCenters)
            foreach (int side in new[] { -1, 1 })
            {
                string name = (side < 0 ? "Shelf_West_" : "Shelf_East_") + z.ToString("0.0");
                var sh = Place(P + "Shelf.prefab", shelves, new Vector3(ShelfX * side, 0f, z), side < 0 ? 90f : -90f, 1f, name);
                if (sh == null)
                    continue;
                sh.transform.localScale = Vector3.Scale(sh.transform.localScale, new Vector3(0.889f, 1f, 1f));
                Rec(sh.transform);
                foreach (var box in sh.GetComponents<BoxCollider>())
                {
                    box.enabled = false;
                    Rec(box);
                }
                var c = Group(name + "_Colliders", shelfColliders, new Vector3(ShelfX * side, 0f, z)).transform;
                for (int b = 0; b < BoardTops.Length; b++)
                    Box(c, "Board_" + (b + 1), new Vector3(0f, BoardTops[b] - 0.02f, 0f), new Vector3(0.30f, 0.04f, 1.60f));
                Box(c, "Side_S", new Vector3(0f, 1.0f, -0.818f), new Vector3(0.30f, 2.0f, 0.036f));
                Box(c, "Side_N", new Vector3(0f, 1.0f, 0.818f), new Vector3(0.30f, 2.0f, 0.036f));
            }

        // Plain orbs: the same size on the same boards, but dead: dark, dull glass with no glow. Only the 8 prophecy
        // orbs glow, all alike, so which 3 are right is found by listening, not by looking. A few slots stay empty,
        // and where a book lies.
        var plain = Group("PlainOrbs", props).transform;
        var taken = new HashSet<(int, int, int, int)>();
        foreach (var o in Orbs)
            taken.Add((o.side, o.shelf, o.slot, o.board));
        var books = new[] { (-1, 0, 1, 0), (-1, 1, 4, 1), (1, 0, 4, 2), (1, 2, 1, 0) };
        foreach (var bk in books)
            taken.Add(bk);
        var rnd = new System.Random(31);
        int n = 0;
        foreach (int side in new[] { -1, 1 })
            for (int shelf = 0; shelf < ShelfCenters.Length; shelf++)
                for (int board = 0; board < BoardTops.Length; board++)
                    for (int slot = 0; slot < Slots.Length; slot++)
                    {
                        bool skip = rnd.NextDouble() < 0.22;
                        if (taken.Contains((side, shelf, slot, board)))
                            continue;
                        // Every prophecy orb keeps plain neighbours on both sides.
                        bool nextToProphecy = taken.Contains((side, shelf, slot - 1, board)) || taken.Contains((side, shelf, slot + 1, board));
                        if (skip && !nextToProphecy)
                            continue;
                        Ball("PlainOrb_" + (++n), plain, SlotPosition(side, shelf, slot, board), OrbDiameter, s_Decor);
                    }

        Place(P + "Book_Red.prefab", props, new Vector3(-3.12f, 0.92f, 2.10f), 90f);
        Place(P + "Book_Green.prefab", props, new Vector3(-3.12f, 1.42f, 4.60f), 75f);
        Place(P + "Book_Red.prefab", props, new Vector3(3.12f, 1.92f, 3.00f), -90f);
        Place(P + "Book_Green.prefab", props, new Vector3(3.12f, 0.92f, 5.30f), -100f);
        Place(P + "Book_Red.prefab", props, new Vector3(3.12f, 0.97f, 5.30f), -80f);

        // Cobwebs: use the rotations of room 1's corner webs (read only).
        var room1 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Dungeon/Room1.prefab");
        Quaternion sw = Quaternion.identity, nw = Quaternion.identity, ne = Quaternion.identity, se = Quaternion.identity;
        var webs = room1 != null ? room1.transform.Find("Decor/Cobwebs") : null;
        if (webs != null)
            foreach (Transform t in webs)
            {
                var p = t.localPosition;
                bool west = p.x < 0f, north = p.z > -0.7f;
                if (west && !north) sw = t.localRotation;
                else if (west) nw = t.localRotation;
                else if (north) ne = t.localRotation;
                else se = t.localRotation;
            }
        var cw = Group("Cobwebs", props).transform;
        void Web(string prefab, Vector3 pos, float scale, Quaternion rot)
        {
            var g = Place(P + prefab + ".prefab", cw, pos, 0f, scale);
            if (g != null) { g.transform.localRotation = rot; Rec(g.transform); }
        }
        Web("Cobweb_A", new Vector3(-3.3f, 3.4f, 0.2f), 1.1f, sw);
        Web("Cobweb_B", new Vector3(3.3f, 3.4f, 0.2f), 0.9f, se);
        Web("Cobweb_C", new Vector3(-3.3f, 3.4f, 9.8f), 1.0f, nw);
        Web("Cobweb_A", new Vector3(3.3f, 3.4f, 9.8f), 0.8f, ne);
        Web("Cobweb_C", new Vector3(-3.15f, 1.95f, 3.2f), 0.35f, sw);
        Web("Cobweb_B", new Vector3(3.15f, 1.45f, 4.8f), 0.3f, se);
        Web("Cobweb_A", new Vector3(-1.3f, 2.6f, 12.8f), 0.5f, nw);

        Place(P + "Chain.prefab", props, new Vector3(-3.28f, 2.6f, 7.0f), 90f);
        Place(P + "Chain.prefab", props, new Vector3(3.28f, 2.4f, 1.2f), -90f);
        Place(P + "BonePile.prefab", props, new Vector3(2.75f, 0f, 9.30f), 30f);
        Place(P + "BonePile.prefab", props, new Vector3(-2.95f, 0f, 6.85f), -60f);
        Place(P + "Table.prefab", props, new Vector3(-2.85f, 0f, 1.0f), 90f);
        Place(P + "SkullSet/Skull_WithCandle.prefab", props, new Vector3(-2.62f, 0.86f, 0.55f), 70f);
        Place(P + "Candle.prefab", props, new Vector3(-2.70f, 0.86f, 1.35f), 0f, 1.3f);
        Place(P + "Candle.prefab", props, new Vector3(-2.90f, 0f, 9.50f), 0f, 1.6f);
        Place(P + "Candle.prefab", props, new Vector3(2.90f, 0f, 9.50f), 0f, 1.5f);
        Place(P + "Candle.prefab", props, new Vector3(1.10f, 0f, 12.55f), 0f, 1.4f);
        Place(P + "Puddle_Drip.prefab", props, new Vector3(1.60f, 0f, 3.00f));
    }

    // ================================================================ exit door and corridor

    /// <summary>
    /// A plain, opaque double door of dark oak planks and iron bands (no serpents), built from primitives: it needs
    /// nothing from EscapeRoom_models.zip. Hinges at the room-side edges of the 2 m opening; it swings away into the
    /// alcove. The beams stop on it (LightBarrier).
    /// </summary>
    static Room3ExitDoor BuildExitDoor(Transform root)
    {
        var go = Group("NorthDoor", root, new Vector3(0f, 0f, 10f));
        go.AddComponent<LightBarrier>();
        var blocker = go.AddComponent<BoxCollider>();
        blocker.center = new Vector3(0f, 1.3f, -0.05f);
        blocker.size = new Vector3(2f, 2.6f, 0.3f);
        var audio = go.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        var door = go.AddComponent<Room3ExitDoor>();
        Transform Leaf(string name, float hingeX, float dir)
        {
            var hinge = Group(name, go.transform, new Vector3(hingeX, 0f, -0.166f)).transform;
            var col = hinge.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(dir * 0.495f, 1.2f, 0.07f);
            col.size = new Vector3(0.99f, 2.4f, 0.12f);
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cube, "Plank_" + i, hinge, new Vector3(dir * (0.125f + i * 0.248f), 1.2f, 0.07f),
                    new Vector3(0.242f, 2.38f, 0.1f), s_Wood, false);
            foreach (float y in new[] { 0.35f, 1.2f, 2.05f })
            {
                Prim(PrimitiveType.Cube, "Band", hinge, new Vector3(dir * 0.495f, y, 0.012f), new Vector3(0.97f, 0.09f, 0.02f), s_Iron, false);
                for (int k = 0; k < 4; k++)
                    Prim(PrimitiveType.Sphere, "Stud", hinge, new Vector3(dir * (0.12f + k * 0.25f), y, 0.0f), Vector3.one * 0.03f, s_Iron, false);
            }
            var ring = Prim(PrimitiveType.Cylinder, "RingHandle", hinge, new Vector3(dir * 0.86f, 1.12f, -0.005f), new Vector3(0.13f, 0.008f, 0.13f), s_Iron, false,
                new Vector3(90f, 0f, 0f));
            ring.name = "RingHandle";
            return hinge;
        }
        var left = Leaf("Leaf_L", -0.99f, 1f);
        var right = Leaf("Leaf_R", 0.99f, -1f);
        // A heavy iron bar across both leaves, under the seal.
        Prim(PrimitiveType.Cube, "Bar", left, new Vector3(0.99f, 1.62f, -0.01f), new Vector3(0.5f, 0.07f, 0.04f), s_Rusty, false);
        SetProps(door, ("leftLeaf", left), ("rightLeaf", right), ("blocker", blocker),
            ("swingSound", Load<AudioClip>("Assets/Audio/Dungeon/SFX_GateSwing.wav")),
            ("slamSound", Load<AudioClip>("Assets/Audio/Dungeon/SFX_GateSlam.wav")));
        return door;
    }

    /// <summary>
    /// Behind the alcove: a narrow dark corridor that runs north and then bends east, out of sight, with a faint cold
    /// glow around the corner - the way on to room 4, not a dead end. (It is outside Room3Bounds, so the room's fill
    /// light and atmosphere stay behind: it is properly dark.)
    /// </summary>
    static void BuildExitCorridor(Transform root)
    {
        var g = Group("ExitCorridor", root);
        g.AddComponent<LightBarrier>();
        var c = g.transform;
        // North leg: x -0.7..0.7, z 13.2..17.4; east leg: x 0.7..3.6, z 16..17.4.
        Prim(PrimitiveType.Cube, "Floor_N", c, new Vector3(0f, -0.15f, 15.3f), new Vector3(1.8f, 0.3f, 4.6f), s_Floor, true);
        Prim(PrimitiveType.Cube, "Floor_E", c, new Vector3(2.25f, -0.15f, 16.7f), new Vector3(3.1f, 0.3f, 1.8f), s_Floor, true);
        Prim(PrimitiveType.Cube, "Wall_W", c, new Vector3(-0.9f, 1.15f, 15.4f), new Vector3(0.4f, 2.3f, 4.8f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_E", c, new Vector3(0.9f, 1.15f, 14.5f), new Vector3(0.4f, 2.3f, 3.0f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_N", c, new Vector3(1.25f, 1.15f, 17.6f), new Vector3(4.7f, 2.3f, 0.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_S_East", c, new Vector3(2.35f, 1.15f, 15.8f), new Vector3(2.9f, 2.3f, 0.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_End", c, new Vector3(3.8f, 1.15f, 16.7f), new Vector3(0.4f, 2.3f, 1.8f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Ceiling_N", c, new Vector3(0f, 2.45f, 15.3f), new Vector3(1.8f, 0.3f, 4.6f), s_Ceiling, true);
        Prim(PrimitiveType.Cube, "Ceiling_E", c, new Vector3(2.25f, 2.45f, 16.7f), new Vector3(3.1f, 0.3f, 1.8f), s_Ceiling, true);
        // The cold hint around the bend: on the far wall and the floor just past the corner.
        if (s_DoorGlow != null)
        {
            Prim(PrimitiveType.Quad, "ColdGlow_Wall", c, new Vector3(1.6f, 1.0f, 17.39f), new Vector3(2.4f, 2.0f, 1f), s_DoorGlow, false, new Vector3(0f, 0f, 0f));
            Prim(PrimitiveType.Quad, "ColdGlow_Floor", c, new Vector3(1.6f, 0.01f, 16.7f), new Vector3(2.2f, 1.4f, 1f), s_DoorGlow, false, new Vector3(90f, 0f, 0f));
        }
        Place("Assets/Prefabs/Dungeon/Props/Cobweb_B.prefab", c, new Vector3(-0.65f, 2.25f, 13.4f), 0f, 0.4f);
        Place("Assets/Prefabs/Dungeon/Props/Chain_Floor.prefab", c, new Vector3(0.35f, 0f, 15.2f), 20f);
    }

    // ================================================================ atmosphere: ceiling, lab story, local lights

    /// <summary>Stone ribs across the vault on corbels, and a ridge beam: the ceiling is no longer one flat slab.</summary>
    static void BuildCeilingRibs(Transform root)
    {
        var g = Group("CeilingRibs", root).transform;
        for (int i = 0; i < 6; i++)
        {
            float z = 0.85f + i * 1.66f;
            Prim(PrimitiveType.Cube, "Rib_" + i, g, new Vector3(0f, 3.28f, z), new Vector3(6.6f, 0.26f, 0.3f), s_Stone, false);
            foreach (int side in new[] { -1, 1 })
            {
                Prim(PrimitiveType.Cube, "Corbel_" + i + (side < 0 ? "W" : "E"), g, new Vector3(side * 3.17f, 3.0f, z), new Vector3(0.26f, 0.5f, 0.32f), s_Stone, false);
                var brace = Prim(PrimitiveType.Cube, "Brace_" + i + (side < 0 ? "W" : "E"), g, new Vector3(side * 2.95f, 3.12f, z), new Vector3(0.5f, 0.16f, 0.26f), s_Stone, false);
                brace.transform.localRotation = Quaternion.Euler(0f, 0f, side * 28f);
            }
        }
        Prim(PrimitiveType.Cube, "RidgeBeam", g, new Vector3(0f, 3.34f, 5f), new Vector3(0.26f, 0.2f, 9.9f), s_Wood, false);
        // An old iron hoop hanging on a chain over the middle of the hall (an unlit chandelier).
        Place("Assets/Prefabs/Dungeon/Props/Chain.prefab", g, new Vector3(0f, 2.9f, 4.2f), 0f, 0.7f);
        var hoop = Prim(PrimitiveType.Cylinder, "Chandelier_Hoop", g, new Vector3(0f, 2.55f, 4.2f), new Vector3(0.7f, 0.012f, 0.7f), s_Rusty, false);
        hoop.name = "Chandelier_Hoop";
    }

    /// <summary>Voldemort's work-table tells a story: shattered prophecy glass, scattered notes, jars and tools.</summary>
    static void BuildLabStory(Transform root)
    {
        var g = Group("LabStory", root).transform;
        const string P = "Assets/Prefabs/Dungeon/Props/";
        var rnd = new System.Random(77);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        // A smashed prophecy: half a sphere of glass on the floor and shards around it.
        var broken = Prim(PrimitiveType.Sphere, "BrokenOrb", g, new Vector3(-2.15f, -0.035f, 1.75f), Vector3.one * OrbDiameter, s_Shard, false);
        broken.name = "BrokenOrb";
        for (int i = 0; i < 14; i++)
        {
            var shard = Prim(PrimitiveType.Cube, "Shard_" + i, g, new Vector3(-2.15f + R(-0.45f, 0.45f), 0.006f, 1.75f + R(-0.4f, 0.45f)),
                new Vector3(R(0.015f, 0.05f), 0.006f, R(0.01f, 0.035f)), s_Shard, false);
            shard.transform.localRotation = Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f));
        }
        // Scattered parchment: on the table and fallen to the floor.
        var paper = new[]
        {
            (new Vector3(-2.80f, 0.868f, 1.10f), 18f), (new Vector3(-2.95f, 0.869f, 0.80f), -25f), (new Vector3(-2.45f, 0.006f, 1.20f), 40f),
            (new Vector3(-2.70f, 0.007f, 2.05f), -12f), (new Vector3(-1.95f, 0.006f, 0.95f), 75f),
        };
        int n = 0;
        foreach (var (pos, yaw) in paper)
            Prim(PrimitiveType.Quad, "LoosePage_" + (++n), g, pos, new Vector3(0.21f, 0.28f, 1f), s_Parchment, false, new Vector3(90f, yaw, 0f));
        // Jars and tools on the table (shared prefabs, placed only).
        Place(P + "Jar_Tall.prefab", g, new Vector3(-3.05f, 0.86f, 1.45f), 10f);
        Place(P + "Jar_Small.prefab", g, new Vector3(-2.88f, 0.86f, 1.58f), -30f);
        Place(P + "Jar_Wide.prefab", g, new Vector3(-3.08f, 0.86f, 0.30f), 60f);
        Place(P + "Jar_Small.prefab", g, new Vector3(-2.05f, 0f, 0.45f), 0f, 1.1f);
        Place(P + "Book_Red.prefab", g, new Vector3(-2.60f, 0.87f, 0.95f), 105f);
        // A brass-less "tool": an iron rod and a mortar.
        var rod = Prim(PrimitiveType.Cylinder, "StirringRod", g, new Vector3(-2.62f, 0.875f, 1.38f), new Vector3(0.012f, 0.16f, 0.012f), s_Iron, false, new Vector3(0f, 30f, 88f));
        rod.name = "StirringRod";
        Prim(PrimitiveType.Cylinder, "Mortar", g, new Vector3(-2.98f, 0.9f, 1.15f), new Vector3(0.12f, 0.04f, 0.12f), s_Stone, false);
        // A second, overturned table corner of crates by the east wall near the entrance.
        Place(P + "Crate.prefab", g, new Vector3(2.85f, 0f, 0.75f), 12f);

        // ---- more story (all low-poly: shared prefabs placed, or a few primitives on room 3 materials)
        // Ledgers and books stacked on the table, a candle stub, more vials.
        Place(P + "Book_Red.prefab", g, new Vector3(-2.42f, 0.87f, 0.52f), 80f);
        Place(P + "Book_Red.prefab", g, new Vector3(-2.43f, 0.92f, 0.53f), 97f, 0.92f);
        Place(P + "Book_Red.prefab", g, new Vector3(-2.41f, 0.965f, 0.51f), 70f, 0.85f);
        Place(P + "Candle.prefab", g, new Vector3(-2.52f, 0.86f, 1.62f), 0f, 1.3f);
        Place(P + "Candle.prefab", g, new Vector3(-3.12f, 0.86f, 0.62f), 0f, 1.0f);
        Place(P + "Jar_Small.prefab", g, new Vector3(-3.12f, 0.86f, 1.72f), 15f, 0.75f);
        Place(P + "Jar_Small.prefab", g, new Vector3(-2.40f, 0.86f, 1.30f), 140f, 0.7f);
        Place(P + "Jar_Tall.prefab", g, new Vector3(-2.30f, 0f, 1.95f), 25f, 0.9f);
        // Rolled scrolls: on the table and fallen on the floor.
        var scrolls = new[]
        {
            (new Vector3(-2.70f, 0.885f, 0.40f), 20f, 0.30f), (new Vector3(-2.35f, 0.025f, 1.45f), -50f, 0.34f),
            (new Vector3(-2.55f, 0.025f, 2.30f), 75f, 0.28f), (new Vector3(-1.85f, 0.025f, 0.65f), 10f, 0.26f),
        };
        n = 0;
        foreach (var (pos, yaw, len) in scrolls)
            Prim(PrimitiveType.Cylinder, "Scroll_" + (++n), g, pos, new Vector3(0.05f, len * 0.5f, 0.05f), s_Parchment, false, new Vector3(0f, yaw, 90f));
        // Glass vials (smoky, like the shards) knocked over on the floor near the smashed orb.
        for (int i = 0; i < 3; i++)
            Prim(PrimitiveType.Cylinder, "Vial_" + i, g, new Vector3(-1.75f - i * 0.18f, 0.02f, 1.95f + i * 0.12f),
                new Vector3(0.035f, 0.06f, 0.035f), s_Shard, false, new Vector3(0f, R(0f, 180f), 90f));
        // A small crate under the table's end and a stack of crates, a cauldron and a stone block in the south-east corner.
        Place(P + "Crate.prefab", g, new Vector3(-2.25f, 0f, 0.30f), -18f, 0.8f);
        Place(P + "Crate.prefab", g, new Vector3(2.87f, 0.4f, 0.76f), -6f, 0.85f);
        Place(P + "StoneBlock.prefab", g, new Vector3(2.45f, 0f, 0.35f), 30f);
        Place(P + "Cauldron.prefab", g, new Vector3(2.75f, 0f, 1.55f), 0f, 0.9f);
        // Spilled pages by the east crates.
        Prim(PrimitiveType.Quad, "LoosePage_E1", g, new Vector3(2.3f, 0.006f, 1.05f), new Vector3(0.21f, 0.28f, 1f), s_Parchment, false, new Vector3(90f, 33f, 0f));
        Prim(PrimitiveType.Quad, "LoosePage_E2", g, new Vector3(2.15f, 0.007f, 0.80f), new Vector3(0.21f, 0.28f, 1f), s_Parchment, false, new Vector3(90f, -48f, 0f));
    }

    /// <summary>
    /// Warm local pools of light where the eye should go (room 3's shader lights, Room3LocalLight), with shadow in
    /// between: candle-glow over Voldemort's notes and table, a warm accent along each shelf wall so the glossy orbs
    /// catch it, and a focused light framing the door and lock. With the
    /// braziers' fires (3) and the orbs' proximity light these are the room's 12 local lights (shader limit 12).
    /// </summary>
    static void BuildLocalLights(Transform root, Transform notes)
    {
        var g = Group("LocalLights", root).transform;
        void L(string name, Vector3 pos, Color color, float intensity, float range, float flicker)
        {
            var go = Group(name, g, pos);
            SetProps(go.AddComponent<Room3LocalLight>(), ("color", color), ("intensity", intensity), ("range", range), ("flicker", flicker), ("startOn", true));
        }
        // Warm pool on Voldemort's table and notes: the eye goes there first.
        L("NotesCandleGlow", new Vector3(-2.55f, 1.6f, 0.95f), new Color(1f, 0.66f, 0.36f), 1.9f, 2.6f, 0.25f);
        L("TableCandleGlow", new Vector3(-2.75f, 1.05f, 1.55f), new Color(1f, 0.6f, 0.3f), 1.2f, 1.6f, 0.35f);
        // Warm accent along each shelf wall, from above and in front, so the glossy plain orbs catch a glassy highlight.
        var warm = new Color(1f, 0.74f, 0.48f);
        L("ShelfLight_West_S", new Vector3(-2.15f, 2.3f, 2.9f), warm, 1.05f, 2.3f, 0.08f);
        L("ShelfLight_West_N", new Vector3(-2.15f, 2.3f, 5.1f), warm, 1.05f, 2.3f, 0.08f);
        L("ShelfLight_East_S", new Vector3(2.15f, 2.3f, 2.9f), warm, 1.05f, 2.3f, 0.08f);
        L("ShelfLight_East_N", new Vector3(2.15f, 2.3f, 5.1f), warm, 1.05f, 2.3f, 0.08f);
        // A subtle focused light framing the door and its lock: the goal.
        L("DoorFrameLight", new Vector3(0f, 2.75f, 8.9f), new Color(1f, 0.7f, 0.42f), 1.8f, 2.7f, 0.05f);
        // A low warm glow over the crates and cauldron in the south-east corner (the lab's storage).
        L("StorageGlow", new Vector3(2.35f, 1.3f, 1.2f), new Color(1f, 0.62f, 0.34f), 0.9f, 1.9f, 0.2f);
    }

    // ================================================================ dev scene

    static void BuildDevScene(Scene scene, Transform zone, Transform room, BurningWeb webs, List<Brazier> braziers,
        List<ProphecyOrb> orbs, List<OrbSocket> sockets, ProphecyDoorLock doorLock, SpellBook book)
    {
        // A short corridor south of the entrance, so the player starts outside the webs.
        var stub = Group("DevCorridor", zone, Vector3.zero);
        stub.AddComponent<LightBarrier>();
        var s = stub.transform;
        Prim(PrimitiveType.Cube, "Floor", s, new Vector3(0f, -0.15f, -2.2f), new Vector3(3.4f, 0.3f, 4.4f), s_Floor, true);
        Prim(PrimitiveType.Cube, "Ceiling", s, new Vector3(0f, 2.75f, -2.2f), new Vector3(3.4f, 0.3f, 4.4f), s_Ceiling, true);
        Prim(PrimitiveType.Cube, "Wall_W", s, new Vector3(-1.5f, 1.3f, -2.2f), new Vector3(0.4f, 2.6f, 4.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_E", s, new Vector3(1.5f, 1.3f, -2.2f), new Vector3(0.4f, 2.6f, 4.4f), s_Wall, true);
        Prim(PrimitiveType.Cube, "Wall_S", s, new Vector3(0f, 1.3f, -4.2f), new Vector3(3.4f, 2.6f, 0.4f), s_Wall, true);

        // Player rig + HUD, copied from EscapeRoom_Main (opened read-only, closed without saving).
        CopyRigFromMain(scene, out var wand);

        var boot = new GameObject("Room3DevBootstrap").AddComponent<Room3DevBootstrap>();
        SetProps(boot, ("entranceWebs", webs), ("braziers", braziers), ("orbs", orbs), ("sockets", sockets),
            ("doorLock", doorLock), ("book", book));

        if (wand == null)
            Debug.LogWarning("[Room3Builder] No PlayerWand found in the copied rig.");
        else
        {
            // Incendio is room 2's reward and already sits on the copied PlayerWand (Assets/Scripts/Wand/IncendioSpell).
            AddSpell<AguamentiSpell>(wand, "Aguamenti", "aguamenti", "אגואמנטי", "Aguamenti", new Color(0.35f, 0.7f, 1f), s_Water, 0.4f);
        }
    }

    static void AddSpell<T>(Transform wand, string name, string id, string hebrew, string incantation, Color color, Material jet, float flash)
        where T : ElementalJetSpell
    {
        var existing = wand.Find(name);
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);
        var go = new GameObject(name);
        go.transform.SetParent(wand, false);
        go.transform.SetAsLastSibling();
        var spell = go.AddComponent<T>();
        SetProps(spell, ("id", id), ("displayName", hebrew), ("menuName", hebrew), ("incantation", incantation), ("color", color),
            ("unlocked", false), ("jetColor", color), ("jetMaterial", jet), ("flashIntensity", flash));
    }

    static void CopyRigFromMain(Scene dev, out Transform wand)
    {
        wand = null;
        var main = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(dev);
            GameObject rigSrc = null, hudSrc = null;
            foreach (var go in main.GetRootGameObjects())
            {
                if (rigSrc == null && go.GetComponentInChildren<Wand>(true) != null)
                    rigSrc = go;
                if (hudSrc == null)
                {
                    var hud = go.GetComponentInChildren<GameHUD>(true);
                    if (hud != null)
                        hudSrc = hud.gameObject;
                }
            }
            if (rigSrc == null)
                throw new System.InvalidOperationException("[Room3Builder] No rig with a Wand in " + MainScenePath);

            var rig = Object.Instantiate(rigSrc);
            rig.name = rigSrc.name;
            SceneManager.MoveGameObjectToScene(rig, dev);
            rig.transform.SetPositionAndRotation(new Vector3(0f, 0f, -1.6f), Quaternion.identity);
            CutForeignReferences(rig, main);
            var w = rig.GetComponentInChildren<Wand>(true);
            wand = w != null ? w.transform : null;

            if (hudSrc != null)
            {
                var managers = new GameObject("Managers");
                SceneManager.MoveGameObjectToScene(managers, dev);
                var hud = Object.Instantiate(hudSrc, managers.transform);
                hud.name = hudSrc.name;
                CutForeignReferences(hud, main);
            }
            else
                Debug.LogWarning("[Room3Builder] No GameHUD in " + MainScenePath);
        }
        finally
        {
            EditorSceneManager.CloseScene(main, true);
        }
    }

    /// <summary>References from the copies back into EscapeRoom_Main would break on save: cut and list them.</summary>
    static void CutForeignReferences(GameObject copy, Scene foreign)
    {
        foreach (var c in copy.GetComponentsInChildren<Component>(true))
        {
            if (c == null)
                continue;
            var so = new SerializedObject(c);
            var it = so.GetIterator();
            bool changed = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null)
                    continue;
                var o = it.objectReferenceValue;
                Scene s = default;
                if (o is GameObject g) s = g.scene;
                else if (o is Component comp) s = comp.gameObject.scene;
                if (s.IsValid() && s == foreign)
                {
                    Debug.Log($"[Room3Builder] Cut reference {c.GetType().Name}.{it.propertyPath} -> {o.name} (in EscapeRoom_Main).");
                    it.objectReferenceValue = null;
                    changed = true;
                }
            }
            if (changed)
                so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
