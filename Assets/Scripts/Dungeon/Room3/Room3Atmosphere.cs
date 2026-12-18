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

    /// <summary>0..1: how far the hall is lit by its chandeliers and orbs (set by HallOrbGlow).</summary>
    public float Lit { get; set; }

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
        DarkForest.SetAmbient(Color.Lerp(m_BaseAmbient, Color.Lerp(ambient, litAmbient, Lit), m_Weight));
        RenderSettings.fogDensity = Mathf.Lerp(m_BaseFog, Mathf.Min(m_BaseFog, fogDensity), m_Weight);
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
