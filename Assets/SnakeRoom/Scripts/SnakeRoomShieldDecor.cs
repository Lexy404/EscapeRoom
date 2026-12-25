using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stage 6d: the shield's ancient metal frame, and a better pedestal. DECORATION ONLY: no colliders, nothing the puzzle reads.
///
/// Why it is built while the game starts (and not by the editor tool, as in 6c): the 6c frame did not show up in the test, and the likely reasons
/// (the size of the disc was only guessed, and the decoration was parented to the squashed disc object) can't be checked from here. So now:
///   - the radius and thickness of the disc are MEASURED from the shield's own mesh and scale, and the whole frame is scaled to them;
///   - the frame hangs on its own object that simply copies the shield's position and rotation every frame (LateUpdate), so it flies, turns and
///     aims exactly with the shield (Leviosa, the aiming tilt, the landing) without ever touching the shield's scale, mesh, collider or material;
///   - the mirror face (the disc itself, the stencil patch used for the snake's reflection, the collider) is not touched at all. The frame's inner
///     edge sits just outside the mirror patch (the patch is 85% of the disc).
/// The materials use the room's own shader (SnakeRoom/FireLit) with a little "self light", so the metal can be seen even in the dark room.
/// If anything is missing the console says so (look for "[SnakeRoom 6d]").
/// </summary>
public class SnakeRoomShieldDecor : MonoBehaviour
{
    public ShieldTarget shield;
    [Tooltip("The pedestal object (named ShieldPedestal, with a child called Pillar).")]
    public Transform pedestal;
    [Tooltip("The room's shader SnakeRoom/FireLit (kept as a reference so the headset build always includes it).")]
    public Shader litShader;
    public Texture2D metalTexture;
    public Texture2D scaleTexture;
    [Tooltip("Build the frame / the pedestal decoration.")]
    public bool buildShieldFrame = true;
    public bool buildPedestalDecor = true;

    Transform m_Frame;
    Material m_Bronze, m_Gold, m_Snake, m_Eye;
    float m_Radius;

    void Start()
    {
        if (litShader == null) litShader = Shader.Find("SnakeRoom/FireLit");
        if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
        MakeMaterials();
        if (buildShieldFrame) BuildFrame();
        if (buildPedestalDecor) BuildPedestal();
    }

    void LateUpdate()
    {
        if (m_Frame != null && shield != null)
            m_Frame.SetPositionAndRotation(shield.transform.position, shield.transform.rotation);
    }

    void OnDestroy()
    {
        foreach (var m in new[] { m_Bronze, m_Gold, m_Snake, m_Eye })
            if (m != null) Destroy(m);
    }

    // ---------------------------------------------------------------- materials

    Material Lit(Color colour, Color selfLight, Texture2D tex, Vector2 tiling)
    {
        var m = new Material(litShader);
        m.SetColor("_BaseColor", colour);
        if (m.HasProperty("_Color")) m.SetColor("_Color", colour);
        if (m.HasProperty("_SelfLight")) m.SetColor("_SelfLight", selfLight);
        if (m.HasProperty("_FadeDuration")) m.SetFloat("_FadeDuration", 0.01f);
        if (m.HasProperty("_FadeDistance")) m.SetVector("_FadeDistance", new Vector4(1000f, 1001f, 0f, 0f));
        if (tex != null)
        {
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", tiling);
        }
        return m;
    }

    void MakeMaterials()
    {
        // dark old bronze, but bright enough to read in the dark (self light), worn gold, green-grey serpent scales, glowing amber eyes
        m_Bronze = Lit(new Color(1.0f, 0.86f, 0.7f), new Color(0.10f, 0.075f, 0.045f), metalTexture, new Vector2(3f, 1f));
        m_Gold = Lit(new Color(1f, 0.74f, 0.28f), new Color(0.16f, 0.11f, 0.035f), null, Vector2.one);
        m_Snake = Lit(new Color(0.55f, 0.75f, 0.5f), new Color(0.045f, 0.07f, 0.04f), scaleTexture, new Vector2(8f, 1f));
        m_Eye = Lit(new Color(1f, 0.85f, 0.2f), new Color(1.1f, 0.85f, 0.15f), null, Vector2.one);
    }

