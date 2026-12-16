using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Stage 11: makes the wand, the hands and the spell wheel of the SnakeRoom scene the same as the partner's (EscapeRoom_Main scene).
///
/// Menu:  SnakeRoom > Sync Wand, Hands And Spell Order With Partner (Stage 11)
///
/// What it does (only in the SnakeRoom scene, which is ours):
///   1. Opens the partner's scene EscapeRoom_Main next to it (read only: it is never saved or changed) and closes it again at the end.
///   2. PlayerHands and Wand: copies every setting (the new wand position and tilt, the thumb, the nail material, the colours ...) from the partner's
///      to ours. Settings that point at objects inside a scene are never copied (our own controllers stay ours).
///   3. The spells the partner already has (Lumos, Leviosa): copies their settings too (not the "unlocked" tick, which is the room's business).
///   4. The order of the spells in the wheel: first the partner's spells in the partner's order, then ours (Incendio, Aguamenti).
///      The puzzle looks spells up by their id, never by their place, so the room does not care about the order.
///   5. Saves the SnakeRoom scene (after copying it to Assets/SnakeRoom/Backups/SnakeRoom_before_stage11.unity).
/// It changes no script and no file of the partner. Run it again any time the partner changes his wand or hands (after a git merge).
/// </summary>
public static class SnakeRoomSyncPartner
{
    const string MainScenePath = "Assets/Scenes/EscapeRoom_Main.unity";
    const string BackupPath = "Assets/SnakeRoom/Backups/SnakeRoom_before_stage11.unity";

