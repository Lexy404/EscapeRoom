#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Stage 17 - shared helpers for the lobby and the corridor, and the menu  SnakeRoom > Build Lobby and Corridor (stage 17).
/// Everything is built from boxes, a few lathe-turned meshes and generated textures (all free, included in the zip), with the cheap
/// "SnakeRoom/Baked" shader: the light is painted into the textures, so nothing flickers or changes with the player's gaze, and the headset has little to do.</summary>
public static class SrBuild
{
    public const string Dir = "Assets/SnakeRoom/Materials/Stage16";
    public const string TexDir = "Assets/SnakeRoom/Textures/Stage16";
    static Shader s_Baked, s_Add;

    public static SnakeRoomController Room()
    {
        var room = Object.FindFirstObjectByType<SnakeRoomController>();
        if (room == null)
            EditorUtility.DisplayDialog("SnakeRoom", "Open the SnakeRoom scene first (no room found).", "OK");
        return room;
    }

    public static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }

    public static bool Init()
    {
        AssetDatabase.Refresh();
        s_Baked = Shader.Find("SnakeRoom/Baked");
        s_Add = Shader.Find("SnakeRoom/BakedAdd");
        if (Shader.Find("SnakeRoom/BakedFog") == null) s_Add = null;
        if (s_Baked == null || s_Add == null || AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/stone_a.png") == null)
        {
            EditorUtility.DisplayDialog("SnakeRoom", "The new shaders or textures are not imported yet. Wait until Unity stops loading (bottom right), then run the menu again.", "OK");
            return false;
        }
        System.IO.Directory.CreateDirectory(Dir);
        return true;
    }

    static Texture2D Tex(string file)
    {
        string path = TexDir + "/" + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        bool clamp = file == "glow.png" || file == "flame.png" || file == "shaft.png" || file == "window.png";
        if (imp != null && (imp.anisoLevel != 4 || (imp.wrapMode == TextureWrapMode.Clamp) != clamp))
        {
            imp.anisoLevel = 4;
            imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.maxTextureSize = 1024;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Make(string name, Shader sh)
    {
        string path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sh;
        return m;
    }

    /// <summary>An opaque, baked-light material. ambient + diffuse together are the brightness (about 1 = the texture as painted).</summary>
    public static Material Mat(string name, string tex, Color tint, float ambient = 0.62f, float diffuse = 0.4f)
    {
        var m = Make(name, s_Baked);
        m.SetTexture("_BaseMap", Tex(tex));
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Ambient", ambient);
        m.SetFloat("_Diffuse", diffuse);
        m.SetVector("_LightDir", new Vector4(0.35f, 0.8f, 0.45f, 0f));
        EditorUtility.SetDirty(m);
        return m;
    }

    public static Material Add(string name, string tex, Color color, float intensity)
    {
        var m = Make(name, s_Add);
        m.SetTexture("_BaseMap", Tex(tex));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Intensity", intensity);
        m.renderQueue = 3000;
        EditorUtility.SetDirty(m);
        return m;
    }

    public static Material Fog(string name, float alpha)
    {
        var sh = Shader.Find("SnakeRoom/BakedFog");
        string path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetFloat("_Alpha", alpha);
        m.renderQueue = 3001;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>A box with its own mesh whose texture coordinates are in METRES (so a brick is the same size on every wall, whatever the wall's size).
    /// tile = metres per texture repeat. The texture starts at the box's corner (so a chess board lines up with the walls).</summary>
    public static Transform Slab(Transform parent, string name, Vector3 center, Vector3 size, Material m, Vector2 tile, bool collider = true, bool randomUV = true, bool topSwap = false, Vector2 uvShift = default)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = center;
        Vector3 h = size * 0.5f;
        var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>(); var T = new List<int>();
        var rnd = new System.Random(name.GetHashCode() ^ (int)(center.x * 100) ^ (int)(center.z * 77));
        Vector2 off = randomUV ? new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble()) : uvShift;
        Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
        for (int ax = 0; ax < 3; ax++)
            for (int sg = -1; sg <= 1; sg += 2)
            {
                Vector3 n = axes[ax] * sg, u = axes[(ax + 1) % 3], v = axes[(ax + 2) % 3];
                float hn = h[ax], hu = h[(ax + 1) % 3], hv = h[(ax + 2) % 3];
                Vector3[] p = { n * hn - u * hu - v * hv, n * hn + u * hu - v * hv, n * hn + u * hu + v * hv, n * hn - u * hu + v * hv };
                int b = V.Count;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 q = p[k] + h;                                    // from the corner
                    Vector2 uv;
                    if (ax == 0) uv = new Vector2(q.z / tile.x, q.y / tile.y);
                    else if (ax == 1) uv = topSwap ? new Vector2(q.z / tile.x, q.x / tile.y) : new Vector2(q.x / tile.x, q.z / tile.y);
                    else uv = new Vector2(q.x / tile.x, q.y / tile.y);
                    V.Add(p[k]); N.Add(n); UV.Add(uv + off);
                }
                bool ok = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), n) > 0f;
                if (ok) T.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                else T.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV); mesh.SetTriangles(T, 0);
        mesh.RecalculateBounds();
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (collider)
            g.AddComponent<BoxCollider>().size = size;
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
        return g.transform;
    }

    /// <summary>A flat quad (it faces -Z at euler 0). For flames, halos, light beams and windows.</summary>
    public static Transform Quad(Transform parent, string name, Vector3 pos, Vector3 euler, Vector2 size, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return g.transform;
    }

    /// <summary>A turned (lathe) shape from (radius, height) pairs; height 0..1. Saved as a mesh asset.</summary>
    public static Mesh Lathe(string name, float[] profile, int seg = 28)
    {
        string path = Dir + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null)
            AssetDatabase.DeleteAsset(path);
        int rings = profile.Length / 2;
        var V = new List<Vector3>(); var UV = new List<Vector2>(); var T = new List<int>();
        for (int j = 0; j < rings; j++)
            for (int i = 0; i <= seg; i++)
            {
                float a = i * 2f * Mathf.PI / seg;
                float r = profile[j * 2], y = profile[j * 2 + 1];
                V.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                UV.Add(new Vector2(i * 2f / seg, y * 1.6f));
            }
        for (int j = 0; j < rings - 1; j++)
            for (int i = 0; i < seg; i++)
            {
                int A = j * (seg + 1) + i, B = A + 1, C = A + (seg + 1), D = C + 1;
                T.AddRange(new[] { A, C, B, B, C, D });
            }
        var m = new Mesh { name = name };
        m.SetVertices(V); m.SetUVs(0, UV); m.SetTriangles(T, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    public static void Remove(Transform room, string name)
    {
        var t = room.Find(name);
        if (t != null)
            Undo.DestroyObjectImmediate(t.gameObject);
    }
}

