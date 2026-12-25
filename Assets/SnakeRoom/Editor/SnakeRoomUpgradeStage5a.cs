using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Adds the menu  SnakeRoom > Upgrade Room (Stage 5a - Basilisk Visuals).  Updates the room that already exists (the scene's
/// "SnakeRoom" and the prefab Assets/SnakeRoom/SnakeRoom.prefab) in place. It is safe to run again: it only adds what is missing.
///   - Makes the assets (in Assets/SnakeRoom/Generated and Materials): the scales picture and its normal map (painted by code, no download),
///     the skull, the lower jaw and the forked tongue (meshes), and the material "SnakeScales" (shader SnakeRoom/SnakeSkin).
///   - Adds the smooth body skin (under the Basilisk) and the smooth tail skin (under the room), the skull, the jaw (on its hinge),
///     the tongue and the slit pupils (on the head and the eyes), and the jaw / tongue animator.
///   - Links them into Basilisk (Body Skin, Legacy Renderers, Procedural Renderers, Head Animator, Body Renderers) and TailPass (Skin).
///   - Hides the old head sphere and chain of spheres (they stay in the scene, keep moving, and come back if Basilisk > Use Procedural Body is switched off).
/// It never deletes anything and never moves anything that already exists. Build Room (rebuild) calls the same code.
/// </summary>
public static class SnakeRoomUpgradeStage5a
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";
    const string GeneratedDir = "Assets/SnakeRoom/Generated";
    const string AlbedoPath = GeneratedDir + "/SnakeScales_Albedo.png";
    const string NormalPath = GeneratedDir + "/SnakeScales_Normal.png";
    const string SkullPath = GeneratedDir + "/BasiliskSkull.asset";
    const string JawPath = GeneratedDir + "/BasiliskJaw.asset";
    const string TonguePath = GeneratedDir + "/BasiliskTongue.asset";
    const string ScalesMaterialPath = "Assets/SnakeRoom/Materials/SnakeScales.mat";
    const string BlackPath = "Assets/SnakeRoom/Materials/Black.mat";
    const int TextureSize = 1024;
    const int TextureSeed = 7;
    static readonly Vector3 TonguePosition = new Vector3(0f, -0.17f, 0.05f);     // in head space

    class Prepared
    {
        public Material scales, black;
        public Mesh skull, jaw, tongue;
    }

    [MenuItem("SnakeRoom/Upgrade Room (Stage 5a - Basilisk Visuals)")]
    public static void Upgrade()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name.ToLower() != "snakeroom")
        {
            EditorUtility.DisplayDialog("SnakeRoom",
                "The open scene is \"" + scene.name + "\".\nThe upgrade only works in the scene named \"SnakeRoom\", so nothing was changed.", "OK");
            return;
        }

        var report = new StringBuilder();
        int changes = 0;

        // 1. The prefab file.
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                int n = Setup(contents, report, "Prefab", false);
                if (n > 0)
                    PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                changes += n;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
        else
        {
            report.AppendLine("Prefab: " + PrefabPath + " was not found (skipped).");
        }

        // 2. The room in the open scene.
        GameObject room = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "SnakeRoom")
                room = go;
        if (room != null)
        {
            int n = Setup(room, report, "Scene", true);
            if (n > 0)
                EditorSceneManager.MarkSceneDirty(scene);
            changes += n;
            var basilisk = room.GetComponentInChildren<Basilisk>(true);
            if (basilisk != null)
                report.AppendLine("Check: Basilisk > Use Procedural Body = " + basilisk.useProceduralBody + ", body skin " + (basilisk.bodySkin != null ? "linked" : "MISSING")
                    + ", head animator " + (basilisk.headAnimator != null ? "linked" : "MISSING") + ".");
        }
        else
        {
            report.AppendLine("Scene: no object named \"SnakeRoom\" was found. Run SnakeRoom > Build Room first.");
        }

        AssetDatabase.SaveAssets();
        string title = changes > 0 ? "Upgrade done: " + changes + " change(s). Save the scene (Ctrl+S)." : "Nothing to change: the room is already up to date.";
        Debug.Log("[SnakeRoom] " + title + "\n" + report);
        EditorUtility.DisplayDialog("SnakeRoom", title + "\n\n" + report, "OK");
    }

    /// <summary>Brings a room up to stage 5a. Returns how many things were changed. report may be null. Also used by Build Room.</summary>
    public static int Setup(GameObject root, StringBuilder report, string where, bool inScene)
    {
        var basilisk = root.GetComponentInChildren<Basilisk>(true);
        if (basilisk == null || basilisk.head == null || basilisk.eyeLeft == null || basilisk.eyeRight == null)
        {
            if (report != null) report.AppendLine(where + ": no complete Basilisk found (skipped).");
            return 0;
        }

        int changes = 0;
        Prepared p = Prepare(report, where, ref changes);
        if (p == null)
            return changes;

        Transform head = basilisk.head;
        var tail = root.GetComponentInChildren<TailPass>(true);

        // ---- the smooth skins
        SnakeSkin bodySkin = EnsureSkin(basilisk.transform, "SnakeSkin_Body", SnakeSkin.Kind.Body, p.scales, inScene, ref changes);
        changes += SetRef(bodySkin, "basilisk", basilisk, inScene);
        SnakeSkin tailSkin = null;
        if (tail != null)
        {
            tailSkin = EnsureSkin(root.transform, "SnakeSkin_Tail", SnakeSkin.Kind.Tail, p.scales, inScene, ref changes);
            changes += SetRef(tailSkin, "tail", tail, inScene);
            changes += SetRef(tail, "skin", tailSkin, inScene);
        }

        // ---- the head
        Renderer skull = EnsureMeshPart(head, "Skull", p.skull, p.scales, Vector3.zero, inScene, ref changes);
        bool jawPivotNew;
        Transform jawPivot = EnsureEmpty(head, "JawPivot", new Vector3(0f, SnakeHeadGeometry.HingeY, SnakeHeadGeometry.HingeZ), inScene, out jawPivotNew);
        if (jawPivotNew) changes++;
        Renderer jaw = EnsureMeshPart(jawPivot, "Jaw", p.jaw, p.scales, Vector3.zero, inScene, ref changes);
        bool tongueNew;
        Renderer tongue = EnsureMeshPart(head, "Tongue", p.tongue, p.scales, TonguePosition, inScene, ref changes, out tongueNew);
        if (tongueNew)
            tongue.gameObject.SetActive(false);                // out of sight until it flicks
        Renderer pupilLeft = EnsurePupil(basilisk.eyeLeft, p.black, inScene, ref changes);
        Renderer pupilRight = EnsurePupil(basilisk.eyeRight, p.black, inScene, ref changes);

        var animator = head.GetComponent<SnakeHeadAnimator>();
        if (animator == null)
        {
            animator = inScene ? Undo.AddComponent<SnakeHeadAnimator>(head.gameObject) : head.gameObject.AddComponent<SnakeHeadAnimator>();
            changes++;
        }
        changes += SetRef(animator, "basilisk", basilisk, inScene);
        changes += SetRef(animator, "jaw", jawPivot, inScene);
        changes += SetRef(animator, "tongue", tongue.transform, inScene);

        // ---- link everything into the Basilisk
        // (the order matters for the reflections, which draw the parts in this order, the last one on top: body and tail first, the head last)
        var newRenderers = new System.Collections.Generic.List<Renderer> { bodySkin.GetComponent<Renderer>() };
        if (tailSkin != null)
            newRenderers.Add(tailSkin.GetComponent<Renderer>());
        newRenderers.Add(skull);
        newRenderers.Add(jaw);
        newRenderers.Add(tongue);
        var procedural = new System.Collections.Generic.List<Renderer> { skull, jaw, tongue, pupilLeft, pupilRight, bodySkin.GetComponent<Renderer>() };

        var so = new SerializedObject(basilisk);
        bool linked = false;

        // the old renderers (the head sphere and the chain of spheres) = what Body Renderers holds now, minus anything new
        var legacy = so.FindProperty("legacyRenderers");
        var body = so.FindProperty("bodyRenderers");
        if (legacy.arraySize == 0)
        {
            for (int i = 0; i < body.arraySize; i++)
            {
                var r = body.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                if (r != null && !newRenderers.Contains(r) && !procedural.Contains(r))
                {
                    int index = legacy.arraySize;
                    legacy.arraySize = index + 1;
                    legacy.GetArrayElementAtIndex(index).objectReferenceValue = r;
                    linked = true;
                }
            }
        }
        foreach (var r in newRenderers)
            linked |= AppendIfMissing(body, r);
        var proceduralProperty = so.FindProperty("proceduralRenderers");
        foreach (var r in procedural)
            linked |= AppendIfMissing(proceduralProperty, r);
        linked |= SetObject(so.FindProperty("bodySkin"), bodySkin);
        linked |= SetObject(so.FindProperty("headAnimator"), animator);
        if (linked)
        {
            so.ApplyModifiedProperties();
            Touch(basilisk, inScene);
            changes++;
        }

        // ---- on screen only the new body (the old spheres stay, hidden)
        var legacyNow = new SerializedObject(basilisk).FindProperty("legacyRenderers");
        for (int i = 0; i < legacyNow.arraySize; i++)
        {
            var r = legacyNow.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
            if (r != null && r.enabled && basilisk.useProceduralBody)
            {
                if (inScene) Undo.RecordObject(r, "SnakeRoom 5a");
                r.enabled = false;
                Touch(r, inScene);
                changes++;
            }
        }

        if (report != null)
            report.AppendLine(where + ": body skin, tail skin, skull, jaw, tongue and pupils are in place (" + changes + " change(s) in all).");
        return changes;
    }

    // ---------------------------------------------------------------- the assets

    static Prepared Prepare(StringBuilder report, string where, ref int changes)
    {
        var shader = Shader.Find("SnakeRoom/SnakeSkin");
        if (shader == null)
        {
            if (report != null)
                report.AppendLine(where + ": the shader \"SnakeRoom/SnakeSkin\" was not found. Wait for Unity to finish importing (or fix the shader's error in the Console) and run the menu again.");
            return null;
        }
        EnsureFolder(GeneratedDir);
        var p = new Prepared();
        Texture2D albedo, normal;
        EnsureTextures(out albedo, out normal, ref changes);
        p.skull = EnsureMesh(SkullPath, "BasiliskSkull", SnakeHeadGeometry.BuildSkull, ref changes);
        p.jaw = EnsureMesh(JawPath, "BasiliskJaw", SnakeHeadGeometry.BuildJaw, ref changes);
        p.tongue = EnsureMesh(TonguePath, "BasiliskTongue", SnakeHeadGeometry.BuildTongue, ref changes);
        p.scales = EnsureScalesMaterial(shader, albedo, normal, ref changes);
        p.black = AssetDatabase.LoadAssetAtPath<Material>(BlackPath);
        if (p.black == null && report != null)
            report.AppendLine(where + ": " + BlackPath + " was not found: the pupils get the default material.");
        return p;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    static void EnsureTextures(out Texture2D albedo, out Texture2D normal, ref int changes)
    {
        albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
        normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
        if (albedo != null && normal != null)
            return;
        try
        {
            EditorUtility.DisplayProgressBar("SnakeRoom", "Painting the scales (a few seconds)...", 0.2f);
            byte[] albedoBytes, normalBytes;
            SnakeSkinTextures.Generate(TextureSize, TextureSeed, out albedoBytes, out normalBytes);
            EditorUtility.DisplayProgressBar("SnakeRoom", "Saving the pictures...", 0.8f);
            if (albedo == null)
            {
                WritePng(AlbedoPath, albedoBytes);
                ConfigureTexture(AlbedoPath, false);
                changes++;
            }
            if (normal == null)
            {
                WritePng(NormalPath, normalBytes);
                ConfigureTexture(NormalPath, true);
                changes++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
        normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
    }

    static void WritePng(string assetPath, byte[] rgba)
    {
        var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false, true);
        tex.LoadRawTextureData(rgba);
        tex.Apply();
        File.WriteAllBytes(assetPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
    }

    // Quest 2: 1024 x 1024, ASTC 6x6, mipmaps, a little anisotropic filtering.
    static void ConfigureTexture(string assetPath, bool normalMap)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
            return;
        importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!normalMap)
        {
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;     // the alpha is the shine
            importer.alphaIsTransparency = false;
        }
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.anisoLevel = 4;
        importer.maxTextureSize = 1024;
        importer.textureCompression = TextureImporterCompression.Compressed;
        var android = importer.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = 1024;
        android.format = TextureImporterFormat.ASTC_6x6;
        android.textureCompression = TextureImporterCompression.Compressed;
        importer.SetPlatformTextureSettings(android);
        importer.SaveAndReimport();
    }

    static Mesh EnsureMesh(string path, string meshName, System.Func<SnakeMeshData> build, ref int changes)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
            return existing;
        SnakeMeshData d = build();
        var mesh = new Mesh { name = meshName };
        if (d.positions.Count > 65000)
            mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(d.positions);
        mesh.SetNormals(d.normals);
        mesh.SetTangents(d.tangents);
        mesh.SetUVs(0, d.uv);
        mesh.SetUVs(1, d.uv2);
        mesh.SetTriangles(d.triangles, 0);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        changes++;
        return mesh;
    }

    static Material EnsureScalesMaterial(Shader shader, Texture2D albedo, Texture2D normal, ref int changes)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ScalesMaterialPath);
        if (mat == null)
        {
            mat = new Material(shader) { name = "SnakeScales" };
            mat.SetColor("_Tint", Color.white);
            mat.SetColor("_BaseColor", new Color(0.12f, 0.28f, 0.12f, 1f));       // the colour the puddle / shield reflections use (as the old snake material)
            mat.SetColor("_SelfLight", new Color(0.08f, 0.11f, 0.08f, 1f));
            mat.SetColor("_BoneColor", new Color(0.72f, 0.68f, 0.52f, 1f));
            mat.SetColor("_FleshColor", new Color(0.42f, 0.10f, 0.12f, 1f));
            mat.SetColor("_StoneColor", new Color(0.5f, 0.5f, 0.52f, 1f));
            mat.SetFloat("_BumpScale", 1f);
            mat.SetFloat("_Gloss", 0.6f);                                          // a moderate shine, only where the wand's light falls
            mat.SetFloat("_GlossPower", 28f);
            AssetDatabase.CreateAsset(mat, ScalesMaterialPath);
            changes++;
        }
        if (mat.shader != shader)
        {
            mat.shader = shader;
            changes++;
        }
        if (mat.GetTexture("_BaseMap") == null && albedo != null)
        {
            mat.SetTexture("_BaseMap", albedo);
            changes++;
        }
        if (mat.GetTexture("_BumpMap") == null && normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            changes++;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- the objects

    static SnakeSkin EnsureSkin(Transform parent, string objectName, SnakeSkin.Kind kind, Material material, bool inScene, ref int changes)
    {
        Transform t = parent.Find(objectName);
        SnakeSkin skin;
        if (t == null)
        {
            var go = new GameObject(objectName);
            if (inScene)
                Undo.RegisterCreatedObjectUndo(go, "SnakeRoom 5a");
            go.transform.SetParent(parent, false);
            skin = go.AddComponent<SnakeSkin>();               // (also adds the MeshFilter and MeshRenderer)
            skin.kind = kind;
            changes++;
            t = go.transform;
        }
        else
        {
            skin = t.GetComponent<SnakeSkin>();
            if (skin == null)
            {
                skin = t.gameObject.AddComponent<SnakeSkin>();
                skin.kind = kind;
                changes++;
            }
        }
        var renderer = t.GetComponent<MeshRenderer>();
        if (renderer.sharedMaterial != material)
        {
            renderer.sharedMaterial = material;
            changes++;
        }
        ConfigureRenderer(renderer, inScene);
        return skin;
    }

    static Transform EnsureEmpty(Transform parent, string objectName, Vector3 localPosition, bool inScene, out bool created)
    {
        Transform t = parent.Find(objectName);
        created = false;
        if (t != null)
            return t;
        var go = new GameObject(objectName);
        if (inScene)
            Undo.RegisterCreatedObjectUndo(go, "SnakeRoom 5a");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        created = true;
        return go.transform;
    }

    static Renderer EnsureMeshPart(Transform parent, string objectName, Mesh mesh, Material material, Vector3 localPosition, bool inScene, ref int changes)
    {
        bool created;
        return EnsureMeshPart(parent, objectName, mesh, material, localPosition, inScene, ref changes, out created);
    }

    static Renderer EnsureMeshPart(Transform parent, string objectName, Mesh mesh, Material material, Vector3 localPosition, bool inScene, ref int changes, out bool created)
    {
        Transform t = parent.Find(objectName);
        created = false;
        if (t == null)
        {
            var go = new GameObject(objectName);
            if (inScene)
                Undo.RegisterCreatedObjectUndo(go, "SnakeRoom 5a");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;
            t = go.transform;
            created = true;
            changes++;
        }
        var filter = t.GetComponent<MeshFilter>();
        if (filter == null)
            filter = t.gameObject.AddComponent<MeshFilter>();
        var renderer = t.GetComponent<MeshRenderer>();
        if (renderer == null)
            renderer = t.gameObject.AddComponent<MeshRenderer>();
        if (filter.sharedMesh != mesh)
        {
            filter.sharedMesh = mesh;
            Touch(filter, inScene);
            if (!created) changes++;
        }
        if (renderer.sharedMaterial != material)
        {
            renderer.sharedMaterial = material;
            if (!created) changes++;
        }
        ConfigureRenderer(renderer, inScene);
        return renderer;
    }

    // A thin, dark slit on the front of the eye: a flat ellipsoid through the middle of the eye, a hair bigger than the eye in
    // depth and a bit smaller in height, so it shows as a pointed vertical slit (the eye's own sphere is not changed).
    static Renderer EnsurePupil(Transform eye, Material black, bool inScene, ref int changes)
    {
        Transform t = eye.Find("Pupil");
        if (t == null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Pupil";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (inScene)
                Undo.RegisterCreatedObjectUndo(go, "SnakeRoom 5a");
            go.transform.SetParent(eye, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(0.12f, 0.92f, 1.06f);
            t = go.transform;
            changes++;
        }
        var renderer = t.GetComponent<MeshRenderer>();
        if (black != null && renderer.sharedMaterial != black)
        {
            renderer.sharedMaterial = black;
            changes++;
        }
        ConfigureRenderer(renderer, inScene);
        return renderer;
    }

    // (only written when something differs, so running the menu again changes nothing)
    static void ConfigureRenderer(Renderer r, bool inScene)
    {
        if (r.shadowCastingMode == ShadowCastingMode.Off && !r.receiveShadows && r.lightProbeUsage == LightProbeUsage.Off && r.reflectionProbeUsage == ReflectionProbeUsage.Off)
            return;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        Touch(r, inScene);
    }

    // ---------------------------------------------------------------- serialized links

    static int SetRef(Object target, string property, Object value, bool inScene)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(property);
        if (p == null || p.objectReferenceValue == value)
            return 0;
        p.objectReferenceValue = value;
        so.ApplyModifiedProperties();
        Touch(target, inScene);
        return 1;
    }

    static bool SetObject(SerializedProperty property, Object value)
    {
        if (property == null || property.objectReferenceValue == value)
            return false;
        property.objectReferenceValue = value;
        return true;
    }

    static bool AppendIfMissing(SerializedProperty list, Object value)
    {
        if (value == null)
            return false;
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == value)
                return false;
        int index = list.arraySize;
        list.arraySize = index + 1;
        list.GetArrayElementAtIndex(index).objectReferenceValue = value;
        return true;
    }

    static void Touch(Object o, bool inScene)
    {
        EditorUtility.SetDirty(o);
        if (inScene && PrefabUtility.IsPartOfPrefabInstance(o))
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }
}
