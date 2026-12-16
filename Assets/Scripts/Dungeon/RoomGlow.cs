using UnityEngine;

/// <summary>
/// The faint light a room has of its own (glowing fungi), so the player is never in complete darkness when Lumos is out:
/// it shines from a line between two points and breathes slowly. It counts only beyond the room's entrance; the room
/// before it keeps its own light (<see cref="RoomLighting.SetNext"/>).
/// </summary>
[ExecuteAlways]
public class RoomGlow : MonoBehaviour
{
    [Header("The line it shines from (local)")]
    [SerializeField] private Vector3 from;
    [SerializeField] private Vector3 to;
    [SerializeField] private float range = 6f;
    [SerializeField] private Color color = new Color(0.45f, 0.85f, 0.8f);
    [SerializeField] private float intensity = 0.4f;
    [Tooltip("How much it swells and fades, and how long one breath takes (s).")]
    [SerializeField, Range(0f, 0.5f)] private float breath = 0.12f;
    [SerializeField] private float breathSeconds = 7f;

    [Header("Entrance")]
    [Tooltip("Local z where this light begins...")]
    [SerializeField] private float entranceZ;
    [Tooltip("...and how many metres further in it has fully taken over.")]
    [SerializeField] private float blend = 1.2f;

    void OnEnable() => Push();

    void Update() => Push();

    void OnDisable() => RoomLighting.NextOff();

    void Push()
    {
        float wave = Application.isPlaying ? Mathf.Sin(Time.time * 2f * Mathf.PI / Mathf.Max(0.1f, breathSeconds)) : 0f;
        RoomLighting.SetNext(transform.TransformPoint(from), transform.TransformPoint(to), range, color,
            intensity * (1f + breath * wave), new Plane(transform.forward, transform.TransformPoint(0f, 0f, entranceZ)), blend);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = color;
        Gizmos.DrawLine(from, to);
    }
}