public static class SnakeRoomBuildEntrance
{
    [MenuItem("SnakeRoom/Build Lobby, Corridor and Glacius (stage 17)")]
    static void Both()
    {
        var room = SrBuild.Room();
        if (room == null || !SrBuild.Init()) return;
        BuildLobby(room);
        var ice = SrBuild.Mat("IceSheet", "ice.png", new Color(1f, 1f, 1f), 0.85f, 0.2f);
        SnakeRoomAddMagicCorridor.Build(room, ice);
        SnakeRoomAddGlacius.Run(room, ice);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[SnakeRoom 17] Done: a small dim lobby, the library corridor with a water channel, and Glacius on the wand. Save the scene (Ctrl+S).");
    }

    // ---------------------------------------------------------------- the lobby: a small, dim torch-lit passage with the chess floor
    const float X = 1.6f, ZF = -8.3f, ZB = -13.6f, H = 3.0f;     // x -2.25..2.25 (3 squares), z -8.3..-17.3 (6 squares of 1.5 m), 3.6 m high
    const float HW = 1.2f, DOOR_H = 2.6f;                        // the doorway in the room's front wall

    static void Torch(Transform root, Vector3 pos, float side, Material iron, Material flameM, Material haloM, Material poolM, List<Transform> flames)
    {
        SrBuild.Slab(root, "Bracket", pos + new Vector3(-side * 0.12f, -0.25f, 0), new Vector3(0.1f, 0.5f, 0.1f), iron, new Vector2(1, 1), false, false);
        SrBuild.Slab(root, "Cup", pos, new Vector3(0.22f, 0.14f, 0.22f), iron, new Vector2(1, 1), false, false);
        Vector3 fp = pos + Vector3.up * 0.38f;
        flames.Add(SrBuild.Quad(root, "Flame", fp, new Vector3(0, 0, 0), new Vector2(0.4f, 0.75f), flameM));
        flames.Add(SrBuild.Quad(root, "Flame", fp, new Vector3(0, 90, 0), new Vector2(0.4f, 0.75f), flameM));
        SrBuild.Quad(root, "Halo", fp + new Vector3(-side * 0.3f, 0, 0), new Vector3(0, 90, 0), new Vector2(3.2f, 3.2f), haloM);
        SrBuild.Quad(root, "Pool", new Vector3(pos.x - side * 0.9f, 0.015f, pos.z), new Vector3(90, 0, 0), new Vector2(3.4f, 3.4f), poolM);
    }

