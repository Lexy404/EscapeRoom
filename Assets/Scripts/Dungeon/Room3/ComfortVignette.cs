using UnityEngine;

/// <summary>
/// A dark screen just in front of the player's eyes (EscapeRoom/ComfortVignette): <see cref="Tunnel"/> darkens the
/// edges of the view while the player is carried (no motion sickness on a flying spirit), <see cref="Dim"/> darkens
/// everything farther than the screen (the orb picker, a quick fade for a mount or dismount). Made on first use, on
/// the camera. (A sphere round the head, seen from inside, was never drawn on this pipeline.)
/// </summary>
public static class ComfortVignette
{
    const float Distance = 0.85f; // the hands stay in front of it; drawn before transparents, so orbs and HUD stay clear
    const float Size = 4f;        // wider than any headset's view at that distance

    /// <summary>The UI layer: the screen lives there; a mirror camera leaves that layer out.</summary>
    public const int Layer = 5;

    static GameObject s_Sphere;
    static Material s_Material;
    static readonly int s_Tunnel = Shader.PropertyToID("_Tunnel");
    static readonly int s_Dim = Shader.PropertyToID("_Dim");
    static float s_TunnelValue, s_DimValue;

    public static float Tunnel
    {
        get => s_TunnelValue;
        set { s_TunnelValue = Mathf.Clamp01(value); Apply(); }
    }

    public static float Dim
    {
        get => s_DimValue;
        set { s_DimValue = Mathf.Clamp01(value); Apply(); }
    }

    /// <summary>Makes the sphere (once per camera) from this material.</summary>
    public static void Ensure(Material source)
    {
        var cam = Camera.main;
        if (source == null || cam == null)
            return;
        if (s_Sphere != null && s_Sphere.transform.parent == cam.transform)
            return;
        if (s_Sphere != null)
            Object.Destroy(s_Sphere);
        s_Sphere = GameObject.CreatePrimitive(PrimitiveType.Quad);
        s_Sphere.name = "ComfortVignette";
        s_Sphere.layer = Layer; // so other cameras (an orb's mirror) can leave it out
        var collider = s_Sphere.GetComponent<Collider>();
        if (collider != null)
            Object.Destroy(collider);
        s_Sphere.transform.SetParent(cam.transform, false);
        s_Sphere.transform.localPosition = new Vector3(0f, 0f, Distance);
        s_Sphere.transform.localRotation = Quaternion.identity;
        s_Sphere.transform.localScale = Vector3.one * Size;
        var r = s_Sphere.GetComponent<MeshRenderer>();
        if (s_Material == null)
            s_Material = new Material(source);
        r.sharedMaterial = s_Material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        Apply();
    }

    static void Apply()
    {
        if (s_Sphere == null || s_Material == null)
            return;
        s_Material.SetFloat(s_Tunnel, s_TunnelValue);
        s_Material.SetFloat(s_Dim, s_DimValue);
        s_Sphere.SetActive(s_TunnelValue > 0.001f || s_DimValue > 0.001f);
    }
}
