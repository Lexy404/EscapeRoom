using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// TEST TOOL (editor only, never part of the game): the menu  SnakeRoom > Show Safe Spots (test tool)  turns on and off
/// coloured dots on the room's floor, in the Scene window:
///   green  = no hole's sweeping beam can reach a player standing here (a pillar or wall hides them, or it is out of reach)
///   yellow = the beam from one hole can reach here
///   red    = the beams from two or more holes can reach here
/// It uses the same numbers as the Basilisk (sweep angle, reach, beam slope), so after changing them, switch the tool
/// off and on again to redraw. It creates no objects and changes nothing in the scene.
/// </summary>
[InitializeOnLoad]
public static class SnakeRoomSafeSpots
{
    const string MenuPath = "SnakeRoom/Show Safe Spots (test tool)";
    const string StateKey = "SnakeRoom.ShowSafeSpots";
    const float Step = 0.5f;          // metres between dots
    const float HalfRoom = 7.75f;     // the builder's room is 16 x 16 m

    static bool s_On;
    static readonly List<Vector3> s_Points = new List<Vector3>();
    static readonly List<Color> s_Colors = new List<Color>();

    static SnakeRoomSafeSpots()
    {
        s_On = SessionState.GetBool(StateKey, false);
        if (s_On)
            SceneView.duringSceneGui += OnSceneGui;
        EditorApplication.delayCall += () => Menu.SetChecked(MenuPath, s_On);
    }

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        s_On = !s_On;
        SessionState.SetBool(StateKey, s_On);
        Menu.SetChecked(MenuPath, s_On);
        SceneView.duringSceneGui -= OnSceneGui;
        s_Points.Clear();
        s_Colors.Clear();
        if (s_On)
        {
            if (!Compute())
            {
                EditorUtility.DisplayDialog("SnakeRoom", "No room with a Basilisk was found in the open scene.", "OK");
                s_On = false;
                SessionState.SetBool(StateKey, false);
                Menu.SetChecked(MenuPath, false);
                return;
            }
            SceneView.duringSceneGui += OnSceneGui;
        }
        SceneView.RepaintAll();
    }

    static bool Compute()
    {
        SnakeRoomController controller = null;
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (controller == null)
                controller = go.GetComponentInChildren<SnakeRoomController>(true);
        if (controller == null || controller.basilisk == null)
            return false;
        var basilisk = controller.basilisk;
        var root = controller.transform;
        Physics.SyncTransforms();

        for (float x = -HalfRoom; x <= HalfRoom + 0.01f; x += Step)
            for (float z = -HalfRoom; z <= HalfRoom + 0.01f; z += Step)
            {
                Vector3 floor = root.TransformPoint(new Vector3(x, 0f, z));
                if (Physics.CheckSphere(floor + Vector3.up * 1f, 0.2f, ~0, QueryTriggerInteraction.Ignore))
                    continue;                                    // inside a pillar or a wall
                int exposed = 0;
                if (controller.startPoint != null)
                {
                    Vector3 fromStart = floor - controller.startPoint.position;
                    fromStart.y = 0f;
                    if (fromStart.magnitude < basilisk.safeSpawnRadius)
                    {
                        s_Points.Add(floor + Vector3.up * 0.03f);
                        s_Colors.Add(new Color(0.1f, 0.9f, 0.2f, 0.8f));
                        continue;                                // the safe start area
                    }
                }
                for (int i = 0; i < basilisk.showPoints.Length; i++)
                    if (basilisk.showPoints[i] != null && BeamReaches(basilisk, root.position, basilisk.showPoints[i].position, floor))
                        exposed++;
                s_Points.Add(floor + Vector3.up * 0.03f);
                s_Colors.Add(exposed == 0 ? new Color(0.1f, 0.9f, 0.2f, 0.8f)
                    : exposed == 1 ? new Color(1f, 0.85f, 0.1f, 0.8f)
                    : new Color(1f, 0.15f, 0.1f, 0.8f));
            }
        return true;
    }

    /// <summary>Can the sweeping beam from this hole touch a player standing at this floor point?</summary>
    static bool BeamReaches(Basilisk basilisk, Vector3 center, Vector3 eye, Vector3 floor)
    {
        Vector3 toCenter = center - eye; toCenter.y = 0f;
        Vector3 toPoint = floor - eye; toPoint.y = 0f;
        float distance = toPoint.magnitude;
        if (distance < 0.5f || distance > basilisk.sweepDistance || toCenter.sqrMagnitude < 0.0001f)
            return false;
        if (Vector3.Angle(toCenter, toPoint) > basilisk.sweepHalfAngle + 5f)
            return false;                                       // outside the sweep
        // The beam slopes from the eye down to the floor at sweepDistance: the height where it passes this point.
        float eyeHeight = eye.y - floor.y;
        float height = eyeHeight * (1f - distance / basilisk.sweepDistance);
        if (height > 1.9f || height < 0f)
            return false;                                       // passes over the player's head
        Vector3 at = floor + Vector3.up * Mathf.Max(0.2f, height);
        return !Physics.Linecast(eye, at, ~0, QueryTriggerInteraction.Ignore);   // a pillar or wall in the way?
    }

    static void OnSceneGui(SceneView view)
    {
        if (!s_On || Event.current.type != EventType.Repaint)
            return;
        for (int i = 0; i < s_Points.Count; i++)
        {
            Handles.color = s_Colors[i];
            Handles.DrawSolidDisc(s_Points[i], Vector3.up, 0.17f);
        }
    }
}
