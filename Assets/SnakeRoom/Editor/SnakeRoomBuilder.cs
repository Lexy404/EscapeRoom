using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds the menu  SnakeRoom > Build Room.  One click builds the whole "Basilisk's Lair" room from simple shapes,
/// connects all the scripts, and saves the room as the prefab Assets/SnakeRoom/SnakeRoom.prefab.
/// Run it again to rebuild the room from scratch (it deletes the old "SnakeRoom" first).
/// </summary>
public static class SnakeRoomBuilder
{
    const string Folder = "Assets/SnakeRoom";
    const string MatFolder = "Assets/SnakeRoom/Materials";

    // Where the room is built. Change this if the team wants another place.
    static readonly Vector3 RoomOffset = new Vector3(0f, -100f, 0f);

    static GameObject FindRoomInScene(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var go in scene.GetRootGameObjects())     // also finds objects that are switched off
            if (go.name == "SnakeRoom")
                return go;
        return null;
    }

    [MenuItem("SnakeRoom/Build Room")]
    public static void Build()
    {
        // Hard guard: this tool only ever builds in the scene called "SnakeRoom".
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name.ToLower() != "snakeroom")
        {
            EditorUtility.DisplayDialog("SnakeRoom",
                "The open scene is \"" + scene.name + "\".\nThe builder only works in the scene named \"SnakeRoom\", so nothing was built.", "OK");
            return;
        }

        // Warn before rebuilding: a rebuild deletes the old room, including any manual changes inside it.
        var existing = FindRoomInScene(scene);
        if (existing != null && !EditorUtility.DisplayDialog("SnakeRoom",
                "A room named \"SnakeRoom\" already exists in this scene.\n" +
                "Rebuilding deletes it (and any changes you made inside it) and overwrites Assets/SnakeRoom/SnakeRoom.prefab.\n\nRebuild?",
                "Rebuild", "Cancel"))
            return;

        EnsureFolder(Folder);
        EnsureFolder(MatFolder);

        if (existing != null)
            Object.DestroyImmediate(existing);

        // ---------- materials (saved as files, so they survive)
        var stone = Lit("Stone", new Color(0.22f, 0.21f, 0.25f), new Color(0.025f, 0.025f, 0.03f));
        var floorMat = Lit("Floor", new Color(0.15f, 0.14f, 0.16f), new Color(0.02f, 0.02f, 0.025f));
        var black = Lit("Black", Color.black, Color.black);
        var silver = Lit("Silver", new Color(0.75f, 0.78f, 0.85f), new Color(0.06f, 0.07f, 0.09f));
        var snakeMat = Lit("Snake", new Color(0.12f, 0.28f, 0.12f), new Color(0.05f, 0.09f, 0.05f));
        var eyeMat = Glow("Eye", new Color(1f, 0.9f, 0.2f));
        var beamMat = Glow("Beam", new Color(0.55f, 0.45f, 0.08f));
        var fireMat = Glow("Fire", new Color(1f, 0.5f, 0.1f));
        var greenMat = Glow("GreenFlame", new Color(0.2f, 1f, 0.3f));
        var shieldGlowMat = Glow("ShieldGlow", new Color(0.3f, 0.4f, 0.55f));
        var bookMat = Glow("Book", new Color(0.3f, 0.85f, 1f));
        var overlayMat = UiMat("StoneOverlay", new Color(0.5f, 0.5f, 0.52f, 0f));

        // ---------- the room itself
        var root = new GameObject("SnakeRoom").transform;
        root.position = RoomOffset;      // far below the forest, so it never overlaps anything else in the scene

        Prim(PrimitiveType.Cube, "Floor", root, new Vector3(0, -0.1f, 0), new Vector3(16, 0.2f, 16), floorMat);
        Prim(PrimitiveType.Cube, "Ceiling", root, new Vector3(0, 7.1f, 0), new Vector3(16.4f, 0.2f, 16.4f), stone);
        Prim(PrimitiveType.Cube, "Wall_Back", root, new Vector3(0, 3.5f, 8.1f), new Vector3(16.4f, 7, 0.2f), stone);
        Prim(PrimitiveType.Cube, "Wall_Front", root, new Vector3(0, 3.5f, -8.1f), new Vector3(16.4f, 7, 0.2f), stone);
        Prim(PrimitiveType.Cube, "Wall_Left", root, new Vector3(-8.1f, 3.5f, 0), new Vector3(0.2f, 7, 16.4f), stone);
        // the right wall has a doorway (z from 2.5 to 5.5) that the gate closes
        Prim(PrimitiveType.Cube, "Wall_Right_A", root, new Vector3(8.1f, 3.5f, -2.85f), new Vector3(0.2f, 7, 10.7f), stone);
        Prim(PrimitiveType.Cube, "Wall_Right_B", root, new Vector3(8.1f, 3.5f, 6.85f), new Vector3(0.2f, 7, 2.7f), stone);
        Prim(PrimitiveType.Cube, "Wall_Right_Top", root, new Vector3(8.1f, 5.1f, 4f), new Vector3(0.2f, 4.2f, 3f), stone);

        Vector3[] pillars =
        {
            new Vector3(-4, 3.5f, -2), new Vector3(4, 3.5f, -2), new Vector3(-4, 3.5f, 3),
            new Vector3(4, 3.5f, 3), new Vector3(-2, 3.5f, 6), new Vector3(2, 3.5f, 6),
        };
        for (int i = 0; i < pillars.Length; i++)
            Prim(PrimitiveType.Cylinder, "Pillar_" + (i + 1), root, pillars[i], new Vector3(1, 3.5f, 1), stone);

        // dark holes in the walls where the head comes out
        Prim(PrimitiveType.Cube, "Hole_Back", root, new Vector3(0, 3, 7.9f), new Vector3(2.2f, 2.2f, 0.1f), black, false);
        Prim(PrimitiveType.Cube, "Hole_Left", root, new Vector3(-7.9f, 2.5f, 6), new Vector3(0.1f, 2, 2.2f), black, false);
        Prim(PrimitiveType.Cube, "Hole_Right", root, new Vector3(7.9f, 2.5f, 7), new Vector3(0.1f, 2, 2.2f), black, false);
        // stage 4b: two more holes, so the head does not seem tied to three places (one behind the start, one on the right wall)
        Prim(PrimitiveType.Cube, "Hole_FrontLeft", root, new Vector3(-5.5f, 2.6f, -7.9f), new Vector3(2.2f, 2.2f, 0.1f), black, false);
        Prim(PrimitiveType.Cube, "Hole_RightFront", root, new Vector3(7.9f, 2.6f, 0.9f), new Vector3(0.1f, 2.2f, 2.2f), black, false);

        // the exit gate (it slides up into the wall above)
        var gate = Prim(PrimitiveType.Cube, "Gate", root, new Vector3(8.0f, 1.5f, 4), new Vector3(0.3f, 3, 3), silver);

        // start point: where the player stands (and comes back to after petrifying)
        var start = Empty("StartPoint", root, new Vector3(0, 0, -6.5f));

        // ---------- fire bowl
        var bowlRoot = Empty("FireBowl", root, new Vector3(3, 0, -5));
        Prim(PrimitiveType.Cylinder, "Base", bowlRoot, new Vector3(0, 0.5f, 0), new Vector3(0.8f, 0.5f, 0.8f), stone);
        var flame = Prim(PrimitiveType.Sphere, "Flame", bowlRoot, new Vector3(0, 1.25f, 0), Vector3.one * 0.6f, fireMat, false);
        flame.SetActive(false);
        var fireBowl = bowlRoot.gameObject.AddComponent<FireBowl>();
        fireBowl.flame = flame;
        fireBowl.lookPoint = flame.transform;

        // text that only shows in the light of the wand
        var textGo = new GameObject("WallText");
        textGo.transform.SetParent(root, false);
        textGo.transform.localPosition = new Vector3(7.85f, 2.4f, -4.5f);
        textGo.transform.localRotation = Quaternion.Euler(0, 90, 0);
        var text = textGo.AddComponent<TextMeshPro>();
        text.text = "Let the beast witness its own curse.";
        text.fontSize = 3;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 0.85f, 0.4f, 0f);
        text.rectTransform.sizeDelta = new Vector2(8, 1.5f);
        textGo.AddComponent<LumosReveal>();

        // ---------- the shield, its green flames, and the pedestal
        var alcove = Empty("ShieldAlcove", root, new Vector3(-7.3f, 1.3f, -3));
        var shieldGo = Prim(PrimitiveType.Cylinder, "Shield", alcove, Vector3.zero, new Vector3(0.9f, 0.04f, 0.9f), silver);
        shieldGo.transform.localRotation = Quaternion.Euler(0, 0, 90);
        Object.DestroyImmediate(shieldGo.GetComponent<Collider>());
        var shieldBox = shieldGo.AddComponent<BoxCollider>();
        shieldBox.size = new Vector3(1f, 2f, 1f);
        var shieldGlow = Prim(PrimitiveType.Sphere, "Glow", shieldGo.transform, Vector3.zero, new Vector3(1.6f, 40f, 1.6f), shieldGlowMat, false);
        shieldGlow.SetActive(false);

        var flamesRoot = Empty("GreenFlames", alcove, new Vector3(0.15f, 0, 0));
        var flameVisuals = Empty("Visuals", flamesRoot, Vector3.zero).gameObject;
        Vector3[] flamePositions = { new Vector3(0, -0.5f, 0.5f), new Vector3(0, 0.5f, -0.5f), new Vector3(0, -0.4f, -0.5f), new Vector3(0, 0.5f, 0.5f) };
        for (int i = 0; i < flamePositions.Length; i++)
            Prim(PrimitiveType.Sphere, "GreenFlame_" + (i + 1), flameVisuals.transform, flamePositions[i], Vector3.one * 0.55f, greenMat, false);
        var flamesBox = flamesRoot.gameObject.AddComponent<BoxCollider>();
        flamesBox.size = new Vector3(0.7f, 1.8f, 1.8f);
        var flames = flamesRoot.gameObject.AddComponent<GreenFlames>();
        flames.visuals = flameVisuals;
        flames.hitCollider = flamesBox;

        var pedestal = Empty("ShieldPedestal", root, new Vector3(0, 0, 0.5f));
        Prim(PrimitiveType.Cylinder, "Pillar", pedestal, new Vector3(0, 0.6f, 0), new Vector3(0.6f, 0.6f, 0.6f), stone);
        var placePoint = Empty("PlacePoint", pedestal, new Vector3(0, 1.5f, 0));
        placePoint.localRotation = Quaternion.Euler(90, 0, 0);

        var shield = shieldGo.AddComponent<ShieldTarget>();
        shield.flames = flames;
        shield.placePoint = placePoint;
        shield.glow = shieldGlow;

        // ---------- book (hidden until the snake is stone)
        Prim(PrimitiveType.Cylinder, "BookStand", root, new Vector3(6.2f, 0.45f, 4), new Vector3(0.5f, 0.45f, 0.5f), stone);
        var book = Prim(PrimitiveType.Cube, "GlacialBook", root, new Vector3(6.2f, 1.05f, 4), new Vector3(0.4f, 0.06f, 0.3f), bookMat, false);
        book.SetActive(false);

        // ---------- the tail that slides by
        var tail = Empty("Tail", root, Vector3.zero);
        for (int i = 0; i < 12; i++)
        {
            float size = Mathf.Lerp(0.2f, 0.9f, i / 11f);
            Prim(PrimitiveType.Sphere, "TailPart_" + i, tail, new Vector3(-i * 0.5f, 0, 0), Vector3.one * size, snakeMat, false);
        }
        tail.gameObject.SetActive(false);
        var tailPass = root.gameObject.AddComponent<TailPass>();
        tailPass.tail = tail;

        // ---------- the basilisk (placeholder shapes: swap in a real model later)
        var snakeRoot = Empty("Basilisk", root, Vector3.zero);
        var head = Empty("Head", snakeRoot, new Vector3(0, 3, 10.5f));
        var headMesh = Prim(PrimitiveType.Sphere, "HeadMesh", head, Vector3.zero, new Vector3(1.3f, 0.9f, 1.8f), snakeMat, false);
        var eyeL = Prim(PrimitiveType.Sphere, "EyeLeft", head, new Vector3(-0.35f, 0.2f, 0.85f), Vector3.one * 0.2f, eyeMat, false);
        var eyeR = Prim(PrimitiveType.Sphere, "EyeRight", head, new Vector3(0.35f, 0.2f, 0.85f), Vector3.one * 0.2f, eyeMat, false);

        const int segmentCount = 14;
        var segments = new Transform[segmentCount];
        var renderers = new Renderer[segmentCount + 1];
        renderers[0] = headMesh.GetComponent<Renderer>();
        for (int i = 0; i < segmentCount; i++)
        {
            float size = Mathf.Lerp(1.0f, 0.25f, i / (segmentCount - 1f));
            var seg = Prim(PrimitiveType.Sphere, "Segment_" + i, snakeRoot, new Vector3(0, 3, 11 + i), Vector3.one * size, snakeMat, false);
            segments[i] = seg.transform;
            renderers[i + 1] = seg.GetComponent<Renderer>();
        }

        // slots: where the head waits (hide) and where it comes out (show)
        var points = Empty("SnakePoints", root, Vector3.zero);
        Vector3[] hide = { new Vector3(0, 3, 10.5f), new Vector3(-10.5f, 2.5f, 6), new Vector3(10.5f, 2.5f, 7),
                           new Vector3(-5.5f, 2.6f, -10.5f), new Vector3(10.5f, 2.6f, 0.9f) };
        Vector3[] show = { new Vector3(0, 3, 6.4f), new Vector3(-6.3f, 2.5f, 6), new Vector3(6.3f, 2.5f, 7),
                           new Vector3(-5.5f, 2.6f, -5.9f), new Vector3(6.3f, 2.6f, 0.9f) };
        var hidePoints = new Transform[hide.Length];
        var showPoints = new Transform[hide.Length];
        for (int i = 0; i < hide.Length; i++)
        {
            hidePoints[i] = Empty("Hide_" + (i + 1), points, hide[i]);
            showPoints[i] = Empty("Show_" + (i + 1), points, show[i]);
        }
        var finalShow = Empty("FinalShow", points, new Vector3(0, 2.6f, 6.8f));

        var basilisk = snakeRoot.gameObject.AddComponent<Basilisk>();
        basilisk.head = head;
        basilisk.eyeLeft = eyeL.transform;
        basilisk.eyeRight = eyeR.transform;
        basilisk.segments = segments;
        basilisk.hidePoints = hidePoints;
        basilisk.showPoints = showPoints;
        basilisk.finalShowPoint = finalShow;
        basilisk.bodyRenderers = renderers;
        basilisk.fireBowl = fireBowl;
        basilisk.shield = shield;
        basilisk.beamMaterial = beamMat;

        // ---------- the conductor
        var controller = root.gameObject.AddComponent<SnakeRoomController>();
        controller.basilisk = basilisk;
        controller.fireBowl = fireBowl;
        controller.flames = flames;
        controller.shield = shield;
        controller.tailPass = tailPass;
        controller.startPoint = start;
        controller.gate = gate.transform;
        controller.book = book.transform;
        controller.overlayMaterial = overlayMat;
        basilisk.room = controller;

        root.gameObject.AddComponent<SnakeRoomSpellInput>();
        root.gameObject.AddComponent<SnakeRoomDevWalk>();

        // ---------- make the scene dark (only the wand should light the room)
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.03f, 0.03f, 0.04f);
        // (walks the scene's own objects; avoids FindObjectsByType, whose sort-mode overload is deprecated in newer Unity 6)
        foreach (var sceneRoot in scene.GetRootGameObjects())
            foreach (var light in sceneRoot.GetComponentsInChildren<Light>())
                if (light.type == LightType.Directional)
                    light.enabled = false;

        // ---------- fake reflections of the snake (puddle + shield); does nothing if the stage 3 shaders are not in the project
        SnakeRoomUpgradeStage3.Setup(root.gameObject, null, "Build", false);

        // ---------- stage 4e: stone covers (hatches) on the holes, and more holes (13 in the walls, 3 in the ceiling, 2 in the floor)
        SnakeRoomUpgradeStage4e.Setup(root.gameObject, null, "Build", false);

        // ---------- stage 5a: the smooth procedural body, tail and head (needs the Stage 5a shader; skipped with a note if it is missing)
        SnakeRoomUpgradeStage5a.Setup(root.gameObject, null, "Build", false);

        // ---------- save as a prefab and finish
        PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, Folder + "/SnakeRoom.prefab", InteractionMode.AutomatedAction);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[SnakeRoom] Room built. Press Play. (F = Lumos, 1/2/3 = Incendio/Aguamenti/Leviosa, WASD + right mouse to move.)");
    }

    // ---------------------------------------------------------------- helpers

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    static Transform Empty(string name, Transform parent, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        return go.transform;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        if (!collider)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // A material that the wand's light can light (the project's own shader).
    static Material Lit(string name, Color color, Color selfLight)
    {
        var m = LoadOrCreate(name, "EscapeRoom/ForestLit");
        m.SetColor("_BaseColor", color);
        m.SetColor("_SelfLight", selfLight);
        EditorUtility.SetDirty(m);
        return m;
    }

    // A glowing material (adds light, like the wand's glow).
    static Material Glow(string name, Color color)
    {
        var m = LoadOrCreate(name, "EscapeRoom/Glow");
        m.SetColor("_Color", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material UiMat(string name, Color color)
    {
        var m = LoadOrCreate(name, "UI/Default");
        m.SetColor("_Color", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material LoadOrCreate(string name, string shaderName)
    {
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null)
            return m;
        var shader = Shader.Find(shaderName);
        if (shader == null)
            throw new System.Exception("Shader not found: " + shaderName);
        m = new Material(shader);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
