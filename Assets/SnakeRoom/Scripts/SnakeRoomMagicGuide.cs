using UnityEngine;

/// <summary>
/// Stage 6f: MAGIC SPARKS THAT SHOW THE WAY (replaces the yellow arrow card of 6e).
/// While a task is on (light the fire bowl, put out the green flames, move the shield, aim at the eyes, read the book, leave through the gate),
/// a few glowing blue-white sparks with soft tails flow out in front of the player, along a gentle curve, towards the thing the task is about,
/// and the thing itself shimmers: a little golden glow with sparkles that rise and swirl around it. When the thing is behind or beside the player,
/// the sparks start at the edge of the view on that side and curve towards it, so turning towards the sparks is the right move.
///
/// It waits a few seconds after the task appeared (so the player first reads the task), only while the player is inside the room and alive,
/// fades in and out softly, and never points at the snake (looking at it is the dangerous part of the puzzle).
/// Everything is ONE small mesh of flat glowing dots (at most about 150) drawn with the room's own additive shader "SnakeRoom/Flame" (made by maths,
/// no picture files). No collider, no light, no sound, no new objects per frame. Switch it off with "Show Guide" = off.
/// What it points at comes from SnakeRoomQuests.GuideTarget (the current task), exactly as the old arrow did.
/// </summary>
public class SnakeRoomMagicGuide : MonoBehaviour
{
    public bool showGuide = true;
    [Tooltip("Stage 8: the sparks are only a HINT. They appear this long (seconds) after the task started, i.e. after this much time without progress (the clock starts again with every new task). Stage 8 sets 30.")]
    public float delaySeconds = 2.5f;
    [Tooltip("Stage 8: size of everything the guide draws (1 = the old size). Stage 8 sets 0.55: small, quiet sparks.")]
    [Range(0.2f, 1.5f)] public float sizeScale = 1f;
    [Tooltip("Colour of the flowing sparks.")]
    public Color streamColour = new Color(0.55f, 0.85f, 1f, 1f);
    [Tooltip("Colour of the glow and the rising sparkles round the target.")]
    public Color auraColour = new Color(1f, 0.82f, 0.4f, 1f);
    [Tooltip("How fast the sparks flow (metres per second).")]
    public float streamSpeed = 2.4f;
    [Tooltip("The sparks show at most this much of the way (metres) from the player.")]
    public float maxStreamLength = 8f;
    [Tooltip("Distance between two flowing sparks (metres).")]
    public float sparkGap = 1.5f;
    [Tooltip("The flowing sparks are hidden when the player is closer than this to the target (metres).")]
    public float hideStreamWithin = 1.8f;
    [Tooltip("Overall brightness of the additive dots (the shader's own Brightness).")]
    public float brightness = 1.6f;

    const int MaxQuads = 192;
    const int CurveSamples = 28;

    SnakeRoomQuests m_Quests;
    SnakeRoomController m_Room;
    Camera m_Cam;
    GameObject m_Go;
    Mesh m_Mesh;
    Material m_Mat;
    Texture2D m_FallbackTex;
    MeshRenderer m_Renderer;

    Vector3[] m_Verts = new Vector3[MaxQuads * 4];
    Vector2[] m_Uvs = new Vector2[MaxQuads * 4];
    Color[] m_Cols = new Color[MaxQuads * 4];
    int[] m_Tris = new int[MaxQuads * 6];
    int m_N;
    Vector3 m_Right, m_Up;

    readonly Vector3[] m_Curve = new Vector3[CurveSamples + 1];
    readonly float[] m_CurveLen = new float[CurveSamples + 1];

