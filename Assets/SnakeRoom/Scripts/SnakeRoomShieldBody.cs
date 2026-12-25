using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stage 6e: THE SHIELD LOOKS LIKE A SHIELD. A classic "heater" shield body (flat top, straight sides, pointed bottom) is built around the
/// round mirror, with a green enamel field, a raised silver rim with gold studs, a gold chevron and an emerald gem (the house colours).
/// The round mirror disc in the middle is the real shield of the puzzle and is NOT touched: its mesh, mirror patch, collider, glow rim,
/// Leviosa flight and aiming all stay exactly as they were. This is only a decoration that is built while the game starts and then copies the
/// shield's position every frame (like 6d's frame did); it has no collider.
///
/// Which way is "up"? The mirror disc is round, so the code keeps the heater's tip pointing DOWN (towards the floor) whatever way the disc turns
/// (hanging on the wall, flying, standing on the pedestal, aiming).
/// The glow rim that shows the aim progress (it sits at 0.43-0.5 of the disc radius) is left completely visible: the body starts outside it.
///
/// If the 6d frame (Stage6d_ShieldFrame) exists it is switched off: the two would overlap.
/// If something is missing, the Console says so (look for "[SnakeRoom 6e]").
/// </summary>
public class SnakeRoomShieldBody : MonoBehaviour
{
    public ShieldTarget shield;

    Transform m_Body;
    Vector3 m_LastUp = Vector3.up;
    Material m_Enamel, m_Metal, m_Gold, m_Gem;
    SnakeRoomShieldDecor m_Decor;
    bool m_FrameHidden;
    int m_Tries;

    void Start()
    {
        if (shield == null)
        {
            var room = GetComponent<SnakeRoomController>();
            if (room != null) shield = room.shield;
        }
        if (shield == null)
        {
            Debug.LogWarning("[SnakeRoom 6e] Shield body: no shield found.");
            enabled = false;
            return;
        }
        var lit = Shader.Find("SnakeRoom/FireLit");
        if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            Debug.LogWarning("[SnakeRoom 6e] Shield body: no shader found (SnakeRoom/FireLit).");
            enabled = false;
            return;
        }
        m_Decor = Object.FindFirstObjectByType<SnakeRoomShieldDecor>(FindObjectsInactive.Include);
        if (m_Decor != null) m_Decor.buildShieldFrame = false;

