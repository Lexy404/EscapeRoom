using UnityEngine;

/// <summary>
/// Stage 6e: "WHICH WAY DO I TURN?" A small glowing gold arrow at the side of the player's view that points towards the thing the current task is
/// about (the fire bowl, the shield, the book, the gate...). It only shows when that thing is NOT in front of the player (more than about 40
/// degrees to the side), pulses gently, and disappears when the player looks towards it. It never points at the snake (looking at the snake is
/// the dangerous part of the puzzle).
///
/// It appears a few seconds after a task starts (so the player first reads the task), only while the player is inside the room and alive.
/// It is a flat picture drawn in front of the camera, with no collider, no light and no sound. Switch it off with "Show Arrow" = off.
/// What it points at comes from SnakeRoomQuests.GuideTarget (the current task).
/// </summary>
public class SnakeRoomGuideArrow : MonoBehaviour
{
    public bool showArrow = true;
    [Tooltip("The arrow appears this long (seconds) after the task started.")]
    public float delaySeconds = 3.5f;
    [Tooltip("Shown when the target is more than this many degrees to the side. Hidden again below 'Hide Below'.")]
    public float showAbove = 40f;
    public float hideBelow = 25f;
    [Tooltip("Distance in front of the eyes (metres) and how far to the side.")]
    public float distance = 1.6f;
    public float sideOffset = 0.8f;
    public float size = 0.16f;
    public Color colour = new Color(1f, 0.85f, 0.4f, 1f);

    SnakeRoomQuests m_Quests;
    SnakeRoomController m_Room;
    Transform m_Arrow;
    Material m_Mat;
    Texture2D m_Tex;
    float m_Alpha;
    bool m_Visible;
    int m_Step = -2;
    float m_StepSince;
    float m_Side = 1f;
    Vector3 m_Pos;
    bool m_HasPos;

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        var shader = Shader.Find("UI/Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("[SnakeRoom 6e] Direction arrow: no shader found (UI/Default), so there is no arrow.");
            enabled = false;
            return;
        }
        m_Tex = MakeArrowTexture();
        m_Mat = new Material(shader);
        m_Mat.mainTexture = m_Tex;
        m_Mat.renderQueue = 4000;
        if (m_Mat.HasProperty("unity_GUIZTestMode"))
            m_Mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);   // drawn on top of the room, never inside a wall

        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.name = "Stage6e_GuideArrow";
        go.transform.SetParent(transform, false);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m_Mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        m_Arrow = go.transform;
        m_Arrow.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (m_Mat != null) Destroy(m_Mat);
        if (m_Tex != null) Destroy(m_Tex);
    }

    void LateUpdate()
    {
        if (m_Arrow == null) return;
        if (m_Quests == null)
        {
            m_Quests = Object.FindFirstObjectByType<SnakeRoomQuests>(FindObjectsInactive.Include);
            if (m_Quests == null) return;
        }
        var cam = Camera.main;
        float dt = Time.deltaTime;

        int step = m_Quests.CurrentStep;
        if (step != m_Step)
        {
            m_Step = step;
            m_StepSince = Time.time;
            m_Visible = false;
        }

        Transform target = showArrow && cam != null && m_Room != null && m_Room.PlayerInside && !m_Room.IsDead ? m_Quests.GuideTarget : null;
        bool wantVisible = false;
        if (target != null && Time.time - m_StepSince >= delaySeconds)
        {
            Vector3 f = cam.transform.forward; f.y = 0f;
            Vector3 to = target.position - cam.transform.position; to.y = 0f;
            if (f.sqrMagnitude > 0.001f && to.sqrMagnitude > 0.01f)
            {
                float delta = Vector3.SignedAngle(f, to, Vector3.up);            // positive = the target is to the right
                float abs = Mathf.Abs(delta);
                if (abs > showAbove) m_Visible = true;
                else if (abs < hideBelow) m_Visible = false;
                if (abs > 8f) m_Side = delta >= 0f ? 1f : -1f;
                wantVisible = m_Visible;
            }
        }
        else
        {
            m_Visible = false;
        }

        m_Alpha = Mathf.MoveTowards(m_Alpha, wantVisible ? 1f : 0f, dt * 3f);
        bool on = m_Alpha > 0.01f && cam != null;
        if (m_Arrow.gameObject.activeSelf != on) m_Arrow.gameObject.SetActive(on);
        if (!on) { m_HasPos = false; return; }

        float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 5f);
        float nudge = 0.03f * Mathf.Sin(Time.time * 5f) * m_Side;                 // it "pushes" a little towards the way to turn
        Vector3 wanted = cam.transform.position + cam.transform.forward * distance + cam.transform.right * (m_Side * sideOffset + nudge) - cam.transform.up * 0.05f;
        m_Pos = m_HasPos ? Vector3.Lerp(m_Pos, wanted, 1f - Mathf.Exp(-14f * dt)) : wanted;
        m_HasPos = true;
        m_Arrow.position = m_Pos;
        m_Arrow.rotation = cam.transform.rotation;
        m_Arrow.localScale = new Vector3(size * pulse * m_Side, size * pulse, 1f);   // the picture points right; a negative x flips it to point left
        var c = colour;
        c.a = m_Alpha * 0.9f;
        m_Mat.color = c;
    }

    /// <summary>A soft arrow pointing right, drawn once into a small texture.</summary>
    static Texture2D MakeArrowTexture()
    {
        const int S = 128;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f;      // -1 .. 1, pointing towards +1
                float v = (y + 0.5f) / S * 2f - 1f;
                // a chevron ">": two thick strokes meeting at the right
                float d = Mathf.Abs(v) - (0.75f - (u + 0.55f) * 0.75f);        // distance (roughly) to the line v = +-(0.75 - 0.75 (u + 0.55))
                float stroke = 0.17f;
                float a = 1f - Mathf.SmoothStep(stroke * 0.55f, stroke, Mathf.Abs(d) * 0.8f);
                if (u < -0.6f || u > 0.75f) a = 0f;
                a = Mathf.Clamp01(a);
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }
}
