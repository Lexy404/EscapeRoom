using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds the menu  SnakeRoom > Upgrade Room (Stage 1).  Updates the room that already exists (the scene's "SnakeRoom"
/// and the prefab Assets/SnakeRoom/SnakeRoom.prefab) to the stage 1 settings, without rebuilding anything.
///   - It only changes a value that still has the old (version 2) default. A value someone changed by hand is kept.
///   - It creates nothing and deletes nothing, so running it again is safe: the second time it changes nothing.
///   - At the end it shows what it changed, and checks that the room's links are in place.
/// (New settings, such as the sweep or the personal space, need nothing: Unity gives them their default values.)
/// </summary>
public static class SnakeRoomUpgrade
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";

    [MenuItem("SnakeRoom/Upgrade Room (Stage 1)")]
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
                int n = UpgradeRoom(contents, "Prefab", report, false);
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

        // 2. The room in the open scene (usually it already got the new values from the prefab).
        GameObject room = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "SnakeRoom")
                room = go;
        if (room != null)
        {
            int n = UpgradeRoom(room, "Scene", report, true);
            if (n > 0)
                EditorSceneManager.MarkSceneDirty(scene);
            changes += n;
            Check(room, report);
        }
        else
        {
            report.AppendLine("Scene: no object named \"SnakeRoom\" was found. Run SnakeRoom > Build Room first.");
        }

        AssetDatabase.SaveAssets();
        string title = changes > 0 ? "Upgrade done: " + changes + " value(s) changed. Save the scene (Ctrl+S)." : "Nothing to change: the room is already up to date.";
        Debug.Log("[SnakeRoom] " + title + "\n" + report);
        EditorUtility.DisplayDialog("SnakeRoom", title + "\n\n" + report, "OK");
    }

    /// <summary>Returns how many values were changed.</summary>
    static int UpgradeRoom(GameObject root, string where, StringBuilder report, bool inScene)
    {
        int changes = 0;
        foreach (var basilisk in root.GetComponentsInChildren<Basilisk>(true))
        {
            float value = basilisk.killSeconds;
            if (ShouldChange(where, "Basilisk > Kill Seconds", value, 3f, 2.5f, report, 1.5f))
            {
                Record(basilisk, inScene);
                basilisk.killSeconds = 2.5f;
                Done(basilisk, inScene);
                changes++;
            }
            value = basilisk.sweepDistance;
            if (ShouldChange(where, "Basilisk > Sweep Distance", value, 12f, 16f, report))
            {
                Record(basilisk, inScene);
                basilisk.sweepDistance = 16f;
                Done(basilisk, inScene);
                changes++;
            }
            value = basilisk.sweepHalfAngle;
            if (ShouldChange(where, "Basilisk > Sweep Half Angle", value, 50f, 60f, report))
            {
                Record(basilisk, inScene);
                basilisk.sweepHalfAngle = 60f;
                Done(basilisk, inScene);
                changes++;
            }
        }
        foreach (var bowl in root.GetComponentsInChildren<FireBowl>(true))
        {
            float value = bowl.burnSeconds;
            if (ShouldChange(where, "FireBowl > Burn Seconds", value, 30f, 60f, report))
            {
                Record(bowl, inScene);
                bowl.burnSeconds = 60f;
                Done(bowl, inScene);
                changes++;
            }
        }
        return changes;
    }

    static bool ShouldChange(string where, string what, float value, float oldDefault, float newValue, StringBuilder report, float olderDefault = -1f)
    {
        if (Mathf.Approximately(value, newValue))
        {
            report.AppendLine(where + ": " + what + " is already " + newValue + ".");
            return false;
        }
        if (!Mathf.Approximately(value, oldDefault) && !Mathf.Approximately(value, olderDefault))
        {
            report.AppendLine(where + ": " + what + " = " + value + " was set by hand, so it was kept.");
            return false;
        }
        report.AppendLine(where + ": " + what + " " + value + " -> " + newValue + ".");
        return true;
    }

    static void Record(Object target, bool inScene)
    {
        if (inScene)
            Undo.RecordObject(target, "SnakeRoom upgrade");
    }

    static void Done(Object target, bool inScene)
    {
        EditorUtility.SetDirty(target);
        if (inScene && PrefabUtility.IsPartOfPrefabInstance(target))
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }

    // Only reads: warns about missing links that the new code needs.
    static void Check(GameObject room, StringBuilder report)
    {
        var basilisk = room.GetComponentInChildren<Basilisk>(true);
        var controller = room.GetComponent<SnakeRoomController>();
        var problems = new StringBuilder();
        if (basilisk == null) problems.AppendLine("- no Basilisk found");
        if (controller == null) problems.AppendLine("- no SnakeRoomController on \"SnakeRoom\"");
        if (basilisk != null)
        {
            if (basilisk.room == null) problems.AppendLine("- Basilisk > Room is empty");
            if (basilisk.beamMaterial == null) problems.AppendLine("- Basilisk > Beam Material is empty");
            if (basilisk.finalShowPoint == null) problems.AppendLine("- Basilisk > Final Show Point is empty");
            if (basilisk.hidePoints == null || basilisk.showPoints == null || basilisk.hidePoints.Length == 0
                || basilisk.hidePoints.Length != basilisk.showPoints.Length)
                problems.AppendLine("- Basilisk > Hide Points / Show Points are empty or not the same length");
        }
        if (controller != null && controller.tailPass == null) problems.AppendLine("- SnakeRoomController > Tail Pass is empty");
        report.AppendLine(problems.Length == 0 ? "Check: all links are in place." : "Check found problems:\n" + problems);
    }
}
