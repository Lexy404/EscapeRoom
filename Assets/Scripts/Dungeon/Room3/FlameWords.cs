using TMPro;
using UnityEngine;

/// <summary>
/// The spirit's words around a pillar's flame in room 3: one Hebrew line of fire bent round a ring about the flame,
/// turning slowly about the vertical axis. It is a TextMeshPro text laid out flat (right to left) and bent onto the
/// ring every frame (each letter stays upright and faces outwards; the far side is culled, so the line reads like a
/// band of fire wrapped round the flame). The letters flicker and lick upwards like flames, white-hot at their feet
/// and in the spirit's colour at their tips. It turns so that the line scrolls past from left to right: Hebrew is read
/// from right to left, so the next words come in from the left. <see cref="Show"/> fades it in and out with the fire.
/// </summary>
public class FlameWords : MonoBehaviour
{
    [TextArea(2, 4)]
    [SerializeField] private string line = "";
    [SerializeField] private TMP_FontAsset font;
    [Tooltip("TextMesh Pro Mobile SDF, culling the back, with a soft underlay as the fire's glow.")]
    [SerializeField] private Material material;
    [Tooltip("The ring's radius (m) and the letters' height (m).")]
    [SerializeField] private float radius = 0.6f;
    [SerializeField] private float letterHeight = 0.11f;
    [Tooltip("The line fills this part of the ring; the rest is a gap between its end and its beginning.")]
    [SerializeField, Range(0.5f, 1f)] private float fill = 0.86f;
    [Tooltip("Seconds for a full turn.")]
    [SerializeField] private float turnSeconds = 32f;
    [SerializeField] private float fadeSeconds = 1.6f;

    const string Separator = "   ";

    TextMeshPro m_Text;
    Material m_Material;
    // One per mesh of the text: letters missing from the font (Cyrillic) come from a fallback font, in a sub-mesh.
    Vector3[][] m_Flat;
    MeshRenderer m_Renderer;
    float[] m_CharX;
    float m_Level, m_Target, m_Angle;
    Color m_Color = new Color(1f, 0.5f, 0.15f);
    bool m_Built;

    static readonly int s_FaceColor = Shader.PropertyToID("_FaceColor");
    static readonly int s_UnderlayColor = Shader.PropertyToID("_UnderlayColor");

    public string Line => Loc.T(line);
    public bool IsShown => m_Target > 0f;

    void Awake()
    {
        var go = new GameObject("Text");
        go.transform.SetParent(transform, false);
        m_Text = go.AddComponent<TextMeshPro>();
        if (font != null)
            m_Text.font = font;
        if (material != null)
        {
            m_Material = new Material(material);
            m_Text.fontSharedMaterial = m_Material;
        }
        m_Text.isRightToLeftText = true;
        m_Text.textWrappingMode = TextWrappingModes.NoWrap;
        m_Text.alignment = TextAlignmentOptions.Center;
        m_Text.fontSize = 1f;
        m_Text.richText = false;
        m_Text.raycastTarget = false;
        m_Renderer = m_Text.GetComponent<MeshRenderer>();
        m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Renderer.receiveShadows = false;
        // Hidden by the renderer, never by deactivating: TextMeshPro would lay the line out flat again on enable.
        m_Renderer.enabled = false;
    }

    // Another language chosen in the menu: the line is laid out again (in its new words and direction).
    void OnEnable() => Loc.Changed += Relayout;
    void OnDisable() => Loc.Changed -= Relayout;
    void Relayout() => m_Built = false;

    void OnDestroy()
    {
        if (m_Material != null)
            Destroy(m_Material);
    }

    /// <summary>Fades in (the fire is lit) or out, in the spirit's colour.</summary>
    public void Show(bool on, Color color)
    {
        m_Color = color;
        m_Target = on ? 1f : 0f;
    }

    /// <summary>Lays the line out flat once: the letter height decides the font size, unless the line would not fit
    /// round the ring (then the letters get smaller).</summary>
    void Build()
    {
        m_Built = true;
        m_Text.isRightToLeftText = Loc.RightToLeft;
        m_Text.text = Loc.T(line) + Separator;
        m_Text.fontSize = 10f;
        m_Text.ForceMeshUpdate();
        // Measured at size 10: the line's height (with the letters that hang below it, about 1.25 letter heights) and width.
        var bounds = m_Text.textBounds.size;
        float size = 10f * letterHeight * 1.25f / Mathf.Max(1e-4f, bounds.y);
        float width = Mathf.Max(0.01f, bounds.x) * size / 10f;
        float room = 2f * Mathf.PI * radius * fill;
        if (width > room)
            size *= room / width;
        m_Text.fontSize = size;
        m_Text.ForceMeshUpdate();
        var info = m_Text.textInfo;
        m_Flat = new Vector3[info.meshInfo.Length][];
        for (int m = 0; m < info.meshInfo.Length; m++)
            m_Flat[m] = info.meshInfo[m].vertices != null ? (Vector3[])info.meshInfo[m].vertices.Clone() : new Vector3[0];
        m_CharX = new float[info.characterCount];
        for (int i = 0; i < info.characterCount; i++)
        {
            var c = info.characterInfo[i];
            if (!c.isVisible)
                continue;
            int v = c.vertexIndex;
            var flat = m_Flat[c.materialReferenceIndex];
            m_CharX[i] = (flat[v].x + flat[v + 2].x) * 0.5f;
        }
    }

