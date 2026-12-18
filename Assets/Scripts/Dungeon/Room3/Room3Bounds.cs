using UnityEngine;

/// <summary>
/// The box of a room (local space of this object). Scripts ask <see cref="Contains"/> whether the player's head is
/// inside; no trigger collider is needed (the rig is on Ignore Raycast and the camera has no collider).
/// </summary>
public class Room3Bounds : MonoBehaviour
{
    [SerializeField] private Vector3 center = Vector3.zero;
    [SerializeField] private Vector3 size = new Vector3(7f, 3.4f, 12.8f);

    public bool Contains(Vector3 worldPoint)
    {
        var p = transform.InverseTransformPoint(worldPoint) - center;
        return Mathf.Abs(p.x) <= size.x * 0.5f && Mathf.Abs(p.y) <= size.y * 0.5f && Mathf.Abs(p.z) <= size.z * 0.5f;
    }

    /// <summary>Is the main camera (the player's head) inside?</summary>
    public bool ContainsPlayer()
    {
        var cam = Camera.main;
        return cam != null && Contains(cam.transform.position);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(center, size);
    }
}
