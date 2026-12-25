using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds the menu  SnakeRoom > Upgrade Room (Stage 4b - Threatening Snake).  Updates the room that already exists (the scene's
/// "SnakeRoom" and the prefab Assets/SnakeRoom/SnakeRoom.prefab) in place, without rebuilding anything:
///   - applies the stage 4b settings to the Basilisk and to the reflections (a bit harder, the snake's own petrification faster),
///   - adds two more holes for the head (so it does not seem tied to three places): "Hole_FrontLeft" on the wall behind the
///     start and "Hole_RightFront" on the right wall, each with its Hide / Show points, and adds them to the Basilisk's lists,
///   - links the reflections to the tail.
/// It never deletes anything and never overwrites a link that is filled in, so running it again is safe.
/// Build Room (rebuild) already makes the same holes.
/// </summary>
public static class SnakeRoomUpgradeStage4b
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";
    const string BlackMaterialPath = "Assets/SnakeRoom/Materials/Black.mat";

    [MenuItem("SnakeRoom/Upgrade Room (Stage 4b - Threatening Snake)")]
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
                report.AppendLine("Check: the Basilisk now has " + basilisk.hidePoints.Length + " holes.");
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

    /// <summary>Brings a room up to stage 4b. Returns how many things were changed. report may be null.</summary>
    static int Setup(GameObject root, StringBuilder report, string where, bool inScene)
    {
        var basilisk = root.GetComponentInChildren<Basilisk>(true);
        if (basilisk == null)
        {
            if (report != null) report.AppendLine(where + ": no Basilisk found (skipped).");
            return 0;
        }
        int changes = 0;

        // settings
        if (basilisk.settingsVersion < 2)
        {
            if (inScene) Undo.RecordObject(basilisk, "SnakeRoom 4b");
            basilisk.ApplyStage4bDefaults();
            Touch(basilisk, inScene);
            changes++;
            if (report != null) report.AppendLine(where + ": Basilisk settings updated (kill time 2 s, snake petrifies in 1 s).");
        }
        var reflections = root.GetComponentInChildren<SnakeReflections>(true);
        if (reflections != null)
        {
            if (reflections.settingsVersion < 2)
            {
                if (inScene) Undo.RecordObject(reflections, "SnakeRoom 4b");
                reflections.ApplyStage4bDefaults();
                Touch(reflections, inScene);
                changes++;
                if (report != null) report.AppendLine(where + ": reflections updated (bigger puddle from the start).");
            }
            var controller = root.GetComponent<SnakeRoomController>();
            if (reflections.tailPass == null && controller != null && controller.tailPass != null)
            {
                if (inScene) Undo.RecordObject(reflections, "SnakeRoom 4b");
                reflections.tailPass = controller.tailPass;
                Touch(reflections, inScene);
                changes++;
                if (report != null) report.AppendLine(where + ": reflections linked to the tail.");
            }
        }
        else if (report != null)
        {
            report.AppendLine(where + ": no SnakeReflections found (run SnakeRoom > Upgrade Room (Stage 3 - Reflections) first if you want the puddle).");
        }

        // two more holes
        changes += AddHole(root, basilisk, inScene, report, where,
            "Hole_FrontLeft", new Vector3(-5.5f, 2.6f, -7.9f), new Vector3(2.2f, 2.2f, 0.1f),
            new Vector3(-5.5f, 2.6f, -10.5f), new Vector3(-5.5f, 2.6f, -5.9f));
        changes += AddHole(root, basilisk, inScene, report, where,
            "Hole_RightFront", new Vector3(7.9f, 2.6f, 0.9f), new Vector3(0.1f, 2.2f, 2.2f),
            new Vector3(10.5f, 2.6f, 0.9f), new Vector3(6.3f, 2.6f, 0.9f));
        return changes;
    }

    static void Touch(Object o, bool inScene)
    {
        EditorUtility.SetDirty(o);
        if (inScene && PrefabUtility.IsPartOfPrefabInstance(o))
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }

    // Adds one hole: the dark patch on the wall, its Hide / Show points, and the entries in the Basilisk's two lists.
    static int AddHole(GameObject root, Basilisk basilisk, bool inScene, StringBuilder report, string where,
                       string holeName, Vector3 holePosition, Vector3 holeScale, Vector3 hidePosition, Vector3 showPosition)
    {
        if (root.transform.Find(holeName) != null)
        {
            if (report != null) report.AppendLine(where + ": " + holeName + " is already there (left as it is).");
            return 0;
        }

        var black = AssetDatabase.LoadAssetAtPath<Material>(BlackMaterialPath);
        var hole = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hole.name = holeName;
        Object.DestroyImmediate(hole.GetComponent<Collider>());
        if (inScene)
            Undo.RegisterCreatedObjectUndo(hole, "SnakeRoom 4b");
        hole.transform.SetParent(root.transform, false);
        hole.transform.localPosition = holePosition;
        hole.transform.localScale = holeScale;
        if (black != null)
            hole.GetComponent<Renderer>().sharedMaterial = black;

        Transform points = basilisk.hidePoints != null && basilisk.hidePoints.Length > 0 && basilisk.hidePoints[0] != null
            ? basilisk.hidePoints[0].parent : root.transform;
        int number = basilisk.hidePoints.Length + 1;
        var hide = new GameObject("Hide_" + number).transform;
        var show = new GameObject("Show_" + number).transform;
        if (inScene)
        {
            Undo.RegisterCreatedObjectUndo(hide.gameObject, "SnakeRoom 4b");
            Undo.RegisterCreatedObjectUndo(show.gameObject, "SnakeRoom 4b");
        }
        hide.SetParent(points, false);
        show.SetParent(points, false);
        hide.position = root.transform.TransformPoint(hidePosition);      // the positions above are in the room's own coordinates
        show.position = root.transform.TransformPoint(showPosition);

        var so = new SerializedObject(basilisk);
        AppendReference(so.FindProperty("hidePoints"), hide);
        AppendReference(so.FindProperty("showPoints"), show);
        so.ApplyModifiedProperties();
        Touch(basilisk, inScene);
        if (report != null) report.AppendLine(where + ": added " + holeName + " (hole " + number + ").");
        return 1;
    }

    static void AppendReference(SerializedProperty list, Object value)
    {
        int index = list.arraySize;
        list.arraySize = index + 1;
        list.GetArrayElementAtIndex(index).objectReferenceValue = value;
    }
}
