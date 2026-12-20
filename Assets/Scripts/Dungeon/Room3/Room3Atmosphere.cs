using UnityEngine;

/// <summary>
/// Deep and dimensional, not flat: while the player's head is inside room 3 the dungeon's flat ambient light is set to a
/// low warm-grey (it may be darker than the dungeon's own: the room's warm local pools of light - table and notes,
/// shelves, door - and the braziers do the lighting, with shadow in between) and the fog is thinned. Leaving
/// the room fades back to exactly what was there before (captured while the player was outside), so the rest of the
/// dungeon keeps its own atmosphere. Only runtime render settings change; no asset is touched.
/// </summary>
public class Room3Atmosphere : MonoBehaviour
{
    [SerializeField] private Room3Bounds bounds;
    [Tooltip("Ambient light inside the room (replaces the dungeon's own while inside; low, so the local pools carry the light).")]
    [SerializeField] private Color ambient = new Color(0.17f, 0.15f, 0.14f);
    [Tooltip("Fog density inside the room (never denser than the dungeon's own).")]
    [SerializeField] private float fogDensity = 0.022f;
    [SerializeField] private float fadeSeconds = 1.5f;
    [Tooltip("Ambient once the hall's chandeliers and orbs are alight (see Lit).")]
    [SerializeField] private Color litAmbient = new Color(0.24f, 0.3f, 0.33f);

    [Header("The open sky")]
    [Tooltip("Ambient from every side once the sky is open over the hall (EnchantedCeiling).")]
    [SerializeField] private Color skyAmbient = new Color(0.42f, 0.44f, 0.58f);
    [Tooltip("The sky's light from above: floors and every upward face brightest, the walls lit from the top.")]
    [SerializeField] private Color skyLight = new Color(0.62f, 0.66f, 0.95f);
    [SerializeField] private float skyLightIntensity = 2f;
    [Tooltip("Fog density under the open sky (the hall's far end clears).")]
    [SerializeField] private float skyFogDensity = 0.008f;

    /// <summary>0..1: how far the hall is lit by its chandeliers and orbs (set by HallOrbGlow).</summary>
    public float Lit { get; set; }
    /// <summary>0..1: how far the sky has opened over the hall (set by EnchantedCeiling).</summary>
    public float SkyOpen { get; set; }

    Color m_BaseAmbient;
    float m_BaseFog, m_Weight;

    void Update()
    {
        var cam = Camera.main;
        bool inside = cam != null && (bounds == null || bounds.Contains(cam.transform.position));
        if (m_Weight <= 0f)
        {
            // Fully outside (or just arrived): remember what the dungeon set, to restore it exactly on the way out.
            m_BaseAmbient = RenderSettings.ambientLight;
            m_BaseFog = RenderSettings.fogDensity;
            if (!inside)
                return;
        }
        m_Weight = Mathf.MoveTowards(m_Weight, inside ? 1f : 0f, Time.deltaTime / Mathf.Max(0.1f, fadeSeconds));
        Apply();
    }

    void Apply()
    {
        var before = Color.Lerp(m_BaseAmbient, Color.Lerp(ambient, litAmbient, Lit), m_Weight);
        float sky = SkyOpen * m_Weight;
        if (sky <= 0.001f)
            DarkForest.SetAmbient(before);
        else
        {
            // Flat ambient plus a light from straight above (spherical harmonics: the room shaders read it per pixel).
            // Custom mode: in Flat mode Unity rebuilds the probe from the flat colour and the light from above is lost.
            // Flat mode converts its colour to linear for the probe and Custom does not: start from that converted
            // colour, so the hall does not jump brighter the moment the sky begins to open, and end on the open sky's
            // own probe (as tuned), the light growing with the sky.
            var open = Color.Lerp(m_BaseAmbient, skyAmbient, m_Weight);
            var flat = Color.Lerp(before.linear, open, sky);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom;
            RenderSettings.ambientLight = Color.Lerp(before, open, sky);
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(flat);
            sh.AddDirectionalLight(Vector3.up, skyLight, skyLightIntensity * sky);
            RenderSettings.ambientProbe = sh;
        }
        float fog = Mathf.Lerp(Mathf.Min(m_BaseFog, fogDensity), Mathf.Min(m_BaseFog, skyFogDensity), SkyOpen);
        RenderSettings.fogDensity = Mathf.Lerp(m_BaseFog, fog, m_Weight);
    }

    void OnDisable()
    {
        if (m_Weight > 0f)
        {
            m_Weight = 0f;
            Apply();
        }
    }
}