    public static void BuildLobby(SnakeRoomController room)
    {
        var rt = room.transform;
        SrBuild.Remove(rt, "EntranceLobby");
        SrBuild.Remove(rt, "EntranceDoor");

        // ---- 1. the opening in the front wall (done once; the room's wall is one box: left + right + top + a plug)
        var wall = SrBuild.FindDeep(rt, "Wall_Front");
        if (wall == null)
        {
            EditorUtility.DisplayDialog("SnakeRoom", "The object Wall_Front was not found in the room.", "OK");
            return;
        }
        var par = wall.parent;
        if (SrBuild.FindDeep(rt, "Wall_Front_Top") == null)
        {
            Vector3 ls = wall.localScale, lp = wall.localPosition;
            float W = ls.x, Hh = ls.y, T = ls.z;
            float partW = W * 0.5f - HW;
            var right = Object.Instantiate(wall.gameObject, par); right.name = "Wall_Front_R";
            var top = Object.Instantiate(wall.gameObject, par); top.name = "Wall_Front_Top";
            var plug = Object.Instantiate(wall.gameObject, par); plug.name = "Wall_Front_Plug";
            Undo.RegisterCreatedObjectUndo(right, "lobby"); Undo.RegisterCreatedObjectUndo(top, "lobby"); Undo.RegisterCreatedObjectUndo(plug, "lobby");
            Undo.RecordObject(wall, "lobby");
            wall.localScale = new Vector3(partW, Hh, T);
            wall.localPosition = new Vector3(lp.x - (HW + partW * 0.5f), lp.y, lp.z);
            right.transform.localScale = new Vector3(partW, Hh, T);
            right.transform.localPosition = new Vector3(lp.x + (HW + partW * 0.5f), lp.y, lp.z);
            float baseY = lp.y - Hh * 0.5f;
            top.transform.localScale = new Vector3(2f * HW + 0.02f, Hh - DOOR_H, T);
            top.transform.localPosition = new Vector3(lp.x, baseY + DOOR_H + (Hh - DOOR_H) * 0.5f, lp.z);
            plug.transform.localScale = new Vector3(2f * HW, DOOR_H, T * 0.98f);
            plug.transform.localPosition = new Vector3(lp.x, baseY + DOOR_H * 0.5f, lp.z);
            plug.SetActive(false);
        }
        var plugT = SrBuild.FindDeep(rt, "Wall_Front_Plug");

        // ---- 2. materials (all dim: the room itself is almost black, so the lobby is only a little brighter than it)
        var stoneA = SrBuild.Mat("LobbyStoneA", "stone_a.png", new Color(0.36f, 0.34f, 0.33f), 0.7f, 0.2f);
        var stoneC = SrBuild.Mat("LobbyStoneC", "stone_c.png", new Color(0.34f, 0.32f, 0.32f), 0.7f, 0.2f);
        var ceil = SrBuild.Mat("LobbyCeiling", "stone_c.png", new Color(0.28f, 0.27f, 0.27f), 0.8f, 0.2f);
        var board = SrBuild.Mat("LobbyBoard", "chess_floor.png", new Color(0.36f, 0.35f, 0.35f), 0.7f, 0.2f);
        var iron = SrBuild.Mat("LobbyIron", "stone_c.png", new Color(0.12f, 0.11f, 0.11f), 0.8f, 0.3f);
        var banner = SrBuild.Mat("LobbyBanner", "marble_black.png", new Color(0.35f, 1.1f, 0.6f), 0.7f, 0.2f);
        var flameM = SrBuild.Add("LobbyFlame", "flame.png", new Color(1f, 0.8f, 0.55f), 1.3f);
        var haloHi = SrBuild.Add("LobbyHaloHi", "glow.png", new Color(1f, 0.5f, 0.18f), 0.4f);
        var haloLo = SrBuild.Add("LobbyHaloLo", "glow.png", new Color(1f, 0.5f, 0.18f), 0.2f);
        var poolHi = SrBuild.Add("LobbyPoolHi", "glow.png", new Color(1f, 0.5f, 0.2f), 0.2f);
        var poolLo = SrBuild.Add("LobbyPoolLo", "glow.png", new Color(1f, 0.5f, 0.2f), 0.1f);

        var root = new GameObject("EntranceLobby").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "lobby");
        root.SetParent(rt, false);
        float depth = ZF - ZB, zc = (ZF + ZB) * 0.5f;
        var t3 = new Vector2(3f, 3f);

