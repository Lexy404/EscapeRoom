using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stage 9 (added to the room by itself when the game starts; no Unity menu to run, nothing is saved in the scene; delete this file to go back to stage 8c).
///  1. TORCHES: every torch flame (the two statue torches and the two exit torches) is painted violet / neon pink, in a way that does not depend on how the flame was built:
///     the colour of every particle system, its fade over time and the flame material are all replaced. The fire bowl (orange) and the green flames stay as they are.
///  2. THE FIRE BOWL gets a new look: a black stone basin with a gold rim, a wide flared mouth, three bronze legs, glowing runes and two golden rings that float and
///     spin over the fire (faster and brighter while it burns). It no longer looks like the pedestal. Its collider and its flame are not touched.
///  3. THE PEDESTAL (the shield's stand) gets a new look: a square stepped plinth of cold steel-blue stone with a glowing blue emblem, and a big ring behind the shield.
///     It is dimly lit from the start, and glows bright blue (with a floor ring and a beam of light) as soon as the green flames are out, until the shield stands on it.
///     The instruction lines now say "the glowing blue stand", which is true.
///  4. MORE HORROR (all made from maths, nothing to import): glowing eyes in the dark that watch from the walls and vanish when you look at them,
///     a low creeping mist on the floor, and a heartbeat that gets faster when a beam is close.
/// STAGE 10 CHANGES (same file): the torch flames are really recoloured now (their flame meshes use a different material that stage 9 did not touch); the room is darker at the
/// start and the bowl, the stand and the writing only appear when Lumos has been cast; the mist is fewer, fainter and starts at once; the new stand has a collider so the snake can not pass through it.
/// Everything is done in memory while the game runs. Every part has its own switch below.
/// </summary>
public class SnakeRoomStage9 : MonoBehaviour
{
    [Header("1. Torch flames")]
    public bool recolourTorches = true;
    [Tooltip("The flame goes from pale pink (new, hot) through neon pink to deep violet (old, cool).")]
    public Color flamePale = new Color(1f, 0.82f, 0.98f);
    public Color flameMid = new Color(1f, 0.20f, 0.88f);
    public Color flameDeep = new Color(0.42f, 0.06f, 0.95f);
    [Tooltip("The torch's own small light.")]
    public Color torchLight = new Color(1f, 0.25f, 0.85f);

    [Header("2. Fire bowl")]
    public bool newBowl = true;

    [Header("3. Pedestal")]
    public bool newPedestal = true;
    public bool changeTexts = true;
    public string shieldTaskLine = "הרימו את המגן בלחש הלביוסה והובילו אותו אל המעמד הכחול הזוהר";
    public string shieldLiftedLine = "המגן באוויר! הוא נשאר קרוב אליכם. לכו איתו אל המעמד הכחול הזוהר";

    [Header("0. Darkness at the start (stage 10)")]
    [Tooltip("The room is nearly black until Lumos is cast: no bowl, no stand, no writing, and a dimmer ambient light.")]
    public bool darkerStart = true;

    [Header("4. Horror")]
    [Tooltip("Pairs of glowing eyes in the dark parts of the walls. Stage 11: OFF (not worth the performance). Turn on to bring it back.")]
    public bool watchingEyes = false;
    public int maxEyePairs = 3;
    [Tooltip("A very faint mist crawling over the floor.")]
    public bool creepingMist = true;
    [Tooltip("A heartbeat while the snake is awake. Faster and louder when a beam is near.")]
    public bool heartbeat = true;
    [Range(0f, 1f)] public float heartbeatVolume = 0.8f;

    SnakeRoomController m_Room;
    bool m_Revealed;                // stage 10: Lumos has been cast in this attempt (until then the bowl, the stand and the writing are not shown)
    public bool Revealed { get { return m_Revealed; } }
    bool m_Ready;
    bool m_Hooked;

