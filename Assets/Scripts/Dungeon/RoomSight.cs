using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Two rooms that see each other only through a passage: what lies on the far side of it and cannot be seen through
/// its openings is not drawn. The Quest would otherwise work through a whole room hidden behind a wall. Only drawing
/// stops: colliders, sounds and scripts go on. Put one on Dungeon_Zone for each pair of rooms (1-2 behind the stone wall,
/// 2-3 behind room 2's iron door). Their rooms never hold the player at the same time, so they never fight over a renderer.
/// </summary>
[DefaultExecutionOrder(1000)] // after everything that moves the player
public class RoomSight : MonoBehaviour
{
    [SerializeField] private GameObject firstRoom;
    [SerializeField] private GameObject secondRoom;
    [Tooltip("Shuts the passage off until it sinks: nothing of the second room is seen before.")]
    [SerializeField] private SinkingWall wall;
    [Tooltip("Or a door that shuts it off until it opens.")]
    [SerializeField] private SerpentDoor door;
    [Tooltip("The openings of the passage, upright across the dungeon's z: middle and width, height (z is ignored).")]
    [SerializeField] private Bounds[] openings;
    [Tooltip("Openings count as this much larger (m): two eyes, and the head moves on until the picture is shown.")]
    [SerializeField] private float margin = 0.15f;

    struct Item
    {
        public Renderer renderer;
        public bool second, hidden; // hidden = decided this frame
        public bool off; // what the renderer was last told
    }

    readonly List<Item> m_Items = new List<Item>();
    readonly Plane[] m_Sides = new Plane[4];

    void Start()
    {
        Collect(firstRoom, false);
        Collect(secondRoom, true);
    }

    void Collect(GameObject room, bool second)
    {
        foreach (var r in room.GetComponentsInChildren<Renderer>(true))
            if (!(r is ParticleSystemRenderer)) // their bounds come late
                m_Items.Add(new Item { renderer = r, second = second });
    }

    void OnDisable()
    {
        for (int i = 0; i < m_Items.Count; i++)
            Hide(i, false);
        Apply();
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || !secondRoom.activeInHierarchy) // also during the fall, which comes in from above
            return;
        See(cam.transform.position);
    }

    void See(Vector3 eye)
    {
        bool shut = (wall != null && !wall.IsOpen && !wall.IsOpening) || (door != null && !door.IsOpen && !door.IsOpening);
        for (int i = 0; i < m_Items.Count; i++)
            if (m_Items[i].renderer != null)
                Hide(i, shut && m_Items[i].second);
        if (!shut)
            foreach (var opening in openings)
                LookThrough(opening, eye);
        Apply();
    }

    void LookThrough(Bounds opening, Vector3 eye)
    {
        var along = transform.forward;
        var middle = transform.TransformPoint(opening.center);
        float side = Vector3.Dot(eye - middle, along);
        if (Mathf.Abs(side) < 0.3f)
            return; // in the opening: both sides are seen
        var beyond = side > 0f ? -along : along;

        // The four planes through the eye and the edges of the opening.
        var right = transform.right * (opening.extents.x + margin);
        var up = transform.up * (opening.extents.y + margin);
        SidePlane(0, eye, middle - right, transform.up, middle);
        SidePlane(1, eye, middle + right, transform.up, middle);
        SidePlane(2, eye, middle - up, transform.right, middle);
        SidePlane(3, eye, middle + up, transform.right, middle);

        for (int i = 0; i < m_Items.Count; i++)
        {
            if (m_Items[i].hidden || m_Items[i].renderer == null)
                continue;
            var b = m_Items[i].renderer.bounds;
            float reach = Reach(b, beyond);
            if (Vector3.Dot(b.center - middle, beyond) - reach < 0f)
                continue; // not wholly behind the opening
            if (!GeometryUtility.TestPlanesAABB(m_Sides, b))
                Hide(i, true);
        }
    }

    static float Reach(Bounds b, Vector3 way) =>
        b.extents.x * Mathf.Abs(way.x) + b.extents.y * Mathf.Abs(way.y) + b.extents.z * Mathf.Abs(way.z);

    void SidePlane(int index, Vector3 eye, Vector3 edge, Vector3 edgeWay, Vector3 inside)
    {
        var plane = new Plane(Vector3.Cross(edge - eye, edgeWay).normalized, eye);
        m_Sides[index] = plane.GetSide(inside) ? plane : plane.flipped;
    }

    void Hide(int index, bool hide)
    {
        var item = m_Items[index];
        item.hidden = hide;
        m_Items[index] = item;
    }

    void Apply()
    {
        for (int i = 0; i < m_Items.Count; i++)
        {
            var item = m_Items[i];
            if (item.hidden == item.off || item.renderer == null)
                continue;
            item.off = item.hidden;
            item.renderer.forceRenderingOff = item.off;
            m_Items[i] = item;
        }
    }
}
