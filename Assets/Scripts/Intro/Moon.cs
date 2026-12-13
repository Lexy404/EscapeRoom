using UnityEngine;

/// <summary>
/// A huge full moon in the sky. Keeps itself at a fixed distance from the camera, in the direction the moon
/// light comes from, so it never gets closer however far the player walks. Uses the fog-free SkyGlow shader;
/// trees in front of it still hide it (depth test), so it peeks through the branches.
/// </summary>
[ExecuteAlways]
public class Moon : MonoBehaviour
{
    [SerializeField] private Light moonLight;
    [Tooltip("Must be inside the camera far clip plane.")]
    [SerializeField] private float distance = 42f;
    [Tooltip("Apparent diameter in degrees (the real moon is about 0.5).")]
    [SerializeField] private float angularDiameter = 20f;
    [SerializeField] private Transform disc;
    [SerializeField] private Transform halo;
    [SerializeField] private float haloScale = 3.2f;

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || moonLight == null)
            return;
        var dir = -moonLight.transform.forward;
        transform.position = cam.transform.position + dir * distance;
        transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        float size = 2f * distance * Mathf.Tan(angularDiameter * 0.5f * Mathf.Deg2Rad) / 0.96f; // disc fills 96% of its quad
        if (disc != null)
            disc.localScale = Vector3.one * size;
        if (halo != null)
            halo.localScale = Vector3.one * size * haloScale;
    }
}
