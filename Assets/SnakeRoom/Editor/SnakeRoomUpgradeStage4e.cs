using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds the menu  SnakeRoom > Upgrade Room (Stage 4e - Hidden Hatches).  Updates the room that already exists (the scene's
/// "SnakeRoom" and the prefab Assets/SnakeRoom/SnakeRoom.prefab) in place, without rebuilding anything:
///   - gives each of the 5 existing holes a stone cover that hides it (the dark patch stays behind the cover),
///   - adds 13 more openings: 8 in the walls (4 of the 13 wall openings are in the wall behind the start point), 3 in the ceiling and
///     2 in the floor, each with its dark patch, its cover (the moving "hatch"), and its Hide / Show points for the head,
///   - links all of it into Basilisk > Hatches (same order as Hide Points) and marks the Basilisk as stage 4e.
/// It never deletes anything, never moves anything that already has a hatch, and finds every opening by its place, so running it
/// again changes nothing. Build Room (rebuild) calls the same code.
/// The cover and the dark patch are temporary shapes (a stone slab and a black cube): replace them by real models later.
/// </summary>
public static class SnakeRoomUpgradeStage4e
{
    const string PrefabPath = "Assets/SnakeRoom/SnakeRoom.prefab";
    const string StonePath = "Assets/SnakeRoom/Materials/Stone.mat";
    const string BlackPath = "Assets/SnakeRoom/Materials/Black.mat";

    const float RecessThickness = 0.03f;      // the dark patch sits flat on the surface
    const float CoverGap = 0.002f;            // the cover is in front of the patch (nearer to the room)
    const float CoverMargin = 0.3f;           // the cover is this much bigger than the opening, so no edge of it shows

    // One opening: where it is (room's own coordinates, on the surface), which way is "into the room", its size,
    // where the head waits (hide) and where it comes out (show), and which way the cover slides.
    struct Spec
    {
        public string name;
        public HatchKind kind;
        public Vector3 center, normal, hide, show;
        public float width, height;
        public int side;                      // ceiling / floor: slide to the left (-1) or the right (+1)
        public bool existing;                 // one of the 5 holes from stages 4a-4b (it must be found, never created)

        public Spec(string name, HatchKind kind, Vector3 center, Vector3 normal, float width, float height, Vector3 hide, Vector3 show, int side, bool existing)
        {
            this.name = name; this.kind = kind; this.center = center; this.normal = normal; this.width = width; this.height = height;
            this.hide = hide; this.show = show; this.side = side; this.existing = existing;
        }
    }

    static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

    // The order matters: the first five are the existing holes (their numbers in the Basilisk stay as they are), the rest are added in this order.
    static readonly Spec[] Specs =
    {
        // ---- walls: the 5 holes that already exist
        new Spec("Back",       HatchKind.Wall, V(0, 3, 8),      V(0, 0, -1), 2.2f, 2.2f, V(0, 3, 10.5f),      V(0, 3, 6.4f),      0, true),
        new Spec("Left",       HatchKind.Wall, V(-8, 2.5f, 6),  V(1, 0, 0),  2.2f, 2.0f, V(-10.5f, 2.5f, 6),  V(-6.3f, 2.5f, 6),  0, true),
        new Spec("Right",      HatchKind.Wall, V(8, 2.5f, 7),   V(-1, 0, 0), 2.2f, 2.0f, V(10.5f, 2.5f, 7),   V(6.3f, 2.5f, 7),   0, true),
        new Spec("FrontLeft",  HatchKind.Wall, V(-5.5f, 2.6f, -8), V(0, 0, 1), 2.2f, 2.2f, V(-5.5f, 2.6f, -10.5f), V(-5.5f, 2.6f, -5.9f), 0, true),
        new Spec("RightFront", HatchKind.Wall, V(8, 2.6f, 0.9f), V(-1, 0, 0), 2.2f, 2.2f, V(10.5f, 2.6f, 0.9f), V(6.3f, 2.6f, 0.9f), 0, true),
        // ---- walls: 8 new (3 more behind the start point, which is at z = -6.5, so 4 in all with FrontLeft)
        new Spec("FrontMidL",  HatchKind.Wall, V(-2.4f, 1.6f, -8), V(0, 0, 1), 2.2f, 2.2f, V(-2.4f, 1.6f, -10.5f), V(-2.4f, 1.6f, -5.7f), 0, false),
        new Spec("FrontMidR",  HatchKind.Wall, V(2.6f, 4.0f, -8),  V(0, 0, 1), 2.2f, 2.2f, V(2.6f, 4.0f, -10.5f),  V(2.6f, 4.0f, -5.7f),  0, false),
        new Spec("FrontRight", HatchKind.Wall, V(5.8f, 2.9f, -8),  V(0, 0, 1), 2.2f, 2.2f, V(5.8f, 2.9f, -10.5f),  V(5.8f, 2.9f, -5.7f),  0, false),
        new Spec("BackLeft",   HatchKind.Wall, V(-5.6f, 4.4f, 8),  V(0, 0, -1), 2.2f, 2.2f, V(-5.6f, 4.4f, 10.5f), V(-5.6f, 4.4f, 5.8f), 0, false),
        new Spec("BackRight",  HatchKind.Wall, V(5.2f, 1.8f, 8),   V(0, 0, -1), 2.2f, 2.2f, V(5.2f, 1.8f, 10.5f),  V(5.2f, 1.8f, 5.8f),  0, false),
        new Spec("LeftNear",   HatchKind.Wall, V(-8, 4.4f, 1.8f),  V(1, 0, 0), 2.2f, 2.2f, V(-10.5f, 4.4f, 1.8f),  V(-6.0f, 4.4f, 1.8f),  0, false),
        new Spec("LeftFront",  HatchKind.Wall, V(-8, 1.7f, -6.2f), V(1, 0, 0), 2.2f, 2.2f, V(-10.5f, 1.7f, -6.2f), V(-6.0f, 1.7f, -6.2f), 0, false),
        new Spec("RightHigh",  HatchKind.Wall, V(8, 5.2f, -4.5f),  V(-1, 0, 0), 2.2f, 2.2f, V(10.5f, 5.2f, -4.5f), V(6.3f, 5.2f, -4.5f),  0, false),
        // ---- ceiling: 3 (the snake hangs down)
        new Spec("CeilA", HatchKind.Ceiling, V(-5.0f, 7, 0.5f),  V(0, -1, 0), 2.2f, 2.2f, V(-5.0f, 9.6f, 0.5f),  V(-5.0f, 5.2f, 0.5f),  -1, false),
        new Spec("CeilB", HatchKind.Ceiling, V(5.0f, 7, -4.2f),  V(0, -1, 0), 2.2f, 2.2f, V(5.0f, 9.6f, -4.2f),  V(5.0f, 5.2f, -4.2f),  1, false),
        new Spec("CeilC", HatchKind.Ceiling, V(-0.5f, 7, 2.8f),  V(0, -1, 0), 2.2f, 2.2f, V(-0.5f, 9.6f, 2.8f),  V(-0.5f, 5.2f, 2.8f),  1, false),
        // ---- floor: 2 (the snake rises)
        new Spec("FloorA", HatchKind.Floor, V(-5.2f, 0, -5.6f), V(0, 1, 0), 2.0f, 2.0f, V(-5.2f, -2.6f, -5.6f), V(-5.2f, 0.95f, -5.6f), -1, false),
        new Spec("FloorB", HatchKind.Floor, V(1.0f, 0, 3.8f),   V(0, 1, 0), 2.0f, 2.0f, V(1.0f, -2.6f, 3.8f),   V(1.0f, 0.95f, 3.8f),   -1, false),
    };

    [MenuItem("SnakeRoom/Upgrade Room (Stage 4e - Hidden Hatches)")]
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
            {
                int linked = 0;
                if (basilisk.hatches != null)
                    foreach (var h in basilisk.hatches)
                        if (h != null)
                            linked++;
                report.AppendLine("Check: the Basilisk has " + basilisk.hidePoints.Length + " holes, " + linked + " of them with a hatch (expected 18 and 18).");
            }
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

    /// <summary>Brings a room up to stage 4e. Returns how many things were changed. report may be null. Also used by Build Room.</summary>
    public static int Setup(GameObject root, StringBuilder report, string where, bool inScene)
    {
        var basilisk = root.GetComponentInChildren<Basilisk>(true);
        if (basilisk == null)
        {
            if (report != null) report.AppendLine(where + ": no Basilisk found (skipped).");
            return 0;
        }
        if (basilisk.hidePoints == null || basilisk.showPoints == null || basilisk.hidePoints.Length == 0)
        {
            if (report != null) report.AppendLine(where + ": the Basilisk has no holes (skipped).");
            return 0;
        }

        int changes = 0;
        var stone = AssetDatabase.LoadAssetAtPath<Material>(StonePath);
        var black = AssetDatabase.LoadAssetAtPath<Material>(BlackPath);
        if ((stone == null || black == null) && report != null)
            report.AppendLine(where + ": a material is missing (" + StonePath + " or " + BlackPath + "): the new shapes get the default material. Run Build Room's materials or assign them by hand.");

        int created = 0, added = 0;
        foreach (var spec in Specs)
        {
            int slot = FindSlot(root.transform, basilisk, spec.hide);
            if (slot < 0)
            {
                if (spec.existing)
                {
                    if (report != null) report.AppendLine(where + ": the hole \"" + spec.name + "\" was not found where it should be (skipped, nothing was added for it).");
                    continue;
                }
                slot = AddSlot(root.transform, basilisk, spec, inScene);
                added++;
                changes++;
            }
            if (EnsureHatch(root.transform, basilisk, spec, slot, stone, black, inScene))
            {
                created++;
                changes++;
            }
        }
        if (report != null)
            report.AppendLine(where + ": " + added + " new hole(s) added, " + created + " hatch(es) created.");

        if (basilisk.settingsVersion4e < 5)
        {
            if (inScene) Undo.RecordObject(basilisk, "SnakeRoom 4e");
            basilisk.ApplyStage4eDefaults();
            Touch(basilisk, inScene);
            changes++;
            if (report != null) report.AppendLine(where + ": Basilisk marked as stage 4e (the new settings have their own defaults).");
        }

        var tail = root.GetComponentInChildren<TailPass>(true);
        if (tail != null)
        {
            if (inScene) Undo.RecordObject(tail, "SnakeRoom 4e");
            Touch(tail, inScene);           // saves "Atmosphere Only" (on) with the room; the tail's own settings are not changed
            if (report != null) report.AppendLine(where + ": tail is atmosphere only (Atmosphere Only = on).");
        }
        return changes;
    }

    // Finds the hole whose Hide point is where the spec says (in the room's own coordinates).
    static int FindSlot(Transform room, Basilisk basilisk, Vector3 hide)
    {
        for (int i = 0; i < basilisk.hidePoints.Length; i++)
        {
            var point = basilisk.hidePoints[i];
            if (point != null && Vector3.Distance(room.InverseTransformPoint(point.position), hide) < 0.35f)
                return i;
        }
        return -1;
    }

    // A new hole: its Hide and Show points (under the same parent as the old ones) and the entries in the Basilisk's lists.
    static int AddSlot(Transform room, Basilisk basilisk, Spec spec, bool inScene)
    {
        Transform points = basilisk.hidePoints[0] != null ? basilisk.hidePoints[0].parent : room;
        int number = basilisk.hidePoints.Length + 1;
        var hide = new GameObject("Hide_" + number).transform;
        var show = new GameObject("Show_" + number).transform;
        if (inScene)
        {
            Undo.RegisterCreatedObjectUndo(hide.gameObject, "SnakeRoom 4e");
            Undo.RegisterCreatedObjectUndo(show.gameObject, "SnakeRoom 4e");
        }
        hide.SetParent(points, false);
        show.SetParent(points, false);
        hide.position = room.TransformPoint(spec.hide);
        show.position = room.TransformPoint(spec.show);

        var so = new SerializedObject(basilisk);
        AppendReference(so.FindProperty("hidePoints"), hide);
        AppendReference(so.FindProperty("showPoints"), show);
        so.ApplyModifiedProperties();
        Touch(basilisk, inScene);
        return basilisk.hidePoints.Length - 1;
    }

    // Makes sure the opening has its dark patch, its cover (the hatch object) and the link from the Basilisk. True if anything was created.
    static bool EnsureHatch(Transform room, Basilisk basilisk, Spec spec, int slot, Material stone, Material black, bool inScene)
    {
        bool created = false;
        string hatchName = "Hatch_" + spec.name;
        Transform hatchTransform = room.Find(hatchName);
        SnakeHatch hatch = hatchTransform != null ? hatchTransform.GetComponent<SnakeHatch>() : null;

        if (hatch == null)
        {
            created = true;
            Vector3 n = spec.normal;
            Vector3 u = spec.kind == HatchKind.Wall ? (Mathf.Abs(n.x) > 0.5f ? Vector3.forward : Vector3.right) : Vector3.right;    // along the opening's width
            Vector3 v = spec.kind == HatchKind.Wall ? Vector3.up : Vector3.forward;                                                    // along its height

            // the dark patch (an existing one from stage 4b is reused: only moved flat onto the surface and sized)
            string holeName = "Hole_" + spec.name;
            Transform recess = room.Find(holeName);
            if (recess == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = holeName;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                if (inScene)
                    Undo.RegisterCreatedObjectUndo(go, "SnakeRoom 4e");
                go.transform.SetParent(room, false);
                recess = go.transform;
            }
            else if (inScene)
            {
                Undo.RecordObject(recess, "SnakeRoom 4e");
            }
            recess.localPosition = spec.center + n * (RecessThickness * 0.5f);
            recess.localRotation = Quaternion.identity;
            recess.localScale = Abs(n) * RecessThickness + Abs(u) * spec.width + Abs(v) * spec.height;
            if (black != null)
                recess.GetComponent<Renderer>().sharedMaterial = black;
            Touch(recess, inScene);

            // the hatch: a root at the opening and the cover (a stone slab, no collider) as its child
            var root = new GameObject(hatchName);
            if (inScene)
                Undo.RegisterCreatedObjectUndo(root, "SnakeRoom 4e");
            root.transform.SetParent(room, false);
            root.transform.localPosition = spec.center;
            root.transform.localRotation = Quaternion.identity;

            float thickness = spec.kind == HatchKind.Floor ? 0.06f : 0.1f;
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.name = "Cover";
            Object.DestroyImmediate(cover.GetComponent<Collider>());
            cover.transform.SetParent(root.transform, false);
            cover.transform.localPosition = n * (RecessThickness + CoverGap + thickness * 0.5f);
            cover.transform.localRotation = Quaternion.identity;
            cover.transform.localScale = Abs(n) * thickness + Abs(u) * (spec.width + CoverMargin) + Abs(v) * (spec.height + CoverMargin);
            if (stone != null)
                cover.GetComponent<Renderer>().sharedMaterial = stone;

            hatch = root.AddComponent<SnakeHatch>();
            hatch.kind = spec.kind;
            hatch.cover = cover.transform;
            hatch.recess = recess;
            hatch.slide = SlideFor(spec);
            Touch(hatch, inScene);
        }

        // the link in Basilisk > Hatches (same number as the hole)
        var so = new SerializedObject(basilisk);
        var list = so.FindProperty("hatches");
        int need = basilisk.hidePoints.Length;
        int old = list.arraySize;
        if (old < need)
        {
            list.arraySize = need;
            for (int i = old; i < need; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = null;      // (a bigger list must not copy the last entry)
        }
        var element = list.GetArrayElementAtIndex(slot);
        if (element.objectReferenceValue == null)
        {
            element.objectReferenceValue = hatch;
            created = true;
        }
        so.ApplyModifiedProperties();
        if (created)
            Touch(basilisk, inScene);
        return created;
    }

    // Walls: the cover slides straight up (high openings, into the ceiling) or straight down (low ones, into the floor),
    // far enough to uncover the whole opening. Ceiling and floor: it slides sideways under / over the surface.
    static Vector3 SlideFor(Spec spec)
    {
        if (spec.kind == HatchKind.Wall)
            return Vector3.up * ((spec.center.y >= 3f ? 1f : -1f) * (spec.height + 0.5f));
        return Vector3.right * (Mathf.Sign(spec.side == 0 ? 1 : spec.side) * (spec.width + 0.5f));
    }

    static Vector3 Abs(Vector3 v)
    {
        return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }

    static void AppendReference(SerializedProperty list, Object value)
    {
        int index = list.arraySize;
        list.arraySize = index + 1;
        list.GetArrayElementAtIndex(index).objectReferenceValue = value;
    }

    static void Touch(Object o, bool inScene)
    {
        EditorUtility.SetDirty(o);
        if (inScene && PrefabUtility.IsPartOfPrefabInstance(o))
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }
}