        // ---- 3. the shell
        SrBuild.Slab(root, "Floor", new Vector3(0, -0.1f, zc), new Vector3(2 * X, 0.2f, depth), board, t3, true, false);
        // the threshold: solid floor under the wall's opening, overlapping both floors (its top is 5 mm lower so that nothing flickers). Without it there is a 0.3 m gap
        SrBuild.Slab(root, "Threshold", new Vector3(0, -0.105f, ZF + 0.3f), new Vector3(2 * HW + 0.8f, 0.2f, 1.6f), board, t3, true, false);
        SrBuild.Slab(root, "Ceiling", new Vector3(0, H + 0.1f, zc), new Vector3(2 * X + 0.6f, 0.2f, depth + 0.3f), ceil, t3);
        SrBuild.Slab(root, "WallL", new Vector3(-X - 0.15f, H * 0.5f, zc), new Vector3(0.3f, H, depth + 0.3f), stoneA, t3);
        SrBuild.Slab(root, "WallR", new Vector3(X + 0.15f, H * 0.5f, zc), new Vector3(0.3f, H, depth + 0.3f), stoneA, t3);
        SrBuild.Slab(root, "WallBack", new Vector3(0, H * 0.5f, ZB - 0.15f), new Vector3(2 * X + 0.6f, H, 0.3f), stoneC, t3);
        float pw = X - HW;
        SrBuild.Slab(root, "FrontPanelL", new Vector3(-(HW + pw * 0.5f), H * 0.5f, ZF + 0.05f), new Vector3(pw, H, 0.1f), stoneC, t3, false);
        SrBuild.Slab(root, "FrontPanelR", new Vector3((HW + pw * 0.5f), H * 0.5f, ZF + 0.05f), new Vector3(pw, H, 0.1f), stoneC, t3, false);
        SrBuild.Slab(root, "FrontPanelTop", new Vector3(0, DOOR_H + (H - DOOR_H) * 0.5f, ZF + 0.05f), new Vector3(2 * HW, H - DOOR_H, 0.1f), stoneC, t3, false);
        foreach (float bz in new[] { -10.0f, -12.2f })
            SrBuild.Slab(root, "Beam", new Vector3(0, H - 0.25f, bz), new Vector3(2 * X, 0.5f, 0.5f), stoneA, t3, false);
        // wall ribs between the torches
        foreach (float sx in new[] { -1f, 1f })
            foreach (float rz in new[] { -9.3f, -11.2f, -13.1f })
                SrBuild.Slab(root, "Rib", new Vector3(sx * (X - 0.15f), H * 0.5f, rz), new Vector3(0.3f, H, 0.5f), stoneC, t3, false);

        // ---- 4. four torches (brighter at the start, fainter towards the doorway), green banners
        var flames = new List<Transform>();
        foreach (float sx in new[] { -1f, 1f })
        {
            if (sx < 0f)
                Torch(root, new Vector3(sx * (X - 0.35f), 1.9f, -12.4f), sx, iron, flameM, haloHi, poolHi, flames);     // two torches only (cheap on the headset)
            else
                Torch(root, new Vector3(sx * (X - 0.35f), 1.9f, -10.2f), sx, iron, flameM, haloLo, poolLo, flames);
            foreach (float bz in new[] { -11.3f })
                SrBuild.Slab(root, "Banner", new Vector3(sx * (X - 0.06f), 2.1f, bz), new Vector3(0.05f, 1.9f, 0.8f), banner, new Vector2(1.2f, 1.2f), false, false);
        }

