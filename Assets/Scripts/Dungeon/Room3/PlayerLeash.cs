using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Keeps the player's head out of room 3's walls. In VR one can walk (or lean) through a wall for real, and the
/// character's capsule follows the head: behind the wall there is no floor and the player falls out of the world.
/// Each frame, inside the room, the head must be clear of solid things and stand above a floor; when it is not, the
/// rig is moved back so the head is where it last was fine (only sideways: the height stays the player's own).
/// </summary>
[DefaultExecutionOrder(200)] // after locomotion
public class PlayerLeash : MonoBehaviour
{
    [Tooltip("The room's area, in this object's parent space (centre, size), where the leash holds.")]
    [SerializeField] private Vector3 areaCenter = new Vector3(0f, 2f, 24f);
    [SerializeField] private Vector3 areaSize = new Vector3(18f, 8f, 52f);
    [SerializeField] private float headRadius = 0.12f;
    [SerializeField] private float floorBelow = 3.2f;
    [Tooltip("A hidden floor under the whole room, beyond the walls too, so nobody falls out of the world; standing on it means being outside: the leash pulls back.")]
    [SerializeField] private Collider safetyFloor;

    const int PlayerLayer = 2;
    static readonly Collider[] s_Hits = new Collider[16];

    XROrigin m_Origin;
    IntroSequence m_Intro;
    CharacterController m_Body;
    Vector3 m_LastGood;
    bool m_HasGood;

    void LateUpdate()
    {
        var cam = Camera.main;
        if (m_Intro == null)
            m_Intro = FindAnyObjectByType<IntroSequence>();
        if (cam == null || m_Intro == null || !m_Intro.InDungeon)
        {
            m_HasGood = false;
            return;
        }
        if (m_Origin == null)
        {
            m_Origin = FindAnyObjectByType<XROrigin>();
            if (m_Origin == null)
                return;
            m_Body = m_Origin.GetComponent<CharacterController>();
        }
        // Scripted moves (fainting, teleports) switch the body off: leave them alone.
        if (m_Body != null && !m_Body.enabled)
        {
            m_HasGood = false;
            return;
        }
        var head = cam.transform.position;
        var area = transform.parent != null ? transform.parent : transform;
        var local = area.InverseTransformPoint(head) - areaCenter;
        if (Mathf.Abs(local.x) > areaSize.x * 0.5f || Mathf.Abs(local.y) > areaSize.y * 0.5f || Mathf.Abs(local.z) > areaSize.z * 0.5f)
        {
            m_HasGood = false;
            return;
        }
        if (Fine(head))
        {
            m_LastGood = head;
            m_HasGood = true;
            return;
        }
        if (!m_HasGood)
            return;
        var back = m_LastGood - head;
        back.y = 0f;
        m_Origin.transform.position += back;
        Physics.SyncTransforms();
    }

    bool Fine(Vector3 head)
    {
        if (!Physics.Raycast(head, Vector3.down, out var floor, floorBelow, ~(1 << PlayerLayer), QueryTriggerInteraction.Ignore)
            || (safetyFloor != null && floor.collider == safetyFloor))
            return false;
        int n = Physics.OverlapSphereNonAlloc(head, headRadius, s_Hits, ~(1 << PlayerLayer), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = s_Hits[i];
            // Only what stands still counts: not the spirits, not orbs or anything that is carried or thrown.
            if (c.attachedRigidbody != null || c.GetComponentInParent<ShadowSpirit>() != null)
                continue;
            if (m_Origin != null && c.transform.IsChildOf(m_Origin.transform))
                continue;
            return false;
        }
        return true;
    }
}
