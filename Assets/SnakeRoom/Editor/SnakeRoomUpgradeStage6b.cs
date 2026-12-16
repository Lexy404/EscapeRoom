using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// SnakeRoom > Upgrade Room (Stage 6b - Cinematic Polish).
/// Works on top of Stage 6 (run Stage 6 first; it is already installed). Writes only under Assets/SnakeRoom. Safe to run again:
/// everything it adds lives under "Stage6b_Decor" / "GlaciusBook", which are rebuilt each time. Nothing of the team's files is changed:
/// the team's SpellBook lectern prefab is only INSTANTIATED (read only) and its texts / look are overridden on our own copy.
///   1. two old torches either side of the statue (dark until the first Lumos, then they light up one after the other)
///   2. tall, natural flames for the fire bowl (orange / yellow) and around the shield (green); an old-metal bowl
///   3. the Glacius book: the team's own Leviosa book (SpellBook + lectern), re-texted for Glacius, replaces the blue rectangle
///   4. tasks and story lines through the team's GameHUD (SnakeRoomQuests)
///   5. the wall writing and the puddle hint are removed; the decorative green crystals are removed
///   6. better textures for pillars, rings, coiled snakes, pedestal; an old iron gate with two serpents instead of the wheel
///   7. a little less fog
/// A one-time backup of the prefab and the scene is made in Assets/SnakeRoom/Backups.
/// </summary>
public static class SnakeRoomUpgradeStage6b
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";
    const string BookPrefabPath = "Assets/Prefabs/Dungeon/Puzzle/SpellBookLectern.prefab";    // the team's book (read only)
    const string MatFolder = "Assets/SnakeRoom/Materials";
    const string GenRoot = "Assets/SnakeRoom/Generated";
    const string GenFolder = "Assets/SnakeRoom/Generated/Stage6b";
    const string BackupFolder = "Assets/SnakeRoom/Backups";
    const string DecorName = "Stage6b_Decor";
    const string BookName = "GlaciusBook";

    static StringBuilder s_Report;

    // Stage 6c FIX: Mathf.SmoothStep(from, to, t) is NOT the shader-style smoothstep(edge0, edge1, x) - it blends between two values.
    // The picture generators below were written with the shader meaning, so the flame came out as a thin line, the snowflake as a solid
    // square and the stone as flat grey. This is the shader-style function they need.
    internal static float SStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-6f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    [MenuItem("SnakeRoom/Upgrade Room (Stage 6b - Cinematic Polish)")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name.ToLower() != "snakeroom")
        {
            EditorUtility.DisplayDialog("SnakeRoom", "The open scene is \"" + scene.name + "\".\nThis upgrade only works in the scene named \"SnakeRoom\". Nothing was changed.", "OK");
            return;
        }
        s_Report = new StringBuilder();
        EnsureFolder(GenRoot);
        EnsureFolder(GenFolder);
        EnsureFolder(BackupFolder);
        MakeBackups();

        int changes = 0;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                changes += Setup(contents, "Prefab");
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }
        else s_Report.AppendLine("Prefab not found (skipped).");

        GameObject room = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "SnakeRoom") room = go;
        if (room == null)
            s_Report.AppendLine("Scene: no object named \"SnakeRoom\" (only the prefab was upgraded).");
        else
        {
            var src = PrefabUtility.IsPartOfPrefabInstance(room) ? PrefabUtility.GetCorrespondingObjectFromSource(room) : null;
            bool connected = src != null && AssetDatabase.GetAssetPath(src) == PrefabPath;
            if (connected)
                s_Report.AppendLine("Scene: the room is connected to the prefab, so it takes the upgrade from the prefab by itself.");
            else
            {
                changes += Setup(room, "Scene");
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        string title = changes > 0 ? "Stage 6b done. Save the scene (Ctrl+S), then press Play." : "Stage 6b: nothing was changed (see below).";
        Debug.Log("[SnakeRoom 6b]\n" + title + "\n" + s_Report);
        EditorUtility.DisplayDialog("SnakeRoom - stage 6b", title + "\n\n" + s_Report, "OK");
    }

    static void MakeBackups()
    {
        string[] files = { PrefabPath, "Assets/Scenes/SnakeRoom.unity" };
        foreach (var f in files)
        {
            string dst = BackupFolder + "/" + Path.GetFileNameWithoutExtension(f) + "_before_stage6b" + Path.GetExtension(f);
            if (AssetDatabase.LoadMainAssetAtPath(f) != null && AssetDatabase.LoadMainAssetAtPath(dst) == null)
            {
                AssetDatabase.CopyAsset(f, dst);
                s_Report.AppendLine("Backup made: " + dst);
            }
        }
    }

    // ===================================================================== setup

    static int Setup(GameObject root, string where)
    {
        var rep = s_Report;
        var rt = root.transform;
        var basilisk = root.GetComponentInChildren<Basilisk>(true);
        var fireBowl = root.GetComponentInChildren<FireBowl>(true);
        var flames = root.GetComponentInChildren<GreenFlames>(true);
        var shield = root.GetComponentInChildren<ShieldTarget>(true);
        var controller = root.GetComponentInChildren<SnakeRoomController>(true);
        if (basilisk == null || fireBowl == null || flames == null || shield == null || controller == null)
        {
            rep.AppendLine(where + ": the room is missing a part (Basilisk / FireBowl / GreenFlames / ShieldTarget / controller). Skipped.");
            return 0;
        }
        if (Find(rt, "Stage6_Decor") == null)
            rep.AppendLine(where + ": WARNING - Stage 6 was not run on this room (no Stage6_Decor). Stage 6b still works, but run Stage 6 first for the best result.");

        // clean rebuild of what this tool owns
        foreach (var n in new[] { DecorName, BookName })
        {
            var old = Find(rt, n);
            while (old != null) { Object.DestroyImmediate(old.gameObject); old = Find(rt, n); }
        }
        var decor = new GameObject(DecorName).transform;
        decor.SetParent(rt, false);

        // ---------- generated pictures and materials
        var tFlame = MakeTexture("Stage6b_Flame", 128, 256, false, true, TexFlame);
        var tRune = MakeTexture("Stage6b_IceRune", 256, 256, false, true, TexRune);
        var tMoss = MakeTexture("Stage6b_MossStone", 256, 256, true, false, TexMossStone);
        var tMetal = MakeTexture("Stage6b_AgedMetal", 128, 128, true, false, TexAgedMetal);
        var tScales = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SnakeRoom/Generated/SnakeScales_Albedo.png");
        var tIron = FindTex("T_IronDoor");

        var matFlameOrange = FlameMat("Stage6b_FlameOrange", tFlame, new Color(1f, 0.52f, 0.1f, 1f));
        var matFlameCore = FlameMat("Stage6b_FlameCore", tFlame, new Color(1f, 0.9f, 0.5f, 1f));
        var matFlameGreen = FlameMat("Stage6b_FlameGreen", tFlame, new Color(0.15f, 1f, 0.35f, 1f));
        var matFlameGreenCore = FlameMat("Stage6b_FlameGreenCore", tFlame, new Color(0.75f, 1f, 0.8f, 1f));
        var matStone = Lit("Stage6b_Stone", new Color(0.8f, 0.86f, 0.84f), new Color(0.03f, 0.045f, 0.04f), tMoss, new Vector2(2f, 4f));
        var matStoneFlat = Lit("Stage6b_StoneBlock", new Color(0.8f, 0.86f, 0.84f), new Color(0.03f, 0.045f, 0.04f), tMoss, new Vector2(1.5f, 1.5f));
        var matRing = Lit("Stage6b_Ring", new Color(0.85f, 0.85f, 0.8f), new Color(0.03f, 0.035f, 0.03f), tMetal, new Vector2(3f, 1f));
        var matCoil = Lit("Stage6b_CoilSnake", new Color(0.35f, 0.55f, 0.32f), new Color(0.025f, 0.05f, 0.03f), tScales != null ? tScales : FindTex("T_SnakeSkin"), new Vector2(10f, 1.2f));
        var matBowl = Lit("Stage6b_BowlMetal", new Color(0.95f, 0.9f, 0.8f), new Color(0.05f, 0.035f, 0.02f), tMetal, new Vector2(3f, 2f));
        var matIron = Lit("Stage6b_Iron", new Color(0.55f, 0.52f, 0.5f), new Color(0.02f, 0.02f, 0.022f), tIron != null ? tIron : tMetal, new Vector2(1f, 1f));
        var matWood = Lit("Stage6b_TorchWood", new Color(0.2f, 0.12f, 0.07f), new Color(0.02f, 0.012f, 0.006f), null, Vector2.one);
        var matGoldEye = Glow("Stage6b_SerpentEye", new Color(1f, 0.75f, 0.15f));
        var matCoal = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/Stage6_Coal.mat");

        var cross = SaveMesh("Stage6b_FlameCross", FlameCross());

        // ---------- 1. torches
        BuildTorches(decor, controller, basilisk, matWood, matIron, matFlameOrange, matFlameCore, matCoal, cross);

        // ---------- 2. flames
        BuildBowlFlame(fireBowl, matBowl, matFlameOrange, matFlameCore, cross);
        BuildGreenFlames(flames, matFlameGreen, matFlameGreenCore, cross);

        // ---------- 3. the Glacius book
        BuildBook(rt, decor, controller, tRune);

        // ---------- 4. tasks and messages
        var quests = root.GetComponent<SnakeRoomQuests>();
        if (quests == null) quests = root.AddComponent<SnakeRoomQuests>();
        quests.room = controller; quests.basilisk = basilisk; quests.fireBowl = fireBowl;
        EditorUtility.SetDirty(quests);

        // ---------- 5. removals
        int removed = 0;
        foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            if (t != null && t.text != null && t.text.Contains("witness its own curse")) { Object.DestroyImmediate(t.gameObject); removed++; }
        var wallText = Find(rt, "WallText");
        while (wallText != null) { Object.DestroyImmediate(wallText.gameObject); wallText = Find(rt, "WallText"); removed++; }
        foreach (var n in new[] { "Crystals_1", "Crystals_2", "CrystalLight_1" })
        {
            var c = Find(rt, n);
            while (c != null) { Object.DestroyImmediate(c.gameObject); c = Find(rt, n); removed++; }
        }
        rep.AppendLine(where + ": removed " + removed + " object(s) (wall writing, green decorative crystals).");
        controller.reflectionHint = "";

        // ---------- 6. look
        RetextureStone(rt, matStone, matStoneFlat, matRing, matCoil);
        BuildGate(rt, decor, controller, matIron, matCoil, matGoldEye);

        // ---------- 7. air: a little less fog (only inside the room, as before)
        controller.fogDensity = Mathf.Min(controller.fogDensity, 0.03f);
        EditorUtility.SetDirty(controller);

        rep.AppendLine(where + ": upgraded.");
        EditorUtility.SetDirty(root);
        return 1;
    }

    // ===================================================================== torches

    static void BuildTorches(Transform decor, SnakeRoomController controller, Basilisk basilisk, Material wood, Material iron, Material flame, Material core, Material coalMat, Mesh cross)
    {
        var holder = new GameObject("Torches").transform;
        holder.SetParent(decor, false);
        var handle = SaveMesh("Stage6b_TorchBody", Lathe(new[]
        {
            P(0f, 0f), P(0.03f, 0f), P(0.035f, 0.1f), P(0.028f, 0.55f), P(0.045f, 0.68f), P(0.1f, 0.74f), P(0.12f, 0.86f), P(0.115f, 0.9f),
            P(0.095f, 0.9f), P(0.09f, 0.8f), P(0f, 0.78f)
        }, 14));
        var plate = SaveMesh("Stage6b_TorchRing", Lathe(new[] { P(0.05f, 0.4f), P(0.075f, 0.4f), P(0.075f, 0.46f), P(0.05f, 0.46f) }, 12));
        var fxs = new List<SnakeRoomFlameFx>();
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -4.9f : 4.9f;
            var torch = new GameObject(i == 0 ? "Torch_Left" : "Torch_Right").transform;
            torch.SetParent(holder, false);
            torch.localPosition = new Vector3(x, 1.7f, 7.6f);
            torch.localRotation = Quaternion.Euler(-16f, 0f, 0f);               // the top leans a little into the room
            AddMesh(torch, "Body", handle, wood);
            AddMesh(torch, "Rings", plate, iron);
            // iron bracket on the wall: a plate and an arm (no colliders)
            var bracket = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(bracket.GetComponent<Collider>());
            bracket.name = "Bracket"; bracket.transform.SetParent(holder, false);
            bracket.transform.localPosition = new Vector3(x, 1.95f, 7.93f);
            bracket.transform.localScale = new Vector3(0.22f, 0.5f, 0.07f);
            bracket.GetComponent<Renderer>().sharedMaterial = iron;
            var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(arm.GetComponent<Collider>());
            arm.name = "Arm"; arm.transform.SetParent(holder, false);
            arm.transform.localPosition = new Vector3(x, 2.15f, 7.78f);
            arm.transform.localScale = new Vector3(0.07f, 0.07f, 0.35f);
            arm.GetComponent<Renderer>().sharedMaterial = iron;

            var light = MakeLight(torch, "TorchLight", new Vector3(0f, 1.15f, -0.15f), new Color(1f, 0.6f, 0.26f), 2.6f, 9f);
            var fx = BuildFlame(torch, "TorchFlame", new Vector3(0f, 0.86f, 0f), 0.34f, 0.62f, flame, core, cross, false, light);
            fxs.Add(fx);
        }
        var ctl = holder.gameObject.AddComponent<SnakeRoomTorches>();
        ctl.room = controller; ctl.basilisk = basilisk; ctl.torches = fxs.ToArray();
    }

    // ===================================================================== flames

    static void BuildBowlFlame(FireBowl bowl, Material bowlMat, Material flame, Material core, Mesh cross)
    {
        var b = bowl.transform.Find("Base");
        if (b != null) { var r = b.GetComponent<MeshRenderer>(); if (r != null) r.sharedMaterial = bowlMat; }
        var f = bowl.flame.transform;
        foreach (var n in new[] { "FireMain", "Stage6b_Flame" })
        {
            var old = f.Find(n);
            while (old != null) { Object.DestroyImmediate(old.gameObject); old = f.Find(n); }
        }
        // the old round particle cloud is replaced by tongues; the embers (sparks) and the coals stay
        var light = f.Find("FireLight") != null ? f.Find("FireLight").GetComponent<Light>() : null;
        if (light != null)
        {
            light.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            light.intensity = 2.8f; light.range = 9f;
            light.color = new Color(1f, 0.6f, 0.25f);
            // Stage 6 flickers this light around a stored base value: raise that value too, or the change would be overwritten every frame
            var s6 = bowl.transform.root.GetComponentInChildren<SnakeRoomStage6Fx>(true);
            if (s6 != null && s6.flickerLights != null && s6.baseIntensity != null)
                for (int i = 0; i < s6.flickerLights.Length && i < s6.baseIntensity.Length; i++)
                    if (s6.flickerLights[i] == light) { s6.baseIntensity[i] = light.intensity; EditorUtility.SetDirty(s6); }
        }
        // the SnakeRoomStage6Fx already flickers this light; the flame object itself starts out switched off and Incendio switches it on
        var fx = BuildFlame(f, "Stage6b_Flame", new Vector3(0f, -0.12f, 0f), 0.95f, 1.55f, flame, core, cross, true, null);
        fx.growSeconds = 0.6f; fx.swayDegrees = 8f; fx.heightFlicker = 0.22f;
        EditorUtility.SetDirty(bowl);
    }

    static void BuildGreenFlames(GreenFlames gf, Material flame, Material core, Mesh cross)
    {
        var v = gf.visuals.transform;
        foreach (var n in new[] { "GreenFlameFx_1", "GreenFlameFx_2", "GreenFlameFx_3", "GreenFlameFx_4", "GreenFlameFx_5" })
        {
            var old = v.Find(n);
            while (old != null) { Object.DestroyImmediate(old.gameObject); old = v.Find(n); }
        }
        for (int i = v.childCount - 1; i >= 0; i--)
            if (v.GetChild(i).name.StartsWith("Stage6b_GreenFlame"))
                Object.DestroyImmediate(v.GetChild(i).gameObject);
        // a ring of tall tongues round the shield (the ring lies in the wall plane: y up, z along the wall)
        const int count = 8;
        for (int i = 0; i < count; i++)
        {
            float a = i / (float)count * 6.2832f;
            float y = Mathf.Sin(a) * 0.6f, z = Mathf.Cos(a) * 0.6f;
            float h = Mathf.Lerp(1.25f, 0.75f, (Mathf.Sin(a) + 1f) * 0.5f);      // the lower ones are the tallest
            var fx = BuildFlame(v, "Stage6b_GreenFlame_" + i, new Vector3(0f, y - 0.15f, z), 0.4f, h, flame, core, cross, true, null);
            fx.speed = 1.15f; fx.swayDegrees = 11f; fx.growSeconds = 0.5f;
        }
        EditorUtility.SetDirty(gf);
    }

    static SnakeRoomFlameFx BuildFlame(Transform parent, string name, Vector3 pos, float width, float height, Material outer, Material core, Mesh cross, bool burnOnStart, Light light)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.localPosition = pos;
        var list = new List<Transform>();
        list.Add(Tongue(root, "T0", Vector3.zero, 0f, width, height, outer, cross));
        list.Add(Tongue(root, "T1", new Vector3(0.12f * width, 0f, 0.06f * width), 40f, width * 0.72f, height * 0.82f, outer, cross));
        list.Add(Tongue(root, "T2", new Vector3(-0.1f * width, 0f, -0.08f * width), 80f, width * 0.6f, height * 0.68f, outer, cross));
        list.Add(Tongue(root, "T3", Vector3.zero, 20f, width * 0.46f, height * 0.56f, core, cross));
        var fx = root.gameObject.AddComponent<SnakeRoomFlameFx>();
        fx.tongues = list.ToArray();
        fx.burnOnStart = burnOnStart;
        fx.flameLight = light;
        return fx;
    }

    static Transform Tongue(Transform parent, string name, Vector3 pos, float yaw, float width, float height, Material mat, Mesh cross)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        g.transform.localScale = new Vector3(width, height, width);
        g.AddComponent<MeshFilter>().sharedMesh = cross;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return g.transform;
    }

    // Three flame-shaped cards crossing at 60 degrees, standing on y = 0, 1 m tall and 1 m wide.
    static Mesh FlameCross()
    {
        var vs = new List<Vector3>(); var uv = new List<Vector2>(); var ts = new List<int>();
        for (int k = 0; k < 3; k++)
        {
            float a = k * 60f * Mathf.Deg2Rad;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.5f;
            int i = vs.Count;
            vs.Add(-d); vs.Add(d); vs.Add(-d + Vector3.up); vs.Add(d + Vector3.up);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
            ts.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
        }
        var m = new Mesh();
        m.SetVertices(vs); m.SetUVs(0, uv); m.SetTriangles(ts, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // ===================================================================== the Glacius book (the team's SpellBook, our texts)

    static void BuildBook(Transform rt, Transform decor, SnakeRoomController controller, Texture2D runeTex)
    {
        var rep = s_Report;
        var bookPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BookPrefabPath);
        if (bookPrefab == null)
        {
            rep.AppendLine("The team's book (" + BookPrefabPath + ") was not found: the old book stays. Copy the team's Assets/Prefabs/Dungeon folder into the project and run this again.");
            return;
        }
        var holder = new GameObject(BookName).transform;
        holder.SetParent(rt, false);
        holder.localPosition = new Vector3(6.2f, 1.2f, 4f);        // where the old book was (the room opens the book when the player walks up to this point)
        var lectern = (GameObject)PrefabUtility.InstantiatePrefab(bookPrefab, holder);
        lectern.transform.localPosition = new Vector3(0f, -1.2f, 0f);
        lectern.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);       // the reader stands on the room side (towards -x)
        MakeLight(holder, "BookGlow", new Vector3(-0.5f, 0.55f, 0f), new Color(0.55f, 0.8f, 1f), 0.9f, 3.5f);

        var book = lectern.GetComponentInChildren<SpellBook>(true);
        if (book == null) { rep.AppendLine("The team's book prefab has no SpellBook component. Skipped."); return; }

        // the vines belong to the Leviosa room's puzzle: off here, and the book must not wait for them
        var vines = Find(lectern.transform, "Vines");
        if (vines != null) vines.gameObject.SetActive(false);
        var so = new SerializedObject(book);
        so.FindProperty("spellId").stringValue = "glacius";
        so.FindProperty("hint").stringValue = "";
        so.FindProperty("snare").objectReferenceValue = null;
        so.ApplyModifiedPropertiesWithoutUndo();

        SetText(lectern.transform, "Title", "GLACIUS");
        SetText(lectern.transform, "HebrewName", "גלאסיוס");
        SetText(lectern.transform, "Description", "כוונו את השרביט אל המים ולחשו את המילים, והם יקפאו לקרח.");
        SetText(lectern.transform, "MarginNote", "שימושי נגד מה שזוחל מתוך המים");
        SetText(lectern.transform, "Signature", "– סלזאר");

        // left page: an ice rune instead of the Leviosa wand gesture
        var gesture = Find(lectern.transform, "Gesture");
        var gr = gesture != null ? gesture.GetComponent<Renderer>() : null;
        if (gr != null && gr.sharedMaterial != null)
        {
            var m = CopyMaterial(gr.sharedMaterial, "Stage6b_IceRune");
            foreach (var prop in new[] { "_BaseMap", "_MainTex" })
                if (m.HasProperty(prop)) m.SetTexture(prop, runeTex);
            var ice = new Color(0.55f, 0.88f, 1.15f, 1f);
            if (m.HasProperty("_Color")) m.SetColor("_Color", ice);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", ice);
            EditorUtility.SetDirty(m);
            SetMaterial(gr, 0, m);
        }
        // the shine behind the open book: ice blue
        var haloT = Find(lectern.transform, "Halo");
        var hr = haloT != null ? haloT.GetComponent<Renderer>() : null;
        if (hr != null && hr.sharedMaterial != null)
        {
            var m = CopyMaterial(hr.sharedMaterial, "Stage6b_IceHalo");
            var c = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.black;
            float lum = Mathf.Max(0.12f, (c.r + c.g + c.b) / 3f * 1.2f);
            if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(lum * 0.45f, lum * 0.9f, lum * 1.3f, c.a));
            EditorUtility.SetDirty(m);
            SetMaterial(hr, 0, m);
        }
        // sparks while the book writes: ice crystals (a gentle cold glitter)
        var sparks = Find(lectern.transform, "Sparks");
        var ps = sparks != null ? sparks.GetComponent<ParticleSystem>() : null;
        if (ps != null)
        {
            try
            {
                var pso = new SerializedObject(ps);
                var sc = pso.FindProperty("InitialModule.startColor");
                if (sc != null)
                {
                    var mn = sc.FindPropertyRelative("minColor"); var mx = sc.FindPropertyRelative("maxColor");
                    if (mn != null) mn.colorValue = new Color(0.6f, 0.9f, 1f, 1f);
                    if (mx != null) mx.colorValue = new Color(0.85f, 0.97f, 1f, 1f);
                }
                pso.ApplyModifiedPropertiesWithoutUndo();
            }
            catch (System.Exception e) { rep.AppendLine("Could not recolour the book sparks (harmless): " + e.Message); }
        }
        // a lamp on the stand so the book is seen even before the wand is pointed at it (cold, soft)
        controller.book = holder;
        controller.spellBook = book;
        controller.bookOpenDistance = 1.3f;
        // the old cube and the old stand are hidden for good (the controller no longer uses them)
        var oldBook = Find(rt, "GlacialBook");
        if (oldBook != null) oldBook.gameObject.SetActive(false);
        var oldStand = Find(rt, "BookStand");
        if (oldStand != null)
        {
            var r = oldStand.GetComponent<Renderer>(); if (r != null) r.enabled = false;
        }
        holder.gameObject.SetActive(false);              // appears when the basilisk turns to stone (as before)
        EditorUtility.SetDirty(controller);
        rep.AppendLine("Glacius book: the team's SpellBook lectern was instantiated (read only) and re-texted; the old blue rectangle is hidden.");
    }

    static void SetText(Transform root, string name, string text)
    {
        var t = Find(root, name);
        var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
        if (tmp == null) { s_Report.AppendLine("Book text \"" + name + "\" was not found on the team's book (skipped)."); return; }
        var so = new SerializedObject(tmp);
        var p = so.FindProperty("m_text");
        if (p != null) { p.stringValue = text; so.ApplyModifiedPropertiesWithoutUndo(); }
    }

    static void SetMaterial(Renderer r, int index, Material m)
    {
        var so = new SerializedObject(r);
        var arr = so.FindProperty("m_Materials");
        if (arr != null && arr.arraySize > index)
        {
            arr.GetArrayElementAtIndex(index).objectReferenceValue = m;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static Material CopyMaterial(Material src, string name)
    {
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(src);
            AssetDatabase.CreateAsset(m, path);
        }
        else
        {
            m.shader = src.shader;
            m.CopyPropertiesFromMaterial(src);
        }
        return m;
    }

    // ===================================================================== look: stone, rings, snakes, pedestal, gate

    static void RetextureStone(Transform rt, Material stone, Material stoneFlat, Material ring, Material coil)
    {
        for (int i = 1; i <= 6; i++)
            SetMat(rt, "Pillar_" + i, stone);
        foreach (var t in rt.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            var r = t.GetComponent<MeshRenderer>();
            if (r == null) continue;
            var parent = t.parent != null ? t.parent.name : "";
            if (parent.StartsWith("PillarDecor_"))
            {
                if (n == "Base" || n == "Cap") r.sharedMaterial = stone;
                else if (n == "Ring") r.sharedMaterial = ring;
                else if (n == "CoiledSnake") r.sharedMaterial = coil;
            }
            else if (n == "GateJamb_L" || n == "GateJamb_R" || n == "GateLintel" || n == "GateKeystone")
                r.sharedMaterial = stoneFlat;
        }
        var ped = Find(rt, "ShieldPedestal");
        if (ped != null)
            foreach (var r in ped.GetComponentsInChildren<MeshRenderer>(true))
                r.sharedMaterial = stone;
    }

    static void BuildGate(Transform rt, Transform decor, SnakeRoomController controller, Material iron, Material snakeMat, Material eye)
    {
        if (controller.gate == null) return;
        // the modern wheel (Stage 6) goes; an old barred gate with two serpents comes instead, riding on the gate so it rises with it
        var wheel = Find(rt, "GateMedallion");
        while (wheel != null) { Object.DestroyImmediate(wheel.gameObject); wheel = Find(rt, "GateMedallion"); }
        var gr = controller.gate.GetComponent<Renderer>();
        if (gr != null) gr.sharedMaterial = iron;
        var g = new GameObject("GateOrnament").transform;
        g.SetParent(decor, false);
        g.position = controller.gate.position;
        float face = -0.19f;                          // the room side of the gate (x towards the room is negative)
        // bars
        for (int i = 0; i < 5; i++)
            Bar(g, "BarV_" + i, new Vector3(face, 0f, -1.2f + i * 0.6f), new Vector3(0.07f, 2.95f, 0.07f), iron);
        for (int i = 0; i < 5; i++)
            Bar(g, "BarH_" + i, new Vector3(face, -1.2f + i * 0.6f, 0f), new Vector3(0.07f, 0.07f, 2.95f), iron);
        // two serpents climbing in S curves, facing each other at the top
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? -1f : 1f;
            var path = new List<Vector3>();
            const int steps = 40;
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                float y = Mathf.Lerp(-1.3f, 1.1f, t);
                float z = side * (0.18f + 0.5f * Mathf.Sin(t * 6.2832f * 1.1f) * (0.35f + 0.65f * t)) + side * 0.35f * (1f - t) * 0.5f;
                path.Add(new Vector3(face - 0.06f, y, z));
            }
            var tube = SaveMesh("Stage6b_GateSerpent_" + s, Tube(path, 0.075f, 0.04f, 8));
            AddMesh(g, "Serpent_" + s, tube, snakeMat);
            // head: a flattened ellipsoid with two glowing eyes
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.name = "SerpentHead_" + s; head.transform.SetParent(g, false);
            head.transform.localPosition = path[path.Count - 1] + new Vector3(0f, 0.07f, -side * 0.02f);
            head.transform.localScale = new Vector3(0.1f, 0.2f, 0.12f);
            head.GetComponent<Renderer>().sharedMaterial = snakeMat;
            foreach (float e in new[] { -1f, 1f })
            {
                var eyeObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(eyeObj.GetComponent<Collider>());
                eyeObj.name = "Eye"; eyeObj.transform.SetParent(head.transform, false);
                eyeObj.transform.localPosition = new Vector3(-0.38f, 0.2f, e * 0.32f);
                eyeObj.transform.localScale = Vector3.one * 0.16f;
                eyeObj.GetComponent<Renderer>().sharedMaterial = eye;
            }
        }
        var follow = g.gameObject.AddComponent<SnakeRoomFollow6>();
        follow.target = controller.gate; follow.offset = g.position - controller.gate.position;
    }

    static void Bar(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(b.GetComponent<Collider>());
        b.name = name; b.transform.SetParent(parent, false);
        b.transform.localPosition = pos; b.transform.localScale = scale;
        b.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // ===================================================================== generated pictures

    internal delegate Color PixelFn(float u, float v);

    static Texture2D MakeTexture(string name, int w, int h, bool tile, bool alpha, PixelFn fn)
    {
        return MakeTextureIn(GenFolder, name, w, h, tile, alpha, fn);
    }

    internal static Texture2D MakeTextureIn(string folder, string name, int w, int h, bool tile, bool alpha, PixelFn fn)
    {
        string path = folder + "/" + name + ".png";
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = fn((x + 0.5f) / w, (y + 0.5f) / h);
        tex.SetPixels32(px);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.alphaIsTransparency = alpha;
            imp.mipmapEnabled = true;
            imp.maxTextureSize = 256;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Stage 6c: rewrites the four generated pictures of stage 6b with the fixed functions (same files, so every material keeps its link).</summary>
    internal static void RegenerateTextures()
    {
        EnsureFolder(GenRoot);
        EnsureFolder(GenFolder);
        MakeTexture("Stage6b_Flame", 128, 256, false, true, TexFlame);
        MakeTexture("Stage6b_IceRune", 256, 256, false, true, TexRune);
        MakeTexture("Stage6b_MossStone", 256, 256, true, false, TexMossStone);
        MakeTexture("Stage6b_AgedMetal", 128, 128, true, false, TexAgedMetal);
    }

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }
    static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
    static float VNoise(float x, float y, int period, int seed)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float a = Hash(Mod(xi, period), Mod(yi, period), seed), b = Hash(Mod(xi + 1, period), Mod(yi, period), seed);
        float c = Hash(Mod(xi, period), Mod(yi + 1, period), seed), d = Hash(Mod(xi + 1, period), Mod(yi + 1, period), seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    // seamless fractal noise: u, v in 0..1, base lattice of "period" cells
    internal static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        int p = period;
        for (int o = 0; o < octaves; o++)
        {
            sum += amp * VNoise(u * p, v * p, p, seed + o * 17);
            norm += amp; amp *= 0.5f; p *= 2;
        }
        return sum / norm;
    }
    // a flame: a teardrop that leans and licks, soft at the edges; grey value = brightness, alpha = the same
    static Color TexFlame(float u, float v)
    {
        float x = (u - 0.5f) * 2f;
        float lean = 0.18f * Mathf.Sin(v * 4.5f + 0.6f) * v;
        float half = 0.72f * Mathf.Pow(Mathf.Clamp01(1f - v), 0.85f) * SStep(0f, 0.14f, v);
        float n = Fbm(u * 0.999f, v * 0.999f, 4, 3, 3) - 0.5f;
        half *= 1f + 0.5f * n;
        float d = Mathf.Abs(x - lean) / Mathf.Max(0.001f, half);
        float k = Mathf.Clamp01(1f - d * d);
        k = Mathf.Pow(k, 1.4f) * Mathf.Pow(Mathf.Clamp01(1f - v), 0.3f);
        k *= Mathf.Lerp(0.75f, 1f, SStep(0f, 0.3f, v));            // a little dimmer at the very bottom (it burns on the bowl)
        return new Color(k, k, k, k);
    }

    // an ice rune: a six-armed snowflake with branches and two thin rings
    static Color TexRune(float u, float v)
    {
        float px = (u - 0.5f) * 2f, py = (v - 0.5f) * 2f;
        float best = 0f;
        for (int k = 0; k < 6; k++)
        {
            float a = -k * 60f * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            float x = px * cs - py * sn, y = px * sn + py * cs;
            best = Mathf.Max(best, Seg(x, y, 0f, 0f, 0.8f, 0f, 0.022f));
            foreach (var br in new[] { new Vector3(0.28f, 0.14f, 0.012f), new Vector3(0.5f, 0.2f, 0.016f), new Vector3(0.66f, 0.1f, 0.012f) })
            {
                best = Mathf.Max(best, Seg(x, y, br.x, 0f, br.x + br.y * 0.7f, br.y * 0.8f, br.z + 0.004f));
                best = Mathf.Max(best, Seg(x, y, br.x, 0f, br.x + br.y * 0.7f, -br.y * 0.8f, br.z + 0.004f));
            }
        }
        float r = Mathf.Sqrt(px * px + py * py);
        best = Mathf.Max(best, 1f - SStep(0.008f, 0.02f, Mathf.Abs(r - 0.9f)));
        best = Mathf.Max(best, (1f - SStep(0.008f, 0.02f, Mathf.Abs(r - 0.2f))) * 0.8f);
        best = Mathf.Max(best, 1f - SStep(0.02f, 0.06f, r));
        return new Color(best, best, best, best);            // white lines: the material tints them (gold, like the Leviosa page)
    }
    static float Seg(float px, float py, float ax, float ay, float bx, float by, float w)
    {
        float dx = bx - ax, dy = by - ay;
        float t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / Mathf.Max(0.00001f, dx * dx + dy * dy));
        float ex = ax + dx * t - px, ey = ay + dy * t - py;
        float d = Mathf.Sqrt(ex * ex + ey * ey);
        return 1f - SStep(w * 0.4f, w, d);
    }

    // old stone with dark cracks and moss patches (seamless)
    static Color TexMossStone(float u, float v)
    {
        float n = Fbm(u, v, 4, 5, 11);
        float grain = Fbm(u, v, 32, 2, 5);
        float ridge = Mathf.Abs(Fbm(u, v, 6, 4, 23) - 0.5f) * 2f;               // near 0 along a crack
        float crack = 1f - SStep(0.010f, 0.04f, ridge);
        float moss = SStep(0.58f, 0.72f, Fbm(u, v, 5, 4, 41) + 0.1f * (grain - 0.5f));
        float g = 0.5f + 0.34f * (n - 0.5f) + 0.14f * (grain - 0.5f);
        Color stone = new Color(g * 0.95f, g * 1.0f, g * 0.98f);
        Color mossC = new Color(0.2f + 0.1f * grain, 0.33f + 0.12f * grain, 0.12f);
        Color c = Color.Lerp(stone, mossC, moss * 0.8f);
        c *= 1f - 0.55f * crack;
        return new Color(c.r, c.g, c.b, 1f);
    }

    // dark old bronze with blue-green patina
    internal static Color TexAgedMetal(float u, float v)
    {
        float n = Fbm(u, v, 4, 4, 7);
        float fine = Fbm(u, v, 24, 2, 9);
        float pat = SStep(0.5f, 0.66f, Fbm(u, v, 3, 4, 31));
        Color bronze = new Color(0.3f + 0.15f * n, 0.22f + 0.1f * n, 0.12f + 0.06f * n) * (0.8f + 0.4f * fine);
        Color patina = new Color(0.2f, 0.42f + 0.1f * n, 0.36f + 0.08f * n);
        Color c = Color.Lerp(bronze, patina, pat * 0.8f);
        return new Color(c.r, c.g, c.b, 1f);
    }

    // ===================================================================== geometry helpers (same method as Stage 6)

    static Vector2 P(float r, float y) { return new Vector2(r, y); }

    static Mesh Lathe(Vector2[] pts, int seg)
    {
        var vs = new List<Vector3>(); var uvs = new List<Vector2>(); var ts = new List<int>();
        int n = pts.Length;
        float v0 = 0f;
        for (int s = 0; s < n - 1; s++)
        {
            Vector2 a = pts[s], b = pts[s + 1];
            float len = (b - a).magnitude;
            int baseIdx = vs.Count;
            for (int j = 0; j <= seg; j++)
            {
                float ang = j / (float)seg * 6.2832f, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                vs.Add(new Vector3(a.x * cs, a.y, a.x * sn)); uvs.Add(new Vector2(j / (float)seg * 2f, v0));
                vs.Add(new Vector3(b.x * cs, b.y, b.x * sn)); uvs.Add(new Vector2(j / (float)seg * 2f, v0 + len));
            }
            v0 += len;
            for (int j = 0; j < seg; j++)
            {
                int i0 = baseIdx + j * 2;
                ts.AddRange(new[] { i0, i0 + 1, i0 + 2, i0 + 2, i0 + 1, i0 + 3 });
            }
        }
        var m = new Mesh();
        m.SetVertices(vs); m.SetUVs(0, uvs); m.SetTriangles(ts, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Mesh Tube(List<Vector3> path, float r0, float r1, int sides)
    {
        var vs = new List<Vector3>(); var uvs = new List<Vector2>(); var ts = new List<int>();
        int n = path.Count;
        float along = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector3 tan = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 nor = Vector3.Cross(tan, Mathf.Abs(tan.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 bin = Vector3.Cross(tan, nor);
            float r = Mathf.Lerp(r0, r1, i / (float)(n - 1));
            if (i > 0) along += (path[i] - path[i - 1]).magnitude;
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * 6.2832f;
                vs.Add(path[i] + (nor * Mathf.Cos(a) + bin * Mathf.Sin(a)) * r);
                uvs.Add(new Vector2(s / (float)sides, along * 2f));
            }
        }
        int stride = sides + 1;
        for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * stride + s, b = a + stride;
                ts.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
        var m = new Mesh();
        m.SetVertices(vs); m.SetUVs(0, uvs); m.SetTriangles(ts, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static GameObject AddMesh(Transform parent, string name, Mesh mesh, Material mat)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    static Light MakeLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        var l = g.AddComponent<Light>();
        l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
        return l;
    }

    // ===================================================================== asset helpers

    static Mesh SaveMesh(string name, Mesh mesh)
    {
        string path = GenFolder + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        mesh.name = name;
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        existing.Clear();
        EditorUtility.CopySerialized(mesh, existing);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static Texture2D FindTex(string name)
    {
        foreach (var g in AssetDatabase.FindAssets(name + " t:Texture2D"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        return null;
    }

    static Material Lit(string name, Color color, Color selfLight, Texture2D tex, Vector2 tiling)
    {
        var m = LoadOrCreate(name, "EscapeRoom/ForestLit");
        m.SetColor("_BaseColor", color);
        m.SetColor("_SelfLight", selfLight);
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", tiling);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Glow(string name, Color color)
    {
        var m = LoadOrCreate(name, "EscapeRoom/Glow");
        m.SetColor("_Color", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    // additive, double-sided, soft: for the flame cards
    static Material FlameMat(string name, Texture2D tex, Color tint)
    {
        var m = LoadOrCreate(name, "Universal Render Pipeline/Particles/Unlit");
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", 5f);
        m.SetFloat("_DstBlend", 1f);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        m.SetColor("_BaseColor", tint);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material LoadOrCreate(string name, string shaderName)
    {
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        var shader = Shader.Find(shaderName);
        if (shader == null) throw new System.Exception("Shader not found: " + shaderName);
        m = new Material(shader);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void SetMat(Transform root, string name, Material m)
    {
        var t = Find(root, name);
        if (t == null || m == null) return;
        var r = t.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = m;
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