        m_Enamel = Lit(lit, new Color(0.10f, 0.42f, 0.27f), new Color(0.02f, 0.10f, 0.06f));
        m_Metal = Lit(lit, new Color(0.88f, 0.86f, 0.80f), new Color(0.14f, 0.14f, 0.13f));
        m_Gold = Lit(lit, new Color(1f, 0.76f, 0.30f), new Color(0.26f, 0.18f, 0.05f));
        m_Gem = Lit(lit, new Color(0.25f, 1f, 0.55f), new Color(0.20f, 0.85f, 0.40f));
        Build();
    }

    void OnDestroy()
    {
        foreach (var m in new[] { m_Enamel, m_Metal, m_Gold, m_Gem })
            if (m != null) Destroy(m);
    }

    static Material Lit(Shader shader, Color colour, Color selfLight)
    {
        var m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
        if (m.HasProperty("_Color")) m.SetColor("_Color", colour);
        if (m.HasProperty("_SelfLight")) m.SetColor("_SelfLight", selfLight);
        if (m.HasProperty("_FadeDuration")) m.SetFloat("_FadeDuration", 0.01f);
        if (m.HasProperty("_FadeDistance")) m.SetVector("_FadeDistance", new Vector4(1000f, 1001f, 0f, 0f));
        return m;
    }

    void LateUpdate()
    {
        if (m_Body == null || shield == null) return;
        bool on = shield.gameObject.activeInHierarchy;
        if (m_Body.gameObject.activeSelf != on) m_Body.gameObject.SetActive(on);
        Vector3 n = shield.transform.up;                                   // the disc is a flat cylinder: its axis is the face direction
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n);
        if (up.sqrMagnitude < 0.05f) up = m_LastUp; else up.Normalize();
        m_LastUp = up;
        m_Body.SetPositionAndRotation(shield.transform.position, Quaternion.LookRotation(up, n));

        // the 6d frame (if it was built) would overlap this body: switch it off (it is built in Start, so look for it for a few frames)
        if (!m_FrameHidden && m_Decor != null && m_Tries++ < 120)
        {
            var f = m_Decor.transform.Find("Stage6d_ShieldFrame");
            if (f != null) { f.gameObject.SetActive(false); m_FrameHidden = true; }
        }
    }

    // ---------------------------------------------------------------- the body

    void Build()
    {
        var mf = shield.GetComponent<MeshFilter>();
        Vector3 lossy = shield.transform.lossyScale;
        float radius = 0.45f, halfThick = 0.04f;
        if (mf != null && mf.sharedMesh != null)
        {
            var b = mf.sharedMesh.bounds;
            radius = Mathf.Max(b.extents.x * lossy.x, b.extents.z * lossy.z);
            halfThick = b.extents.y * lossy.y;
        }
        if (radius < 0.05f) radius = 0.45f;
        float k = radius / 0.45f;                    // everything below is drawn for a disc of radius 0.45 and scaled by k

        var go = new GameObject("Stage6e_ShieldBody");
        go.transform.SetParent(transform, false);
        m_Body = go.transform;
        m_Body.SetPositionAndRotation(shield.transform.position, shield.transform.rotation);

        // heater outline in the disc plane (x = across, z = up), convex, counter-clockwise
        var outline = new[]
        {
            new Vector2( 0.00f, -1.22f), new Vector2( 0.34f, -0.95f), new Vector2( 0.56f, -0.55f), new Vector2( 0.68f, -0.10f),
            new Vector2( 0.70f,  0.30f), new Vector2( 0.68f,  0.66f), new Vector2( 0.56f,  0.78f), new Vector2( 0.00f,  0.80f),
            new Vector2(-0.56f,  0.78f), new Vector2(-0.68f,  0.66f), new Vector2(-0.70f,  0.30f), new Vector2(-0.68f, -0.10f),
            new Vector2(-0.56f, -0.55f), new Vector2(-0.34f, -0.95f)
        };
        for (int i = 0; i < outline.Length; i++) outline[i] *= k;

        float inner = 0.53f * k;                      // outside the aim-progress rim of the disc (which reaches 0.5)
        float top = Mathf.Max(halfThick * 1.1f, 0.045f * k);

        // profile from the inner edge outwards over the front, round the edge, and back inwards over the back.
        // u = 0 is the inner edge, u = 1 the outer edge (1 = the heater outline at that angle). y = height above the disc plane.
        // material: 0 = enamel, 1 = metal
        var prof = new List<Vector3>();      // x = u, y = height, z = material of the segment that STARTS here
        float t = top;
        prof.Add(new Vector3(0.00f, t * 0.95f, 1));
        prof.Add(new Vector3(0.05f, t * 1.30f, 1));
        prof.Add(new Vector3(0.12f, t * 1.00f, 0));
        prof.Add(new Vector3(0.66f, t * 0.85f, 0));
        prof.Add(new Vector3(0.74f, t * 1.55f, 1));
        prof.Add(new Vector3(0.90f, t * 1.55f, 1));
        prof.Add(new Vector3(0.97f, t * 1.05f, 1));
        prof.Add(new Vector3(1.00f, t * 0.55f, 1));
        int front = prof.Count;
        for (int i = front - 1; i >= 0; i--)
        {
            var p = prof[i];
            float mat = i > 0 ? prof[i - 1].z : 1f;          // on the way back, a segment has the material of the front segment it mirrors
            prof.Add(new Vector3(p.x, -p.y, mat));
        }

        const int N = 96;
        int M = prof.Count;
        var R = new float[N];
        for (int j = 0; j < N; j++)
        {
            float a = j * Mathf.PI * 2f / N;
            R[j] = OutlineRadius(outline, new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
        }
        var verts = new Vector3[N * M];
        var uvs = new Vector2[N * M];
        for (int j = 0; j < N; j++)
        {
            float a = j * Mathf.PI * 2f / N;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            for (int m = 0; m < M; m++)
            {
                float r = Mathf.Lerp(inner, Mathf.Max(R[j], inner + 0.05f), prof[m].x);
                verts[j * M + m] = new Vector3(ca * r, prof[m].y, sa * r);
                uvs[j * M + m] = new Vector2(j / (float)N, prof[m].x);
            }
        }
        var tris = new List<int>[] { new List<int>(), new List<int>() };
        for (int j = 0; j < N; j++)
        {
            int j2 = (j + 1) % N;
            for (int m = 0; m < M; m++)
            {
                int m2 = m + 1;
                bool closing = m2 == M;                       // the last segment joins the back's inner edge to the front's inner edge (the inner wall)
                if (closing) m2 = 0;
                int a0 = j * M + m, b0 = j2 * M + m, c0 = j * M + m2, d0 = j2 * M + m2;
                int sub = m < M - 1 && prof[m].z < 0.5f ? 0 : 1;
                tris[sub].Add(a0); tris[sub].Add(b0); tris[sub].Add(c0);
                tris[sub].Add(b0); tris[sub].Add(d0); tris[sub].Add(c0);
            }
        }
        var mesh = new Mesh { name = "Stage6e_ShieldBody" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.subMeshCount = 2;
        mesh.SetTriangles(tris[0], 0);
        mesh.SetTriangles(tris[1], 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var body = new GameObject("Body");
        body.transform.SetParent(m_Body, false);
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = body.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { m_Enamel, m_Metal };
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // gold bezel ring round the mirror, gold chevron and a gem on each face, studs along the rim
        float h = top * 1.55f;
        foreach (float side in new[] { -1f, 1f })
        {
            var ring = new GameObject("BezelRing");
            ring.transform.SetParent(m_Body, false);
            ring.AddComponent<MeshFilter>().sharedMesh = Torus(inner - 0.004f * k, 0.012f * k, 64, 8);
            ring.AddComponent<MeshRenderer>().sharedMaterial = m_Gold;
            ring.transform.localPosition = new Vector3(0f, side * top * 1.32f, 0f);

            // chevron: two bars forming a "V" in the lower field
            for (int s = -1; s <= 1; s += 2)
            {
                var bar = Part(PrimitiveType.Cube, "Chevron", m_Gold);
                bar.transform.SetParent(m_Body, false);
                bar.transform.localScale = new Vector3(0.40f * k, 0.014f * k, 0.065f * k);
                bar.transform.localPosition = new Vector3(s * 0.17f * k, side * top * 1.25f, -0.80f * k + 0.17f * k * 0.62f);
                bar.transform.localRotation = Quaternion.Euler(0f, -s * 32f, 0f);        // a "V" with its point down
            }
            var gem = Part(PrimitiveType.Sphere, "Gem", m_Gem);
            gem.transform.SetParent(m_Body, false);
            gem.transform.localScale = new Vector3(0.11f * k, 0.05f * k, 0.15f * k);
            gem.transform.localPosition = new Vector3(0f, side * top * 1.35f, -0.66f * k);

            // studs along the rim ridge
            for (int i = 0; i < 16; i++)
            {
                float a = (i + 0.5f) / 16f * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float r = Mathf.Lerp(inner, OutlineRadius(outline, dir), 0.82f);
                var stud = Part(PrimitiveType.Sphere, "Stud", m_Gold);
                stud.transform.SetParent(m_Body, false);
                stud.transform.localScale = new Vector3(0.045f * k, 0.03f * k, 0.045f * k);
                stud.transform.localPosition = new Vector3(dir.x * r, side * h * 1.02f, dir.y * r);
            }
        }
        Debug.Log("[SnakeRoom 6e] Shield body built (disc radius " + radius.ToString("0.00") + " m, scale " + k.ToString("0.00") + ").");
    }

    GameObject Part(PrimitiveType type, string name, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.name = name;
        go.transform.SetParent(m_Body, false);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    /// <summary>Distance from the centre to the (convex) outline along a direction.</summary>
    static float OutlineRadius(Vector2[] poly, Vector2 dir)
    {
        float best = 0f;
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
            Vector2 e = b - a;
            float denom = dir.x * e.y - dir.y * e.x;
            if (Mathf.Abs(denom) < 1e-6f) continue;
            float tRay = (a.x * e.y - a.y * e.x) / denom;                // along the ray
            float tEdge = (a.x * dir.y - a.y * dir.x) / denom;           // along the edge
            if (tRay > 0f && tEdge >= -1e-4f && tEdge <= 1f + 1e-4f)
                best = Mathf.Max(best, tRay);
        }
        return best > 0.05f ? best : 0.7f;
    }

    /// <summary>A thin ring lying in the x-z plane.</summary>
    static Mesh Torus(float radius, float tube, int segs, int sides)
    {
        var v = new Vector3[segs * sides];
        var tri = new List<int>();
        for (int i = 0; i < segs; i++)
        {
            float a = i / (float)segs * Mathf.PI * 2f;
            Vector3 c = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            for (int j = 0; j < sides; j++)
            {
                float b = j / (float)sides * Mathf.PI * 2f;
                v[i * sides + j] = c + outward * (Mathf.Cos(b) * tube) + Vector3.up * (Mathf.Sin(b) * tube);
            }
        }
        for (int i = 0; i < segs; i++)
        {
            int i2 = (i + 1) % segs;
            for (int j = 0; j < sides; j++)
            {
                int j2 = (j + 1) % sides;
                int a0 = i * sides + j, b0 = i2 * sides + j, c0 = i * sides + j2, d0 = i2 * sides + j2;
                tri.Add(a0); tri.Add(c0); tri.Add(b0);
                tri.Add(b0); tri.Add(c0); tri.Add(d0);
            }
        }
        var m = new Mesh { name = "Stage6e_Torus" };
        m.vertices = v;
        m.triangles = tri.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
