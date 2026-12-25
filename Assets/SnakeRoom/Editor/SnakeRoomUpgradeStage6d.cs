using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// SnakeRoom > Upgrade Room (Stage 6d - Final Polish).
/// Works on top of Stage 6c (run 6c first; it is already installed). Writes only under Assets/SnakeRoom. Safe to run again: everything it
/// builds lives under objects named "Stage6d_...", which are rebuilt each time, and the flames of 6c are rebuilt in place (same objects, new particles).
/// Nothing of the team's files is changed.
///   1. tasks: the new SnakeRoomQuests (plain text only; the look is put on the text by the script) + the two new hint lines
///   2. bigger, fuller flames: fire bowl (wide, layered), the two torches (bigger and brighter), the green flames round the shield (a continuous ring)
///   3. statue key lights, guiding lights (bowl, shield, pedestal, book, gate) and two golden exit torches (SnakeRoomGuidance)
///   4. shield frame + pedestal decoration (SnakeRoomShieldDecor, built while the game starts)
///   5. the Glacius book's left-page text (SnakeRoomBookText)
///   6. music (three moods) and a torch-lighting sound (SnakeRoomAudio, already updated by the files in the ZIP)
/// A one-time backup of the prefab and the scene is made in Assets/SnakeRoom/Backups (*_before_stage6d).
/// </summary>
public static class SnakeRoomUpgradeStage6d
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";
    const string MatFolder = "Assets/SnakeRoom/Materials";
    const string BackupFolder = "Assets/SnakeRoom/Backups";
    const string DecorName = "Stage6d_Decor";

    static StringBuilder s_Report;

    [MenuItem("SnakeRoom/Upgrade Room (Stage 6d - Final Polish)")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name.ToLower() != "snakeroom")
        {
            EditorUtility.DisplayDialog("SnakeRoom", "The open scene is \"" + scene.name + "\".\nThis upgrade only works in the scene named \"SnakeRoom\". Nothing was changed.", "OK");
            return;
        }
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("SnakeRoom", "Press Play again to leave Play mode first, then run the upgrade. Nothing was changed.", "OK");
            return;
        }
        s_Report = new StringBuilder();
        if (!AssetDatabase.IsValidFolder(BackupFolder)) AssetDatabase.CreateFolder("Assets/SnakeRoom", "Backups");
        MakeBackups();

        if (Shader.Find("SnakeRoom/Flame") == null || Shader.Find("SnakeRoom/FireLit") == null)
        {
            EditorUtility.DisplayDialog("SnakeRoom - stage 6d",
                "The room's shaders (SnakeRoom/Flame, SnakeRoom/FireLit) were not found.\nRun Stage 6c first, wait for the compile to finish, and look in the Console for red errors.\nNothing was changed.", "OK");
            return;
        }

        int changes = 0;
        bool ran6c = true;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                int c = Setup(contents, "Prefab");
                changes += c;
                if (c == 0) ran6c = false;
                if (c > 0) PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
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
        string title = changes > 0 ? "Stage 6d done. Save the scene (Ctrl+S), then press Play." : "Stage 6d: nothing was changed (see below).";
        if (!ran6c && changes == 0) title += "\nStage 6c does not seem to be installed on this room.";
        Debug.Log("[SnakeRoom 6d]\n" + title + "\n" + s_Report);
        EditorUtility.DisplayDialog("SnakeRoom - stage 6d", title + "\n\n" + s_Report, "OK");
    }

    static void MakeBackups()
    {
        string[] files = { PrefabPath, "Assets/Scenes/SnakeRoom.unity" };
        foreach (var f in files)
        {
            string dst = BackupFolder + "/" + Path.GetFileNameWithoutExtension(f) + "_before_stage6d" + Path.GetExtension(f);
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
        var quests = root.GetComponentInChildren<SnakeRoomQuests>(true);
        var audio = root.GetComponentInChildren<SnakeRoomAudio>(true);
        if (basilisk == null || fireBowl == null || flames == null || shield == null || controller == null)
        {
            rep.AppendLine(where + ": the room is missing a part (Basilisk / FireBowl / GreenFlames / ShieldTarget / controller). Skipped.");
            return 0;
        }
        var bowlFlame = Find(rt, "Stage6c_Flame");
        var greenRoot = Find(rt, "Stage6c_GreenFlames");
        if (bowlFlame == null || greenRoot == null || quests == null)
        {
            rep.AppendLine(where + ": Stage 6c was not found on this room (no Stage6c_Flame / Stage6c_GreenFlames / SnakeRoomQuests). Run Stage 6c first. Skipped.");
            return 0;
        }

        // ---------- clean rebuild of what this tool owns
        RemoveAll(rt, DecorName);
        RemoveAll(rt, "Stage6c_ShieldDecor");        // replaced by the runtime frame (SnakeRoomShieldDecor)
        RemoveAll(rt, "Stage6c_PedestalDecor");
        var decor = new GameObject(DecorName).transform;
        decor.SetParent(rt, false);

        var mats = new Mats();
        mats.body = FlameMat("Stage6d_FlameBody", new Color(1f, 0.5f, 0.1f), 0.34f, 1.5f, 1f);
        mats.lick = FlameMat("Stage6d_FlameLick", new Color(1f, 0.6f, 0.16f), 0.5f, 1.2f, 0f);
        mats.lickYellow = FlameMat("Stage6d_FlameYellow", new Color(1f, 0.82f, 0.32f), 0.5f, 1.1f, 0f);
        mats.core = FlameMat("Stage6d_FlameCore", new Color(1f, 0.93f, 0.62f), 0.55f, 1.0f, 0f);
        mats.ember = FlameMat("Stage6d_Ember", new Color(1f, 0.7f, 0.28f), 1.9f, 1.6f, 1f);
        mats.gBody = FlameMat("Stage6d_GreenBody", new Color(0.1f, 0.85f, 0.35f), 0.3f, 1.5f, 1f);
        mats.gLick = FlameMat("Stage6d_GreenLick", new Color(0.2f, 1f, 0.45f), 0.42f, 1.2f, 0f);
        mats.gCore = FlameMat("Stage6d_GreenCore", new Color(0.8f, 1f, 0.85f), 0.45f, 1.0f, 0f);
        mats.gSpark = FlameMat("Stage6d_GreenSpark", new Color(0.45f, 1f, 0.6f), 1.9f, 1.6f, 1f);
        mats.glow = FlameMat("Stage6d_PedestalGlow", new Color(0.95f, 0.85f, 0.55f), 0.9f, 1.4f, 1f);

        // ---------- 1. tasks
        SetUpQuests(quests);

        // ---------- 2. flames
        RebuildBowlFlame(fireBowl, bowlFlame, mats);
        var torchFx = RebuildTorches(rt, mats);
        RebuildGreenFlames(greenRoot, shield, mats);

        // ---------- 3. lights and guidance
        BuildGuidance(rt, decor, controller, basilisk, fireBowl, flames, shield, greenRoot, mats);

        // ---------- 4. shield frame + pedestal (runtime)
        var sd = decor.gameObject.AddComponent<SnakeRoomShieldDecor>();
        sd.shield = shield;
        sd.pedestal = Find(rt, "ShieldPedestal");
        sd.litShader = Shader.Find("SnakeRoom/FireLit");
        sd.metalTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SnakeRoom/Generated/Stage6c/Stage6c_ShieldMetal.png");
        sd.scaleTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SnakeRoom/Generated/SnakeScales_Albedo.png");
        rep.AppendLine("Shield: a frame (thick bronze ring, gold bezel, studs, teeth, a serpent on each face) and the pedestal decoration are built when the game starts, sized to the disc by measuring it. The mirror, collider, Leviosa and rays are untouched.");

        // ---------- 5. book text
        var book = Find(rt, "GlaciusBook");
        var bt = decor.gameObject.AddComponent<SnakeRoomBookText>();
        bt.book = book;
        rep.AppendLine(book != null ? "Glacius book: left page = \"גם המים הסוערים ביותר נכנעים לכוחו של הקרח.\", signature hidden (applied while the game runs)." : "Glacius book: GlaciusBook was not found (the text script is added but has nothing to change).");

        // ---------- 6. audio, controller
        if (audio != null)
        {
            audio.playMusic = true;
            audio.musicVolume = Mathf.Max(audio.musicVolume, 0.5f);
            audio.musicLog = true;
            audio.torches = torchFx;
            EditorUtility.SetDirty(audio);
            rep.AppendLine("Audio: music in three moods (calm / tense after the snake appears / victory after it turns to stone), a torch-lighting sound; the music start bug is fixed in SnakeRoomAudio.cs.");
        }
        else
            rep.AppendLine("Audio: no SnakeRoomAudio found (run Stage 6c). Skipped.");
        var torchCtl = rt.GetComponentInChildren<SnakeRoomTorches>(true);
        if (torchCtl != null) { torchCtl.torches = torchFx; EditorUtility.SetDirty(torchCtl); }
        controller.tailDelayAfterWake = 10f;
        EditorUtility.SetDirty(controller);
        rep.AppendLine("Tail: the first pass waits for the wake-up and for the head to be out (the script was changed), not for the time since entering.");

        EditorUtility.SetDirty(root);
        rep.AppendLine(where + ": upgraded.");
        return 1;
    }

    class Mats
    {
        public Material body, lick, lickYellow, core, ember, gBody, gLick, gCore, gSpark, glow;
    }

    // ===================================================================== tasks

    static void SetUpQuests(SnakeRoomQuests q)
    {
        // texts saved in the scene by 6c would hide a changed default, so they are written again
        q.taskLumos = "האירו את החדר בעזרת לחש הלומוס";
        q.taskDistract = "מצאו דרך להסיח את דעתו של הבסיליסק";
        q.taskDefeat = "מצאו דרך להביס את הבסיליסק";
        q.taskLearn = "למדו לחש חדש";
        q.taskExit = "צאו מחדר הסודות";
        q.msgEnter = "חשוך פה... מזל שלמדנו את לחש הלומוס!";
        q.msgSnake = "בסיליסק?! חייבים להסיח את דעתו! אולי נוכל להדליק את קערת האש...";
        q.msgFire = "זה עבד! כדאי למהר לפני שהאש תכבה.";
        q.msgGreen = "המגן מוקף בלהבות! מזל שלמדנו את לחש האגואמנטי.";
        q.msgLevi = "אולי נוכל להשתמש בלחש הלביוסה כדי להעביר את המגן אל המעמד.";
        q.msgStone = "הצלחנו! נראה שספר לחשים הופיע ליד שער היציאה.";
        q.msgLearned = "למדתם לחש חדש: גלאסיוס!";
        q.msgExit = "השער נפתח. צאו דרך השער הפתוח.";
        q.activeColor = "#FFE49A"; q.waitingColor = "#B4BDB8"; q.doneColor = "#7F9A8C";
        EditorUtility.SetDirty(q);
        s_Report.AppendLine("Tasks: plain text only (no tags); colour + strike-through are put on the text by SnakeRoomQuests. Two new hint lines (green flames, Leviosa) and the new line after the snake turns to stone.");
    }

    // ===================================================================== particle helpers

    class PsSpec
    {
        public float rate = 20f, lifeMin = 0.8f, lifeMax = 1.2f, sizeMin = 0.3f, sizeMax = 0.5f, riseMin = 0.8f, riseMax = 1.2f;
        public float radius = 0.2f, thickness = 1f, noise = 0.3f, spread = 0.05f, rot = 0.25f;
        public int max = 60;
        public Vector3 shapeRotation = new Vector3(-90f, 0f, 0f);
        public bool worldVelocity;
        public Color c0 = Color.white, c1 = Color.white, c2 = Color.white;
        public Color startA = Color.white, startB = Color.white;
        public float a0 = 0f, a1 = 1f, a2 = 0.7f, a3 = 0f;
        public float sizeStart = 0.7f, sizePeak = 1f, sizeEnd = 0.3f;
        public float sizePeakAlt = -1f;            // if >= 0: the size curve is random between sizePeak and this (each flame lick breathes differently)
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
        main.startRotation = new ParticleSystem.MinMaxCurve(-s.rot, s.rot);            // radians: a lean, so the licks are not all upright
        main.startColor = new ParticleSystem.MinMaxGradient(s.startA, s.startB);        // each particle a slightly different colour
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
        nz.frequency = 0.8f;
        nz.scrollSpeed = 0.7f;
        nz.damping = true;
        nz.quality = ParticleSystemNoiseQuality.Low;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(Grad(s));

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        var c1 = new AnimationCurve(new Keyframe(0f, s.sizeStart), new Keyframe(0.3f, s.sizePeak), new Keyframe(1f, s.sizeEnd));
        if (s.sizePeakAlt >= 0f)
        {
            var c2 = new AnimationCurve(new Keyframe(0f, s.sizeStart * 0.8f), new Keyframe(0.4f, s.sizePeakAlt), new Keyframe(1f, s.sizeEnd * 0.7f));
            size.size = new ParticleSystem.MinMaxCurve(1f, c1, c2);
        }
        else
            size.size = new ParticleSystem.MinMaxCurve(1f, c1);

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

    static void ClearSystems(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var c = root.GetChild(i);
            if (c.GetComponent<ParticleSystem>() != null)
                Object.DestroyImmediate(c.gameObject);
        }
    }

    static Color Warm(float r, float g, float b) { return new Color(r, g, b); }

    // ===================================================================== the fire bowl: wide, layered, organic

    // r = the radius the flame should fill (a good part of the bowl's width). k = overall height scale.
    static ParticleSystem[] BowlSystems(Transform parent, float r, float k, Mats m)
    {
        // 1. the body of the fire: wide, soft, round blobs that fill the bowl and rise slowly (the "volume")
        var body = new PsSpec
        {
            rate = 24f, lifeMin = 0.9f, lifeMax = 1.4f, sizeMin = r * 1.5f, sizeMax = r * 2.4f, riseMin = 0.35f * k, riseMax = 0.7f * k,
            radius = r * 0.85f, thickness = 1f, noise = 0.28f * k, spread = 0.12f, max = 45, rot = 3f,
            c0 = Warm(1f, 0.55f, 0.1f), c1 = Warm(0.95f, 0.3f, 0.05f), c2 = Warm(0.4f, 0.07f, 0.02f),
            startA = Warm(1f, 0.85f, 0.7f), startB = Warm(1f, 1f, 1f),
            a0 = 0f, a1 = 0.8f, a2 = 0.5f, a3 = 0f, sizeStart = 0.7f, sizePeak = 1f, sizeEnd = 0.6f
        };
        // 2. big orange licks over the whole width: tall, leaning, each a different size and speed
        var licksA = new PsSpec
        {
            rate = 34f, lifeMin = 0.7f, lifeMax = 1.25f, sizeMin = r * 1.2f, sizeMax = r * 2.2f, riseMin = 0.8f * k, riseMax = 1.5f * k,
            radius = r * 0.9f, thickness = 1f, noise = 0.5f * k, spread = 0.18f, max = 55, rot = 0.38f,
            c0 = Warm(1f, 0.75f, 0.25f), c1 = Warm(1f, 0.45f, 0.08f), c2 = Warm(0.55f, 0.08f, 0.02f),
            startA = Warm(1f, 0.8f, 0.6f), startB = Warm(1f, 1f, 0.9f),
            a0 = 0f, a1 = 0.95f, a2 = 0.7f, a3 = 0f, sizeStart = 0.75f, sizePeak = 1f, sizeEnd = 0.2f, sizePeakAlt = 1.35f
        };
        // 3. narrower yellow licks, a little taller, in the middle
        var licksB = new PsSpec
        {
            rate = 24f, lifeMin = 0.55f, lifeMax = 0.95f, sizeMin = r * 0.8f, sizeMax = r * 1.5f, riseMin = 1.0f * k, riseMax = 1.8f * k,
            radius = r * 0.55f, thickness = 1f, noise = 0.45f * k, spread = 0.12f, max = 40, rot = 0.3f,
            c0 = Warm(1f, 0.95f, 0.55f), c1 = Warm(1f, 0.72f, 0.2f), c2 = Warm(1f, 0.3f, 0.04f),
            startA = Warm(1f, 0.9f, 0.7f), startB = Warm(1f, 1f, 1f),
            a0 = 0f, a1 = 1f, a2 = 0.75f, a3 = 0f, sizeStart = 0.8f, sizePeak = 1f, sizeEnd = 0.15f, sizePeakAlt = 1.3f
        };
        // 4. a small bright core
        var core = new PsSpec
        {
            rate = 18f, lifeMin = 0.4f, lifeMax = 0.7f, sizeMin = r * 0.6f, sizeMax = r * 1.0f, riseMin = 0.8f * k, riseMax = 1.3f * k,
            radius = r * 0.3f, thickness = 1f, noise = 0.25f * k, spread = 0.06f, max = 25, rot = 0.2f,
            c0 = Warm(1f, 1f, 0.8f), c1 = Warm(1f, 0.85f, 0.35f), c2 = Warm(1f, 0.4f, 0.06f),
            a0 = 0f, a1 = 1f, a2 = 0.8f, a3 = 0f, sizeStart = 0.8f, sizePeak = 1f, sizeEnd = 0.2f
        };
        // 5. fine sparks drifting up and away
        var sparks = new PsSpec
        {
            rate = 14f, lifeMin = 1.4f, lifeMax = 2.6f, sizeMin = 0.025f, sizeMax = 0.06f, riseMin = 0.7f * k, riseMax = 1.7f * k,
            radius = r, thickness = 1f, noise = 0.9f, spread = 0.3f, max = 40, rot = 3f,
            c0 = Warm(1f, 0.9f, 0.5f), c1 = Warm(1f, 0.5f, 0.12f), c2 = Warm(0.5f, 0.1f, 0.02f),
            a0 = 0f, a1 = 1f, a2 = 0.8f, a3 = 0f, sizeStart = 1f, sizePeak = 1f, sizeEnd = 0.2f
        };
        return new[]
        {
            MakePS(parent, "Body", Vector3.zero, m.body, body),
            MakePS(parent, "LicksOrange", Vector3.zero, m.lick, licksA),
            MakePS(parent, "LicksYellow", Vector3.zero, m.lickYellow, licksB),
            MakePS(parent, "Core", Vector3.zero, m.core, core),
            MakePS(parent, "Sparks", Vector3.zero, m.ember, sparks)
        };
    }

    static void RebuildBowlFlame(FireBowl bowl, Transform flameRoot, Mats m)
    {
        // the rim radius of the bowl (measured from its stone / metal, not from the flame particles)
        float rim = 0.38f;
        float best = 0f;
        foreach (var rend in bowl.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (rend.transform.IsChildOf(flameRoot)) continue;
            if (rend.GetComponent<ParticleSystem>() != null) continue;
            float w = Mathf.Min(rend.bounds.extents.x, rend.bounds.extents.z);
            if (w > best && w < 1.2f) best = w;
        }
        if (best > 0.1f) rim = Mathf.Clamp(best * 0.82f, 0.22f, 0.5f);
        ClearSystems(flameRoot);
        var fx = flameRoot.GetComponent<SnakeRoomFlameFx>();
        fx.systems = BowlSystems(flameRoot, rim, 0.9f, m);
        fx.growSeconds = 1.0f;
        var src = flameRoot.GetComponent<SnakeRoomFireSource>();
        src.color = new Color(1f, 0.55f, 0.2f);
        src.intensity = 4.4f;
        src.range = 13f;
        src.flicker = 0.34f;
        EditorUtility.SetDirty(fx); EditorUtility.SetDirty(src);
        s_Report.AppendLine("Fire bowl: wider and fuller (5 overlapping layers: body, orange licks, yellow licks, core, sparks); fills about " + Mathf.RoundToInt(rim * 200f) + " cm of the bowl's width; stronger, flickering orange light (reaches the walls).");
    }

    // ===================================================================== torches

    static SnakeRoomFlameFx[] RebuildTorches(Transform rt, Mats m)
    {
        var list = new List<SnakeRoomFlameFx>();
        foreach (var name in new[] { "Torch_Left", "Torch_Right" })
        {
            var torch = Find(rt, name);
            if (torch == null) continue;
            torch.localScale = Vector3.one * 1.3f;            // a bigger torch (decorative; no collider, nothing reads it)
            var root = FindChild(torch, "Stage6c_TorchFlame");
            if (root == null) continue;
            ClearSystems(root);
            var fx = root.GetComponent<SnakeRoomFlameFx>();
            fx.systems = BowlSystems(root, 0.12f, 1.0f, m);
            fx.growSeconds = 1.0f;
            var src = root.GetComponent<SnakeRoomFireSource>();
            src.color = new Color(1f, 0.52f, 0.18f);
            src.intensity = 5.2f;
            src.range = 15f;
            src.flicker = 0.32f;
            EditorUtility.SetDirty(fx); EditorUtility.SetDirty(src);
            list.Add(fx);
        }
        s_Report.AppendLine("Torches: " + list.Count + " torch(es) 30% bigger, with much larger layered flames and a stronger light (about 60% brighter, longer reach).");
        return list.ToArray();
    }

    // ===================================================================== green flames: a continuous magic fire round the shield

    static void RebuildGreenFlames(Transform root, ShieldTarget shield, Mats m)
    {
        float discR = 0.45f;
        var mf = shield.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            var b = mf.sharedMesh.bounds;
            Vector3 l = shield.transform.lossyScale;
            discR = Mathf.Max(b.extents.x * l.x, b.extents.z * l.z);
        }
        discR = Mathf.Clamp(discR, 0.25f, 0.8f);
        float ring = discR * 1.32f;
        float sz = discR / 0.45f;
        Vector3 rotY = new Vector3(0f, 90f, 0f);        // the ring lies in the wall plane (y up, z along the wall), as in 6c

        // a continuous, low glowing band all the way round (round soft blobs that overlap), so there are no gaps
        var band = new PsSpec
        {
            rate = 70f, lifeMin = 0.8f, lifeMax = 1.3f, sizeMin = 0.36f * sz, sizeMax = 0.62f * sz, riseMin = 0.12f, riseMax = 0.35f,
            radius = ring, thickness = 0.3f, noise = 0.22f, spread = 0.06f, max = 90, worldVelocity = true, shapeRotation = rotY, rot = 3f,
            c0 = Warm(0.2f, 0.95f, 0.5f), c1 = Warm(0.08f, 0.7f, 0.28f), c2 = Warm(0.02f, 0.25f, 0.1f),
            startA = Warm(0.8f, 1f, 0.85f), startB = Warm(1f, 1f, 1f),
            a0 = 0f, a1 = 0.7f, a2 = 0.5f, a3 = 0f, sizeStart = 0.8f, sizePeak = 1f, sizeEnd = 0.6f
        };
        // flame licks of many sizes and angles on top of it (random size, life, speed, lean: no repeating pattern)
        var licksA = new PsSpec
        {
            rate = 80f, lifeMin = 0.5f, lifeMax = 1.15f, sizeMin = 0.28f * sz, sizeMax = 0.85f * sz, riseMin = 0.45f, riseMax = 1.25f,
            radius = ring, thickness = 0.3f, noise = 0.5f, spread = 0.12f, max = 100, worldVelocity = true, shapeRotation = rotY, rot = 0.5f,
            c0 = Warm(0.55f, 1f, 0.65f), c1 = Warm(0.12f, 0.95f, 0.35f), c2 = Warm(0.02f, 0.3f, 0.12f),
            startA = Warm(0.7f, 1f, 0.8f), startB = Warm(1f, 1f, 1f),
            a0 = 0f, a1 = 0.9f, a2 = 0.7f, a3 = 0f, sizeStart = 0.75f, sizePeak = 1f, sizeEnd = 0.2f, sizePeakAlt = 1.4f
        };
        var licksB = new PsSpec
        {
            rate = 36f, lifeMin = 0.4f, lifeMax = 0.8f, sizeMin = 0.16f * sz, sizeMax = 0.36f * sz, riseMin = 0.6f, riseMax = 1.3f,
            radius = ring * 0.97f, thickness = 0.2f, noise = 0.45f, spread = 0.1f, max = 50, worldVelocity = true, shapeRotation = rotY, rot = 0.45f,
            c0 = Warm(0.92f, 1f, 0.92f), c1 = Warm(0.5f, 1f, 0.65f), c2 = Warm(0.1f, 0.8f, 0.3f),
            a0 = 0f, a1 = 1f, a2 = 0.8f, a3 = 0f, sizeStart = 0.8f, sizePeak = 1f, sizeEnd = 0.2f, sizePeakAlt = 1.3f
        };
        var sparks = new PsSpec
        {
            rate = 16f, lifeMin = 1.2f, lifeMax = 2.2f, sizeMin = 0.025f, sizeMax = 0.06f, riseMin = 0.4f, riseMax = 1.1f,
            radius = ring, thickness = 0.4f, noise = 0.7f, spread = 0.16f, max = 40, worldVelocity = true, shapeRotation = rotY, rot = 3f,
            c0 = Warm(0.7f, 1f, 0.8f), c1 = Warm(0.2f, 1f, 0.45f), c2 = Warm(0.05f, 0.4f, 0.15f),
            a0 = 0f, a1 = 1f, a2 = 0.8f, a3 = 0f, sizeStart = 1f, sizePeak = 1f, sizeEnd = 0.2f
        };
        ClearSystems(root);
        var fx = root.GetComponent<SnakeRoomFlameFx>();
        fx.systems = new[]
        {
            MakePS(root, "Band", Vector3.zero, m.gBody, band),
            MakePS(root, "LicksA", Vector3.zero, m.gLick, licksA),
            MakePS(root, "LicksB", Vector3.zero, m.gCore, licksB),
            MakePS(root, "Sparks", Vector3.zero, m.gSpark, sparks)
        };
        fx.growSeconds = 0.8f;
        var src = root.GetComponent<SnakeRoomFireSource>();
        src.color = new Color(0.25f, 1f, 0.5f);
        src.intensity = 3.0f;
        src.range = 9f;
        src.flicker = 0.32f;
        EditorUtility.SetDirty(fx); EditorUtility.SetDirty(src);
        s_Report.AppendLine("Green flames: a continuous ring of magic fire (a glowing band plus licks of random size, angle, speed and life, and sparks) at radius " + ring.ToString("0.00") + " m round the disc; Aguamenti still switches it all off (the same objects as before).");
    }

    // ===================================================================== lights, guidance, exit torches

    static SnakeRoomFireSource MakeSource(Transform parent, string name, Vector3 localPos, Color colour, float intensity, float range, float flicker)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var s = go.AddComponent<SnakeRoomFireSource>();
        s.color = colour; s.intensity = intensity; s.range = range; s.flicker = flicker;
        s.extra = 0f;
        s.enabled = false;
        return s;
    }

    static void BuildGuidance(Transform rt, Transform decor, SnakeRoomController controller, Basilisk basilisk, FireBowl bowl, GreenFlames flames, ShieldTarget shield, Transform greenRoot, Mats m)
    {
        var g = decor.gameObject.AddComponent<SnakeRoomGuidance>();
        g.room = controller; g.basilisk = basilisk; g.fireBowl = bowl; g.flames = flames; g.shield = shield; g.gate = controller.gate;

        // cinematic key lights on the statue's face (it faces the room: z is the room's depth, the back wall is at z = +8)
        g.keyUnder = MakeSource(decor, "StatueKey_Under", new Vector3(0f, 0.35f, 5.7f), new Color(1f, 0.48f, 0.16f), 3.6f, 8.5f, 0.22f);
        g.keyLeft = MakeSource(decor, "StatueKey_Left", new Vector3(-3.4f, 1.9f, 5.9f), new Color(1f, 0.62f, 0.28f), 2.6f, 8f, 0.2f);
        g.keyRight = MakeSource(decor, "StatueKey_Right", new Vector3(3.4f, 1.9f, 5.9f), new Color(0.4f, 0.95f, 0.7f), 2.0f, 8f, 0.18f);

        // the green flames: the existing source on the flame ring, driven by the guidance (dim at first, stronger after the bowl)
        g.greenSource = greenRoot.GetComponent<SnakeRoomFireSource>();

        // the pedestal
        var ped = Find(rt, "ShieldPedestal");
        if (ped != null)
        {
            Vector3 top = rt.InverseTransformPoint(ped.position) + new Vector3(0f, 1.7f, 0f);
            g.pedestalLight = MakeSource(decor, "PedestalGuide", top, new Color(0.8f, 0.92f, 1f), 2.4f, 5.5f, 0.12f);
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.name = "PedestalGlow";
            glow.transform.SetParent(decor, false);
            glow.transform.localPosition = rt.InverseTransformPoint(ped.position) + new Vector3(0f, 1.5f, 0f);
            glow.transform.localScale = new Vector3(1.3f, 1.3f, 1f);
            var gr = glow.GetComponent<Renderer>();
            gr.sharedMaterial = m.glow;
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gr.receiveShadows = false;
            gr.enabled = false;
            g.pedestalGlow = gr;
        }

        // the way out: a golden light on the book, one at the gate, and two golden torches either side of the gate
        var book = Find(rt, "GlaciusBook");
        if (book != null)
            g.bookLight = MakeSource(decor, "BookGold", rt.InverseTransformPoint(book.position) + new Vector3(-0.35f, 0.9f, 0f), new Color(1f, 0.78f, 0.38f), 2.6f, 5.5f, 0.12f);
        if (controller.gate != null)
        {
            Vector3 gp = rt.InverseTransformPoint(controller.gate.position);
            g.gateLight = MakeSource(decor, "GateGold", new Vector3(gp.x - 0.9f, 2.0f, gp.z), new Color(1f, 0.8f, 0.42f), 2.6f, 8f, 0.1f);
            var iron = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/Stage6b_Iron.mat");
            var torches = new List<SnakeRoomFlameFx>();
            foreach (float dz in new[] { -1.75f, 1.75f })
            {
                var t = new GameObject(dz < 0 ? "Stage6d_ExitTorch_A" : "Stage6d_ExitTorch_B").transform;
                t.SetParent(decor, false);
                t.localPosition = new Vector3(gp.x - 0.45f, 1.75f, gp.z + dz);
                var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.name = "Handle"; body.transform.SetParent(t, false);
                body.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                body.transform.localScale = new Vector3(0.09f, 0.45f, 0.09f);
                if (iron != null) body.GetComponent<Renderer>().sharedMaterial = iron;
                var bracket = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(bracket.GetComponent<Collider>());
                bracket.name = "Bracket"; bracket.transform.SetParent(t, false);
                bracket.transform.localPosition = new Vector3(0.28f, 0.1f, 0f);
                bracket.transform.localScale = new Vector3(0.5f, 0.07f, 0.07f);
                if (iron != null) bracket.GetComponent<Renderer>().sharedMaterial = iron;
                var flame = new GameObject("Flame").transform;
                flame.SetParent(t, false);
                flame.localPosition = new Vector3(0f, 0.78f, 0f);
                var fx = flame.gameObject.AddComponent<SnakeRoomFlameFx>();
                fx.systems = BowlSystems(flame, 0.1f, 0.9f, m);
                fx.burnOnStart = false;
                fx.growSeconds = 1.0f;
                var src = flame.gameObject.AddComponent<SnakeRoomFireSource>();
                src.color = new Color(1f, 0.62f, 0.22f);
                src.intensity = 3.6f; src.range = 10f; src.flicker = 0.3f; src.follow = fx;
                torches.Add(fx);
            }
            g.exitTorches = torches.ToArray();
        }

        // make the hints and the first-appearance flare of 6c stronger
        var hint = rt.GetComponentInChildren<SnakeRoomBowlHint>(true);
        if (hint != null)
        {
            hint.glowBrightness = 1.5f;
            if (hint.source != null) { hint.source.intensity = 2.0f; hint.source.range = 6f; EditorUtility.SetDirty(hint.source); }
            if (hint.embers != null)
            {
                var em = hint.embers.emission;
                em.rateOverTime = 14f;
            }
            EditorUtility.SetDirty(hint);
        }
        var emerge = rt.GetComponentInChildren<SnakeRoomEmergence>(true);
        if (emerge != null) { emerge.peak = 2.3f; emerge.settle = 0.7f; EditorUtility.SetDirty(emerge); }
        var face = Find(rt, "StatueFaceFire");
        var faceSrc = face != null ? face.GetComponent<SnakeRoomFireSource>() : null;
        if (faceSrc != null) { faceSrc.intensity = 2.6f; EditorUtility.SetDirty(faceSrc); }
        EditorUtility.SetDirty(g);
        s_Report.AppendLine("Guiding lights: 3 statue key lights (from below, warm from the left, cool green from the right) after Lumos; bowl smoulder stronger; green flames stronger after the bowl; the pedestal glows after the flames are out; golden book light, gate light and two exit torches after the snake turns to stone, stronger when the gate rises.");
    }

    // ===================================================================== asset helpers

    static Material LoadOrCreate(string name, Shader shader)
    {
        string path = MatFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
        {
            if (mat.shader != shader) mat.shader = shader;
            return mat;
        }
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static Material FlameMat(string name, Color tint, float intensity, float soft, float round)
    {
        var mat = LoadOrCreate(name, Shader.Find("SnakeRoom/Flame"));
        mat.SetColor("_Color", tint);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_Soft", soft);
        mat.SetFloat("_Round", round);
        EditorUtility.SetDirty(mat);
        return mat;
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

    static Transform FindChild(Transform root, string name)
    {
        for (int i = 0; i < root.childCount; i++)
            if (root.GetChild(i).name == name) return root.GetChild(i);
        return null;
    }
}