    void Update()
    {
        if (m_Text == null)
            return;
        m_Level = Mathf.MoveTowards(m_Level, m_Target, Time.deltaTime / Mathf.Max(0.05f, fadeSeconds));
        if (m_Level <= 0f)
        {
            SetVisible(false);
            return;
        }
        if (!m_Built)
            Build();
        SetVisible(true);
        // Hebrew is read from the right: the line comes in from the left. Other languages the other way round.
        m_Angle += (Loc.RightToLeft ? 1f : -1f) * Time.deltaTime * 360f / Mathf.Max(1f, turnSeconds);
        // Turning this way the front of the ring moves to the right: the following (left-hand) words come into view.
        transform.localRotation = Quaternion.Euler(0f, -m_Angle, 0f);
        Bend();
        if (m_Material != null)
        {
            float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 7f, 3.1f);
            var glow = new Color(m_Color.r, m_Color.g, m_Color.b, 0.75f * m_Level * flicker);
            m_Material.SetColor(s_UnderlayColor, glow);
            foreach (var sub in m_Text.GetComponentsInChildren<TMP_SubMesh>())
            {
                var fallback = sub.sharedMaterial;
                if (fallback != null && fallback.HasProperty(s_UnderlayColor))
                {
                    if (!fallback.IsKeywordEnabled("UNDERLAY_ON") && m_Material.IsKeywordEnabled("UNDERLAY_ON"))
                    {
                        // The fallback material copies the main one when made: make sure it glows the same.
                        fallback.EnableKeyword("UNDERLAY_ON");
                        foreach (var name in new[] { "_UnderlayOffsetX", "_UnderlayOffsetY", "_UnderlayDilate", "_UnderlaySoftness" })
                            if (m_Material.HasProperty(name) && fallback.HasProperty(name))
                                fallback.SetFloat(name, m_Material.GetFloat(name));
                    }
                    fallback.SetColor(s_UnderlayColor, glow);
                }
            }
        }
    }

    /// <summary>The text and its sub-meshes (letters from a fallback font have their own renderer).</summary>
    void SetVisible(bool on)
    {
        m_Renderer.enabled = on;
        foreach (var sub in m_Text.GetComponentsInChildren<TMP_SubMesh>(true))
            if (sub.renderer != null)
                sub.renderer.enabled = on;
    }

    /// <summary>Every letter onto the ring, upright, facing out; flickering and licking upwards like a flame.</summary>
    void Bend()
    {
        var info = m_Text.textInfo;
        if (m_Flat == null || info.meshInfo.Length < m_Flat.Length)
            return;
        for (int m = 0; m < m_Flat.Length; m++)
            if (info.meshInfo[m].vertices == null || info.meshInfo[m].vertices.Length < m_Flat[m].Length)
                return;
        float t = Time.time;
        var hot = Color.Lerp(m_Color, Color.white, 0.75f);
        for (int i = 0; i < info.characterCount; i++)
        {
            var c = info.characterInfo[i];
            if (!c.isVisible)
                continue;
            int v = c.vertexIndex;
            int mesh = c.materialReferenceIndex;
            var flatMesh = m_Flat[mesh];
            var bent = info.meshInfo[mesh].vertices;
            var colors = info.meshInfo[mesh].colors32;
            float theta = m_CharX[i] / radius;
            float s = Mathf.Sin(theta), co = Mathf.Cos(theta);
            var centre = new Vector3(s * radius, 0f, -co * radius);
            var tangent = new Vector3(co, 0f, s);
            float seed = i * 1.37f;
            float lick = 0.015f * Mathf.Sin(t * 5.3f + seed) + 0.01f * (Mathf.PerlinNoise(t * 3f, seed) - 0.5f);
            float stretch = 1f + 0.18f * Mathf.PerlinNoise(t * 4.5f, seed + 7f);
            float bright = Mathf.Clamp01(0.6f + 0.6f * Mathf.PerlinNoise(t * 6f, seed + 13f)) * m_Level;
            for (int k = 0; k < 4; k++)
            {
                var p = flatMesh[v + k];
                float dx = p.x - m_CharX[i];
                // The tops of the letters stretch up and sway, the feet stay put.
                bool top = k == 1 || k == 2;
                float y = p.y * (top ? stretch : 1f) + (top ? lick : 0f);
                float sway = top ? 0.012f * Mathf.Sin(t * 4.1f + seed * 2f) : 0f;
                bent[v + k] = centre + tangent * (dx + sway) + Vector3.up * y;
                var col = top ? m_Color : hot;
                colors[v + k] = new Color(col.r, col.g, col.b, bright);
            }
        }
        m_Text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
    }
}
