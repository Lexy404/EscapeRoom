using UnityEngine;

/// <summary>
/// Keeps the HUD's task list (GameHUD, untouched) off Voldemort's notes: while the player is in room 3 and the notes
/// come near the task list in their view, the list glides to the side of the view away from the notes (and a little
/// higher); when the notes are out of the way it glides back. Only the list's runtime placement under the HUD is
/// moved, and it is put back exactly when the player leaves the room or this is disabled.
/// </summary>
public class Room3TaskPanelGuard : MonoBehaviour
{
    [SerializeField] private Room3Bounds bounds;
    [Tooltip("The area to keep clear (the notes' centre) and its half size (m).")]
    [SerializeField] private Transform notes;
    [SerializeField] private Vector2 notesHalfSize = new Vector2(0.95f, 0.7f);
    [Tooltip("Extra clearance around the notes (degrees).")]
    [SerializeField] private float margin = 6f;
    [Tooltip("Half size of the task list in the view (degrees).")]
    [SerializeField] private Vector2 panelHalfAngles = new Vector2(12f, 9f);
    [SerializeField] private float glideSpeed = 4f;

    // Candidate spots for the list (yaw right, pitch up), the HUD's own spot first.
    static readonly Vector2[] s_Spots =
    {
        new Vector2(18f, 18f), new Vector2(-18f, 18f), new Vector2(20f, 30f), new Vector2(-20f, 30f),
        new Vector2(28f, -6f), new Vector2(-28f, -6f), new Vector2(0f, 34f),
    };

    Transform m_Tasks;
    Vector3 m_HomePos;
    Quaternion m_HomeRot;
    float m_Distance;
    Vector2 m_Home, m_Current;
    bool m_Moved;

    public Vector2 CurrentAngles => m_Current;
    public bool IsMoved => m_Moved;

    void LateUpdate()
    {
        if (!Find())
            return;
        var cam = Camera.main;
        bool inside = cam != null && (bounds == null || bounds.Contains(cam.transform.position));
        var target = m_Home;
        if (inside && notes != null)
        {
            var parent = m_Tasks.parent;
            if (Overlaps(parent, m_Home))
            {
                float best = -1f;
                foreach (var spot in s_Spots)
                {
                    float clear = Clearance(parent, spot);
                    if (clear > best)
                    {
                        best = clear;
                        target = spot;
                    }
                    if (clear > 0f && spot == m_Current)
                    {
                        // Stay where it is while that spot is clear (no jumping between spots).
                        target = spot;
                        break;
                    }
                }
            }
        }
        if (!inside && !m_Moved)
            return;
        m_Current = Vector2.MoveTowards(m_Current, target, Time.deltaTime * glideSpeed * 30f);
        Place(m_Current);
        m_Moved = m_Current != m_Home;
        if (!m_Moved)
        {
            m_Tasks.localPosition = m_HomePos;
            m_Tasks.localRotation = m_HomeRot;
        }
    }

    bool Find()
    {
        if (m_Tasks != null)
            return true;
        var hud = GameHUD.Instance;
        if (hud == null)
            return false;
        // The HUD builds its panels under its own root object (HUD_Root), not under the GameHUD component.
        m_Tasks = FindChild(hud.transform, "Tasks");
        if (m_Tasks == null)
        {
            var root = GameObject.Find("HUD_Root");
            if (root != null)
                m_Tasks = FindChild(root.transform, "Tasks");
        }
        if (m_Tasks == null)
            return false;
        m_HomePos = m_Tasks.localPosition;
        m_HomeRot = m_Tasks.localRotation;
        m_Distance = m_HomePos.magnitude;
        var dir = m_HomePos.normalized;
        m_Home = new Vector2(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg);
        m_Current = m_Home;
        return true;
    }

    static Transform FindChild(Transform t, string name)
    {
        foreach (Transform c in t)
        {
            if (c.name == name)
                return c;
            var found = FindChild(c, name);
            if (found != null)
                return found;
        }
        return null;
    }

    void Place(Vector2 angles)
    {
        var dir = Quaternion.Euler(-angles.y, angles.x, 0f) * Vector3.forward;
        m_Tasks.localPosition = dir * m_Distance;
        m_Tasks.localRotation = Quaternion.LookRotation(dir, Vector3.up);
    }

    /// <summary>The notes' corners as yaw / pitch angles in the HUD's frame; the clearance (degrees) of a list spot.</summary>
    float Clearance(Transform hudFrame, Vector2 spot)
    {
        var c = notes.position;
        var right = notes.right * notesHalfSize.x;
        var up = notes.up * notesHalfSize.y;
        float minYaw = 999f, maxYaw = -999f, minPitch = 999f, maxPitch = -999f;
        bool any = false;
        for (int i = 0; i < 4; i++)
        {
            var p = c + right * (i % 2 == 0 ? -1f : 1f) + up * (i < 2 ? -1f : 1f);
            var local = hudFrame.InverseTransformPoint(p);
            if (local.z <= 0.05f)
                continue;
            any = true;
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            minYaw = Mathf.Min(minYaw, yaw);
            maxYaw = Mathf.Max(maxYaw, yaw);
            minPitch = Mathf.Min(minPitch, pitch);
            maxPitch = Mathf.Max(maxPitch, pitch);
        }
        if (!any)
            return 999f;
        float dx = Mathf.Max(minYaw - (spot.x + panelHalfAngles.x), spot.x - panelHalfAngles.x - maxYaw);
        float dy = Mathf.Max(minPitch - (spot.y + panelHalfAngles.y), spot.y - panelHalfAngles.y - maxPitch);
        return Mathf.Max(dx, dy) - margin;
    }

    bool Overlaps(Transform hudFrame, Vector2 spot) => Clearance(hudFrame, spot) <= 0f;

    void OnDisable()
    {
        if (m_Tasks != null && m_Moved)
        {
            m_Tasks.localPosition = m_HomePos;
            m_Tasks.localRotation = m_HomeRot;
            m_Current = m_Home;
            m_Moved = false;
        }
    }
}
