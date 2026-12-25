using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds the menu  SnakeRoom > Upgrade Room (Stage 4c - Final Mechanics).  Updates the room that already exists (the scene's
/// "SnakeRoom" and the prefab Assets/SnakeRoom/SnakeRoom.prefab) in place, without rebuilding anything:
///   - Basilisk: dimmer real beams and eyes (the puddle shows them fully), the gaze danger and the other 4c settings,
///   - SnakeReflections: a somewhat bigger puddle (shows the head from more places in the room),
///   - TailPass: the dangerous tail, a slower tail and the new route (only if the route is still exactly the one from stage 4b;
///     a route you moved by hand is left alone and reported),
///   - SnakeRoomController: makes sure the new settings are saved with the room.
/// It never deletes anything and never changes anything that was already changed (settings versions), so running it again is safe.
/// All values stay editable in the Inspector afterwards.
/// </summary>
public static class SnakeRoomUpgradeStage4c
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";

    [MenuItem("SnakeRoom/Upgrade Room (Stage 4c - Final Mechanics)")]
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

    /// <summary>Brings a room up to stage 4c. Returns how many things were changed. report may be null.</summary>
    static int Setup(GameObject root, StringBuilder report, string where, bool inScene)
    {
        int changes = 0;

        var basilisk = root.GetComponentInChildren<Basilisk>(true);
        if (basilisk == null)
        {
            if (report != null) report.AppendLine(where + ": no Basilisk found (skipped).");
            return 0;
        }
        if (basilisk.settingsVersion4c < 3)
        {
            Record(basilisk, inScene);
            basilisk.ApplyStage4cDefaults();
            Touch(basilisk, inScene);
            changes++;
            if (report != null) report.AppendLine(where + ": Basilisk updated (dimmer real beams and eyes, gaze danger, fair warning before the beams light up).");
        }

        var reflections = root.GetComponentInChildren<SnakeReflections>(true);
        if (reflections != null)
        {
            if (reflections.settingsVersion < 3)
            {
                Record(reflections, inScene);
                reflections.ApplyStage4cDefaults();
                Touch(reflections, inScene);
                changes++;
                if (report != null) report.AppendLine(where + ": reflections updated (a somewhat bigger puddle).");
            }
        }
        else if (report != null)
        {
            report.AppendLine(where + ": no SnakeReflections found (run SnakeRoom > Upgrade Room (Stage 3 - Reflections) first).");
        }

        var tail = root.GetComponentInChildren<TailPass>(true);
        if (tail != null)
        {
            if (tail.settingsVersion < 3)
            {
                Record(tail, inScene);
                bool routeChanged = tail.ApplyStage4cDefaults();
                Touch(tail, inScene);
                changes++;
                if (report != null)
                    report.AppendLine(where + ": tail updated (it can petrify after " + tail.contactSeconds + " s of contact; slower; "
                        + (routeChanged ? "new route clear of the pillar and the book stand)." : "your own route was kept: check it against the pillar at (4, 3) and the book stand at (6.2, 4))."));
            }
        }
        else if (report != null)
        {
            report.AppendLine(where + ": no TailPass found (skipped).");
        }

        var controller = root.GetComponent<SnakeRoomController>();
        if (controller != null && changes > 0)
        {
            Touch(controller, inScene);          // saves the new settings (hint text, grace times) with the room
            if (report != null) report.AppendLine(where + ": room controller settings saved.");
        }
        return changes;
    }

    static void Record(Object o, bool inScene)
    {
        if (inScene)
            Undo.RecordObject(o, "SnakeRoom 4c");
    }

    static void Touch(Object o, bool inScene)
    {
        EditorUtility.SetDirty(o);
        if (inScene && PrefabUtility.IsPartOfPrefabInstance(o))
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }
}
