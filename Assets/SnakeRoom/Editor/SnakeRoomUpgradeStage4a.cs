using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds the menu  SnakeRoom > Upgrade Room (Stage 4a - Wand Spells).
/// In the open "SnakeRoom" scene it adds the three puzzle spells (Incendio, Aguamenti, Leviosa) as children of the
/// wand object "PlayerWand", right after Lumos, so they show up in the wand's spell menu in the headset.
/// A spell that the wand already has (same id) is left alone. Never deletes anything. Safe to run twice.
/// </summary>
public static class SnakeRoomUpgradeStage4a
{
    [MenuItem("SnakeRoom/Upgrade Room (Stage 4a - Wand Spells)")]
    public static void Upgrade()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name.ToLower() != "snakeroom")
        {
            EditorUtility.DisplayDialog("SnakeRoom",
                "The open scene is \"" + scene.name + "\".\nThis only works in the scene named \"SnakeRoom\", so nothing was changed.", "OK");
            return;
        }
        Wand wand = null;
        foreach (var go in scene.GetRootGameObjects())      // (walks the scene itself: no FindObject... call, whose overloads are being deprecated)
        {
            wand = go.GetComponentInChildren<Wand>(true);
            if (wand != null)
                break;
        }
        if (wand == null)
        {
            EditorUtility.DisplayDialog("SnakeRoom", "No wand (object \"PlayerWand\") was found in this scene. Nothing was changed.", "OK");
            return;
        }

        var report = new StringBuilder();
        int changes = 0;
        changes += AddSpell<SnakeRoomIncendio>(wand, "Incendio", "incendio", "אינסנדיו", "Incendio", new Color(1f, 0.55f, 0.15f), report);
        changes += AddSpell<SnakeRoomAguamenti>(wand, "Aguamenti", "aguamenti", "אגוומנטי", "Aguamenti", new Color(0.3f, 0.65f, 1f), report);
        changes += AddSpell<SnakeRoomLeviosa>(wand, "Leviosa", "leviosa", "ויינגרדיום לביוסה", "Wingardium Leviosa", new Color(0.85f, 0.75f, 1f), report);

        if (changes > 0)
            EditorSceneManager.MarkSceneDirty(scene);
        string title = changes > 0 ? "Done: " + changes + " spell(s) added. Save the scene (Ctrl+S)." : "Nothing to change: the spells are already there.";
        Debug.Log("[SnakeRoom] " + title + "\n" + report);
        EditorUtility.DisplayDialog("SnakeRoom", title + "\n\n" + report, "OK");
    }

    static int AddSpell<T>(Wand wand, string objectName, string id, string hebrew, string latin, Color color, StringBuilder report) where T : Spell
    {
        foreach (var existing in wand.GetComponentsInChildren<Spell>(true))
        {
            if (existing.Id == id)
            {
                report.AppendLine(objectName + ": the wand already has a spell with id \"" + id + "\" (left as it is).");
                return 0;
            }
        }
        var go = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(go, "SnakeRoom spells");
        go.transform.SetParent(wand.transform, false);
        var spell = Undo.AddComponent<T>(go);
        var so = new SerializedObject(spell);
        so.FindProperty("id").stringValue = id;
        so.FindProperty("displayName").stringValue = hebrew;
        so.FindProperty("incantation").stringValue = latin;
        so.FindProperty("color").colorValue = color;
        so.FindProperty("unlocked").boolValue = true;     // known from the start in this room's test scene
        so.ApplyModifiedPropertiesWithoutUndo();
        report.AppendLine(objectName + ": added (id \"" + id + "\").");
        return 1;
    }
}