        // ---- 5. the doorway: heavy stone frame
        SrBuild.Slab(root, "DoorPostL", new Vector3(-HW - 0.3f, DOOR_H * 0.5f, ZF - 0.3f), new Vector3(0.6f, DOOR_H, 0.6f), stoneC, t3);
        SrBuild.Slab(root, "DoorPostR", new Vector3(HW + 0.3f, DOOR_H * 0.5f, ZF - 0.3f), new Vector3(0.6f, DOOR_H, 0.6f), stoneC, t3);
        SrBuild.Slab(root, "DoorLintel", new Vector3(0, DOOR_H + 0.25f, ZF - 0.3f), new Vector3(2 * HW + 1.2f, 0.5f, 0.6f), stoneA, t3);

        // ---- 6. darkness: six dark sheets across the passage, so it fades to black towards the doorway
        var fog = SrBuild.Fog("LobbyFog", 0.24f);
        for (int i = 0; i < 5; i++)
            SrBuild.Quad(root, "Fog" + i, new Vector3(0, H * 0.5f, -13.0f + i * 0.9f), Vector3.zero, new Vector2(2 * X - 0.1f, H - 0.1f), fog);

        // ---- 7. fx, spawn, lobby logic
        var fx = root.gameObject.AddComponent<SnakeRoomMagicCorridorFx>();
        fx.lights = new Light[0]; fx.crystals = new Transform[0]; fx.orbs = new Transform[0];
        fx.flames = flames.ToArray(); fx.spinners = new Transform[0];
        var spawn = new GameObject("LobbySpawn").transform;
        spawn.SetParent(root, false);
        spawn.localPosition = new Vector3(0, 0, ZB + 0.8f);
        spawn.localRotation = Quaternion.identity;                 // faces +Z = towards the doorway
        var lobby = root.gameObject.AddComponent<SnakeRoomLobby>();
        lobby.spawn = spawn;
        lobby.plug = plugT != null ? plugT.gameObject : null;
        Selection.activeGameObject = root.gameObject;
    }
}

/// <summary>Stage 17: puts Glacius on the wand (a child "Glacius" next to the other spells) if it is not there, and makes the room's puddle freezable.</summary>
public static class SnakeRoomAddGlacius
{
    static bool SetField(SerializedObject so, string[] names, System.Action<SerializedProperty> set)
    {
        foreach (var n in names)
        {
            var p = so.FindProperty(n);
            if (p != null) { set(p); return true; }
        }
        return false;
    }

    public static void Run(SnakeRoomController room, Material ice)
    {
        var wand = Object.FindFirstObjectByType<Wand>(FindObjectsInactive.Include);
        if (wand == null)
        {
            Debug.LogWarning("[SnakeRoom 17] No Wand in this scene, so the Glacius spell was not added (the water and ice still work with a wand that has the spell).");
        }
        else
        {
            bool has = false;
            foreach (var sp in wand.GetComponentsInChildren<Spell>(true))
                if (sp.Id == "glacius") has = true;
            if (!has)
            {
                var g = new GameObject("Glacius");
                Undo.RegisterCreatedObjectUndo(g, "glacius");
                g.transform.SetParent(wand.transform, false);
                var sp = g.AddComponent<SnakeRoomGlacius>();
                var so = new SerializedObject(sp);
                var done = new List<string>();
                if (SetField(so, new[] { "id", "spellId", "m_Id" }, p => p.stringValue = "glacius")) done.Add("id");
                if (SetField(so, new[] { "displayName", "m_DisplayName" }, p => p.stringValue = "גלאסיוס")) done.Add("name");
                if (SetField(so, new[] { "incantation", "m_Incantation" }, p => p.stringValue = "Glacius")) done.Add("incantation");
                if (SetField(so, new[] { "color", "m_Color" }, p => p.colorValue = new Color(0.55f, 0.85f, 1f))) done.Add("color");
                if (SetField(so, new[] { "unlocked", "m_Unlocked" }, p => p.boolValue = false)) done.Add("locked until the book");
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[SnakeRoom 17] Glacius added to the wand (set: " + string.Join(", ", done) + "). If the id was not set, select Wand > Glacius and type glacius in the id field.");
            }
        }
        // the room's puddle is NOT connected to Glacius: it is made at run time by SnakeReflections and must stay untouched.
        // (an earlier version connected it; remove that connection if it is in the scene)
        foreach (var r in room.GetComponentsInChildren<Renderer>(true))
        {
            var old = r.GetComponent<SnakeRoomFreezable>();
            if (old != null && (r.name.ToLowerInvariant().Contains("puddle") || (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.Contains("Puddle"))))
                Object.DestroyImmediate(old, true);
        }
    }
}
#endif