    // ---------------------------------------------------------------- the shield frame

    void BuildFrame()
    {
        if (shield == null) { Debug.LogWarning("[SnakeRoom 6d] Shield decor: no shield set."); return; }
        var mf = shield.GetComponent<MeshFilter>();
        Vector3 lossy = shield.transform.lossyScale;
        float halfThick = 0.04f;
        if (mf != null && mf.sharedMesh != null)
        {
            var b = mf.sharedMesh.bounds;
            m_Radius = Mathf.Max(b.extents.x * lossy.x, b.extents.z * lossy.z);
            halfThick = b.extents.y * lossy.y;
        }
        if (m_Radius < 0.05f) m_Radius = 0.45f;
        const float design = 0.445f;                         // the radius the shapes below were drawn for
        float k = m_Radius / design;
        float h = Mathf.Max(0.125f * k, halfThick + 0.065f * k);       // how far the frame stands out from the disc on each side

        var go = new GameObject("Stage6d_ShieldFrame");
        go.transform.SetParent(transform, false);
        m_Frame = go.transform;
        m_Frame.SetPositionAndRotation(shield.transform.position, shield.transform.rotation);

        float s = k;
        var profile = new[]
        {
            P(0.435f * s, -0.05f * s), P(0.46f * s, -h * 0.76f), P(0.52f * s, -h), P(0.60f * s, -h * 0.86f), P(0.66f * s, -h * 0.5f), P(0.69f * s, 0f),
            P(0.66f * s, h * 0.5f), P(0.60f * s, h * 0.86f), P(0.52f * s, h), P(0.46f * s, h * 0.76f), P(0.435f * s, 0.05f * s), P(0.435f * s, -0.05f * s)
        };
        Add(m_Frame, "Frame", Lathe(profile, 64), m_Bronze);
        foreach (float side in new[] { -1f, 1f })
        {
            var bezel = Add(m_Frame, "Bezel", Torus(0.45f * s, 0.011f * s, 64, 8), m_Gold);
            bezel.transform.localPosition = new Vector3(0f, side * (h * 0.74f), 0f);
        }
        var stud = Lathe(new[] { P(0f, 0f), P(0.03f * s, 0f), P(0.036f * s, 0.014f * s), P(0.026f * s, 0.03f * s), P(0f, 0.036f * s) }, 10);
        var tooth = Box(0.05f * s, 0.07f * s, 0.035f * s);
        var diamond = Box(0.04f * s, 0.012f * s, 0.04f * s);
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * 6.2832f + (side > 0 ? 0f : 0.26f);
                var st = Add(m_Frame, "Stud", stud, m_Gold);
                st.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.5f * s, side * h * 0.99f, Mathf.Sin(a) * 0.5f * s);
                st.transform.localRotation = side > 0 ? Quaternion.identity : Quaternion.Euler(180f, 0f, 0f);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8f * 6.2832f;
                var d = Add(m_Frame, "Rune", diamond, m_Gold);
                d.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.64f * s, side * h * 0.82f, Mathf.Sin(a) * 0.64f * s);
                d.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 45f, 0f);
            }
        }
        for (int i = 0; i < 24; i++)
        {
            float a = i / 24f * 6.2832f;
            var t = Add(m_Frame, "Tooth", tooth, m_Bronze);
            t.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.70f * s, 0f, Mathf.Sin(a) * 0.70f * s);
            t.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
        }
        // a serpent coiled round each face of the frame, biting its own tail (the head has two glowing amber eyes)
        foreach (float side in new[] { -1f, 1f })
        {
            var path = new List<Vector3>();
            const int steps = 120;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float a = t * 6.2832f * 0.97f + (side > 0 ? 0f : 3.1f);
                float r = (0.585f + 0.03f * Mathf.Sin(a * 5f)) * s;
                float y = side * (h * 0.97f + 0.014f * s * Mathf.Sin(a * 5f + 1.3f));
                path.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
            }
            Add(m_Frame, "Serpent", Tube(path, 0.046f * s, 0.02f * s, 8), m_Snake);
            AddSerpentHead(m_Frame, path[0] - (path[1] - path[0]).normalized * 0.02f * s, (path[1] - path[0]).normalized, new Vector3(0f, side, 0f), 0.085f * s, 0.06f * s, 0.13f * s);
        }
        Debug.Log("[SnakeRoom 6d] Shield frame built: disc radius " + m_Radius.ToString("0.000") + " m, frame stands out " + h.ToString("0.000") + " m on each side.");
    }

    // ---------------------------------------------------------------- the pedestal

    void BuildPedestal()
    {
        if (pedestal == null) { Debug.LogWarning("[SnakeRoom 6d] Shield decor: no pedestal set (skipped)."); return; }
        var pillar = pedestal.Find("Pillar");
        var rend = pillar != null ? pillar.GetComponent<Renderer>() : null;
        if (rend == null) { Debug.LogWarning("[SnakeRoom 6d] Shield decor: the pedestal has no 'Pillar' renderer (skipped)."); return; }
        Bounds b = rend.bounds;
        float h = b.size.y;
        float rad = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z), 0.15f, 0.5f);
        var holder = new GameObject("Stage6d_PedestalDecor").transform;
        holder.SetParent(pedestal, true);
        holder.position = new Vector3(b.center.x, b.min.y, b.center.z);
        holder.rotation = Quaternion.identity;
        float s = rad / 0.30f;                                        // the shapes were drawn for a column of radius 0.30
        var ring = Torus(0.31f * s, 0.035f * s, 40, 8);
        foreach (float f in new[] { 0.3f, 0.62f })
            Add(holder, "Ring", ring, m_Bronze).transform.localPosition = new Vector3(0f, h * f, 0f);
        var crown = Lathe(new[] { P(0.28f * s, 0f), P(0.46f * s, 0.03f), P(0.5f * s, 0.07f), P(0.46f * s, 0.1f), P(0.3f * s, 0.09f), P(0.28f * s, 0f) }, 40);
        Add(holder, "Crown", crown, m_Bronze).transform.localPosition = new Vector3(0f, h - 0.09f, 0f);
        Add(holder, "CrownGold", Torus(0.46f * s, 0.014f, 40, 6), m_Gold).transform.localPosition = new Vector3(0f, h, 0f);
        for (int n = 0; n < 3; n++)
        {
            var path = new List<Vector3>();
            const int steps = 60;
            float phase = n * 2.0944f;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float a = phase + t * 6.2832f * 1.15f;
                float r = (0.30f + 0.012f * Mathf.Sin(t * 18f)) * s;
                path.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(h * 0.12f, h - 0.14f, t), Mathf.Sin(a) * r));
            }
            Add(holder, "Serpent", Tube(path, 0.04f, 0.055f, 8), m_Snake);
            Vector3 hp = path[path.Count - 1];
            Vector3 outward = new Vector3(hp.x, 0f, hp.z).normalized;
            AddSerpentHead(holder, hp + outward * 0.05f + Vector3.up * 0.03f, outward, Vector3.up, 0.1f, 0.075f, 0.16f);
        }
        Debug.Log("[SnakeRoom 6d] Pedestal decoration built (column radius " + rad.ToString("0.00") + " m, height " + h.ToString("0.00") + " m).");
    }

    void AddSerpentHead(Transform parent, Vector3 pos, Vector3 forward, Vector3 up, float w, float hgt, float len)
    {
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(head.GetComponent<Collider>());
        head.name = "SerpentHead";
        head.transform.SetParent(parent, false);
        head.transform.localPosition = pos;
        head.transform.localRotation = Quaternion.LookRotation(forward, up);
        head.transform.localScale = new Vector3(w, hgt, len);
        Setup(head.GetComponent<Renderer>(), m_Snake);
        foreach (float e in new[] { -1f, 1f })
        {
            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(eye.GetComponent<Collider>());
            eye.name = "Eye";
            eye.transform.SetParent(head.transform, false);
            eye.transform.localPosition = new Vector3(e * 0.36f, 0.3f, 0.3f);
            eye.transform.localScale = Vector3.one * 0.2f;
            Setup(eye.GetComponent<Renderer>(), m_Eye);
        }
    }

    // ---------------------------------------------------------------- meshes (made while the game starts; a few thousand triangles in all)

    static Vector2 P(float r, float y) { return new Vector2(r, y); }

    static void Setup(Renderer r, Material m)
    {
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    static GameObject Add(Transform parent, string name, Mesh mesh, Material mat)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        Setup(g.AddComponent<MeshRenderer>(), mat);
        return g;
    }

    // Turns a profile (radius, height) round the y axis. The profile goes counter-clockwise in (radius, height): the outside is the front.
    static Mesh Lathe(Vector2[] pts, int seg)
    {
        var vs = new List<Vector3>(); var uvs = new List<Vector2>(); var ts = new List<int>();
        float v0 = 0f;
        for (int s = 0; s < pts.Length - 1; s++)
        {
            Vector2 a = pts[s], b = pts[s + 1];
            float len = (b - a).magnitude;
            int baseIdx = vs.Count;
            for (int j = 0; j <= seg; j++)
            {
                float ang = j / (float)seg * 6.2832f, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                vs.Add(new Vector3(a.x * cs, a.y, a.x * sn)); uvs.Add(new Vector2(j / (float)seg * 2f, v0));
                vs.Add(new Vector3(b.x * cs, b.y, b.x * sn)); uvs.Add(new Vector2(j / (float)seg * 2f, v0 + len));
            }
            v0 += len;
            for (int j = 0; j < seg; j++)
            {
                int i0 = baseIdx + j * 2;
                ts.AddRange(new[] { i0, i0 + 1, i0 + 2, i0 + 2, i0 + 1, i0 + 3 });
            }
        }
        var m = new Mesh();
        m.SetVertices(vs); m.SetUVs(0, uvs); m.SetTriangles(ts, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Mesh Torus(float R, float r, int major, int minor)
    {
        var pts = new Vector2[minor + 1];
        for (int i = 0; i <= minor; i++)
        {
            float a = -1.5708f + i / (float)minor * 6.2832f;
            pts[i] = new Vector2(R + Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }
        return Lathe(pts, major);
    }

    static Mesh Box(float x, float y, float z)
    {
        float hx = x * 0.5f, hy = y * 0.5f, hz = z * 0.5f;
        var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var ts = new List<int>();
        void Face(Vector3 n, Vector3 u, Vector3 v)
        {
            int i = vs.Count;
            Vector3 c = n;
            vs.Add(Vector3.Scale(c - u - v, new Vector3(hx, hy, hz))); vs.Add(Vector3.Scale(c - u + v, new Vector3(hx, hy, hz)));
            vs.Add(Vector3.Scale(c + u + v, new Vector3(hx, hy, hz))); vs.Add(Vector3.Scale(c + u - v, new Vector3(hx, hy, hz)));
            for (int k = 0; k < 4; k++) ns.Add(n);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
            ts.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });     // clockwise seen from outside (u x v = n)
        }
        Face(Vector3.right, Vector3.up, Vector3.forward);
        Face(Vector3.left, Vector3.forward, Vector3.up);
        Face(Vector3.up, Vector3.forward, Vector3.right);
        Face(Vector3.down, Vector3.right, Vector3.forward);
        Face(Vector3.forward, Vector3.right, Vector3.up);
        Face(Vector3.back, Vector3.up, Vector3.right);
        var m = new Mesh();
        m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, uv); m.SetTriangles(ts, 0);
        m.RecalculateBounds();
        return m;
    }

    static Mesh Tube(List<Vector3> path, float r0, float r1, int sides)
    {
        var vs = new List<Vector3>(); var uvs = new List<Vector2>(); var ts = new List<int>();
        int n = path.Count;
        float along = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector3 tan = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 nor = Vector3.Cross(tan, Mathf.Abs(tan.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 bin = Vector3.Cross(tan, nor);
            float r = Mathf.Lerp(r0, r1, i / (float)(n - 1));
            if (i > 0) along += (path[i] - path[i - 1]).magnitude;
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * 6.2832f;
                vs.Add(path[i] + (nor * Mathf.Cos(a) + bin * Mathf.Sin(a)) * r);
                uvs.Add(new Vector2(s / (float)sides, along * 2f));
            }
        }
        int stride = sides + 1;
        for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * stride + s, b = a + stride;
                ts.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
        var m = new Mesh();
        m.SetVertices(vs); m.SetUVs(0, uvs); m.SetTriangles(ts, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }
}
