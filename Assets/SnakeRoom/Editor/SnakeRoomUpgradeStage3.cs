using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds the menu  SnakeRoom > Upgrade Room (Stage 3 - Reflections).  Updates the room that already exists (the scene's
/// "SnakeRoom" and the prefab Assets/SnakeRoom/SnakeRoom.prefab) in place, without rebuilding anything:
///   - adds the SnakeReflections component to the Basilisk object and fills in its links and shaders,
///   - creates one empty object "PuddlePoint" (where the puddle forms; move it if you like).
/// It never deletes anything and never overwrites a link that is already filled in, so running it again is safe.
/// Build Room calls the same code, so a rebuilt room is identical.
/// </summary>
public static class SnakeRoomUpgradeStage3
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";
    const string MaskPath = "Assets/SnakeRoom/Shaders/SnakeRoom_StencilMask.shader";
    const string MirrorPath = "Assets/SnakeRoom/Shaders/SnakeRoom_MirrorSnake.shader";
    const string PuddlePath = "Assets/SnakeRoom/Shaders/SnakeRoom_PuddleWater.shader";

    [MenuItem("SnakeRoom/Upgrade Room (Stage 3 - Reflections)")]
    public static void Upgrade()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name.ToLower() != "snakeroom")
        {
            EditorUtility.DisplayDialog("SnakeRoom",
                "The open scene is \"" + scene.name + "\".\nThe upgrade only works in the scene named \"SnakeRoom\", so nothing was changed.", "OK");
            return;
        }
        if (LoadShader(MaskPath) == null || LoadShader(MirrorPath) == null || LoadShader(PuddlePath) == null)
        {
            EditorUtility.DisplayDialog("SnakeRoom",
                "The three new shader files were not found in Assets/SnakeRoom/Shaders.\nCopy the whole SnakeRoom folder from the ZIP into Assets, wait for Unity to finish, and try again.", "OK");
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

        // 2. The room in the open scene (usually it already got the changes from the prefab).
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
            var reflections = room.GetComponentInChildren<SnakeReflections>(true);
            report.AppendLine(reflections != null
                ? "Check: SnakeReflections is on the Basilisk object (Mode = " + reflections.mode + ")."
                : "Check: SnakeReflections was NOT found on the Basilisk object.");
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

    static Shader LoadShader(string path) => AssetDatabase.LoadAssetAtPath<Shader>(path);

    /// <summary>Adds / completes the reflections on a room. Returns how many things were changed. report may be null.</summary>
    public static int Setup(GameObject root, StringBuilder report, string where, bool inScene)
    {
        var basilisk = root.GetComponentInChildren<Basilisk>(true);
        if (basilisk == null)
        {
            if (report != null) report.AppendLine(where + ": no Basilisk found (skipped).");
            return 0;
        }
        Shader mask = LoadShader(MaskPath), mirror = LoadShader(MirrorPath), puddle = LoadShader(PuddlePath);
        if (mask == null || mirror == null || puddle == null)
        {
            Debug.LogWarning("[SnakeRoom] The reflection shaders are missing (Assets/SnakeRoom/Shaders), so reflections were not added.");
            if (report != null) report.AppendLine(where + ": reflection shaders missing (skipped).");
            return 0;
        }

        int changes = 0;
        var reflections = root.GetComponentInChildren<SnakeReflections>(true);
        if (reflections == null)
        {
            reflections = inScene ? Undo.AddComponent<SnakeReflections>(basilisk.gameObject) : basilisk.gameObject.AddComponent<SnakeReflections>();
            changes++;
            if (report != null) report.AppendLine(where + ": added SnakeReflections to " + basilisk.name + ".");
        }
        else if (inScene)
        {
            Undo.RecordObject(reflections, "SnakeRoom reflections");
        }

        var controller = root.GetComponent<SnakeRoomController>();
        changes += Fill(ref reflections.basilisk, basilisk);
        changes += Fill(ref reflections.shield, basilisk.shield);
        changes += Fill(ref reflections.room, controller != null ? controller : basilisk.room);
        changes += Fill(ref reflections.flames, controller != null ? controller.flames : null);
        changes += Fill(ref reflections.maskShader, mask);
        changes += Fill(ref reflections.mirrorShader, mirror);
        changes += Fill(ref reflections.puddleShader, puddle);

        if (reflections.puddlePoint == null)
        {
            Transform point = root.transform.Find("PuddlePoint");
            if (point == null)
            {
                var go = new GameObject("PuddlePoint");
                if (inScene)
                    Undo.RegisterCreatedObjectUndo(go, "SnakeRoom reflections");
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, -1.5f);
                point = go.transform;
                changes++;
                if (report != null) report.AppendLine(where + ": created PuddlePoint (the middle of the floor, in front of the pedestal).");
            }
            reflections.puddlePoint = point;
            changes++;
        }

        if (changes > 0)
        {
            EditorUtility.SetDirty(reflections);
            if (inScene && PrefabUtility.IsPartOfPrefabInstance(reflections))
                PrefabUtility.RecordPrefabInstancePropertyModifications(reflections);
        }
        else if (report != null)
        {
            report.AppendLine(where + ": reflections are already set up.");
        }
        return changes;
    }

    // Fills a link only if it is empty (never overwrites). Returns 1 if it changed something.
    static int Fill<T>(ref T field, T value) where T : Object
    {
        if (field != null || value == null)
            return 0;
        field = value;
        return 1;
    }
}
