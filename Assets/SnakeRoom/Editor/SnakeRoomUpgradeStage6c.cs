using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// SnakeRoom > Upgrade Room (Stage 6c - Visual, Audio &amp; UX Polish).
/// Works on top of Stage 6b (run 6b first; it is already installed). Writes only under Assets/SnakeRoom. Safe to run again: everything it adds
/// lives under objects named "Stage6c_...", which are rebuilt each time. Nothing of the team's files is changed (the team's book prefab and
/// GameHUD are only read / used).
///   1. fixes the pictures of stage 6b (the flame line, the solid blue snowflake square and the flat grey pillars all came from one wrong function)
///   2. fire light: the room's own shader (SnakeRoom/FireLit) replaces the team's ForestLit on the room's materials, so bowl / torches / green flames
///      really light the statue, walls, floor and snake (the headset's URP has no additional lights, so Light components never did)
///   3. real fire: particle flames for the bowl (big), the torches and the green flames around the shield
///   4. a smouldering hint over the bowl after the snake wakes, a warm flare at the statue's mouth when it comes out, a beacon at the gate after the book
///   5. a thick, engraved, serpent-decorated shield frame and a better pedestal (the mirror face, collider and mechanics are untouched)
///   6. the Glacius book: gold snowflake, the exact Hebrew texts
///   7. the cumulative task list (SnakeRoomQuests), the audio conductor (SnakeRoomAudio), a less glowing puddle
/// A one-time backup of the prefab and the scene is made in Assets/SnakeRoom/Backups.
/// </summary>
public static class SnakeRoomUpgradeStage6c
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";
    const string BookPrefabPath = "Assets/Prefabs/Dungeon/Puzzle/SpellBookLectern.prefab";
    const string MatFolder = "Assets/SnakeRoom/Materials";
    const string GenRoot = "Assets/SnakeRoom/Generated";
    const string GenFolder = "Assets/SnakeRoom/Generated/Stage6c";
    const string BackupFolder = "Assets/SnakeRoom/Backups";
    const string DecorName = "Stage6c_Decor";

    static StringBuilder s_Report;

    [MenuItem("SnakeRoom/Upgrade Room (Stage 6c - Visual, Audio & UX Polish)")]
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

        var fireLit = Shader.Find("SnakeRoom/FireLit");
        var flameShader = Shader.Find("SnakeRoom/Flame");
        if (fireLit == null || flameShader == null)
        {
            EditorUtility.DisplayDialog("SnakeRoom - stage 6c",
                "The room's new shaders were not found (SnakeRoom/FireLit, SnakeRoom/Flame).\nLook in the Console for a red error (a shader that did not compile), fix or send it to me, and run this again.\nNothing was changed.", "OK");
            return;
        }

        // the pictures of stage 6b were wrong (see SnakeRoomUpgradeStage6b.SStep): write them again, same files
        SnakeRoomUpgradeStage6b.RegenerateTextures();
        s_Report.AppendLine("Pictures: the stage 6b pictures (flame, snowflake, stone, metal) were drawn again with the corrected function.");

        int converted = ConvertMaterials(fireLit);
        s_Report.AppendLine("Materials: " + converted + " material(s) of the room now use the room's own shader (SnakeRoom/FireLit, with fire light).");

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
        string title = changes > 0 ? "Stage 6c done. Save the scene (Ctrl+S), then press Play." : "Stage 6c: nothing was changed (see below).";
        Debug.Log("[SnakeRoom 6c]\n" + title + "\n" + s_Report);
        EditorUtility.DisplayDialog("SnakeRoom - stage 6c", title + "\n\n" + s_Report, "OK");
    }

    static void MakeBackups()
    {
        string[] files = { PrefabPath, "Assets/Scenes/SnakeRoom.unity" };
        foreach (var f in files)
        {
            string dst = BackupFolder + "/" + Path.GetFileNameWithoutExtension(f) + "_before_stage6c" + Path.GetExtension(f);
            if (AssetDatabase.LoadMainAssetAtPath(f) != null && AssetDatabase.LoadMainAssetAtPath(dst) == null)
            {
                AssetDatabase.CopyAsset(f, dst);
                s_Report.AppendLine("Backup made: " + dst);
            }
        }
    }

    // Our materials (Assets/SnakeRoom/Materials) that use the team's forest shader now use the room's own copy of it, which adds the fire light.
    // Both shaders have exactly the same properties, so nothing about the look changes except the added light.
    static int ConvertMaterials(Shader fireLit)
    {
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MatFolder }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m != null && m.shader != null && m.shader.name == "EscapeRoom/ForestLit")
            {
                m.shader = fireLit;
                EditorUtility.SetDirty(m);
                n++;
            }
        }
        return n;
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
        var tail = root.GetComponentInChildren<TailPass>(true);
        if (basilisk == null || fireBowl == null || flames == null || shield == null || controller == null)
        {
            rep.AppendLine(where + ": the room is missing a part (Basilisk / FireBowl / GreenFlames / ShieldTarget / controller). Skipped.");
            return 0;
        }
        if (Find(rt, "Stage6b_Decor") == null)
            rep.AppendLine(where + ": WARNING - Stage 6b was not run on this room (no Stage6b_Decor). Run Stage 6b first; 6c still builds what it can.");

        // ---------- clean rebuild of what this tool owns
        foreach (var n in new[] { DecorName, "Stage6c_Flame", "Stage6c_GreenFlames", "Stage6c_Hint", "Stage6c_ShieldDecor", "Stage6c_PedestalDecor", "Stage6c_TorchFlame",
                                   "Stage6b_Flame", "TorchFlame", "TorchLight" })
            RemoveAll(rt, n);
        foreach (var t in rt.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name.StartsWith("Stage6b_GreenFlame_"))
                Object.DestroyImmediate(t.gameObject);
        var decor = new GameObject(DecorName).transform;
        decor.SetParent(rt, false);

        // ---------- materials
        var mats = new Mats();
        mats.flameOuter = FlameMat("Stage6c_FlameOuter", new Color(1f, 0.62f, 0.18f), 0.30f, 1.3f, 0f);
        mats.flameCore = FlameMat("Stage6c_FlameCore", new Color(1f, 0.9f, 0.55f), 0.45f, 1.0f, 0f);
        mats.ember = FlameMat("Stage6c_Ember", new Color(1f, 0.7f, 0.3f), 1.8f, 1.6f, 1f);
        mats.greenOuter = FlameMat("Stage6c_GreenOuter", new Color(0.15f, 1f, 0.4f), 0.34f, 1.3f, 0f);
        mats.greenCore = FlameMat("Stage6c_GreenCore", new Color(0.8f, 1f, 0.85f), 0.45f, 1.0f, 0f);
        mats.greenEmber = FlameMat("Stage6c_GreenEmber", new Color(0.4f, 1f, 0.55f), 1.8f, 1.6f, 1f);
        mats.hintGlow = FlameMat("Stage6c_HintGlow", new Color(1f, 0.3f, 0.07f), 0f, 1.2f, 1f);

        // ---------- 1. fire: bowl, green flames, torches
        var bowlFx = BuildBowlFlame(fireBowl, mats);
        var greenFx = BuildGreenFlames(flames, mats);
        var torchFx = RebuildTorches(rt, controller, basilisk, mats);

        // ---------- 2. light sources, hints, cinematic emergence
        BuildLightingAndHints(rt, decor, controller, basilisk, fireBowl, bowlFx, torchFx, mats);

        // ---------- 3. shield and pedestal
        BuildShield(rt, shield);

        // ---------- 4. the Glacius book
        FixBook(rt, controller);

        // ---------- 5. tasks, audio, puddle
        SetUpQuests(root, controller, basilisk, fireBowl);
        SetUpAudio(decor, controller, basilisk, fireBowl, flames, shield, tail, torchFx);
        TunePuddle(root);

        controller.tailDelayAfterWake = 10f;
        EditorUtility.SetDirty(controller);
        rep.AppendLine(where + ": upgraded.");
        EditorUtility.SetDirty(root);
        return 1;
    }

    class Mats
    {
        public Material flameOuter, flameCore, ember, greenOuter, greenCore, greenEmber, hintGlow;
    }

    // ===================================================================== fire

    class PsSpec
    {
        public float rate = 20f, lifeMin = 0.8f, lifeMax = 1.2f, sizeMin = 0.3f, sizeMax = 0.5f, riseMin = 0.8f, riseMax = 1.2f;
        public float radius = 0.2f, thickness = 1f, noise = 0.3f, spread = 0.05f;
        public int max = 60;
        public Vector3 shapeRotation = new Vector3(-90f, 0f, 0f);
        public bool worldVelocity;
        public Color c0 = Color.white, c1 = Color.white, c2 = Color.white;
        public float a0 = 0f, a1 = 1f, a2 = 0.7f, a3 = 0f;
        public float sizeStart = 0.7f, sizePeak = 1f, sizeEnd = 0.3f;
    }

    static Gradient Grad(PsSpec s)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(s.c0, 0f), new GradientColorKey(s.c1, 0.35f), new GradientColorKey(s.c2, 1f) },
            new[] { new GradientAlphaKey(s.a0, 0f), new GradientAlphaKey(s.a1, 0.15f), new GradientAlphaKey(s.a2, 0.6f), new GradientAlphaKey(s.a3, 1f) });
        return g;
    }

    static ParticleSystem MakePS(Transform parent, string name, Vector3 localPos, Material mat, PsSpec s)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(s.lifeMin, s.lifeMax);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(s.sizeMin, s.sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);          // radians: a little lean, the flame stays upright
        main.startColor = Color.white;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.gravityModifier = 0f;
        main.maxParticles = s.max;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = s.rate;

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = s.radius;
        sh.radiusThickness = s.thickness;
        sh.arc = 360f;
        sh.rotation = s.shapeRotation;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = s.worldVelocity ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-s.spread, s.spread);
        vel.y = new ParticleSystem.MinMaxCurve(s.riseMin, s.riseMax);
        vel.z = new ParticleSystem.MinMaxCurve(-s.spread, s.spread);

        var nz = ps.noise;
        nz.enabled = s.noise > 0f;
        nz.strength = s.noise;
        nz.frequency = 0.9f;
        nz.scrollSpeed = 0.6f;
        nz.damping = true;
        nz.quality = ParticleSystemNoiseQuality.Low;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(Grad(s));

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, s.sizeStart), new Keyframe(0.3f, s.sizePeak), new Keyframe(1f, s.sizeEnd)));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        r.maxParticleSize = 1f;

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    // A full flame: outer fire, a bright core, and a few embers. size = overall scale (1 = the bowl's big flame).
    static ParticleSystem[] FlameSet(Transform parent, Vector3 pos, float k, Material outer, Material core, Material ember, bool green, float radiusScale)
    {
        var o = new PsSpec
        {
            rate = 40f * k, lifeMin = 0.85f, lifeMax = 1.3f, sizeMin = 0.55f * k, sizeMax = 0.9f * k, riseMin = 1.1f * k, riseMax = 1.7f * k,
            radius = 0.30f * radiusScale, noise = 0.35f * k, spread = 0.10f * k, max = 70,
            c0 = green ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.72f, 0.22f),
            c1 = green ? new Color(0.1f, 0.9f, 0.3f) : new Color(1f, 0.42f, 0.08f),
            c2 = green ? new Color(0.02f, 0.3f, 0.12f) : new Color(0.55f, 0.08f, 0.02f),
            a0 = 0f, a1 = 0.9f, a2 = 0.75f, a3 = 0f, sizeStart = 0.75f, sizePeak = 1f, sizeEnd = 0.25f
        };
        var c = new PsSpec
        {
            rate = 28f * k, lifeMin = 0.5f, lifeMax = 0.8f, sizeMin = 0.32f * k, sizeMax = 0.5f * k, riseMin = 0.9f * k, riseMax = 1.4f * k,
            radius = 0.16f * radiusScale, noise = 0.2f * k, spread = 0.05f * k, max = 45,
            c0 = green ? new Color(0.9f, 1f, 0.9f) : new Color(1f, 0.95f, 0.7f),
            c1 = green ? new Color(0.5f, 1f, 0.65f) : new Color(1f, 0.75f, 0.25f),
            c2 = green ? new Color(0.1f, 0.8f, 0.3f) : new Color(1f, 0.35f, 0.05f),
            a0 = 0f, a1 = 1f, a2 = 0.8f, a3 = 0f, sizeStart = 0.8f, sizePeak = 1f, sizeEnd = 0.2f
        };
        var e = new PsSpec
        {
            rate = 10f * k, lifeMin = 1.6f, lifeMax = 2.6f, sizeMin = 0.03f * k, sizeMax = 0.06f * k, riseMin = 0.6f * k, riseMax = 1.2f * k,
            radius = 0.30f * radiusScale, noise = 0.7f * k, spread = 0.18f * k, max = 40,
            c0 = green ? new Color(0.7f, 1f, 0.8f) : new Color(1f, 0.85f, 0.45f),
            c1 = green ? new Color(0.2f, 1f, 0.45f) : new Color(1f, 0.45f, 0.12f),
            c2 = green ? new Color(0.05f, 0.4f, 0.15f) : new Color(0.5f, 0.1f, 0.02f),
            a0 = 0f, a1 = 1f, a2 = 0.8f, a3 = 0f, sizeStart = 1f, sizePeak = 1f, sizeEnd = 0.2f
        };
        return new[]
        {
            MakePS(parent, "Outer", pos, outer, o),
            MakePS(parent, "Core", pos, core, c),
            MakePS(parent, "Embers", pos, ember, e)
        };
    }

    static SnakeRoomFlameFx BuildBowlFlame(FireBowl bowl, Mats m)
    {
        var f = bowl.flame.transform;
        var root = new GameObject("Stage6c_Flame").transform;
        root.SetParent(f, false);
        root.localPosition = new Vector3(0f, -0.12f, 0f);
        var systems = FlameSet(root, Vector3.zero, 1f, m.flameOuter, m.flameCore, m.ember, false, 1f);
        var fx = root.gameObject.AddComponent<SnakeRoomFlameFx>();
        fx.systems = systems;
        fx.burnOnStart = true;
        fx.growSeconds = 0.8f;
        var src = root.gameObject.AddComponent<SnakeRoomFireSource>();
        src.color = new Color(1f, 0.55f, 0.2f);
        src.intensity = 2.8f;
        src.range = 11f;
        src.flicker = 0.25f;
        src.follow = fx;
        EditorUtility.SetDirty(bowl);
        s_Report.AppendLine("Fire bowl: a big particle flame (outer fire, bright core, embers) and its fire light.");
        return fx;
    }

    static SnakeRoomFlameFx BuildGreenFlames(GreenFlames gf, Mats m)
    {
        var v = gf.visuals.transform;
        var root = new GameObject("Stage6c_GreenFlames").transform;
        root.SetParent(v, false);
        root.localPosition = new Vector3(0f, -0.15f, 0f);
        // a ring round the shield. The ring lies in the wall plane (y up, z along the wall): the shape is turned to match, the flames rise straight up in the world.
        var outer = new PsSpec
        {
            rate = 64f, lifeMin = 0.65f, lifeMax = 1.0f, sizeMin = 0.30f, sizeMax = 0.5f, riseMin = 0.55f, riseMax = 0.95f,
            radius = 0.6f, thickness = 0.12f, noise = 0.3f, spread = 0.06f, max = 90, worldVelocity = true, shapeRotation = new Vector3(0f, 90f, 0f),
            c0 = new Color(0.45f, 1f, 0.55f), c1 = new Color(0.1f, 0.9f, 0.3f), c2 = new Color(0.02f, 0.3f, 0.12f),
            a0 = 0f, a1 = 0.9f, a2 = 0.75f, a3 = 0f, sizeStart = 0.75f, sizePeak = 1f, sizeEnd = 0.25f
        };
        var core = new PsSpec
        {
            rate = 34f, lifeMin = 0.45f, lifeMax = 0.7f, sizeMin = 0.18f, sizeMax = 0.3f, riseMin = 0.5f, riseMax = 0.9f,
            radius = 0.58f, thickness = 0.08f, noise = 0.2f, spread = 0.04f, max = 50, worldVelocity = true, shapeRotation = new Vector3(0f, 90f, 0f),
            c0 = new Color(0.9f, 1f, 0.9f), c1 = new Color(0.5f, 1f, 0.65f), c2 = new Color(0.1f, 0.8f, 0.3f),
            a0 = 0f, a1 = 1f, a2 = 0.8f, a3 = 0f, sizeStart = 0.8f, sizePeak = 1f, sizeEnd = 0.2f
        };
        var spark = new PsSpec
        {
            rate = 16f, lifeMin = 1.2f, lifeMax = 2.0f, sizeMin = 0.025f, sizeMax = 0.055f, riseMin = 0.5f, riseMax = 1.1f,
            radius = 0.6f, thickness = 0.2f, noise = 0.6f, spread = 0.12f, max = 40, worldVelocity = true, shapeRotation = new Vector3(0f, 90f, 0f),
            c0 = new Color(0.7f, 1f, 0.8f), c1 = new Color(0.2f, 1f, 0.45f), c2 = new Color(0.05f, 0.4f, 0.15f),
            a0 = 0f, a1 = 1f, a2 = 0.8f, a3 = 0f, sizeStart = 1f, sizePeak = 1f, sizeEnd = 0.2f
        };
        var systems = new[]
        {
            MakePS(root, "Outer", Vector3.zero, m.greenOuter, outer),
            MakePS(root, "Core", Vector3.zero, m.greenCore, core),
            MakePS(root, "Sparks", Vector3.zero, m.greenEmber, spark)
        };
        var fx = root.gameObject.AddComponent<SnakeRoomFlameFx>();
        fx.systems = systems;
        fx.burnOnStart = true;
        fx.growSeconds = 0.6f;
        var src = root.gameObject.AddComponent<SnakeRoomFireSource>();
        src.color = new Color(0.25f, 1f, 0.5f);
        src.intensity = 1.8f;
        src.range = 7f;
        src.flicker = 0.3f;
        src.follow = fx;
        EditorUtility.SetDirty(gf);
        s_Report.AppendLine("Green flames: a ring of magic fire (outer, core, sparks) round the shield, with a green light.");
        return fx;
    }

    static SnakeRoomFlameFx[] RebuildTorches(Transform rt, SnakeRoomController controller, Basilisk basilisk, Mats m)
    {
        var torches = rt.GetComponentInChildren<SnakeRoomTorches>(true);
        var list = new List<SnakeRoomFlameFx>();
        foreach (var name in new[] { "Torch_Left", "Torch_Right" })
        {
            var torch = Find(rt, name);
            if (torch == null)
                continue;
            var root = new GameObject("Stage6c_TorchFlame").transform;
            root.SetParent(torch, false);
            root.localPosition = new Vector3(0f, 0.86f, 0f);
            var systems = FlameSet(root, Vector3.zero, 0.34f, m.flameOuter, m.flameCore, m.ember, false, 0.15f);
            var fx = root.gameObject.AddComponent<SnakeRoomFlameFx>();
            fx.systems = systems;
            fx.burnOnStart = false;
            fx.growSeconds = 0.9f;
            var src = root.gameObject.AddComponent<SnakeRoomFireSource>();
            src.color = new Color(1f, 0.52f, 0.18f);
            src.intensity = 3.2f;
            src.range = 12f;
            src.flicker = 0.3f;
            src.follow = fx;
            list.Add(fx);
        }
        if (torches != null && list.Count > 0)
        {
            torches.torches = list.ToArray();
            EditorUtility.SetDirty(torches);
            s_Report.AppendLine("Torches: " + list.Count + " particle flames with warm fire light (they still light after the first Lumos, just before the snake wakes).");
        }
        else
            s_Report.AppendLine("Torches: not found (run Stage 6b first). Skipped.");
        return list.ToArray();
    }

    // ===================================================================== lighting, hint, emergence, beacon

    static void BuildLightingAndHints(Transform rt, Transform decor, SnakeRoomController controller, Basilisk basilisk, FireBowl bowl, SnakeRoomFlameFx bowlFx, SnakeRoomFlameFx[] torchFx, Mats m)
    {
        // the manager that gives the fire sources to the shaders
        decor.gameObject.AddComponent<SnakeRoomFireLights>();

        // a warm glow on the statue's face and mouth (follows the torches; the torches light up just before the snake wakes)
        var face = new GameObject("StatueFaceFire").transform;
        face.SetParent(decor, false);
        face.localPosition = new Vector3(0f, 2.6f, 4.8f);
        var faceSrc = face.gameObject.AddComponent<SnakeRoomFireSource>();
        faceSrc.color = new Color(1f, 0.55f, 0.22f);
        faceSrc.intensity = 1.9f;
        faceSrc.range = 9f;
        faceSrc.flicker = 0.18f;
        faceSrc.follow = torchFx.Length > 0 ? torchFx[0] : null;

        // the flare at the mouth when the head comes out
        var mouth = new GameObject("StatueMouthFlare").transform;
        mouth.SetParent(decor, false);
        mouth.localPosition = new Vector3(0f, 1.5f, 5.6f);
        var mouthSrc = mouth.gameObject.AddComponent<SnakeRoomFireSource>();
        mouthSrc.color = new Color(1f, 0.62f, 0.3f);
        mouthSrc.intensity = 1.5f;
        mouthSrc.range = 7f;
        mouthSrc.flicker = 0.1f;
        mouthSrc.extra = 0f;
        mouthSrc.enabled = false;
        var em = decor.gameObject.AddComponent<SnakeRoomEmergence>();
        em.room = controller; em.basilisk = basilisk; em.mouthLight = mouthSrc;

        // a smouldering hint over the cold bowl
        var hint = new GameObject("Stage6c_Hint").transform;
        hint.SetParent(bowl.transform, false);
        hint.position = bowl.flame.transform.position + Vector3.up * 0.02f;
        var emberSpec = new PsSpec
        {
            rate = 7f, lifeMin = 1.8f, lifeMax = 3f, sizeMin = 0.03f, sizeMax = 0.055f, riseMin = 0.25f, riseMax = 0.6f,
            radius = 0.28f, noise = 0.5f, spread = 0.08f, max = 30,
            c0 = new Color(1f, 0.6f, 0.2f), c1 = new Color(1f, 0.32f, 0.08f), c2 = new Color(0.4f, 0.07f, 0.02f),
            a0 = 0f, a1 = 0.9f, a2 = 0.6f, a3 = 0f, sizeStart = 1f, sizePeak = 1f, sizeEnd = 0.3f
        };
        var embers = MakePS(hint, "HintEmbers", Vector3.zero, m.ember, emberSpec);
        var glowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(glowGo.GetComponent<Collider>());
        glowGo.name = "HintGlow";
        glowGo.transform.SetParent(hint, false);
        glowGo.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        glowGo.transform.localScale = new Vector3(1.4f, 1.4f, 1f);
        var gr = glowGo.GetComponent<Renderer>();
        gr.sharedMaterial = m.hintGlow;
        gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        gr.receiveShadows = false;
        gr.enabled = false;
        var hintSrc = hint.gameObject.AddComponent<SnakeRoomFireSource>();
        hintSrc.color = new Color(1f, 0.32f, 0.1f);
        hintSrc.intensity = 0.9f;
        hintSrc.range = 4.5f;
        hintSrc.flicker = 0.3f;
        hintSrc.extra = 0f;
        hintSrc.enabled = false;
        var bh = hint.gameObject.AddComponent<SnakeRoomBowlHint>();
        bh.room = controller; bh.basilisk = basilisk; bh.fireBowl = bowl;
        bh.embers = embers; bh.glow = gr; bh.source = hintSrc;

        // a beacon at the gate after the book was read
        if (controller.gate != null)
        {
            var beacon = new GameObject("GateBeacon").transform;
            beacon.SetParent(decor, false);
            Vector3 gp = rt.InverseTransformPoint(controller.gate.position);
            beacon.localPosition = new Vector3(gp.x - 1.4f, 1.5f, gp.z);
            var bs = beacon.gameObject.AddComponent<SnakeRoomFireSource>();
            bs.color = new Color(0.55f, 1f, 0.8f);
            bs.intensity = 1.5f;
            bs.range = 7f;
            bs.flicker = 0.08f;
            bs.extra = 0f;
            bs.enabled = false;
            var gb = decor.gameObject.AddComponent<SnakeRoomGateBeacon>();
            gb.room = controller; gb.source = bs;
        }
        s_Report.AppendLine("Lighting: statue face + mouth glow, the cold-bowl smoulder hint (after the snake wakes), a gate beacon (after the book).");
    }

    // ===================================================================== the shield

    static void BuildShield(Transform rt, ShieldTarget shield)
    {
        var metalTex = SnakeRoomUpgradeStage6b.MakeTextureIn(GenFolder, "Stage6c_ShieldMetal", 256, 256, true, false, TexShieldMetal);
        var fireLit = Shader.Find("SnakeRoom/FireLit");
        var matFrame = LitMat("Stage6c_ShieldFrame", fireLit, new Color(0.95f, 0.9f, 0.82f), new Color(0.05f, 0.045f, 0.035f), metalTex, new Vector2(3f, 1f));
        var matGold = LitMat("Stage6c_ShieldGold", fireLit, new Color(0.95f, 0.72f, 0.28f), new Color(0.09f, 0.06f, 0.02f), null, Vector2.one);
        var matFace = LitMat("Stage6c_ShieldFace", fireLit, new Color(0.8f, 0.86f, 0.9f), new Color(0.1f, 0.115f, 0.13f), null, Vector2.one);
        var matSnake = LitMat("Stage6c_ShieldSerpent", fireLit, new Color(0.45f, 0.62f, 0.4f), new Color(0.035f, 0.055f, 0.035f),
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SnakeRoom/Generated/SnakeScales_Albedo.png"), new Vector2(8f, 1f));
        var matEye = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/Stage6b_SerpentEye.mat");

        // the disc itself becomes a polished, bluish-silver face (this is what the snake's reflection is drawn over; its shape and collider are untouched)
        var sr = shield.GetComponent<MeshRenderer>();
        if (sr != null && matFace != null) sr.sharedMaterial = matFace;

        // decoration: a child of the shield (so it flies, turns and aims with it), without colliders, in metres in the shield's own axes (y = the disc's axis)
        var holder = new GameObject("Stage6c_ShieldDecor").transform;
        holder.SetParent(shield.transform, false);
        Vector3 L = shield.transform.lossyScale;
        holder.localScale = new Vector3(1f / Mathf.Max(0.0001f, L.x), 1f / Mathf.Max(0.0001f, L.y), 1f / Mathf.Max(0.0001f, L.z));
        holder.localPosition = Vector3.zero;
        holder.localRotation = Quaternion.identity;

        // thick frame (a rounded ring that wraps the disc's own rim): the inside edge stays outside the mirror patch (radius 0.4365)
        var frameProfile = new[]
        {
            P(0.445f, -0.05f), P(0.46f, -0.095f), P(0.52f, -0.125f), P(0.60f, -0.108f), P(0.66f, -0.062f), P(0.685f, 0f),
            P(0.66f, 0.062f), P(0.60f, 0.108f), P(0.52f, 0.125f), P(0.46f, 0.095f), P(0.445f, 0.05f), P(0.445f, -0.05f)
        };
        AddMesh(holder, "Frame", SaveMesh("Stage6c_ShieldFrame", Lathe(frameProfile, 64)), matFrame);
        // thin gold bezel lines on both faces, just outside the mirror
        foreach (float side in new[] { -1f, 1f })
        {
            var bezel = AddMesh(holder, side > 0 ? "Bezel_Top" : "Bezel_Bottom", SaveMesh("Stage6c_ShieldBezel", Torus(0.452f, 0.011f, 64, 8)), matGold);
            bezel.transform.localPosition = new Vector3(0f, side * 0.052f, 0f);
        }
        // studs and teeth
        var stud = SaveMesh("Stage6c_ShieldStud", Lathe(new[] { P(0f, 0f), P(0.03f, 0f), P(0.036f, 0.014f), P(0.026f, 0.03f), P(0f, 0.036f) }, 10));
        var tooth = SaveMesh("Stage6c_ShieldTooth", Box(0.05f, 0.07f, 0.035f));
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * 6.2832f + (side > 0 ? 0f : 0.26f);
                var s = AddMesh(holder, "Stud", stud, matGold);
                s.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.5f, side * 0.122f, Mathf.Sin(a) * 0.5f);
                s.transform.localRotation = side > 0 ? Quaternion.identity : Quaternion.Euler(180f, 0f, 0f);
            }
        for (int i = 0; i < 24; i++)
        {
            float a = i / 24f * 6.2832f;
            var t = AddMesh(holder, "Tooth", tooth, matFrame);
            t.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.695f, 0f, Mathf.Sin(a) * 0.695f);
            t.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
        }
        // a serpent coiled round each face of the frame, biting its own tail (the head has two glowing eyes)
        foreach (float side in new[] { -1f, 1f })
        {
            var path = new List<Vector3>();
            const int steps = 120;
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                float a = t * 6.2832f * 0.97f + (side > 0 ? 0f : 3.1f);
                float r = 0.585f + 0.03f * Mathf.Sin(a * 5f);
                float y = side * (0.122f + 0.014f * Mathf.Sin(a * 5f + 1.3f));
                path.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
            }
            var tube = SaveMesh(side > 0 ? "Stage6c_ShieldSerpent_Top" : "Stage6c_ShieldSerpent_Bottom", Tube(path, 0.046f, 0.02f, 8));
            AddMesh(holder, side > 0 ? "Serpent_Top" : "Serpent_Bottom", tube, matSnake);
            Vector3 headPos = path[0];
            Vector3 dir = (path[1] - path[0]).normalized;
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.name = "SerpentHead"; head.transform.SetParent(holder, false);
            head.transform.localPosition = headPos - dir * 0.02f;
            head.transform.localRotation = Quaternion.LookRotation(dir, new Vector3(0f, side, 0f));
            head.transform.localScale = new Vector3(0.085f, 0.06f, 0.13f);
            head.GetComponent<Renderer>().sharedMaterial = matSnake;
            if (matEye != null)
                foreach (float e in new[] { -1f, 1f })
                {
                    var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(eye.GetComponent<Collider>());
                    eye.name = "Eye"; eye.transform.SetParent(head.transform, false);
                    eye.transform.localPosition = new Vector3(e * 0.36f, 0.3f, 0.3f);
                    eye.transform.localScale = Vector3.one * 0.2f;
                    eye.GetComponent<Renderer>().sharedMaterial = matEye;
                }
        }
        // cross a few more gold accents: eight small rune diamonds on the rim
        var diamond = SaveMesh("Stage6c_ShieldRune", Box(0.04f, 0.012f, 0.04f));
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8f * 6.2832f;
                var d = AddMesh(holder, "Rune", diamond, matGold);
                d.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.64f, side * 0.1f, Mathf.Sin(a) * 0.64f);
                d.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 45f, 0f);
            }
        EditorUtility.SetDirty(shield);

        // the pedestal: a bronze crown, two rings and three serpents coiled round the column
        BuildPedestal(rt, matFrame, matGold, matSnake, matEye);
        s_Report.AppendLine("Shield: thick engraved frame, gold bezel and studs, a serpent round each face, polished mirror face; the mirror, collider, Leviosa and the rays are unchanged. Pedestal decorated.");
    }

    static void BuildPedestal(Transform rt, Material bronze, Material gold, Material snake, Material eye)
    {
        var ped = Find(rt, "ShieldPedestal");
        if (ped == null) return;
        var pillar = ped.Find("Pillar");
        var rend = pillar != null ? pillar.GetComponent<Renderer>() : null;
        if (rend == null) return;
        Bounds b = rend.bounds;
        var holder = new GameObject("Stage6c_PedestalDecor").transform;
        holder.SetParent(ped, false);
        holder.position = new Vector3(b.center.x, b.min.y, b.center.z);
        holder.rotation = Quaternion.identity;
        float h = b.size.y;
        // rings at the foot, the middle and the top of the column
        var ring = SaveMesh("Stage6c_PedestalRing", Torus(0.31f, 0.035f, 40, 8));
        foreach (float f in new[] { 0.3f, 0.62f })
            AddMesh(holder, "Ring", ring, bronze).transform.localPosition = new Vector3(0f, h * f, 0f);
        var crown = SaveMesh("Stage6c_PedestalCrown", Lathe(new[] { P(0.28f, 0f), P(0.46f, 0.03f), P(0.5f, 0.07f), P(0.46f, 0.1f), P(0.3f, 0.09f), P(0.28f, 0f) }, 40));
        AddMesh(holder, "Crown", crown, bronze).transform.localPosition = new Vector3(0f, h - 0.09f, 0f);
        var goldRing = SaveMesh("Stage6c_PedestalGold", Torus(0.46f, 0.014f, 40, 6));
        AddMesh(holder, "CrownGold", goldRing, gold).transform.localPosition = new Vector3(0f, h + 0.0f, 0f);
        // three serpents spiral up the column, heads at the top looking out
        for (int s = 0; s < 3; s++)
        {
            var path = new List<Vector3>();
            const int steps = 60;
            float phase = s * 2.0944f;
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                float a = phase + t * 6.2832f * 1.15f;
                float r = 0.30f + 0.012f * Mathf.Sin(t * 18f);
                path.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(h * 0.12f, h - 0.14f, t), Mathf.Sin(a) * r));
            }
            AddMesh(holder, "Serpent_" + s, SaveMesh("Stage6c_PedestalSerpent_" + s, Tube(path, 0.04f, 0.055f, 8)), snake);
            Vector3 hp = path[path.Count - 1];
            Vector3 outward = new Vector3(hp.x, 0f, hp.z).normalized;
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.name = "SerpentHead"; head.transform.SetParent(holder, false);
            head.transform.localPosition = hp + outward * 0.05f + Vector3.up * 0.03f;
            head.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
            head.transform.localScale = new Vector3(0.1f, 0.075f, 0.16f);
            head.GetComponent<Renderer>().sharedMaterial = snake;
            if (eye != null)
                foreach (float e in new[] { -1f, 1f })
                {
                    var o = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(o.GetComponent<Collider>());
                    o.name = "Eye"; o.transform.SetParent(head.transform, false);
                    o.transform.localPosition = new Vector3(e * 0.35f, 0.3f, 0.32f);
                    o.transform.localScale = Vector3.one * 0.2f;
                    o.GetComponent<Renderer>().sharedMaterial = eye;
                }
        }
    }

    // dark old bronze with scratches, patches of green patina and worn gold edges (tiles in both directions)
    static Color TexShieldMetal(float u, float v)
    {
        float n = SnakeRoomUpgradeStage6b.Fbm(u, v, 4, 4, 57);
        float fine = SnakeRoomUpgradeStage6b.Fbm(u, v, 40, 2, 59);
        float big = SnakeRoomUpgradeStage6b.Fbm(u, v, 3, 4, 61);
        float streak = Mathf.Abs(SnakeRoomUpgradeStage6b.Fbm(u * 4f, v * 0.5f, 8, 2, 63) - 0.5f) * 2f;
        float scratch = 1f - SnakeRoomUpgradeStage6b.SStep(0f, 0.06f, streak);
        float k = 0.75f + 0.5f * fine;
        Color bronze = new Color((0.20f + 0.16f * n) * k, (0.17f + 0.13f * n) * k, (0.12f + 0.09f * n) * k);
        float verd = SnakeRoomUpgradeStage6b.SStep(0.60f, 0.78f, big + 0.08f * (fine - 0.5f)) * 0.55f;
        Color patina = new Color(0.16f, 0.34f + 0.08f * n, 0.28f + 0.06f * n);
        Color c = Color.Lerp(bronze, patina, verd);
        float wear = SnakeRoomUpgradeStage6b.SStep(0.62f, 0.8f, SnakeRoomUpgradeStage6b.Fbm(u, v, 6, 4, 67)) * 0.55f;
        Color gold = new Color(0.62f * k, 0.46f * k, 0.18f * k);
        c = Color.Lerp(c, gold, wear);
        c += Color.white * (scratch * 0.07f);
        return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
    }

    // ===================================================================== the Glacius book

    static void FixBook(Transform rt, SnakeRoomController controller)
    {
        var book = Find(rt, "GlaciusBook");
        if (book == null)
        {
            s_Report.AppendLine("Glacius book: GlaciusBook was not found (run Stage 6b first). Skipped.");
            return;
        }
        SetText(book, "Title", "GLACIUS");
        SetText(book, "HebrewName", "גלאסיוס");
        SetText(book, "Description", "כוונו את השרביט אל המים ולחשו את מילות הכישוף כדי להקפיא אותם.");
        SetText(book, "MarginNote", "״גם המים הסוערים ביותר נכנעים לכוחו של הקרח.״");
        SetText(book, "Signature", "— סלזאר");
        foreach (var name in new[] { "Description", "MarginNote" })
        {
            var t = Find(book, name);
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) continue;
            // if a longer text does not fit, it shrinks a little instead of running off the page
            float size = tmp.fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = size;
            tmp.fontSizeMin = size * 0.6f;
            EditorUtility.SetDirty(tmp);
        }
        // the snowflake: gold, like the Leviosa gesture (same colour as the team's original page material)
        Color gold = new Color(1f, 0.66f, 0.2f, 1f);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BookPrefabPath);
        if (prefab != null)
        {
            var g = Find(prefab.transform, "Gesture");
            var gr = g != null ? g.GetComponent<Renderer>() : null;
            if (gr != null && gr.sharedMaterial != null && gr.sharedMaterial.HasProperty("_Color"))
                gold = gr.sharedMaterial.GetColor("_Color");
        }
        var rune = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/Stage6b_IceRune.mat");
        if (rune != null && rune.HasProperty("_Color"))
        {
            rune.SetColor("_Color", gold);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SnakeRoom/Generated/Stage6b/Stage6b_IceRune.png");
            if (tex != null && rune.HasProperty("_MainTex")) rune.SetTexture("_MainTex", tex);
            EditorUtility.SetDirty(rune);
        }
        EditorUtility.SetDirty(controller);
        s_Report.AppendLine("Glacius book: gold snowflake (the picture was a solid square because of the wrong function, now fixed), the exact Hebrew texts, long text shrinks to fit.");
    }

    static void SetText(Transform root, string name, string text)
    {
        var t = Find(root, name);
        var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
        if (tmp == null) { s_Report.AppendLine("Book text \"" + name + "\" was not found (skipped)."); return; }
        var so = new SerializedObject(tmp);
        var p = so.FindProperty("m_text");
        if (p != null) { p.stringValue = text; so.ApplyModifiedPropertiesWithoutUndo(); }
    }

    // ===================================================================== tasks, audio, puddle

    static void SetUpQuests(GameObject root, SnakeRoomController controller, Basilisk basilisk, FireBowl bowl)
    {
        var q = root.GetComponent<SnakeRoomQuests>();
        if (q == null) q = root.AddComponent<SnakeRoomQuests>();
        q.room = controller; q.basilisk = basilisk; q.fireBowl = bowl;
        // the texts saved in the scene by stage 6b are replaced by the stage 6c texts (a saved text would hide a changed default)
        q.taskLumos = "האירו את החדר בעזרת לחש הלומוס";
        q.taskDistract = "מצאו דרך להסיח את דעתו של הבסיליסק";
        q.taskDefeat = "מצאו דרך להביס את הבסיליסק";
        q.taskLearn = "למדו לחש חדש";
        q.taskExit = "צאו מחדר הסודות";
        q.msgEnter = "חשוך פה... מזל שלמדנו את לחש הלומוס!";
        q.msgSnake = "בסיליסק?! חייבים להסיח את דעתו! אולי נוכל להדליק את קערת האש...";
        q.msgFire = "זה עבד! כדאי למהר לפני שהאש תכבה.";
        q.msgStone = "הצלחנו! נראה שהדרך החוצה נפתחה.";
        q.msgLearned = "למדתם לחש חדש: גלאסיוס!";
        q.msgExit = "השער נפתח. צאו דרך השער הפתוח.";
        q.activeColor = "#FFE49A"; q.waitingColor = "#A9B3AD"; q.doneColor = "#86A394";
        EditorUtility.SetDirty(q);
        s_Report.AppendLine("Tasks: the cumulative list of five tasks (fixed numbers, current one highlighted, finished ones struck through and kept).");
    }

    static void SetUpAudio(Transform decor, SnakeRoomController controller, Basilisk basilisk, FireBowl bowl, GreenFlames flames, ShieldTarget shield, TailPass tail, SnakeRoomFlameFx[] torchFx)
    {
        var a = decor.gameObject.AddComponent<SnakeRoomAudio>();
        a.room = controller; a.basilisk = basilisk; a.fireBowl = bowl; a.flames = flames; a.shield = shield; a.tailPass = tail;
        a.gate = controller.gate; a.torches = torchFx;
        EditorUtility.SetDirty(a);
        s_Report.AppendLine("Audio: SnakeRoomAudio added (music while inside, drips, cave echo, emergence, whispers, tail, fire, shield, petrify, success, gate, Glacius). Built-in sounds are made from maths; real recordings can be dropped into its slots.");
    }

    static void TunePuddle(GameObject root)
    {
        var refl = root.GetComponentInChildren<SnakeReflections>(true);
        if (refl == null) return;
        refl.puddleBrightness = Mathf.Min(refl.puddleBrightness, 0.65f);
        refl.waterOpacity = Mathf.Min(refl.waterOpacity, 0.42f);
        EditorUtility.SetDirty(refl);
        s_Report.AppendLine("Puddle: it glows less (a darker sheen in its shader and lower brightness / opacity); the reflections are kept.");
    }

    // ===================================================================== mesh helpers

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

    // A ring (torus) lying flat (axis = y): major radius R, tube radius r.
    static Mesh Torus(float R, float r, int major, int minor)
    {
        var pts = new Vector2[minor + 1];
        // counter-clockwise in (radius, height) so the normals point outwards (same convention as Lathe)
        for (int i = 0; i <= minor; i++)
        {
            float a = -1.5708f + i / (float)minor * 6.2832f;
            pts[i] = new Vector2(R + Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }
        return Lathe(pts, major);
    }

    static Mesh Box(float x, float y, float z)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var src = g.GetComponent<MeshFilter>().sharedMesh;
        var verts = src.vertices;
        for (int i = 0; i < verts.Length; i++)
            verts[i] = new Vector3(verts[i].x * x, verts[i].y * y, verts[i].z * z);
        var m = new Mesh();
        m.vertices = verts; m.normals = src.normals; m.uv = src.uv; m.triangles = src.triangles;
        m.RecalculateBounds();
        Object.DestroyImmediate(g);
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
        r.receiveShadows = false;
        return g;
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

    static Material LoadOrCreate(string name, Shader shader)
    {
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null)
        {
            if (m.shader != shader) m.shader = shader;
            return m;
        }
        m = new Material(shader);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material LitMat(string name, Shader shader, Color color, Color selfLight, Texture2D tex, Vector2 tiling)
    {
        var m = LoadOrCreate(name, shader);
        m.SetColor("_BaseColor", color);
        m.SetColor("_SelfLight", selfLight);
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", tiling);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material FlameMat(string name, Color tint, float intensity, float soft, float round)
    {
        var m = LoadOrCreate(name, Shader.Find("SnakeRoom/Flame"));
        m.SetColor("_Color", tint);
        m.SetFloat("_Intensity", intensity);
        m.SetFloat("_Soft", soft);
        m.SetFloat("_Round", round);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void RemoveAll(Transform root, string name)
    {
        var t = Find(root, name);
        while (t != null) { Object.DestroyImmediate(t.gameObject); t = Find(root, name); }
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
