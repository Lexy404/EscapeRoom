using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// SnakeRoom > Upgrade Room (Stage 6 - Chamber of Secrets).
/// Turns the grey prototype into the "Chamber of Secrets" look, WITHOUT touching the puzzle logic, the colliders, the spells or the other room's files:
///   - the Slytherin statue (a relief of a bearded face) is built into the back wall, 8 m wide; its mouth is widened and opened (the blocking
///     tunnel end is removed from a COPY of the mesh, the FBX is never changed) and the snake's first appearance and the final petrification come out of it,
///   - stone textures from the other room's art (read only) on walls, ceiling, floor, pillars; snake coils, bases and capitals on the pillars; stalactites,
///   - a real hollow fire bowl with particle fire, embers and light; particle green flames; steam when Aguamenti puts them out,
///   - an old shield, an old pedestal and book stand, a grand gate frame with medallion, crystals and bones on the floor,
///   - cold green / blue air and fill lights.
/// It works on the prefab Assets/SnakeRoom/SnakeRoom.prefab (a scene copy that is connected to the prefab follows by itself) or, if the scene copy is
/// not connected, on the scene copy. Safe to run again: everything it adds lives under "Stage6_Decor" which is rebuilt each time.
/// A one-time backup of the prefab and the floor material is made in Assets/SnakeRoom/Backups.
/// </summary>
public static class SnakeRoomUpgradeStage6
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";
    const string MatFolder = "Assets/SnakeRoom/Materials";
    const string GenFolder = "Assets/SnakeRoom/Generated/Stage6";
    const string BackupFolder = "Assets/SnakeRoom/Backups";
    const string StatueFolder = "Assets/SnakeRoom/Models/SlytherinStatue";
    const string DecorName = "Stage6_Decor";

    // ---- statue constants (measured from the FBX: width 1.9, height 1.0, depth 0.84 in model units)
    const float StatueWidth = 8.0f;            // metres
    const float LipProtrusion = 1.5f;          // metres: how far the mouth's lip sticks out from the wall
    const float WallFace = 8.0f;               // the back wall's inner face (room z)
    const float StatueBackZ = 8.04f;           // the relief's flat back (a hair inside the wall)
    const float MouthCenterY = 1.0f;

    static StringBuilder s_Report;

    [MenuItem("SnakeRoom/Upgrade Room (Stage 6 - Chamber of Secrets)")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name.ToLower() != "snakeroom")
        {
            EditorUtility.DisplayDialog("SnakeRoom", "The open scene is \"" + scene.name + "\".\nThis upgrade only works in the scene named \"SnakeRoom\". Nothing was changed.", "OK");
            return;
        }
        s_Report = new StringBuilder();
        var report = s_Report;
        EnsureFolder("Assets/SnakeRoom/Generated");
        EnsureFolder(GenFolder);
        EnsureFolder(BackupFolder);
        MakeBackups(report);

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
        else report.AppendLine("Prefab not found (skipped).");

        GameObject room = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "SnakeRoom") room = go;
        if (room == null)
            report.AppendLine("Scene: no object named \"SnakeRoom\" (only the prefab was upgraded).");
        else
        {
            var src = PrefabUtility.IsPartOfPrefabInstance(room) ? PrefabUtility.GetCorrespondingObjectFromSource(room) : null;
            bool connected = src != null && AssetDatabase.GetAssetPath(src) == PrefabPath;
            if (connected)
                report.AppendLine("Scene: the room is connected to the prefab, so it takes the upgrade from the prefab by itself.");
            else
            {
                changes += Setup(room, "Scene");
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        string title = "Stage 6 done. Save the scene (Ctrl+S), then press Play.";
        Debug.Log("[SnakeRoom 6]\n" + title + "\n" + report);
        EditorUtility.DisplayDialog("SnakeRoom - stage 6", title + "\n\n" + report, "OK");
    }

    static void MakeBackups(StringBuilder report)
    {
        string[] files = { PrefabPath, MatFolder + "/Floor.mat" };
        foreach (var f in files)
        {
            string dst = BackupFolder + "/" + System.IO.Path.GetFileNameWithoutExtension(f) + "_before_stage6" + System.IO.Path.GetExtension(f);
            if (AssetDatabase.LoadMainAssetAtPath(f) != null && AssetDatabase.LoadMainAssetAtPath(dst) == null)
            {
                AssetDatabase.CopyAsset(f, dst);
                report.AppendLine("Backup made: " + dst);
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

        var old = Find(rt, DecorName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var decor = new GameObject(DecorName).transform;
        decor.SetParent(rt, false);

        // ---------- textures (the other room's art: read only) and materials (ours)
        var tWall = Tex("T_DungeonWall"); var tFloor = Tex("T_DungeonFloor"); var tPlain = Tex("T_PlainStone");
        var tSkin = Tex("T_SnakeSkin"); var tIron = Tex("T_IronDoor"); var tGlow = Tex("T_SoftGlow"); var tDust = Tex("T_DustPuff");
        var tStatue = AssetDatabase.LoadAssetAtPath<Texture2D>(StatueFolder + "/Meshy_AI_The_Stone_Oracle_20261216_texture.png");
        foreach (var t in new[] { tWall, tFloor, tPlain, tIron })
            if (t != null && t.wrapMode != TextureWrapMode.Repeat)
                rep.AppendLine("Note: the picture " + t.name + " is not set to Repeat (it is the other room's file, left as it is), so tiling will stretch instead of repeat.");
        if (tWall == null) rep.AppendLine("The other room's wall picture (T_DungeonWall) was not found: walls keep a plain colour.");

        var cold = new Color(0.62f, 0.72f, 0.70f);
        var matWall = Lit("Stage6_Wall", cold, new Color(0.035f, 0.055f, 0.05f), tWall, new Vector2(4f, 2f));
        var matCeil = Lit("Stage6_Ceiling", new Color(0.5f, 0.58f, 0.57f), new Color(0.025f, 0.04f, 0.04f), tPlain != null ? tPlain : tWall, new Vector2(4f, 4f));
        var matPillar = Lit("Stage6_Pillar", new Color(0.66f, 0.74f, 0.72f), new Color(0.04f, 0.06f, 0.055f), tPlain != null ? tPlain : tWall, new Vector2(2f, 5f));
        var matCover = Lit("Stage6_Cover", cold, new Color(0.035f, 0.055f, 0.05f), tWall, new Vector2(1f, 1f));
        var matStatue = Lit("Stage6_Statue", new Color(0.72f, 0.78f, 0.75f), new Color(0.05f, 0.07f, 0.065f), tStatue, Vector2.one);
        var matBronze = Lit("Stage6_OldMetal", new Color(0.5f, 0.5f, 0.42f), new Color(0.04f, 0.045f, 0.035f), null, Vector2.one);
        var matGate = Lit("Stage6_Gate", new Color(0.6f, 0.58f, 0.5f), new Color(0.035f, 0.04f, 0.035f), tIron, Vector2.one);
        var matSnake = Lit("Stage6_PillarSnake", new Color(0.32f, 0.48f, 0.3f), new Color(0.03f, 0.05f, 0.03f), tSkin, new Vector2(6f, 1f));
        var matBone = Lit("Stage6_Bone", new Color(0.5f, 0.46f, 0.36f), new Color(0.03f, 0.03f, 0.025f), null, Vector2.one);
        var matBlack = Asset<Material>(MatFolder + "/Black.mat");
        var matFloor = Asset<Material>(MatFolder + "/Floor.mat");
        if (matFloor != null)
        {
            matFloor.SetColor("_BaseColor", new Color(0.42f, 0.5f, 0.5f));
            matFloor.SetColor("_SelfLight", new Color(0.03f, 0.045f, 0.045f));
            if (tFloor != null) { matFloor.SetTexture("_BaseMap", tFloor); matFloor.SetTextureScale("_BaseMap", new Vector2(6f, 6f)); }
            EditorUtility.SetDirty(matFloor);
        }
        var matGlowGreen = Glow("Stage6_Crystal", new Color(0.15f, 0.8f, 0.45f));
        var matCoal = Glow("Stage6_Coal", new Color(0.9f, 0.25f, 0.05f));
        var fxFire = ParticleMat("Stage6_FxFire", tGlow, true);
        var fxSteam = ParticleMat("Stage6_FxSteam", tDust != null ? tDust : tGlow, false);

        // surfaces
        SetMat(rt, "Floor", matFloor);
        SetMat(rt, "Ceiling", matCeil);
        foreach (var n in new[] { "Wall_Back", "Wall_Front", "Wall_Left", "Wall_Right_A", "Wall_Right_B", "Wall_Right_Top" })
            SetMat(rt, n, matWall);
        for (int i = 1; i <= 6; i++)
            SetMat(rt, "Pillar_" + i, matPillar);
        foreach (var h in root.GetComponentsInChildren<SnakeHatch>(true))
            if (h.cover != null)
            {
                var r = h.cover.GetComponent<Renderer>();
                if (r != null && matCover != null) r.sharedMaterial = matCover;
            }

        // ---------- statue + mouth
        BuildStatue(rt, decor, basilisk, matStatue, matBlack, rep);

        // ---------- pillars (bases, capitals, coiled snakes) and ceiling stalactites
        BuildPillarDecor(rt, decor, matPillar, matSnake, matBronze);
        BuildStalactites(decor, matCeil);

        // ---------- fire bowl, flames, steam, lights
        var lights = new List<Light>(); var bases = new List<float>();
        BuildFireBowl(fireBowl, matPillar, matBronze, matCoal, fxFire, lights, bases);
        var steam = BuildGreenFlames(flames, fxFire, fxSteam, lights, bases);
        var fx = decor.gameObject.AddComponent<SnakeRoomStage6Fx>();
        fx.flames = flames; fx.steam = steam; fx.flickerLights = lights.ToArray(); fx.baseIntensity = bases.ToArray();

        // ---------- shield, pedestal, book stand, gate
        BuildShieldAndStands(rt, shield, controller, matBronze, matPillar);
        BuildGate(rt, decor, controller, matGate, matPillar, matBronze);

        // ---------- floor details (crystals, bones) and fill lights
        BuildFloorDetails(decor, matGlowGreen, matBone, matPillar);
        MakeLight(decor, "Fill_Blue_1", new Vector3(-4f, 5.2f, -2f), new Color(0.3f, 0.5f, 0.95f), 0.6f, 11f);
        MakeLight(decor, "Fill_Green_2", new Vector3(4f, 5.2f, 2f), new Color(0.25f, 0.9f, 0.55f), 0.6f, 11f);

        // ---------- the room's air: cold green, a little lighter than before (only inside the room)
        controller.ambientColor = new Color(0.045f, 0.065f, 0.07f);
        controller.fogColor = new Color(0.012f, 0.03f, 0.035f);
        controller.fogDensity = 0.04f;
        EditorUtility.SetDirty(controller);

        WriteCredits();
        rep.AppendLine(where + ": upgraded.");
        EditorUtility.SetDirty(root);
        return 1;
    }

    // ===================================================================== statue

    struct StatueMap { public int w, u, d; public float sU, sD; public float cW, bottom, back, ew; }

    static void BuildStatue(Transform rt, Transform decor, Basilisk basilisk, Material matStatue, Material matBlack, StringBuilder rep)
    {
        Mesh src = null;
        string[] fbx = AssetDatabase.FindAssets("t:Model", new[] { StatueFolder });
        foreach (var g in fbx)
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g)))
                if (o is Mesh m && src == null) src = m;
        if (src == null)
        {
            rep.AppendLine("The statue model was not found in " + StatueFolder + ". The statue was skipped (the old back-wall hatch stays as it was).");
            return;
        }
        Vector3[] v; Vector3[] n; Vector2[] uv; int[] tri;
        try { v = src.vertices; n = src.normals; uv = src.uv; tri = src.triangles; }
        catch (System.Exception e) { rep.AppendLine("Could not read the statue mesh: " + e.Message); return; }

        // 1. find the model's own axes: width = the longest side; back = the flat side (most vertices on one extreme plane); bottom = the ragged side
        var lo = new float[3]; var hi = new float[3];
        for (int a = 0; a < 3; a++) { lo[a] = float.MaxValue; hi[a] = float.MinValue; }
        foreach (var p in v) for (int a = 0; a < 3; a++) { lo[a] = Mathf.Min(lo[a], p[a]); hi[a] = Mathf.Max(hi[a], p[a]); }
        int W = 0; for (int a = 1; a < 3; a++) if (hi[a] - lo[a] > hi[W] - lo[W]) W = a;
        var map = new StatueMap { w = W };
        int bestCount = -1;
        for (int a = 0; a < 3; a++)
        {
            if (a == W) continue;
            float e = hi[a] - lo[a];
            int cLo = 0, cHi = 0;
            foreach (var p in v) { if (p[a] < lo[a] + 0.01f * e) cLo++; if (p[a] > hi[a] - 0.01f * e) cHi++; }
            if (cLo > bestCount) { bestCount = cLo; map.d = a; map.sD = -1f; }
            if (cHi > bestCount) { bestCount = cHi; map.d = a; map.sD = 1f; }
        }
        map.u = 3 - W - map.d;
        {
            float e = hi[map.u] - lo[map.u]; int cLo = 0, cHi = 0;
            foreach (var p in v) { if (p[map.u] < lo[map.u] + 0.01f * e) cLo++; if (p[map.u] > hi[map.u] - 0.01f * e) cHi++; }
            map.sU = cLo >= cHi ? 1f : -1f;        // bottom = the side with more vertices on its edge
        }
        map.ew = hi[W] - lo[W];
        map.cW = (hi[W] + lo[W]) * 0.5f;
        map.bottom = map.sU > 0 ? lo[map.u] : hi[map.u];
        map.back = map.sD > 0 ? hi[map.d] : lo[map.d];
        float c = map.ew / 1.9f;                    // all constants below were measured with a width of 1.9

        // 2. statue space (before scaling): X = across, Y = up from the bottom, D = from the back plane towards the room
        int count = v.Length;
        var X = new float[count]; var Y = new float[count]; var D = new float[count];
        for (int i = 0; i < count; i++)
        {
            X[i] = (v[i][map.w] - map.cW) / c;
            Y[i] = (v[i][map.u] - map.bottom) * map.sU / c;
            D[i] = (map.back - v[i][map.d]) * map.sD / c;
        }
        // 3. widen the mouth (a smooth stretch around it) so the head fits through
        const float K = 2.1f;
        var X2 = new float[count];
        for (int i = 0; i < count; i++)
        {
            float wx = 1f - Smooth(0.12f, 0.65f, Mathf.Abs(X[i]));
            float wy = 1f - Smooth(0.47f, 0.65f, Y[i]);
            X2[i] = X[i] * (1f + (K - 1f) * wx * wy);
        }
        // 4. remove everything inside the mouth: the tunnel walls and the end cap that blocks it (the liner below replaces them)
        const float CutHalf = 0.225f, CutTop = 0.47f, CutDepth = 0.50f;
        var keep = new List<int>();
        for (int t = 0; t < tri.Length; t += 3)
        {
            float cx = (X2[tri[t]] + X2[tri[t + 1]] + X2[tri[t + 2]]) / 3f;
            float cy = (Y[tri[t]] + Y[tri[t + 1]] + Y[tri[t + 2]]) / 3f;
            float cd = (D[tri[t]] + D[tri[t + 1]] + D[tri[t + 2]]) / 3f;
            if (Mathf.Abs(cx) < CutHalf && cy < CutTop && cd < CutDepth) continue;
            keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]);
        }
        // 5. to metres, in the room's frame (front towards -z)
        float sxy = StatueWidth / 1.9f;             // metres per statue unit across / up
        float sz = (LipProtrusion / 0.658f);        // metres per statue unit of depth (a flattened relief)
        var mesh = new Mesh { name = "Stage6_StatueCarved" };
        var nv = new Vector3[count]; var nn = new Vector3[count];
        for (int i = 0; i < count; i++)
            nv[i] = new Vector3(X2[i] * sxy, Y[i] * sxy - 0.05f, StatueBackZ - D[i] * sz);
        // orientation (mirror) check from the first big triangles: if the axes are mirrored the winding must be flipped
        Vector3 axisW = Axis(map.w), axisU = Axis(map.u) * map.sU, axisD = Axis(map.d) * map.sD;     // the rows of the linear map raw -> room (x, y, z)
        bool mirrored = Vector3.Dot(Vector3.Cross(axisW, axisU), axisD) < 0f;     // a negative determinant flips the triangles' winding
        for (int i = 0; i < count; i++)
        {
            Vector3 rn = i < n.Length ? n[i] : Vector3.back;
            nn[i] = new Vector3(Vector3.Dot(rn, axisW) / sxy, Vector3.Dot(rn, axisU) / sxy, Vector3.Dot(rn, axisD) / sz).normalized;
        }
        var idx = keep.ToArray();
        if (mirrored)
            for (int t = 0; t < idx.Length; t += 3) { int tmp = idx[t + 1]; idx[t + 1] = idx[t + 2]; idx[t + 2] = tmp; }
        mesh.vertices = nv; mesh.normals = nn; mesh.uv = uv; mesh.triangles = idx;
        mesh.RecalculateBounds();
        var saved = SaveMesh("Stage6_StatueCarved", mesh);

        var statue = new GameObject("SlytherinStatue");
        statue.transform.SetParent(decor, false);
        statue.AddComponent<MeshFilter>().sharedMesh = saved;
        var mr = statue.AddComponent<MeshRenderer>();
        mr.sharedMaterial = matStatue;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 6. the mouth liner: a black open box (no colliders) from the wall to the lip, seen from inside, so the opening is a dark tunnel
        float hw = CutHalf * sxy, top = CutTop * sxy - 0.05f, zFront = StatueBackZ - CutDepth * sz - 0.02f, zBack = WallFace - 0.01f;
        var liner = new GameObject("MouthLiner");
        liner.transform.SetParent(decor, false);
        liner.AddComponent<MeshFilter>().sharedMesh = SaveMesh("Stage6_MouthLiner", InwardBox(-hw, hw, 0f, top, zFront, zBack));
        var lr = liner.AddComponent<MeshRenderer>();
        lr.sharedMaterial = matBlack;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        MakeLight(decor, "StatueMouthGlow", new Vector3(0f, 1.3f, 7.0f), new Color(0.2f, 0.9f, 0.5f), 1.0f, 6f);
        MakeLight(decor, "StatueFaceLight", new Vector3(0f, 4.6f, 5.0f), new Color(0.35f, 0.75f, 0.7f), 0.9f, 7f);

        // 7. the snake: first appearance (slot 0) and the final petrification (final slot 0) now use the mouth; the old back hatch is removed from slot 0
        float lipZ = StatueBackZ - 0.658f * sz;
        Move(rt, basilisk.hidePoints[0], new Vector3(0f, MouthCenterY, 10.5f));
        Move(rt, basilisk.showPoints[0], new Vector3(0f, MouthCenterY, lipZ - 1.1f));
        if (basilisk.finalShowPoint != null)
            Move(rt, basilisk.finalShowPoint, new Vector3(0f, MouthCenterY + 0.15f, lipZ - 1.0f));
        if (basilisk.hatches != null && basilisk.hatches.Length > 0)
            basilisk.hatches[0] = null;
        foreach (var nm in new[] { "Hatch_Back", "Hole_Back" })
        {
            var t = Find(rt, nm);
            if (t != null) t.gameObject.SetActive(false);
        }
        EditorUtility.SetDirty(basilisk);
        s_Report.AppendLine("Statue: axes found (across=" + "xyz"[map.w] + ", up=" + "xyz"[map.u] + ", depth=" + "xyz"[map.d] + (mirrored ? ", mirrored fix on" : "") + "), mouth opened, snake slot 1 + final slot now use the mouth (lip at room z=" + lipZ.ToString("0.0") + ").");
    }

    static Vector3 Axis(int a) { return a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward; }
    static float Smooth(float a, float b, float x) { float s = Mathf.Clamp01((x - a) / (b - a)); return s * s * (3f - 2f * s); }

    static void Move(Transform room, Transform point, Vector3 roomLocal)
    {
        if (point == null) return;
        point.position = room.TransformPoint(roomLocal);
        EditorUtility.SetDirty(point);
    }

    // A box whose faces look inwards (back, left, right, top, bottom; open towards -z).
    static Mesh InwardBox(float x0, float x1, float y0, float y1, float zNear, float zFar)
    {
        var m = new Mesh();
        var vs = new List<Vector3>(); var ts = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)      // a,b,c,d counter-clockwise seen from the inside
        {
            int i = vs.Count; vs.Add(a); vs.Add(b); vs.Add(c); vs.Add(d);
            ts.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        // seen from the room (looking +z): back face
        Quad(new Vector3(x0, y0, zFar), new Vector3(x0, y1, zFar), new Vector3(x1, y1, zFar), new Vector3(x1, y0, zFar));
        Quad(new Vector3(x0, y0, zNear), new Vector3(x0, y1, zNear), new Vector3(x0, y1, zFar), new Vector3(x0, y0, zFar));   // left wall (x0)
        Quad(new Vector3(x1, y0, zFar), new Vector3(x1, y1, zFar), new Vector3(x1, y1, zNear), new Vector3(x1, y0, zNear));   // right wall (x1)
        Quad(new Vector3(x0, y1, zFar), new Vector3(x0, y1, zNear), new Vector3(x1, y1, zNear), new Vector3(x1, y1, zFar));   // top
        Quad(new Vector3(x0, y0, zNear), new Vector3(x0, y0, zFar), new Vector3(x1, y0, zFar), new Vector3(x1, y0, zNear));   // bottom
        m.SetVertices(vs); m.SetTriangles(ts, 0);
        // The winding above is for one handedness; the material is drawn double sided by flipping if needed: add the reversed triangles too (cheap, 10 triangles).
        var both = new List<int>(ts);
        for (int i = 0; i < ts.Count; i += 3) { both.Add(ts[i]); both.Add(ts[i + 2]); both.Add(ts[i + 1]); }
        m.SetTriangles(both, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // ===================================================================== pillars, ceiling

    static void BuildPillarDecor(Transform rt, Transform decor, Material stone, Material snakeMat, Material metal)
    {
        var baseMesh = SaveMesh("Stage6_PillarBase", LatheRing(new[] { P(0.45f, 0f), P(0.8f, 0f), P(0.8f, 0.18f), P(0.66f, 0.32f), P(0.58f, 0.6f), P(0.45f, 0.6f) }, 20));
        var capMesh = SaveMesh("Stage6_PillarCap", LatheRing(new[] { P(0.45f, 6.35f), P(0.58f, 6.35f), P(0.66f, 6.62f), P(0.82f, 6.8f), P(0.82f, 7.0f), P(0.45f, 7.0f) }, 20));
        var ringMesh = SaveMesh("Stage6_PillarRing", LatheRing(new[] { P(0.45f, 1.5f), P(0.57f, 1.5f), P(0.57f, 1.65f), P(0.45f, 1.65f) }, 20));
        for (int i = 1; i <= 6; i++)
        {
            var p = Find(rt, "Pillar_" + i);
            if (p == null) continue;
            var g = new GameObject("PillarDecor_" + i).transform;
            g.SetParent(decor, false);
            g.localPosition = new Vector3(p.localPosition.x, 0f, p.localPosition.z);
            AddMesh(g, "Base", baseMesh, stone); AddMesh(g, "Cap", capMesh, stone); AddMesh(g, "Ring", ringMesh, metal);
            // a snake coiled up the pillar
            var rnd = new System.Random(100 + i);
            float turns = 3f + (float)rnd.NextDouble(), phase = (float)rnd.NextDouble() * 6.28f; bool flip = i % 2 == 0;
            var tube = Tube(HelixPoints(0.54f, 0.9f, 5.7f, turns, phase, flip, 90), 0.085f, 0.045f, 8);
            AddMesh(g, "CoiledSnake", SaveMesh("Stage6_CoilSnake_" + i, tube), snakeMat);
        }
    }

    static List<Vector3> HelixPoints(float r, float y0, float y1, float turns, float phase, bool flip, int steps)
    {
        var pts = new List<Vector3>();
        for (int s = 0; s <= steps; s++)
        {
            float t = s / (float)steps, a = phase + (flip ? -1 : 1) * t * turns * 6.2832f;
            pts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(y0, y1, t), Mathf.Sin(a) * r));
        }
        return pts;
    }

    static void BuildStalactites(Transform decor, Material mat)
    {
        var cone = SaveMesh("Stage6_Stalactite", LatheRing(new[] { P(0f, -1f), P(0.1f, -0.62f), P(0.2f, -0.25f), P(0.26f, 0f), P(0f, 0f) }, 8));
        Vector2[] holes = { new Vector2(-5f, 0.5f), new Vector2(5f, -4.2f), new Vector2(-0.5f, 2.8f) };
        var rnd = new System.Random(77);
        int made = 0;
        for (int tries = 0; tries < 80 && made < 16; tries++)
        {
            float x = (float)(rnd.NextDouble() * 15f - 7.5f), z = (float)(rnd.NextDouble() * 15f - 7.5f);
            bool near = false;
            foreach (var h in holes) if (Vector2.Distance(h, new Vector2(x, z)) < 2.8f) near = true;
            if (near || Mathf.Abs(z + 6.5f) < 1.6f && Mathf.Abs(x) < 1.6f) continue;
            var g = AddMesh(decor, "Stalactite_" + made, cone, mat);
            float s = 0.7f + (float)rnd.NextDouble() * 1.1f;
            g.transform.localPosition = new Vector3(x, 7.0f, z);
            g.transform.localScale = new Vector3(s * 0.8f, s * 0.9f, s * 0.8f);
            made++;
        }
    }

    // ===================================================================== fire bowl + flames

    static void BuildFireBowl(FireBowl bowl, Material stone, Material metal, Material coal, Material fx, List<Light> lights, List<float> bases)
    {
        var b = bowl.transform.Find("Base");
        if (b != null)
        {
            // meshes are authored in the bowl's own metres, then divided by the Base object's scale so the collider and the object stay as they were
            var prof = LatheRing(new[]
            {
                P(0f, 0f), P(0.42f, 0f), P(0.42f, 0.1f), P(0.28f, 0.2f), P(0.22f, 0.55f), P(0.3f, 0.85f), P(0.34f, 0.95f),
                P(0.52f, 1.05f), P(0.6f, 1.22f), P(0.62f, 1.38f), P(0.54f, 1.38f), P(0.5f, 1.2f), P(0.35f, 1.05f), P(0f, 1.02f)
            }, 24, false);
            Rebase(prof, b);
            b.GetComponent<MeshFilter>().sharedMesh = SaveMesh("Stage6_FireBowl", prof);
            b.GetComponent<MeshRenderer>().sharedMaterial = metal;
        }
        var flame = bowl.flame;
        RemoveChildren(flame.transform, "Coals", "FireMain", "Embers", "FireLight");
        flame.GetComponent<Renderer>().enabled = false;                       // the old glowing ball
        flame.transform.localScale = Vector3.one;                              // FireBowl's flicker multiplies this (children are in metres)
        flame.transform.localPosition = new Vector3(0f, 1.25f, 0f);
        // coals (a flat glowing disc), main fire, embers, light: all children of the flame object, so they come and go with Incendio's timer
        var coals = new GameObject("Coals"); coals.transform.SetParent(flame.transform, false);
        coals.transform.localPosition = new Vector3(0f, -0.2f, 0f);
        coals.AddComponent<MeshFilter>().sharedMesh = SaveMesh("Stage6_Coals", Disc(0.42f, 0.06f, 14));
        coals.AddComponent<MeshRenderer>().sharedMaterial = coal;
        var fire = Particles("FireMain", flame.transform, new Vector3(0f, -0.15f, 0f), fx, 22, 0.45f, 0.85f, 0.5f, 1.1f, 0.35f, 0.6f, 0.15f, 8f, FireGradient(false), true);
        Particles("Embers", flame.transform, new Vector3(0f, 0f, 0f), fx, 7, 1.3f, 2.4f, 0.5f, 1.2f, 0.025f, 0.05f, 0.3f, 25f, EmberGradient(), true);
        var light = MakeLight(flame.transform, "FireLight", new Vector3(0f, 0.3f, 0f), new Color(1f, 0.55f, 0.2f), 2.2f, 8f);
        lights.Add(light); bases.Add(light.intensity);
    }

    static ParticleSystem BuildGreenFlames(GreenFlames gf, Material fx, Material steamMat, List<Light> lights, List<float> bases)
    {
        RemoveChildren(gf.visuals.transform, "GreenFlameFx_1", "GreenFlameFx_2", "GreenFlameFx_3", "GreenFlameFx_4", "GreenFlameFx_5", "GreenLight");
        RemoveChildren(gf.transform, "PutOutSteam");
        foreach (var r in gf.visuals.GetComponentsInChildren<Renderer>(true))
            if (!(r is ParticleSystemRenderer)) r.enabled = false;          // the old pulsing circles
        Vector3[] pos = { new Vector3(0, -0.5f, 0.5f), new Vector3(0, 0.5f, -0.5f), new Vector3(0, -0.4f, -0.5f), new Vector3(0, 0.5f, 0.5f), new Vector3(0, 0f, 0f) };
        for (int i = 0; i < pos.Length; i++)
            Particles("GreenFlameFx_" + (i + 1), gf.visuals.transform, pos[i] + new Vector3(0f, -0.15f, 0f), fx, 14, 0.5f, 0.95f, 0.35f, 0.8f, 0.3f, 0.55f, 0.1f, 8f, FireGradient(true), true);
        var light = MakeLight(gf.visuals.transform, "GreenLight", new Vector3(-0.3f, 0f, 0f), new Color(0.25f, 1f, 0.4f), 1.6f, 5f);
        lights.Add(light); bases.Add(light.intensity);
        // steam puff for Aguamenti: lives on the flames' root (which stays on when the visuals switch off)
        var ps = Particles("PutOutSteam", gf.transform, Vector3.zero, steamMat, 0, 1.2f, 2.0f, 0.4f, 0.9f, 0.5f, 0.9f, 0.1f, 30f, SteamGradient(), false);
        var main = ps.main; main.loop = false; main.playOnAwake = false;
        var em = ps.emission; em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)22) });
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(1, 1.6f)));
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    static void RemoveChildren(Transform parent, params string[] names)
    {
        foreach (var n in names)
        {
            var t = parent.Find(n);
            while (t != null) { Object.DestroyImmediate(t.gameObject); t = parent.Find(n); }
        }
    }

    static Gradient FireGradient(bool green)
    {
        var g = new Gradient();
        if (green)
            g.SetKeys(new[] { new GradientColorKey(new Color(0.8f, 1f, 0.85f), 0f), new GradientColorKey(new Color(0.25f, 1f, 0.35f), 0.25f), new GradientColorKey(new Color(0.05f, 0.5f, 0.2f), 0.7f), new GradientColorKey(new Color(0f, 0.2f, 0.1f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.15f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
        else
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.65f), 0f), new GradientColorKey(new Color(1f, 0.7f, 0.2f), 0.2f), new GradientColorKey(new Color(1f, 0.38f, 0.06f), 0.55f), new GradientColorKey(new Color(0.5f, 0.06f, 0.01f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.12f), new GradientAlphaKey(0.6f, 0.55f), new GradientAlphaKey(0f, 1f) });
        return g;
    }
    static Gradient EmberGradient()
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 0.6f), new GradientColorKey(new Color(0.4f, 0.05f, 0f), 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        return g;
    }
    static Gradient SteamGradient()
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(0.55f, 0.7f, 0.65f), 0f), new GradientColorKey(new Color(0.3f, 0.38f, 0.36f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.4f, 0.2f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Material mat, float rate, float lifeMin, float lifeMax, float speedMin, float speedMax,
                                    float sizeMin, float sizeMax, float noise, float angle, Gradient color, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);       // the cone shoots up
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = loop; main.playOnAwake = loop;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.maxParticles = 60;
        var em = ps.emission; em.rateOverTime = rate;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = angle; shape.radius = 0.14f;
        var col = ps.colorOverLifetime; col.enabled = true; col.color = new ParticleSystem.MinMaxGradient(color);
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.15f)));
        if (noise > 0f)
        {
            var nz = ps.noise; nz.enabled = true; nz.strength = noise; nz.frequency = 0.8f; nz.quality = ParticleSystemNoiseQuality.Low;
        }
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        if (loop) ps.Play();
        return ps;
    }

    // ===================================================================== shield, stands, gate

    static void BuildShieldAndStands(Transform rt, ShieldTarget shield, SnakeRoomController controller, Material metal, Material stone)
    {
        // Shield: same size and flat face as before (the reflection patch is unchanged); only a raised rim, drawn the same on both faces.
        var sr = shield.GetComponent<MeshRenderer>();
        var sf = shield.GetComponent<MeshFilter>();
        if (sr != null && sf != null)
        {
            var top = new[] { P(0f, 0.04f), P(0.435f, 0.04f), P(0.44f, 0.07f), P(0.47f, 0.085f), P(0.5f, 0.07f), P(0.505f, 0.04f) };
            var m = LatheClosedSymmetric(top, 40);
            RebaseScaleOnly(m, shield.transform);
            sf.sharedMesh = SaveMesh("Stage6_Shield", m);
            sr.sharedMaterial = metal;
        }
        // Pedestal and book stand: lathe-turned stone
        var ped = Find(rt, "ShieldPedestal");
        var pp = ped != null ? ped.Find("Pillar") : null;
        if (pp != null)
        {
            var m = LatheRing(new[] { P(0f, 0f), P(0.5f, 0f), P(0.5f, 0.12f), P(0.36f, 0.22f), P(0.28f, 0.5f), P(0.26f, 1.0f), P(0.36f, 1.08f), P(0.4f, 1.2f), P(0f, 1.2f) }, 20, false);
            Rebase(m, pp); pp.GetComponent<MeshFilter>().sharedMesh = SaveMesh("Stage6_Pedestal", m);
        }
        var bs = Find(rt, "BookStand");
        if (bs != null)
        {
            var m = LatheRing(new[] { P(0f, 0f), P(0.42f, 0f), P(0.42f, 0.1f), P(0.27f, 0.2f), P(0.2f, 0.5f), P(0.22f, 0.82f), P(0.34f, 0.9f), P(0.46f, 0.96f), P(0.46f, 1.0f), P(0f, 1.0f) }, 20, false);
            // positioned like the old cylinder: centre (6.2, 0.45, 4), scale (0.5, 0.45, 0.5) -> the book at y 1.05 sits on the top at 1.0
            Rebase(m, bs); bs.GetComponent<MeshFilter>().sharedMesh = SaveMesh("Stage6_BookStand", m);
        }
    }

    static void BuildGate(Transform rt, Transform decor, SnakeRoomController controller, Material gateMat, Material stone, Material metal)
    {
        if (controller.gate == null) return;
        var gr = controller.gate.GetComponent<Renderer>();
        if (gr != null) gr.sharedMaterial = gateMat;
        // fixed stone frame in the doorway (x 7.55..8.0; the doorway is z 2.5..5.5, 3 m high)
        Frame(decor, "GateJamb_L", new Vector3(7.75f, 1.6f, 2.3f), new Vector3(0.5f, 3.2f, 0.4f), stone);
        Frame(decor, "GateJamb_R", new Vector3(7.75f, 1.6f, 5.7f), new Vector3(0.5f, 3.2f, 0.4f), stone);
        Frame(decor, "GateLintel", new Vector3(7.7f, 3.18f, 4f), new Vector3(0.6f, 0.36f, 4.0f), stone);
        Frame(decor, "GateKeystone", new Vector3(7.62f, 3.65f, 4f), new Vector3(0.4f, 0.6f, 0.7f), stone);
        // medallion on the gate itself (rises with it)
        var med = new GameObject("GateMedallion").transform;
        med.SetParent(decor, false);
        med.position = controller.gate.position + new Vector3(-0.2f, 0f, 0f);
        med.rotation = Quaternion.Euler(0f, 0f, 90f);                          // the lathe's axis (y) points along x
        AddMesh(med, "Ring_Outer", SaveMesh("Stage6_RingOuter", Tube(Circle(1.05f), 0.07f, 0.07f, 8, true)), metal);
        AddMesh(med, "Ring_Inner", SaveMesh("Stage6_RingInner", Tube(Circle(0.6f), 0.05f, 0.05f, 8, true)), metal);
        AddMesh(med, "Boss", SaveMesh("Stage6_Boss", LatheRing(new[] { P(0f, 0f), P(0.2f, 0f), P(0.17f, 0.07f), P(0.1f, 0.13f), P(0f, 0.15f) }, 16, false)), metal);
        for (int i = 0; i < 8; i++)
        {
            var spoke = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(spoke.GetComponent<Collider>());
            spoke.name = "Spoke_" + i;
            spoke.transform.SetParent(med, false);
            spoke.transform.localRotation = Quaternion.Euler(0f, i * 45f, 0f);
            spoke.transform.localPosition = Vector3.zero;
            spoke.transform.localScale = new Vector3(0.05f, 0.05f, 2.0f);
            spoke.GetComponent<Renderer>().sharedMaterial = metal;
        }
        var follow = med.gameObject.AddComponent<SnakeRoomFollow6>();
        follow.target = controller.gate; follow.offset = med.position - controller.gate.position;
    }

    static void Frame(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.name = name; g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // ===================================================================== floor details

    static void BuildFloorDetails(Transform decor, Material crystalMat, Material boneMat, Material stone)
    {
        var crystal = MeshByName("Crystal_Cluster");
        var bones = MeshByName("BonePile");
        var rubble = MeshByName("StoneBlock");
        if (crystal != null)
        {
            PlaceMesh(decor, "Crystals_1", crystal, crystalMat, new Vector3(-7.0f, 0f, 7.0f), 0.9f, 20f);
            PlaceMesh(decor, "Crystals_2", crystal, crystalMat, new Vector3(7.1f, 0f, 7.3f), 0.7f, 140f);
            MakeLight(decor, "CrystalLight_1", new Vector3(-6.7f, 0.9f, 6.7f), new Color(0.2f, 1f, 0.55f), 0.7f, 5f);
        }
        if (bones != null)
        {
            PlaceMesh(decor, "Bones_1", bones, boneMat, new Vector3(-7.0f, 0f, -7.0f), 0.5f, 30f);
            PlaceMesh(decor, "Bones_2", bones, boneMat, new Vector3(6.9f, 0f, -6.9f), 0.45f, 200f);
            PlaceMesh(decor, "Bones_3", bones, boneMat, new Vector3(-6.8f, 0f, 3.8f), 0.4f, 80f);
        }
        if (rubble != null)
        {
            PlaceMesh(decor, "Rubble_1", rubble, stone, new Vector3(6.6f, 0f, -2.2f), 0.45f, 15f);
            PlaceMesh(decor, "Rubble_2", rubble, stone, new Vector3(-6.7f, 0f, 1.2f), 0.35f, 100f);
        }
    }

    static void PlaceMesh(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, float height, float yaw)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        float s = height / Mathf.Max(0.001f, mesh.bounds.size.y);
        g.transform.localScale = Vector3.one * s;
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        g.transform.localPosition = pos - new Vector3(0f, mesh.bounds.min.y * s, 0f);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static void WriteCredits()
    {
        string path = StatueFolder + "/CREDITS.txt";
        string text = "Slytherin statue (\"The Stone Oracle\"): 3D model generated with Meshy AI (https://www.meshy.ai), licensed under CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/).\n" +
                      "Used in the Basilisk's Lair room. The original FBX and textures are unchanged; the room uses a carved copy of the mesh (Assets/SnakeRoom/Generated/Stage6).\n";
        System.IO.File.WriteAllText(System.IO.Path.GetFullPath(path), text);
    }

    // ===================================================================== geometry helpers

    static Vector2 P(float r, float y) { return new Vector2(r, y); }

    // Surface of revolution round the Y axis. Points go (r, y); a segment going UP faces outwards, going OUT faces down, going IN faces up, going DOWN faces the axis.
    // close = also join the last point to the first (a ring).
    static Mesh LatheRing(Vector2[] pts, int seg, bool close = true)
    {
        var vs = new List<Vector3>(); var uvs = new List<Vector2>(); var ts = new List<int>();
        int n = pts.Length, segCount = close ? n : n - 1;
        float v0 = 0f;
        for (int s = 0; s < segCount; s++)
        {
            Vector2 a = pts[s], b = pts[(s + 1) % n];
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
                int i0 = baseIdx + j * 2;       // a(j), b(j), a(j+1), b(j+1)
                ts.AddRange(new[] { i0, i0 + 1, i0 + 2, i0 + 2, i0 + 1, i0 + 3 });
            }
        }
        var m = new Mesh();
        m.SetVertices(vs); m.SetUVs(0, uvs); m.SetTriangles(ts, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // A closed disc-like solid that is the same on both faces: "top" lists the upper surface from the axis outwards, ending at the edge.
    static Mesh LatheClosedSymmetric(Vector2[] top, int seg)
    {
        var path = new List<Vector2>();
        for (int i = 0; i < top.Length; i++) path.Add(new Vector2(top[i].x, -top[i].y));          // bottom, from the axis outwards
        for (int i = top.Length - 1; i >= 0; i--) path.Add(top[i]);                              // up the edge and back to the axis on top
        return LatheRing(path.ToArray(), seg, false);
    }

    static Mesh Disc(float radius, float thick, int seg)
    {
        return LatheRing(new[] { P(0f, -thick), P(radius, -thick), P(radius, 0f), P(radius * 0.7f, thick), P(0f, thick * 1.2f) }, seg, false);
    }

    static List<Vector3> Circle(float r)
    {
        var pts = new List<Vector3>();
        for (int i = 0; i <= 48; i++) { float a = i / 48f * 6.2832f; pts.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); }
        return pts;
    }

    // A tube along a path (radius r0 at the start, r1 at the end).
    static Mesh Tube(List<Vector3> path, float r0, float r1, int sides, bool closed = false)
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
                ts.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });      // faces outwards
            }
        var m = new Mesh();
        m.indexFormat = vs.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        m.SetVertices(vs); m.SetUVs(0, uvs); m.SetTriangles(ts, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // Vertices authored in the parent's metres -> the child's own local space (so its scale / position stay as they were).
    // (authored round the object's own vertical axis, standing on the floor: only the height offset and the scale are undone)
    static void Rebase(Mesh m, Transform t)
    {
        var s = t.localScale; float y0 = t.localPosition.y;
        var v = m.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = new Vector3(v[i].x / s.x, (v[i].y - y0) / s.y, v[i].z / s.z);
        m.vertices = v;
        m.RecalculateNormals(); m.RecalculateBounds();
    }

    // Authored in the object's own axes and metres: only the (non-uniform) scale is undone. Used for the shield, whose disc axis is its own Y.
    static void RebaseScaleOnly(Mesh m, Transform t)
    {
        var s = t.localScale;
        var v = m.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = new Vector3(v[i].x / s.x, v[i].y / s.y, v[i].z / s.z);
        m.vertices = v;
        m.RecalculateNormals(); m.RecalculateBounds();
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

    static T Asset<T>(string path) where T : Object { return AssetDatabase.LoadAssetAtPath<T>(path); }

    static Texture2D Tex(string name)
    {
        foreach (var g in AssetDatabase.FindAssets(name + " t:Texture2D"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (System.IO.Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        return null;
    }

    static Mesh MeshByName(string name)
    {
        foreach (var g in AssetDatabase.FindAssets(name + " t:Mesh"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (System.IO.Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Mesh>(p);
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

    // Soft particles: additive (fire) or alpha-blended (steam), URP "Particles/Unlit".
    static Material ParticleMat(string name, Texture2D tex, bool additive)
    {
        var m = LoadOrCreate(name, "Universal Render Pipeline/Particles/Unlit");
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", 5f);
        m.SetFloat("_DstBlend", additive ? 1f : 10f);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        m.SetColor("_BaseColor", Color.white);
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