    [MenuItem("SnakeRoom/Sync Wand, Hands And Spell Order With Partner (Stage 11)")]
    static void Run()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("SnakeRoom", "Stop Play mode first, then run this again.", "OK");
            return;
        }
        Scene ours = SceneManager.GetActiveScene();
        if (!ours.IsValid() || ours.path.IndexOf("SnakeRoom", System.StringComparison.OrdinalIgnoreCase) < 0)
        {
            EditorUtility.DisplayDialog("SnakeRoom", "Open the scene SnakeRoom first (double click it in Assets/Scenes), then run this again.", "OK");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath) == null)
        {
            EditorUtility.DisplayDialog("SnakeRoom", "The partner's scene was not found: " + MainScenePath + "\nDid the merge with the partner's work happen?", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(BackupPath) == null)
            AssetDatabase.CopyAsset(ours.path, BackupPath);

        Scene main = SceneManager.GetSceneByPath(MainScenePath);
        bool openedMain = false;
        if (!main.IsValid() || !main.isLoaded)
        {
            main = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            openedMain = true;
        }
        SceneManager.SetActiveScene(ours);

        var log = new StringBuilder();
        int changes = 0;
        try
        {
            var mainHands = FindIn<PlayerHands>(main);
            var ourHands = FindIn<PlayerHands>(ours);
            var mainWand = FindIn<Wand>(main);
            var ourWand = FindIn<Wand>(ours);
            if (mainHands == null || ourHands == null || mainWand == null || ourWand == null)
            {
                EditorUtility.DisplayDialog("SnakeRoom", "Did not find PlayerHands / Wand in both scenes (partner's: " + (mainHands != null && mainWand != null) + ", ours: " + (ourHands != null && ourWand != null) + "). Nothing was changed.", "OK");
                return;
            }

            changes += CopySettings(mainHands, ourHands, new HashSet<string>(), "PlayerHands", log);
            changes += CopySettings(mainWand, ourWand, new HashSet<string>(), "Wand", log);

            // the spells
            var mainSpells = new List<Spell>(mainWand.GetComponentsInChildren<Spell>(true));
            var ourSpells = new List<Spell>(ourWand.GetComponentsInChildren<Spell>(true));
            foreach (var ours1 in ourSpells)
            {
                Spell theirs = mainSpells.Find(s => s.Id == ours1.Id && s.GetType() == ours1.GetType());
                if (theirs != null)
                    changes += CopySettings(theirs, ours1, new HashSet<string> { "unlocked" }, "Spell " + ours1.Id, log);
            }

            // the order of the wheel: the partner's spells first (in his order), then ours
            var wanted = new List<Spell>();
            foreach (var theirs in mainSpells)
            {
                Spell match = ourSpells.Find(s => s.Id == theirs.Id);
                if (match != null && !wanted.Contains(match))
                    wanted.Add(match);
            }
            foreach (var s in ourSpells)
                if (!wanted.Contains(s))
                    wanted.Add(s);
            changes += Reorder(ourSpells, wanted, log);
            changes += EnsureMenuSlots(ourWand, wanted.Count, log);

            if (changes > 0)
            {
                EditorSceneManager.MarkSceneDirty(ours);
                EditorSceneManager.SaveScene(ours);
            }
            log.AppendLine("Order of the spells in the wheel now: " + Names(new List<Spell>(ourWand.GetComponentsInChildren<Spell>(true))));
            log.AppendLine("Partner's order: " + Names(mainSpells));
        }
        finally
        {
            if (openedMain)
                EditorSceneManager.CloseScene(main, true);
        }
        Debug.Log("[SnakeRoom 11] Sync with the partner:\n" + log);
        EditorUtility.DisplayDialog("SnakeRoom", (changes > 0 ? changes + " change(s) made and the scene was saved." : "Everything was already the same as the partner's. Nothing changed.") + "\n\n" + log, "OK");
    }

    static T FindIn<T>(Scene scene) where T : Component
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            var c = root.GetComponentInChildren<T>(true);
            if (c != null)
                return c;
        }
        return null;
    }

    static string Names(List<Spell> spells)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < spells.Count; i++)
            sb.Append(i == 0 ? "" : " > ").Append(spells[i].Id);
        return sb.ToString();
    }

    // Copies every setting of "from" into "to" (same kind of component), except settings that point at scene objects (on either side).
    static int CopySettings(Component from, Component to, HashSet<string> skip, string label, StringBuilder log)
    {
        var src = new SerializedObject(from);
        var dst = new SerializedObject(to);
        var it = src.GetIterator();
        bool enter = true;
        int changed = 0;
        while (it.NextVisible(enter))
        {
            enter = false;
            string name = it.name;
            if (name == "m_Script" || skip.Contains(name))
                continue;
            var target = dst.FindProperty(name);
            if (target == null || target.propertyType != it.propertyType)
                continue;
            if (HasSceneReference(it) || HasSceneReference(target))
                continue;
            if (SerializedProperty.DataEquals(target, it))
                continue;
            dst.CopyFromSerializedProperty(it);
            changed++;
            log.AppendLine("  " + label + ": " + name + " updated");
        }
        if (changed > 0)
            dst.ApplyModifiedProperties();
        return changed;
    }

    static bool HasSceneReference(SerializedProperty p)
    {
        if (p.propertyType == SerializedPropertyType.ObjectReference)
            return p.objectReferenceValue != null && !EditorUtility.IsPersistent(p.objectReferenceValue);
        if (!p.hasVisibleChildren)
            return false;
        var c = p.Copy();
        var end = p.GetEndProperty();
        bool enter = true;
        while (c.Next(enter) && !SerializedProperty.EqualContents(c, end))
        {
            enter = true;
            if (c.propertyType == SerializedPropertyType.ObjectReference && c.objectReferenceValue != null && !EditorUtility.IsPersistent(c.objectReferenceValue))
                return true;
        }
        return false;
    }

    // Puts the spells in the wanted order (they must be children of the same object; the places they occupy among the children are kept).
    static int Reorder(List<Spell> current, List<Spell> wanted, StringBuilder log)
    {
        if (current.Count < 2)
            return 0;
        Transform parent = current[0].transform.parent;
        var slots = new List<int>();
        foreach (var s in current)
        {
            if (s.transform.parent != parent)
            {
                log.AppendLine("  The spells are not all children of the same object: the order was not changed.");
                return 0;
            }
            slots.Add(s.transform.GetSiblingIndex());
        }
        slots.Sort();
        bool same = true;
        for (int i = 0; i < current.Count; i++)
            if (current[i] != wanted[i])
                same = false;
        if (same)
            return 0;
        Undo.RegisterFullObjectHierarchyUndo(parent.gameObject, "Reorder spells");
        for (int i = 0; i < wanted.Count; i++)
            wanted[i].transform.SetSiblingIndex(slots[i]);
        log.AppendLine("  The spells were put in the partner's order.");
        return 1;
    }

    static int EnsureMenuSlots(Wand wand, int spells, StringBuilder log)
    {
        var so = new SerializedObject(wand);
        var p = so.FindProperty("menuSlots");
        if (p != null && p.propertyType == SerializedPropertyType.Integer && p.intValue < spells)
        {
            p.intValue = spells;
            so.ApplyModifiedProperties();
            log.AppendLine("  The wheel got " + spells + " places (it had too few for all the spells).");
            return 1;
        }
        return 0;
    }
}
