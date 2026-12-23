using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The radial spell menu around the wand's tip: one disc per slot on a ring (the first at the top, then
/// clockwise), the highlighted one framed in white. It travels with the player. Drawn on top of the world.
/// Built and driven by <see cref="Wand"/>.
/// </summary>
public class SpellMenu
{
    const float Radius = 0.115f;
    const float DiscSize = 0.06f;
    const float BackdropSize = 0.36f;
    const float Deadzone = 0.5f;

    // Draw order (HUD materials ignore depth; the queue decides what's on top; text is 4002).
    const int QueueBackdrop = 3996;
    const int QueueRing = 3997;
    const int QueueDisc = 3998;
    const int QueueDot = 3999;

    class Slot
    {
        public Transform transform;
        public Material ring, disc, dot;
        public TextMeshPro label, mark;
        public float scale = 1f;
    }

    readonly Wand m_Wand;
    readonly TMP_FontAsset m_Font;
    readonly Material m_FontMaterial, m_PanelMaterial;
    readonly string m_Hint;

    Transform m_Root;
    Material m_Backdrop;
    readonly List<Slot> m_Slots = new List<Slot>();
    Vector3 m_FromHead;   // menu centre relative to the head, in the player's (XR origin) space
    Vector3 m_Head;       // smoothed head position, same space
    int m_Highlight = -1;
    int m_Active = -1;
    float m_OpenTime;

    public bool IsOpen { get; private set; }

    public SpellMenu(Wand wand, TMP_FontAsset font, Material fontMaterial, Material panelMaterial, string hint)
    {
        m_Wand = wand;
        m_Font = font;
        m_FontMaterial = fontMaterial;
        m_PanelMaterial = panelMaterial;
        m_Hint = hint;
    }

    public void Open(int active)
    {
        if (m_Root == null || m_Slots.Count != m_Wand.MenuSlotCount)
            Build();
        m_Active = active;
        m_Highlight = active;

        // Around the tip, facing the player's eyes.
        var tip = m_Wand.Tip;
        var cam = Camera.main;
        var head = cam != null ? cam.transform.position : tip.position - tip.forward;
        var toHead = (head - tip.position).normalized;
        var centre = tip.position + toHead * 0.05f + Vector3.up * 0.03f;
        var body = m_Wand.transform.parent;
        m_Head = body.InverseTransformPoint(head);
        m_FromHead = body.InverseTransformPoint(centre) - m_Head;
        Follow(head);
        m_Root.gameObject.SetActive(true);
        m_OpenTime = Time.time;
        IsOpen = true;
        Refresh();
        Animate(1f);
    }

    /// <summary>
    /// Keeps the menu with the player. It rides on the XR origin, so stick movement and turns carry it along
    /// exactly; steps and leans in the real room are followed softly.
    /// </summary>
    public void Follow()
    {
        var cam = Camera.main;
        if (cam == null)
            return;
        var head = m_Wand.transform.parent.InverseTransformPoint(cam.transform.position);
        m_Head = Vector3.Lerp(m_Head, head, 1f - Mathf.Exp(-10f * Time.deltaTime));
        Follow(m_Wand.transform.parent.TransformPoint(m_Head));
    }

    void Follow(Vector3 head)
    {
        var centre = m_Wand.transform.parent.TransformPoint(m_Head + m_FromHead);
        m_Root.SetPositionAndRotation(centre, Quaternion.LookRotation(centre - head, Vector3.up));
    }

    /// <summary>The highlighted slot (-1 if none).</summary>
    public int Highlighted => m_Highlight;

    /// <summary>Returns the slot that was highlighted (-1 if none).</summary>
    public int Close()
    {
        IsOpen = false;
        if (m_Root != null)
            m_Root.gameObject.SetActive(false);
        return m_Highlight;
    }

    /// <summary>Called every frame while open with the right stick.</summary>
    public void Steer(Vector2 stick)
    {
        if (stick.magnitude > Deadzone)
        {
            // 0° at the top, clockwise.
            float angle = Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg;
            if (angle < 0f)
                angle += 360f;
            float step = 360f / m_Slots.Count;
            int index = Mathf.RoundToInt(angle / step) % m_Slots.Count;
            if (index != m_Highlight)
            {
                m_Highlight = index;
                Refresh();
                m_Wand.OnMenuHighlight();
            }
        }
        Animate(1f - Mathf.Exp(-14f * Time.deltaTime));
    }

    public void Destroy()
    {
        if (m_Root != null)
            Object.Destroy(m_Root.gameObject);
    }

    // ---------------------------------------------------------------- visuals