    int m_Step = -2;
    float m_StepSince;
    float m_Level;           // 0..1 fade of everything
    Vector3 m_SmoothAim;
    bool m_HasAim;
    bool m_Ok;

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room != null)
            m_Room.RoomReset += OnRoomReset;            // stage 8: after a petrify the 30 s of the hint start again
        var shader = Shader.Find("SnakeRoom/Flame");
        bool flameShader = shader != null;
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("[SnakeRoom 6f] Magic guide: no shader found (SnakeRoom/Flame), so there are no guide sparks.");
            enabled = false;
            return;
        }
        m_Mat = new Material(shader);
        if (flameShader)
        {
            m_Mat.SetFloat("_Round", 1f);
            m_Mat.SetFloat("_Soft", 1.7f);
            m_Mat.SetFloat("_Intensity", brightness);
            m_Mat.SetColor("_Color", Color.white);
        }
        else
        {
            // fallback: a soft round dot picture (normal transparent blending)
            m_FallbackTex = MakeDot();
            m_Mat.mainTexture = m_FallbackTex;
        }
        m_Mat.renderQueue = 3100;

        for (int q = 0; q < MaxQuads; q++)
        {
            int v = q * 4, t = q * 6;
            m_Tris[t] = v; m_Tris[t + 1] = v + 2; m_Tris[t + 2] = v + 1;
            m_Tris[t + 3] = v; m_Tris[t + 4] = v + 3; m_Tris[t + 5] = v + 2;
            m_Uvs[v] = new Vector2(0, 0); m_Uvs[v + 1] = new Vector2(1, 0); m_Uvs[v + 2] = new Vector2(1, 1); m_Uvs[v + 3] = new Vector2(0, 1);
        }

        m_Mesh = new Mesh { name = "Stage6f_MagicGuide" };
        m_Mesh.MarkDynamic();
        m_Go = new GameObject("Stage6f_MagicGuide");           // no parent, no movement: the vertices are written in world space
        m_Go.hideFlags = HideFlags.DontSave;
        m_Go.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
        m_Renderer = m_Go.AddComponent<MeshRenderer>();
        m_Renderer.sharedMaterial = m_Mat;
        m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Renderer.receiveShadows = false;
        m_Renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        m_Renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        m_Renderer.allowOcclusionWhenDynamic = false;
        m_Renderer.enabled = false;
        m_Ok = true;
    }

    void OnRoomReset(bool teleported)
    {
        m_StepSince = Time.time;
        m_HasAim = false;
    }

    void OnDestroy()
    {
        if (m_Room != null)
            m_Room.RoomReset -= OnRoomReset;
        if (m_Go != null) Destroy(m_Go);
        if (m_Mesh != null) Destroy(m_Mesh);
        if (m_Mat != null) Destroy(m_Mat);
        if (m_FallbackTex != null) Destroy(m_FallbackTex);
    }

    void LateUpdate()
    {
        if (!m_Ok) return;
        if (m_Quests == null)
        {
            m_Quests = Object.FindFirstObjectByType<SnakeRoomQuests>(FindObjectsInactive.Include);
            if (m_Quests == null) return;
        }
        m_Cam = Camera.main;
        float dt = Time.deltaTime;

        int step = m_Quests.CurrentStep;
        if (step != m_Step)
        {
            m_Step = step;
            m_StepSince = Time.time;
            m_HasAim = false;
        }

        Transform target = showGuide && m_Cam != null && m_Room != null && m_Room.PlayerInside && !m_Room.IsDead ? m_Quests.GuideTarget : null;
        bool want = target != null && Time.time - m_StepSince >= delaySeconds;
        m_Level = Mathf.MoveTowards(m_Level, want ? 1f : 0f, dt / (want ? 1.2f : 0.5f));
        if (m_Level <= 0.01f || target == null)
        {
            if (m_Renderer.enabled) m_Renderer.enabled = false;
            return;
        }

        Vector3 aim = AimOf(target, m_Step);
        m_SmoothAim = m_HasAim ? Vector3.Lerp(m_SmoothAim, aim, 1f - Mathf.Exp(-10f * dt)) : aim;
        m_HasAim = true;
        aim = m_SmoothAim;

        m_N = 0;
        m_Right = m_Cam.transform.right;
        m_Up = m_Cam.transform.up;
        float t = Time.time;

        Vector3 camPos = m_Cam.transform.position;
        Vector3 toAimFlat = aim - camPos; toAimFlat.y = 0f;
        float flatDist = toAimFlat.magnitude;

        DrawAura(aim, t, m_Level, m_Step == 6 ? 0.75f : (m_Step == 5 ? 0.4f : 0.38f));
        if (flatDist > hideStreamWithin)
            DrawStream(camPos, aim, toAimFlat / flatDist, t, m_Level);

        Upload();
    }

    // ---------------------------------------------------------------- where the target is

    Vector3 AimOf(Transform target, int step)
    {
        var bowl = target.GetComponentInParent<FireBowl>();
        if (bowl != null)
            return bowl.AimPoint;
        if (m_Room != null && target == m_Room.gate)
        {
            // the doorway: the gate rises when it opens, the sparks keep pointing at the doorway
            Vector3 local = m_Room.transform.InverseTransformPoint(target.position);
            local.y = Mathf.Min(local.y, 1.5f);
            return m_Room.transform.TransformPoint(local);
        }
        if (m_Room != null && target == m_Room.book)
            return target.position + Vector3.up * 0.35f;
        var st = target.GetComponent<SpellTarget>();
        if (st != null)
            return st.AimCenter;
        return target.position;
    }

    // ---------------------------------------------------------------- drawing

    void Quad(Vector3 p, float size, Color c)
    {
        if (m_N >= MaxQuads || c.a < 0.004f)
            return;
        size *= sizeScale;                          // stage 8
        int v = m_N * 4;
        Vector3 r = m_Right * size, u = m_Up * size;
        m_Verts[v] = p - r - u;
        m_Verts[v + 1] = p + r - u;
        m_Verts[v + 2] = p + r + u;
        m_Verts[v + 3] = p - r + u;
        m_Cols[v] = m_Cols[v + 1] = m_Cols[v + 2] = m_Cols[v + 3] = c;
        m_N++;
    }

    static Color Tint(Color c, float alpha) { c.a = Mathf.Clamp01(alpha); return c; }

    /// <summary>A golden glow with sparkles that rise and swirl round the target.</summary>
    void DrawAura(Vector3 centre, float t, float level, float radius)
    {
        float pulse = 0.85f + 0.15f * Mathf.Sin(t * 2.6f);
        Quad(centre, (0.55f + 0.1f * Mathf.Sin(t * 2.1f)) * (radius / 0.38f), Tint(auraColour, 0.28f * level * pulse));
        Quad(centre, 0.2f * (radius / 0.38f), Tint(Color.white, 0.35f * level * pulse));
        const int N = 22;
        for (int i = 0; i < N; i++)
        {
            float phase = i / (float)N;
            float rise = Mathf.Repeat(t * 0.32f + phase * 1.7f, 1f);                  // 0..1, it rises and starts again
            float angle = (t * 0.9f + phase * 6.2832f * 3f);
            float rad = (radius * (0.55f + 0.45f * Mathf.Sin(rise * Mathf.PI)) + 0.05f * Mathf.Sin(t * 3f + i)) * sizeScale;
            Vector3 p = centre + new Vector3(Mathf.Cos(angle) * rad, (-0.25f + rise * (radius * 3.2f)) * sizeScale, Mathf.Sin(angle) * rad);
            float a = Mathf.Sin(rise * Mathf.PI);
            a *= a;
            Quad(p, 0.035f + 0.03f * Mathf.Sin(t * 5f + i * 1.7f) * 0.5f + 0.02f, Tint(i % 3 == 0 ? Color.white : auraColour, 0.9f * a * level));
        }
    }

    /// <summary>Sparks with soft tails that flow from the player towards the target along a curve.</summary>
    void DrawStream(Vector3 camPos, Vector3 aim, Vector3 toAimDir, float t, float level)
    {
        Vector3 camFwd = m_Cam.transform.forward; camFwd.y = 0f;
        if (camFwd.sqrMagnitude < 0.001f) return;
        camFwd.Normalize();
        float ang = Vector3.SignedAngle(camFwd, toAimDir, Vector3.up);               // + = the target is to the right
        // start in front of the player, towards the target, but never further than the edge of the view
        Vector3 startDir = Quaternion.AngleAxis(Mathf.Clamp(ang, -38f, 38f), Vector3.up) * camFwd;
        Vector3 s = camPos + startDir * 0.9f + Vector3.down * 0.55f;
        Vector3 e = aim - toAimDir * 0.4f;
        Vector3 ctrl = s + startDir * Mathf.Min(2.6f, Vector3.Distance(s, e) * 0.5f) + Vector3.up * 0.25f;

        // sample the curve (a quadratic Bezier) and measure it, so the sparks flow at an even speed
        float total = 0f;
        for (int i = 0; i <= CurveSamples; i++)
        {
            float u = i / (float)CurveSamples;
            float w = 1f - u;
            m_Curve[i] = w * w * s + 2f * w * u * ctrl + u * u * e;
            if (i > 0) total += Vector3.Distance(m_Curve[i], m_Curve[i - 1]);
            m_CurveLen[i] = total;
        }
        float L = Mathf.Min(total, Mathf.Max(2f, maxStreamLength));
        if (L < 1f) return;

        float facing = Mathf.Abs(ang) < 12f ? 0.7f : 1f;                              // a little calmer when the target is straight ahead
        float gap = Mathf.Max(0.6f, sparkGap);
        int count = Mathf.Max(1, Mathf.CeilToInt(L / gap));
        float period = gap * count;
        for (int k = 0; k < count; k++)
        {
            float head = Mathf.Repeat(t * streamSpeed + k * gap, period);
            for (int j = 0; j < 7; j++)
            {
                float sd = head - j * 0.12f;
                if (sd < 0f || sd > L) continue;
                float fade = Mathf.SmoothStep(0f, 1f, sd / 0.5f) * (1f - Mathf.SmoothStep(L - 1.2f, L, sd));
                float tail = 1f - j / 7f;
                Vector3 p = PointAt(sd);
                p += m_Right * (Mathf.Sin(sd * 4f + t * 3f) * 0.035f) + m_Up * (Mathf.Cos(sd * 3.3f + t * 2.4f) * 0.03f);
                float size = (j == 0 ? 0.085f : 0.07f) * (0.5f + 0.5f * tail);
                Color c = j == 0 ? Color.Lerp(streamColour, Color.white, 0.6f) : streamColour;
                Quad(p, size, Tint(c, (j == 0 ? 1f : 0.75f * tail * tail) * fade * level * facing));
                if (j == 0)
                    Quad(p, size * 3.2f, Tint(streamColour, 0.18f * fade * level * facing));          // soft halo round the head
            }
        }
    }

    Vector3 PointAt(float distance)
    {
        for (int i = 1; i <= CurveSamples; i++)
        {
            if (m_CurveLen[i] >= distance)
            {
                float span = Mathf.Max(0.0001f, m_CurveLen[i] - m_CurveLen[i - 1]);
                return Vector3.Lerp(m_Curve[i - 1], m_Curve[i], (distance - m_CurveLen[i - 1]) / span);
            }
        }
        return m_Curve[CurveSamples];
    }

    void Upload()
    {
        if (m_N == 0)
        {
            if (m_Renderer.enabled) m_Renderer.enabled = false;
            return;
        }
        m_Mesh.Clear();
        m_Mesh.SetVertices(m_Verts, 0, m_N * 4);
        m_Mesh.SetUVs(0, m_Uvs, 0, m_N * 4);
        m_Mesh.SetColors(m_Cols, 0, m_N * 4);
        m_Mesh.SetTriangles(m_Tris, 0, m_N * 6, 0, true);
        if (!m_Renderer.enabled) m_Renderer.enabled = true;
    }

    /// <summary>Only used if the room's own shader is missing: a soft round dot.</summary>
    static Texture2D MakeDot()
    {
        const int S = 32;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - (u * u + v * v)), 1.6f);
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }
}