    // ---------------------------------------------------------------- start

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room == null)
        {
            enabled = false;
            return;
        }
        if (creepingMist)
            BuildMist();                // stage 10: from the very first moment (it used to appear after 2.6 s), but fewer and fainter
        StartCoroutine(Setup());
    }

    void OnEnable() { Hook(); }

    void OnDisable()
    {
        if (m_Room != null && m_Hooked)
            m_Room.RoomReset -= OnReset;
        m_Hooked = false;
    }

    void Hook()
    {
        if (m_Hooked || m_Room == null)
            return;
        m_Room.RoomReset += OnReset;
        m_Hooked = true;
    }

    void OnReset(bool teleported)
    {
        m_Revealed = false;             // stage 10: every attempt starts in the dark again
        m_NextEye = Time.time + 12f;
        if (recolourTorches)
            StartCoroutine(RecolourSoon());
    }

    IEnumerator RecolourSoon()
    {
        yield return new WaitForSeconds(0.6f);
        PaintTorches();
    }

    // Waits until stage 8 (which starts at 1.2 s) has moved things and set its texts, then applies everything once.
    IEnumerator Setup()
    {
        yield return new WaitForSeconds(2.6f);
        Hook();
        m_Basilisk = m_Room.basilisk;
        if (recolourTorches)
            PaintTorches();
        if (newBowl)
            BuildBowl();
        if (newPedestal)
            BuildPedestal();
        if (changeTexts)
            ApplyTexts();
        if (watchingEyes)
            BuildEyes();
        if (heartbeat)
            BuildHeart();
        m_Ready = true;
        // some flames are created late: look again a few times (only new ones are painted)
        for (int i = 0; i < 6; i++)
        {
            yield return new WaitForSeconds(5f);
            if (recolourTorches)
                PaintTorches();
        }
    }

    Basilisk m_Basilisk;

    // ---------------------------------------------------------------- small helpers

    static bool IsUnder(Transform t, Transform root)
    {
        for (Transform p = t; p != null; p = p.parent)
            if (p == root)
                return true;
        return false;
    }

    static bool NameHas(Transform t, string text)
    {
        for (Transform p = t; p != null; p = p.parent)
            if (p.name.IndexOf(text, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }

    Transform FindByName(string objectName)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == objectName)
                return t;
        return null;
    }

    // Any room material that has the room's own surface shader (so the new parts get the same fire light as the rest of the room).
    Material SurfaceSource(Renderer preferred)
    {
        if (preferred != null && preferred.sharedMaterial != null && preferred.sharedMaterial.HasProperty("_BaseColor"))
            return preferred.sharedMaterial;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "SnakeRoom/FireLit")
                return r.sharedMaterial;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor") && !(r is ParticleSystemRenderer))
                return r.sharedMaterial;
        return null;
    }

    static Material MakeSurface(Material src, Color albedo, Color self)
    {
        if (src == null)
            return null;
        var m = new Material(src);
        if (m.HasProperty("_BaseMap"))
            m.SetTexture("_BaseMap", Texture2D.whiteTexture);
        if (m.HasProperty("_BaseColor"))
            m.SetColor("_BaseColor", albedo);
        if (m.HasProperty("_SelfLight"))
            m.SetColor("_SelfLight", self);
        return m;
    }

    static GameObject Piece(Transform parent, string objectName, Mesh mesh, Material mat, Vector3 localPos)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    static GameObject Primitive(Transform parent, string objectName, PrimitiveType type, Material mat, Vector3 localPos, Vector3 localScale)
    {
        var go = GameObject.CreatePrimitive(type);
        var col = go.GetComponent<Collider>();
        if (col != null)
            Destroy(col);
        go.name = objectName;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    // A round bar from a to b (parent's space).
    static GameObject Bar(Transform parent, string objectName, Vector3 a, Vector3 b, float thickness, Material mat)
    {
        var go = Primitive(parent, objectName, PrimitiveType.Cylinder, mat, (a + b) * 0.5f, new Vector3(thickness, (b - a).magnitude * 0.5f, thickness));
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
        return go;
    }

    // A solid of revolution. The outline is a list of (radius, height) points, going round COUNTER-clockwise in the (radius, height) picture
    // (bottom centre -> outwards -> up the outside -> over the edge -> down the inside), so the faces look outwards.
    static Mesh Lathe(Vector2[] outline, int segments)
    {
        int n = outline.Length;
        var verts = new Vector3[n * (segments + 1)];
        var uvs = new Vector2[verts.Length];
        for (int i = 0; i < n; i++)
            for (int j = 0; j <= segments; j++)
            {
                float a = j / (float)segments * Mathf.PI * 2f;
                verts[i * (segments + 1) + j] = new Vector3(outline[i].x * Mathf.Cos(a), outline[i].y, outline[i].x * Mathf.Sin(a));
                uvs[i * (segments + 1) + j] = new Vector2(j / (float)segments, i / (float)(n - 1));
            }
        var tris = new List<int>();
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < segments; j++)
            {
                int a = i * (segments + 1) + j;
                int b = (i + 1) * (segments + 1) + j;
                int c = a + 1;
                int d = b + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(c); tris.Add(b); tris.Add(d);
            }
        var mesh = new Mesh { name = "Stage9_Lathe" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // A ring (torus) lying flat (its axis is up), middle radius R and tube radius r.
    static Mesh Torus(float R, float r, int segments, int tubeSegments)
    {
        var outline = new Vector2[tubeSegments + 1];
        for (int i = 0; i <= tubeSegments; i++)
        {
            float t = -Mathf.PI * 0.5f + i / (float)tubeSegments * Mathf.PI * 2f;
            outline[i] = new Vector2(R + r * Mathf.Cos(t), r * Mathf.Sin(t));
        }
        return Lathe(outline, segments);
    }

    // A flat square for the additive glow shader: x -0.5..0.5, y 0..1 when "fromBottom" (a beam), else -0.5..0.5 (a dot).
    static Mesh GlowQuad(bool fromBottom)
    {
        float y0 = fromBottom ? 0f : -0.5f, y1 = fromBottom ? 1f : 0.5f;
        var mesh = new Mesh { name = "Stage9_Quad" };
        mesh.vertices = new[] { new Vector3(-0.5f, y0, 0f), new Vector3(0.5f, y0, 0f), new Vector3(-0.5f, y1, 0f), new Vector3(0.5f, y1, 0f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
        return mesh;
    }

    static Material MakeGlowMaterial(Color colour, float intensity, float round, float soft)
    {
        var shader = Shader.Find("SnakeRoom/Flame");
        if (shader == null)
            return null;
        var m = new Material(shader);
        m.SetColor("_Color", colour);
        m.SetFloat("_Intensity", intensity);
        m.SetFloat("_Round", round);
        m.SetFloat("_Soft", soft);
        return m;
    }

    // ---------------------------------------------------------------- 1. torch flames

    readonly HashSet<ParticleSystem> m_Painted = new HashSet<ParticleSystem>();
    readonly HashSet<Renderer> m_PaintedGlows = new HashSet<Renderer>();

    static float Peak(Color c) { return Mathf.Max(c.r, Mathf.Max(c.g, c.b)); }

    bool LooksGreen(SnakeRoomFlameFx fx)
    {
        if (NameHas(fx.transform, "Green"))
            return true;
        if (m_Room.flames != null && IsUnder(fx.transform, m_Room.flames.transform))
            return true;
        if (fx.systems != null)
            foreach (var ps in fx.systems)
            {
                if (ps == null || m_Painted.Contains(ps))
                    continue;
                var sc = ps.main.startColor;
                Color c = sc.mode == ParticleSystemGradientMode.TwoColors ? sc.colorMax : sc.color;
                if (sc.mode == ParticleSystemGradientMode.Gradient && sc.gradient != null)
                    c = sc.gradient.Evaluate(0.5f);
                if (c.g > c.r * 1.15f && c.g > c.b)
                    return true;
            }
        return false;
    }

    List<SnakeRoomFlameFx> FindTorchFlames()
    {
        var list = new List<SnakeRoomFlameFx>();
        var torches = GetComponentInChildren<SnakeRoomTorches>(true);
        if (torches != null && torches.torches != null)
            foreach (var fx in torches.torches)
                if (fx != null && !list.Contains(fx))
                    list.Add(fx);
        var guide = GetComponentInChildren<SnakeRoomGuidance>(true);
        if (guide != null && guide.exitTorches != null)
            foreach (var fx in guide.exitTorches)
                if (fx != null && !list.Contains(fx))
                    list.Add(fx);
        var all = GetComponentsInChildren<SnakeRoomFlameFx>(true);
        foreach (var fx in all)
            if (NameHas(fx.transform, "Torch") && !list.Contains(fx))
                list.Add(fx);
        var bowl = m_Room.fireBowl;
        list.RemoveAll(fx => (bowl != null && IsUnder(fx.transform, bowl.transform)) || LooksGreen(fx));
        if (list.Count == 0)
        {
            // fall back: every flame that is neither the bowl's nor green
            foreach (var fx in all)
                if (!(bowl != null && IsUnder(fx.transform, bowl.transform)) && !LooksGreen(fx))
                    list.Add(fx);
            // the bowl's own flame object may sit elsewhere: leave out any flame that is within 1.5 m of the bowl
            if (bowl != null)
                list.RemoveAll(fx => Vector3.Distance(new Vector3(fx.transform.position.x, 0f, fx.transform.position.z), new Vector3(bowl.transform.position.x, 0f, bowl.transform.position.z)) < 1.5f);
        }
        return list;
    }

    Gradient MagicGradient(GradientAlphaKey[] alphaKeys)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(flamePale, 0f), new GradientColorKey(flameMid, 0.35f), new GradientColorKey(flameDeep, 1f) },
            alphaKeys);
        return g;
    }

    static GradientAlphaKey[] AlphaOf(ParticleSystem.MinMaxGradient value)
    {
        Gradient g = null;
        if (value.mode == ParticleSystemGradientMode.Gradient || value.mode == ParticleSystemGradientMode.RandomColor)
            g = value.gradient;
        else if (value.mode == ParticleSystemGradientMode.TwoGradients)
            g = value.gradientMax;
        if (g != null && g.alphaKeys != null && g.alphaKeys.Length > 0)
            return g.alphaKeys;
        return new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) };
    }

    static float PeakOf(ParticleSystem.MinMaxGradient value)
    {
        float p = 1f;
        switch (value.mode)
        {
            case ParticleSystemGradientMode.Color:
                p = Peak(value.color);
                break;
            case ParticleSystemGradientMode.TwoColors:
                p = Mathf.Max(Peak(value.colorMin), Peak(value.colorMax));
                break;
            case ParticleSystemGradientMode.Gradient:
            case ParticleSystemGradientMode.RandomColor:
                if (value.gradient != null)
                    foreach (var k in value.gradient.colorKeys)
                        p = Mathf.Max(p, Peak(k.color));
                break;
        }
        return Mathf.Max(1f, p);
    }

    void PaintSystem(ParticleSystem ps)
    {
        var main = ps.main;
        var startColour = main.startColor;
        float alpha = 1f;
        if (startColour.mode == ParticleSystemGradientMode.Color)
            alpha = startColour.color.a;
        else if (startColour.mode == ParticleSystemGradientMode.TwoColors)
            alpha = Mathf.Max(startColour.colorMin.a, startColour.colorMax.a);
        float peak = PeakOf(startColour);
        var over = ps.colorOverLifetime;
        if (over.enabled)
            peak = Mathf.Max(peak, PeakOf(over.color));
        GradientAlphaKey[] alphaKeys = over.enabled ? AlphaOf(over.color) : AlphaOf(startColour);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(peak, peak, peak, alpha));
        over.enabled = true;
        over.color = new ParticleSystem.MinMaxGradient(MagicGradient(alphaKeys));
        var bySpeed = ps.colorBySpeed;
        if (bySpeed.enabled)
            bySpeed.enabled = false;
        var pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            var m = pr.material;           // an own copy of the material: the bowl, which uses the same file, stays orange
            if (m != null && m.HasProperty("_Color"))
                m.SetColor("_Color", Color.white);
        }
        if (ps.isPlaying)
        {
            ps.Clear(true);
            ps.Play(true);
        }
    }

    // The pink for a flame mesh: a hot (yellow-white) original becomes pale pink, an orange one neon pink, a red tip deep violet.
    Color PinkFor(Color original)
    {
        float k = Mathf.Clamp01((original.g - 0.25f) / 0.65f);          // 0 = red / orange, 1 = yellow-white
        Color c = k > 0.5f ? Color.Lerp(flameMid, flamePale, (k - 0.5f) * 2f) : Color.Lerp(flameDeep, flameMid, k * 2f);
        float peak = Mathf.Max(1f, Peak(original));
        c = new Color(c.r * peak, c.g * peak, c.b * peak, original.a);
        return c;
    }

    void PaintMeshFlame(Renderer r)
    {
        var m = r.material;               // an own copy: the fire bowl uses the same material file and stays orange
        if (m == null)
            return;
        foreach (string prop in new[] { "_BaseColor", "_Color", "_TintColor", "_MainColor" })
            if (m.HasProperty(prop))
                m.SetColor(prop, PinkFor(m.GetColor(prop)));
        // vertex colours of the flame mesh (copy the mesh: the bowl's flame shares the original)
        var mf = r.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
        {
            var src = mf.sharedMesh;
            var cols = src.colors;
            if (cols != null && cols.Length == src.vertexCount && cols.Length > 0)
            {
                var copy = Instantiate(src);
                var painted = new Color[cols.Length];
                for (int i = 0; i < cols.Length; i++)
                {
                    Color pc = PinkFor(cols[i]);
                    // a vertex colour of white (the usual "no tint") stays white-ish pink: the material carries the colour then
                    painted[i] = pc;
                }
                copy.colors = painted;
                mf.sharedMesh = copy;
            }
        }
    }

    void PaintTorches()
    {
        int flames = 0, systems = 0, glows = 0;
        var names = new System.Text.StringBuilder();
        foreach (var fx in FindTorchFlames())
        {
            bool fresh = false;
            var systemsOfFx = new List<ParticleSystem>();
            if (fx.systems != null)
                systemsOfFx.AddRange(fx.systems);
            systemsOfFx.AddRange(fx.GetComponentsInChildren<ParticleSystem>(true));
            foreach (var ps in systemsOfFx)
            {
                if (ps == null || !m_Painted.Add(ps))
                    continue;
                PaintSystem(ps);
                systems++;
                fresh = true;
            }
            // stage 10: the flame "tongues" and glows are meshes with their own material (the torches have no particle systems at all).
            // Their colour is a property of the material (_BaseColor and / or _Color) and sometimes of the mesh itself (vertex colours): both are replaced.
            foreach (var r in fx.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.sharedMaterial == null)
                    continue;
                if (!m_PaintedGlows.Add(r))
                    continue;
                PaintMeshFlame(r);
                glows++;
                fresh = true;
            }
            if (fx.flameLight != null)
            {
                fx.flameLight.color = torchLight;
                fx.flameLight.range = Mathf.Min(fx.flameLight.range, 2.5f);
            }
            if (fresh)
            {
                flames++;
                names.Append(fx.transform.root == fx.transform ? fx.name : fx.transform.parent != null ? fx.transform.parent.name + "/" + fx.name : fx.name).Append("; ");
            }
        }
        if (flames > 0)
            Debug.Log("[SnakeRoom 9/10] Torch flames painted violet-pink: " + flames + " flames, " + glows + " flame meshes, " + systems + " particle systems (" + names + ").");
        else if (m_Painted.Count == 0 && m_PaintedGlows.Count == 0)
            Debug.LogWarning("[SnakeRoom 9] No torch flame was found, so nothing was painted. Please send me this line.");
    }

    // ---------------------------------------------------------------- 2. the fire bowl

    Transform m_BowlRoot;
    Material m_BowlRunes;
    readonly List<Transform> m_Halos = new List<Transform>();
    readonly List<float> m_HaloSpeed = new List<float>();
    float m_BowlGlow;

    void BuildBowl()
    {
        var bowl = m_Room.fireBowl;
        if (bowl == null)
            return;
        var baseT = bowl.transform.Find("Base");
        Renderer baseRenderer = baseT != null ? baseT.GetComponent<Renderer>() : null;
        Material src = SurfaceSource(baseRenderer);
        if (src == null)
        {
            Debug.LogWarning("[SnakeRoom 9] No room material found, so the new fire bowl is skipped.");
            return;
        }
        if (baseRenderer != null)
            baseRenderer.enabled = false;           // the old basin (its collider stays: the spell still hits it)
        var holder = new GameObject("Stage9_Bowl").transform;
        holder.SetParent(bowl.transform, false);
        holder.localPosition = Vector3.zero;
        m_BowlRoot = holder;

        var stone = MakeSurface(src, new Color(0.10f, 0.09f, 0.13f), new Color(0.012f, 0.01f, 0.02f));
        var gold = MakeSurface(src, new Color(0.95f, 0.68f, 0.22f), new Color(0.07f, 0.045f, 0.0f));
        var bronze = MakeSurface(src, new Color(0.45f, 0.27f, 0.12f), new Color(0.03f, 0.015f, 0f));
        m_BowlRunes = MakeSurface(src, new Color(1f, 0.62f, 0.22f), new Color(0.3f, 0.2f, 0.1f));

        // the basin: a wide flared mouth, a thick rim, an inside that dips towards the coals
        var basin = new[]
        {
            new Vector2(0f, 0.88f), new Vector2(0.14f, 0.88f), new Vector2(0.24f, 0.92f), new Vector2(0.40f, 0.99f), new Vector2(0.56f, 1.10f),
            new Vector2(0.70f, 1.24f), new Vector2(0.78f, 1.35f), new Vector2(0.80f, 1.40f), new Vector2(0.76f, 1.42f), new Vector2(0.72f, 1.39f),
            new Vector2(0.66f, 1.29f), new Vector2(0.52f, 1.14f), new Vector2(0.32f, 1.03f), new Vector2(0f, 0.99f)
        };
        Piece(holder, "Basin", Lathe(basin, 28), stone, Vector3.zero);
        Piece(holder, "RimGold", Torus(0.775f, 0.032f, 28, 8), gold, new Vector3(0f, 1.405f, 0f));
        Piece(holder, "BeltGold", Torus(0.67f, 0.022f, 28, 6), gold, new Vector3(0f, 1.195f, 0f));
        Piece(holder, "Knot", Lathe(new[] { new Vector2(0f, 0.74f), new Vector2(0.16f, 0.78f), new Vector2(0.2f, 0.84f), new Vector2(0.15f, 0.9f), new Vector2(0f, 0.9f) }, 16), gold, Vector3.zero);

        // three bronze legs and clawed feet
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.PI * 2f / 3f + 0.4f;
            Vector3 top = new Vector3(Mathf.Cos(a) * 0.22f, 0.9f, Mathf.Sin(a) * 0.22f);
            Vector3 mid = new Vector3(Mathf.Cos(a) * 0.46f, 0.5f, Mathf.Sin(a) * 0.46f);
            Vector3 foot = new Vector3(Mathf.Cos(a) * 0.58f, 0.04f, Mathf.Sin(a) * 0.58f);
            Bar(holder, "LegUpper", top, mid, 0.1f, bronze);
            Bar(holder, "LegLower", mid, foot, 0.085f, bronze);
            Primitive(holder, "Joint", PrimitiveType.Sphere, gold, mid, Vector3.one * 0.12f);
            Primitive(holder, "Claw", PrimitiveType.Sphere, bronze, foot + new Vector3(Mathf.Cos(a) * 0.05f, 0.03f, Mathf.Sin(a) * 0.05f), new Vector3(0.17f, 0.09f, 0.17f));
        }

        // glowing runes on the outside of the mouth
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;
            var rune = Primitive(holder, "Rune", PrimitiveType.Cube, m_BowlRunes, new Vector3(Mathf.Cos(a) * 0.715f, 1.27f, Mathf.Sin(a) * 0.715f), new Vector3(0.05f, 0.14f, 0.012f));
            rune.transform.localRotation = Quaternion.Euler(-24f, -a * Mathf.Rad2Deg + 90f, 0f) * Quaternion.Euler(0f, 0f, 45f);
        }

        // two golden rings floating and spinning over the fire
        float[] radius = { 0.86f, 0.68f };
        float[] height = { 1.62f, 1.88f };
        float[] tilt = { 16f, -22f };
        float[] speed = { 22f, -34f };
        for (int i = 0; i < 2; i++)
        {
            var halo = Piece(holder, "FloatingRing", Torus(radius[i], 0.014f, 36, 5), m_BowlRunes, new Vector3(0f, height[i], 0f)).transform;
            halo.localRotation = Quaternion.Euler(tilt[i], i * 40f, 0f);
            m_Halos.Add(halo);
            m_HaloSpeed.Add(speed[i]);
        }
        Debug.Log("[SnakeRoom 9] New fire bowl built (basin, rim, three legs, runes, two floating rings).");
    }

    void UpdateBowl(float dt)
    {
        if (m_BowlRoot == null)
            return;
        var bowl = m_Room.fireBowl;
        float target = bowl != null && bowl.IsLit ? 1f : 0f;
        m_BowlGlow = Mathf.MoveTowards(m_BowlGlow, target, dt / 0.8f);
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * (2f + 3f * m_BowlGlow));
        if (m_BowlRunes != null && m_BowlRunes.HasProperty("_SelfLight"))
        {
            Color dim = new Color(0.25f, 0.16f, 0.08f);
            Color bright = new Color(1.5f, 1.0f, 0.55f);
            m_BowlRunes.SetColor("_SelfLight", Color.Lerp(dim, bright * pulse, m_BowlGlow));
        }
        for (int i = 0; i < m_Halos.Count; i++)
        {
            float rpm = m_HaloSpeed[i] * (0.4f + 2.2f * m_BowlGlow);
            m_Halos[i].Rotate(0f, rpm * dt, 0f, Space.Self);
            var p = m_Halos[i].localPosition;
            m_Halos[i].localPosition = new Vector3(p.x, (i == 0 ? 1.62f : 1.88f) + 0.04f * Mathf.Sin(Time.time * 1.3f + i * 2f), p.z);
        }
    }

    // ---------------------------------------------------------------- 3. the pedestal

    Transform m_Pedestal, m_PedHolder, m_RingHolder;
    Material m_PedRunes, m_PedFloor, m_BeaconMat;
    Transform m_Beacon;
    float m_Ped;
    ShieldTarget m_Shield;

    void BuildPedestal()
    {
        Transform ped = FindByName("ShieldPedestal");
        m_Shield = m_Room.shield;
        if (ped == null)
        {
            Debug.LogWarning("[SnakeRoom 9] ShieldPedestal not found, so the new pedestal is skipped.");
            return;
        }
        var pillar = ped.Find("Pillar");
        Material src = SurfaceSource(pillar != null ? pillar.GetComponent<Renderer>() : null);
        if (src == null)
        {
            Debug.LogWarning("[SnakeRoom 9] No room material found, so the new pedestal is skipped.");
            return;
        }
        foreach (var r in ped.GetComponentsInChildren<Renderer>(true))
            r.enabled = false;                       // the old column, rings and serpents (colliders stay)
        m_Pedestal = ped;

        var holder = new GameObject("Stage9_Pedestal").transform;
        m_PedHolder = holder;
        holder.SetParent(ped, false);
        holder.localPosition = Vector3.zero;
        // turned so that its front looks away from the snake: the player who walks up to it from the shield sees the emblem
        Vector3 toSnake = Vector3.forward;
        if (m_Basilisk != null && m_Basilisk.finalShowPoint != null)
        {
            toSnake = m_Basilisk.finalShowPoint.position - ped.position;
            toSnake.y = 0f;
            if (toSnake.sqrMagnitude < 0.01f)
                toSnake = Vector3.forward;
        }
        holder.rotation = Quaternion.LookRotation(toSnake.normalized, Vector3.up);

        var stone = MakeSurface(src, new Color(0.30f, 0.36f, 0.46f), new Color(0.012f, 0.018f, 0.03f));
        var steel = MakeSurface(src, new Color(0.62f, 0.70f, 0.80f), new Color(0.03f, 0.04f, 0.06f));
        m_PedRunes = MakeSurface(src, new Color(0.45f, 0.82f, 1f), new Color(0.2f, 0.25f, 0.3f));
        m_PedFloor = MakeSurface(src, new Color(0.45f, 0.82f, 1f), new Color(0.2f, 0.25f, 0.3f));

        Primitive(holder, "Step1", PrimitiveType.Cube, stone, new Vector3(0f, 0.07f, 0f), new Vector3(1.5f, 0.14f, 1.5f));
        Primitive(holder, "Step2", PrimitiveType.Cube, stone, new Vector3(0f, 0.21f, 0f), new Vector3(1.1f, 0.14f, 1.1f));
        Primitive(holder, "Column", PrimitiveType.Cube, stone, new Vector3(0f, 0.66f, 0f), new Vector3(0.62f, 0.76f, 0.62f));
        Primitive(holder, "Cap", PrimitiveType.Cube, steel, new Vector3(0f, 1.09f, 0f), new Vector3(0.95f, 0.1f, 0.95f));
        Primitive(holder, "CapGlow", PrimitiveType.Cube, m_PedRunes, new Vector3(0f, 1.03f, 0f), new Vector3(0.975f, 0.022f, 0.975f));
        // the emblem on the front (the side the player comes from): a bar and two diamonds
        Primitive(holder, "EmblemBar", PrimitiveType.Cube, m_PedRunes, new Vector3(0f, 0.66f, -0.317f), new Vector3(0.05f, 0.46f, 0.012f));
        foreach (float y in new[] { 0.86f, 0.46f })
        {
            var d = Primitive(holder, "EmblemDiamond", PrimitiveType.Cube, m_PedRunes, new Vector3(0f, y, -0.317f), new Vector3(0.13f, 0.13f, 0.012f));
            d.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }
        Primitive(holder, "StepGlow", PrimitiveType.Cube, m_PedRunes, new Vector3(0f, 0.215f, -0.555f), new Vector3(0.9f, 0.02f, 0.012f));
        // a ring on the floor
        Piece(holder, "FloorRing", Torus(0.98f, 0.02f, 40, 6), m_PedFloor, new Vector3(0f, 0.02f, 0f));

        // the big ring behind the shield (it sits on the shield's landing spot, so it always matches the shield's direction)
        Transform landing = m_Shield != null ? m_Shield.placePoint : null;
        if (landing != null)
        {
            var ring = new GameObject("Stage9_ShieldRing").transform;
            m_RingHolder = ring;
            ring.SetParent(landing, false);
            ring.localPosition = new Vector3(0f, -0.14f, 0f);
            ring.localRotation = Quaternion.identity;
            Piece(ring, "RingSteel", Torus(0.88f, 0.04f, 44, 8), steel, Vector3.zero);
            Piece(ring, "RingGlow", Torus(0.79f, 0.014f, 44, 5), m_PedRunes, new Vector3(0f, 0.01f, 0f));
        }

        // stage 10: the new stand is solid for the snake's checks (its head and the line of sight to the bowl): before, only the thin old column had a collider,
        // so a head or a neck could pass through the wide steps. (The shield's landing spot is above these boxes.)
        var steps = new GameObject("Stage9_StepsCollider").AddComponent<BoxCollider>();
        steps.transform.SetParent(holder, false);
        steps.center = new Vector3(0f, 0.15f, 0f);
        steps.size = new Vector3(1.7f, 0.3f, 1.7f);
        var column = new GameObject("Stage9_ColumnCollider").AddComponent<BoxCollider>();
        column.transform.SetParent(holder, false);
        column.center = new Vector3(0f, 0.65f, 0f);
        column.size = new Vector3(0.85f, 1.0f, 0.85f);
        Physics.SyncTransforms();

        // a beam of cold light that rises above the pedestal when it is time to bring the shield
        m_BeaconMat = MakeGlowMaterial(new Color(0.45f, 0.8f, 1f), 0f, 0f, 1.4f);
        if (m_BeaconMat != null)
        {
            var beacon = Piece(holder, "Stage9_Beam", GlowQuad(true), m_BeaconMat, Vector3.zero);
            beacon.transform.position = ped.position + new Vector3(0f, 2.1f, 0f);
            beacon.transform.localScale = new Vector3(1.3f, 4.2f, 1f);
            m_Beacon = beacon.transform;
            beacon.SetActive(false);
        }
        Debug.Log("[SnakeRoom 9] New pedestal built at (" + transform.InverseTransformPoint(ped.position).x.ToString("0.0") + ", " + transform.InverseTransformPoint(ped.position).z.ToString("0.0") + ").");
    }

    void UpdatePedestal(float dt)
    {
        if (m_Pedestal == null)
            return;
        bool inside = m_Room.PlayerInside && !m_Room.IsDead;
        bool flamesOut = m_Room.flames != null && m_Room.flames.Extinguished;
        bool placed = m_Shield != null && m_Shield.IsPlaced;
        bool wanted = inside && flamesOut && !placed;
        m_Ped = Mathf.MoveTowards(m_Ped, wanted ? 1f : 0f, dt / 1.2f);
        float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * 2.6f);
        float level = Mathf.Max(0.12f, m_Ped * pulse, placed && !m_Room.IsDead ? 0.7f : 0f);
        Color dim = new Color(0.2f, 0.25f, 0.3f);
        Color bright = new Color(1.1f, 1.5f, 1.9f);
        Color self = Color.Lerp(dim, bright, Mathf.Clamp01((level - 0.12f) / 0.88f));
        if (m_PedRunes != null && m_PedRunes.HasProperty("_SelfLight"))
            m_PedRunes.SetColor("_SelfLight", self);
        if (m_PedFloor != null && m_PedFloor.HasProperty("_SelfLight"))
            m_PedFloor.SetColor("_SelfLight", Color.Lerp(dim * 0.6f, bright, Mathf.Clamp01(m_Ped * (0.6f + 0.4f * Mathf.Sin(Time.time * 2.6f + 1.5f)))));
        if (m_Beacon != null)
        {
            bool show = m_Ped > 0.01f;
            if (m_Beacon.gameObject.activeSelf != show)
                m_Beacon.gameObject.SetActive(show);
            if (show)
            {
                m_BeaconMat.SetFloat("_Intensity", 1.4f * m_Ped * pulse);
                var cam = Camera.main;
                if (cam != null)
                {
                    Vector3 flat = m_Beacon.position - cam.transform.position;
                    flat.y = 0f;
                    if (flat.sqrMagnitude > 0.01f)
                        m_Beacon.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                }
            }
        }
    }

    void ApplyTexts()
    {
        var quests = GetComponentInChildren<SnakeRoomQuests>(true);
        if (quests != null)
            quests.stepShield = shieldTaskLine;
        if (m_Room.shield != null)
            m_Room.shield.liftedMessage = shieldLiftedLine;
        var s7 = GetComponent<SnakeRoomStage7>();
        if (s7 != null)
            s7.taskShield = shieldTaskLine;
        var s8 = GetComponent<SnakeRoomStage8>();
        if (s8 != null)
            s8.shieldLiftedLine = shieldLiftedLine;
    }

    // ---------------------------------------------------------------- 4. horror: creeping mist

    ParticleSystem m_Mist;

    void BuildMist()
    {
        var mat = MakeGlowMaterial(new Color(0.34f, 0.56f, 0.46f), 0.55f, 1f, 1.4f);
        if (mat == null)
            return;
        var go = new GameObject("Stage9_Mist");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.duration = 14f;
        main.startLifetime = 14f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new Color(1f, 1f, 1f, 0.10f);      // stage 11: was 0.14
        main.maxParticles = 4;               // stage 11: was 7 (fewer big see-through puffs = lighter for the headset)
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var emission = ps.emission;
        emission.rateOverTime = 0.3f;                    // stage 11: was 0.5
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(13f, 0.5f, 13f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.16f, 0.16f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0.03f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.16f, 0.16f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        ps.Play(true);
        m_Mist = ps;
        Debug.Log("[SnakeRoom 9] Creeping mist added.");
    }

    float m_NextMistCheck;

    void UpdateMist()
    {
        if (m_Mist == null || Time.time < m_NextMistCheck)
            return;
        m_NextMistCheck = Time.time + 1f;
        bool want = m_Room.PlayerInside;
        if (m_Mist.gameObject.activeSelf != want)
            m_Mist.gameObject.SetActive(want);
    }

    // ---------------------------------------------------------------- 4. horror: watching eyes

    class EyePair
    {
        public GameObject go;
        public Transform t;
        public bool on;
        public int spot;
        public float age, life, scale;
        public Vector3 pos;
    }

    static readonly Vector3[] EyeSpots =
    {
        new Vector3(-7.6f, 1.7f, -6.0f), new Vector3(-7.6f, 0.5f, 0.8f), new Vector3(-7.6f, 2.2f, 5.0f), new Vector3(7.6f, 1.3f, -5.5f),
        new Vector3(7.6f, 2.4f, -0.5f), new Vector3(7.6f, 1.0f, 6.6f), new Vector3(-6.0f, 0.6f, 7.6f), new Vector3(5.5f, 1.6f, 7.6f),
        new Vector3(-1.2f, 1.0f, -7.6f), new Vector3(4.0f, 2.0f, -7.6f), new Vector3(-5.5f, 0.7f, -7.6f)
    };

    readonly List<EyePair> m_Eyes = new List<EyePair>();
    float[] m_EyeCool;
    float m_NextEye;
    bool m_EyesActiveBefore;

    void BuildEyes()
    {
        var green = MakeGlowMaterial(new Color(0.8f, 1f, 0.25f), 3.2f, 1f, 1.6f);
        var red = MakeGlowMaterial(new Color(1f, 0.16f, 0.1f), 3.2f, 1f, 1.6f);
        if (green == null || red == null)
            return;
        // one mesh with two round dots
        var mesh = new Mesh { name = "Stage9_Eyes" };
        float sep = 0.065f, size = 0.06f;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var cols = new List<Color>();
        var tris = new List<int>();
        foreach (float side in new[] { -1f, 1f })
        {
            int i0 = verts.Count;
            float cx = side * sep;
            verts.Add(new Vector3(cx - size, -size * 0.75f, 0f)); verts.Add(new Vector3(cx + size, -size * 0.75f, 0f));
            verts.Add(new Vector3(cx - size, size * 0.75f, 0f)); verts.Add(new Vector3(cx + size, size * 0.75f, 0f));
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));
            for (int k = 0; k < 4; k++)
                cols.Add(Color.white);
            tris.AddRange(new[] { i0, i0 + 2, i0 + 1, i0 + 2, i0 + 3, i0 + 1 });
        }
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        m_EyeCool = new float[EyeSpots.Length];
        for (int i = 0; i < Mathf.Max(1, maxEyePairs); i++)
        {
            var p = new EyePair();
            p.go = Piece(transform, "Stage9_Eyes", mesh, i % 3 == 2 ? red : green, Vector3.zero);
            p.t = p.go.transform;
            p.go.SetActive(false);
            m_Eyes.Add(p);
        }
        Debug.Log("[SnakeRoom 9] Watching eyes added (" + m_Eyes.Count + " pairs, " + EyeSpots.Length + " places).");
    }

    void UpdateEyes(float dt)
    {
        if (m_Eyes.Count == 0)
            return;
        var cam = Camera.main;
        bool active = cam != null && m_Basilisk != null && m_Room.PlayerInside && !m_Room.IsDead && m_Basilisk.IsAwake && !m_Basilisk.IsEnding;
        if (active && !m_EyesActiveBefore)
            m_NextEye = Mathf.Max(m_NextEye, Time.time + 10f);
        m_EyesActiveBefore = active;
        foreach (var p in m_Eyes)
        {
            if (!p.on)
            {
                if (active && Time.time >= m_NextEye)
                    TrySpawnEyes(p, cam);
                continue;
            }
            p.age += dt;
            Vector3 to = p.pos - cam.transform.position;
            float dist = to.magnitude;
            bool seen = dist > 0.01f && Vector3.Angle(cam.transform.forward, to) < 20f;
            float target = (!active || seen || p.age > p.life) ? 0f : 1f;
            p.scale = Mathf.MoveTowards(p.scale, target, dt * (target > p.scale ? 1.4f : 9f));
            if (target <= 0f && p.scale <= 0.001f)
            {
                p.on = false;
                p.go.SetActive(false);
                m_EyeCool[p.spot] = Time.time + 12f;
                m_NextEye = Time.time + Random.Range(4f, 9f);
                continue;
            }
            // blink now and then
            float blink = Mathf.PerlinNoise(Time.time * 0.8f, p.spot * 3.7f) > 0.9f ? 0.1f : 1f;
            p.t.position = p.pos;
            if (to.sqrMagnitude > 0.0001f)
                p.t.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
            p.t.localScale = new Vector3(p.scale, p.scale * blink, p.scale);
        }
    }

    void TrySpawnEyes(EyePair p, Camera cam)
    {
        int tries = 8;
        while (tries-- > 0)
        {
            int s = Random.Range(0, EyeSpots.Length);
            if (m_EyeCool[s] > Time.time)
                continue;
            bool used = false;
            foreach (var other in m_Eyes)
                if (other.on && other.spot == s)
                    used = true;
            if (used)
                continue;
            Vector3 pos = transform.TransformPoint(EyeSpots[s]);
            Vector3 to = pos - cam.transform.position;
            if (to.magnitude < 3.5f || to.magnitude > 16f || Vector3.Angle(cam.transform.forward, to) < 55f)
                continue;
            p.spot = s;
            p.pos = pos;
            p.age = 0f;
            p.life = Random.Range(5f, 10f);
            p.scale = 0f;
            p.on = true;
            p.go.SetActive(true);
            p.t.localScale = Vector3.zero;
            m_NextEye = Time.time + Random.Range(3f, 7f);
            return;
        }
        m_NextEye = Time.time + 2f;
    }

    // ---------------------------------------------------------------- 4. horror: heartbeat

    AudioSource m_HeartSource;
    AudioClip m_HeartClip;
    float m_HeartLevel, m_NextBeat;

    static AudioClip MakeHeartbeat()
    {
        const int rate = 22050;
        var d = new float[(int)(0.6f * rate)];
        AddThump(d, rate, 0f, 1f);
        AddThump(d, rate, 0.21f, 0.7f);
        float peak = 0.001f;
        for (int i = 0; i < d.Length; i++)
            peak = Mathf.Max(peak, Mathf.Abs(d[i]));
        for (int i = 0; i < d.Length; i++)
            d[i] = d[i] / peak * 0.9f;
        var clip = AudioClip.Create("Stage9_Heartbeat", d.Length, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    static void AddThump(float[] d, int rate, float start, float amp)
    {
        int s = (int)(start * rate);
        int len = (int)(0.22f * rate);
        float phase = 0f;
        for (int k = 0; k < len && s + k < d.Length; k++)
        {
            float t = k / (float)rate;
            float f = Mathf.Lerp(100f, 52f, Mathf.Clamp01(t / 0.15f));
            phase += 2f * Mathf.PI * f / rate;
            float env = Mathf.Exp(-t * 17f) * Mathf.Min(1f, t * 500f);
            d[s + k] += (Mathf.Sin(phase) + 0.45f * Mathf.Sin(phase * 2f)) * env * amp;
        }
    }

    void BuildHeart()
    {
        var go = new GameObject("Stage9_Heartbeat");
        go.transform.SetParent(transform, false);
        m_HeartSource = go.AddComponent<AudioSource>();
        m_HeartSource.playOnAwake = false;
        m_HeartSource.spatialBlend = 0f;
        m_HeartSource.bypassReverbZones = true;
        m_HeartClip = MakeHeartbeat();
        Debug.Log("[SnakeRoom 9] Heartbeat added.");
    }

    void UpdateHeart(float dt)
    {
        if (m_HeartSource == null || m_Basilisk == null)
            return;
        bool on = m_Room.PlayerInside && !m_Room.IsDead && m_Basilisk.IsAwake && !m_Basilisk.IsEnding;
        float danger = Mathf.Clamp01(m_Room.BeamDanger);
        m_HeartLevel = Mathf.MoveTowards(m_HeartLevel, on ? 0.3f + 0.7f * danger : 0f, dt * 0.5f);
        if (m_HeartLevel > 0.02f && Time.time >= m_NextBeat)
        {
            float bpm = Mathf.Lerp(54f, 114f, danger);
            m_NextBeat = Time.time + 60f / bpm;
            m_HeartSource.PlayOneShot(m_HeartClip, 0.6f * m_HeartLevel * heartbeatVolume);
        }
    }

    // ---------------------------------------------------------------- stage 10: dark until Lumos

    bool m_AmbientDark;

    // Until the first Lumos of an attempt the room is nearly black: the bowl, the stand with its ring and beam are not drawn at all, and the room's faint ambient light is reduced.
    void UpdateReveal()
    {
        if (!m_Revealed && m_Room.PlayerInside && !m_Room.IsDead && SnakeRoomUtil.LumosOn())
            m_Revealed = true;
        if (m_BowlRoot != null && m_BowlRoot.gameObject.activeSelf != m_Revealed)
            m_BowlRoot.gameObject.SetActive(m_Revealed);
        if (m_PedHolder != null && m_PedHolder.gameObject.activeSelf != m_Revealed)
            m_PedHolder.gameObject.SetActive(m_Revealed);
        if (m_RingHolder != null && m_RingHolder.gameObject.activeSelf != m_Revealed)
            m_RingHolder.gameObject.SetActive(m_Revealed);
        // darker air before the first Lumos (the room controller sets the normal ambient light when the player walks in; here it is lowered / given back)
        if (m_Room.PlayerInside && darkerStart)
        {
            bool dark = !m_Revealed;
            if (dark)
            {
                Color c = m_Room.ambientColor * 0.15f;
                if (RenderSettings.ambientLight != c)
                {
                    RenderSettings.ambientLight = c;
                    var probe = new UnityEngine.Rendering.SphericalHarmonicsL2();
                    probe.AddAmbientLight(c);
                    RenderSettings.ambientProbe = probe;
                }
                m_AmbientDark = true;
            }
            else if (m_AmbientDark)
            {
                m_AmbientDark = false;
                Color c = m_Room.ambientColor;
                RenderSettings.ambientLight = c;
                var probe = new UnityEngine.Rendering.SphericalHarmonicsL2();
                probe.AddAmbientLight(c);
                RenderSettings.ambientProbe = probe;
            }
        }
    }

    // ---------------------------------------------------------------- every frame

    void Update()
    {
        UpdateMist();
        UpdateReveal();
        if (!m_Ready)
            return;
        float dt = Time.deltaTime;
        UpdateBowl(dt);
        UpdatePedestal(dt);
        UpdateEyes(dt);
        UpdateHeart(dt);
    }

    // ---------------------------------------------------------------- boot: attach this to the room when the game starts

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        new GameObject("SnakeRoom9_Boot").AddComponent<SnakeRoomStage9Boot>();
    }
}

public class SnakeRoomStage9Boot : MonoBehaviour
{
    float m_Next;
    float m_GiveUp = 180f;

    void Update()
    {
        if (Time.unscaledTime < m_Next) return;
        m_Next = Time.unscaledTime + 0.5f;
        m_GiveUp -= 0.5f;
        var room = Object.FindFirstObjectByType<SnakeRoomController>(FindObjectsInactive.Include);
        if (room != null)
        {
            if (room.GetComponent<SnakeRoomStage9>() == null)
                room.gameObject.AddComponent<SnakeRoomStage9>();
            Destroy(gameObject);
        }
        else if (m_GiveUp <= 0f)
        {
            Destroy(gameObject);
        }
    }
}