    void Refresh()
    {
        var spells = m_Wand.Spells;
        for (int i = 0; i < m_Slots.Count; i++)
        {
            var slot = m_Slots[i];
            var spell = i < spells.Count ? spells[i] : null;
            bool known = spell != null && spell.Unlocked;
            bool highlighted = i == m_Highlight;
            bool active = i == m_Active;

            var c = known ? spell.Color : new Color(0.5f, 0.5f, 0.55f);
            slot.disc.color = known ? new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.35f, 0.92f) : new Color(0.08f, 0.08f, 0.1f, 0.85f);
            slot.dot.color = known ? new Color(c.r, c.g, c.b, 0.95f) : new Color(0f, 0f, 0f, 0f);
            slot.ring.color = highlighted ? new Color(1f, 1f, 1f, 0.95f)
                : active ? new Color(1f, 0.82f, 0.45f, 0.9f)
                : new Color(1f, 0.82f, 0.45f, known ? 0.35f : 0.15f);
            slot.mark.gameObject.SetActive(!known);
            slot.label.text = known ? spell.MenuName : "";
            slot.label.color = highlighted ? Color.white : new Color(0.9f, 0.88f, 0.82f, 0.85f);
        }
    }

    void Animate(float k)
    {
        float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - m_OpenTime) / 0.15f));
        m_Root.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, open);
        for (int i = 0; i < m_Slots.Count; i++)
        {
            var slot = m_Slots[i];
            float target = i == m_Highlight ? 1.3f : 1f;
            slot.scale = Mathf.Lerp(slot.scale, target, k);
            slot.transform.localScale = Vector3.one * slot.scale;
        }
    }

    void Build()
    {
        Destroy();
        m_Slots.Clear();
        m_Root = new GameObject("SpellMenu").transform;
        var circle = GameHUD.CircleTexture();
        var ring = GameHUD.RingTexture(0.12f);

        m_Backdrop = MakeMaterial(circle, QueueBackdrop);
        m_Backdrop.color = new Color(0.02f, 0.03f, 0.06f, 0.6f);
        Wand.CreateQuad("Backdrop", m_Root, m_Backdrop).transform.localScale = Vector3.one * BackdropSize;

        int count = m_Wand.MenuSlotCount;
        for (int i = 0; i < count; i++)
        {
            float angle = i * 360f / count * Mathf.Deg2Rad;
            var slot = new Slot();
            slot.transform = new GameObject("Slot" + i).transform;
            slot.transform.SetParent(m_Root, false);
            // Clockwise from the top as seen by the player (the root faces away from them: +x is their right).
            slot.transform.localPosition = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f) * Radius;
            slot.ring = MakeMaterial(ring, QueueRing);
            slot.disc = MakeMaterial(circle, QueueDisc);
            slot.dot = MakeMaterial(circle, QueueDot);
            Wand.CreateQuad("Ring", slot.transform, slot.ring).transform.localScale = Vector3.one * (DiscSize + 0.008f);
            Wand.CreateQuad("Disc", slot.transform, slot.disc).transform.localScale = Vector3.one * DiscSize;
            Wand.CreateQuad("Dot", slot.transform, slot.dot).transform.localScale = Vector3.one * DiscSize * 0.35f;
            slot.mark = CreateText("Mark", slot.transform, 0.32f, false);
            slot.mark.text = "?";
            slot.mark.color = new Color(0.6f, 0.6f, 0.65f);
            slot.label = CreateText("Label", slot.transform, 0.15f, true);
            slot.label.transform.localPosition = new Vector3(0f, -DiscSize * 0.5f - 0.012f, 0f);
            m_Slots.Add(slot);
        }

        // Under the ring, clear of the spells' names.
        var hint = CreateText("Hint", m_Root, 0.13f, true);
        hint.text = Loc.T(m_Hint);
        hint.color = new Color(0.95f, 0.85f, 0.6f);
        hint.transform.localPosition = new Vector3(0f, -BackdropSize * 0.5f - 0.015f, 0f);
        m_Root.gameObject.SetActive(false);
    }

    Material MakeMaterial(Texture texture, int queue)
    {
        var m = m_PanelMaterial != null ? new Material(m_PanelMaterial) : new Material(Shader.Find("EscapeRoom/HUDPanel"));
        m.mainTexture = texture;
        m.renderQueue = queue;
        return m;
    }

    TextMeshPro CreateText(string name, Transform parent, float size, bool rightToLeft)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshPro>();
        if (m_Font != null)
            text.font = m_Font;
        if (m_FontMaterial != null)
            text.fontSharedMaterial = m_FontMaterial;
        text.isRightToLeftText = rightToLeft && Loc.RightToLeft;
        text.richText = false;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta = new Vector2(0.2f, 0.05f);
        text.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return text;
    }
}
