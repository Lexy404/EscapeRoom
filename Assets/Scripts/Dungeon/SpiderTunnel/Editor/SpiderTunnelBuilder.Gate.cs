using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The way on from the queen's lair: behind the wall she rams open, a short passage widens into a tall hall lit by
/// many torches (the warm light that shone through the crack), and at its end stand room 4's doors: two leaves that
/// are themselves the relief of the Pergamon giant (the right one mirrored), in a stone portal with a flat arch.
/// </summary>
public static partial class SpiderTunnelBuilder
{
    const string GateTexDir = TexDir + "/Room4Gate";
    // the passage runs straight on from the breach (away from the lair); the gate wall stands GateDist from the cracked
    // wall's foot. The doors: two leaves of 3 x 5.7 m (the relief's own proportions), a rectangular opening.
    const float GateDist = 11.5f, GateHalf = 6f, DoorH = 11.4f;
    const float HallHalf = 11.5f, HallRy = 14f, HallYc = 5f, GateMouth = 2.05f;
    // the door's root stands this far behind the gate wall: its leaves' faces are 0.15 m in front of the wall
    const float GateDoorBack = 0.35f;
    const float MouthHalf = 2.05f, MouthTop = 3.4f, LairWall = 1.6f; // the opening behind the slab; the rock round it
    const float GateCove = 14.2f, GateCoveR = 4f; // the gate's wall starts to curve over into the vault at this height
    const float GatePassage = 6.5f; // how deep the dark passage behind the doors goes (room 4 is not joined yet)
    const float PortalFront = -(GateDoorBack + 0.8f); // the portal's face, in the door's space

    /// <summary>The torches' flames (tunnel space) and how bright each is: their light is baked with the fungi's.</summary>
    struct GateLamp { public Vector3 p; public Color c; public float strength, reach; }
    static readonly List<GateLamp> s_Lanterns = new List<GateLamp>();

    static void GateLight(Vector3 p, Color c, float strength, float reach)
    {
        s_Lanterns.Add(new GateLamp { p = p, c = c.linear, strength = strength, reach = reach });
    }
    static bool s_WebGuard;

    static Vector3 GateAx { get { var a = -s_BreachN; a.y = 0f; return a.normalized; } }
    static Vector3 GateSide { get { return Vector3.Cross(Vector3.up, GateAx).normalized; } }

    /// <summary>Along the passage (0 at the cracked wall's foot) and across it (+ = right, looking at the gate).</summary>
    static Vector2 GateUV(Vector3 q)
    {
        var r = q - s_Breach;
        var ax = GateAx; var side = GateSide;
        return new Vector2(r.x * ax.x + r.z * ax.z, r.x * side.x + r.z * side.z);
    }

    static Vector3 GatePoint(float u, float v, float y)
    {
        var p = s_Breach + GateAx * u + GateSide * v;
        p.y = y;
        return p;
    }

    /// <summary>In the hall past the queen's wall (no webs there: the spiders shun its light).</summary>
    static bool InGate(Vector3 p)
    {
        if (!s_BreachOn)
            return false;
        var uv = GateUV(p);
        return uv.x > -0.2f && uv.x < GateDist + 2f && Mathf.Abs(uv.y) < HallHalf + 2f;
    }

    /// <summary>The passage and hall (negative = air): from the slab's width it flares into a tall vault; the gate wall
    /// ends it, with a niche the shape of the doors.</summary>
    static float GateField(Vector3 q, float lair)
    {
        var uv = GateUV(q);
        float u = uv.x, v = uv.y;
        // as wide as the queen's slab where it opens (so the doors show at once), then up into the vault
        float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 5.5f, u));
        float w = Mathf.Lerp(GateMouth, HallHalf, t), ry = Mathf.Lerp(GateMouth, HallRy, t), yc = Mathf.Lerp(1.5f, HallYc, t);
        // an ellipse's distance, near enough (k0 (k0 - 1) / k1): no rock islands in the air
        float ex = v / w, ey = (q.y - yc) / ry;
        float k0 = Mathf.Sqrt(ex * ex + ey * ey);
        float fx = v / (w * w), fy = (q.y - yc) / (ry * ry);
        float k1 = Mathf.Max(Mathf.Sqrt(fx * fx + fy * fy), 1e-5f);
        float hall = k0 * (k0 - 1f) / k1;
        // the gate's wall stands straight up past the portal's arch, then curves over into the vault (a half dome):
        // no hard crease where it meets the ceiling or the side walls
        float over = Mathf.Max(0f, q.y - GateCove);
        float endWall = u - GateDist + over * over / (2f * GateCoveR);
        hall = -SMin(-hall, -endWall, 2f);
        hall = Mathf.Max(hall, -0.6f - u);
        float opening = Mathf.Max(Mathf.Abs(v) - (GateHalf + 0.05f), q.y - (DoorH + 0.05f));
        float niche = Mathf.Max(opening, Mathf.Max(GateDist - 0.3f - u, u - (GateDist + GatePassage))); // the dark way on behind the doors
        // between the lair and the hall the rock stays thick, but for the opening the queen's slab covers: without this the
        // hall flares through the lair's wall beside the slab (lair = the distance to the lair without the passage)
        float mouth = new Vector2(Mathf.Max(Mathf.Abs(v) - MouthHalf + 1.1f, 0f), Mathf.Max(q.y - MouthTop + 1.1f, 0f)).magnitude - 1.1f; // rounded on top
        hall = Mathf.Max(hall, Mathf.Min(LairWall - lair, mouth));
        return Mathf.Min(hall, niche);
    }

    /// <summary>The rock calms down by the gate wall: the portal stands against an even face.</summary>
    static float GateCalm(Vector3 q)
    {
        var uv = GateUV(q);
        if (Mathf.Abs(uv.y) > 9f)
            return 1f;
        float calm = Mathf.Lerp(1f, 0.15f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GateDist - 1.6f, GateDist - 0.3f, uv.x)));
        // above the portal the rock is rough again: the cove is cave rock like the rest of the vault
        return Mathf.Lerp(calm, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GateCove - 0.3f, GateCove + 1.5f, q.y)));
    }

    // ---------------------------------------------------------------- build

    static void BuildGate(Transform parent, System.Text.StringBuilder log)
    {
        Folder(GateTexDir);
        s_Lanterns.Clear();
        var root = new GameObject("Room4Gate").transform;
        root.SetParent(parent, false);
        var door = BuildGateDoor(root);
        BuildPortal(root, door);
        int n = BuildColumns(root, door);
        BuildGateFx(root, door);
        int stones = BuildGateRubble(root);
        log.AppendLine("room 4 gate at " + door.localPosition.ToString("F1") + ", columns " + n + ", stones " + stones + ", piers " + string.Join(" ", s_PierDepths.ConvertAll(d => d.ToString("F1")).ToArray()));
    }

    // ---------------------------------------------------------------- the doors

    static Transform BuildGateDoor(Transform root)
    {
        var go = new GameObject("Room4Door");
        go.transform.SetParent(root, false);
        go.transform.localPosition = GatePoint(GateDist + GateDoorBack, 0f, 0f);
        go.transform.localRotation = Quaternion.LookRotation(GateAx, Vector3.up);
        var blocker = go.AddComponent<BoxCollider>();
        blocker.center = new Vector3(0f, DoorH * 0.5f, -0.3f);
        blocker.size = new Vector3(2f * GateHalf, DoorH, 0.5f);

        // each leaf its own cracks and moss (made by gate_relief2.py and moss.py): never a mirrored copy
        var reliefMatL = ReliefMaterial("_L");
        var reliefMatR = ReliefMaterial("_R");
        var reliefL = SaveMesh(BuildRelief(false));
        var reliefR = SaveMesh(BuildRelief(true));
        var slab = SaveMesh(BuildLeafSlab());
        System.Func<string, float, Mesh, float, Material, Transform> leaf = (name, hingeX, reliefMesh, dir, relief) =>
        {
            var hinge = new GameObject(name).transform;
            hinge.SetParent(go.transform, false);
            hinge.localPosition = new Vector3(hingeX, 0f, -0.5f);
            var col = hinge.gameObject.AddComponent<BoxCollider>();
            // the slab and the relief standing proud of it: the player can't walk into the stone
            col.center = new Vector3(dir * LeafW * 0.5f, DoorH * 0.5f, (0.32f - 0.01f - ReliefDepth) * 0.5f);
            col.size = new Vector3(LeafW, DoorH, 0.33f + ReliefDepth);
            var body = Part("Slab", hinge, slab, relief, false);
            body.transform.localPosition = new Vector3(dir * LeafW * 0.5f, 0.12f, 0f);
            var r = Part("Relief", hinge, reliefMesh, relief, false);
            r.transform.localPosition = new Vector3(dir * LeafW * 0.5f, 0.12f, 0f);
            // the cobra's neck and head grow out of the big snake's coil, where the frieze's worn head was
            var suffix = dir > 0f ? "_L" : "_R";
            var cobra = Part("Cobra", hinge, SaveMesh(BuildCobra(dir < 0f)), CobraMaterial(suffix), false);
            cobra.transform.localPosition = r.transform.localPosition;
            var cb = cobra.AddComponent<BoxCollider>();
            cb.size *= 0.85f;
            return hinge;
        };
        var left = leaf("Leaf_L", -GateHalf, reliefL, 1f, reliefMatL);
        var right = leaf("Leaf_R", GateHalf, reliefR, -1f, reliefMatR);
        // they swing slowly towards the player when he comes near (GateApproach, set up with the glow in BuildGateFx)
        go.AddComponent<AudioSource>();
        var sd = go.AddComponent<SerpentDoor>();
        var so = new SerializedObject(sd);
        so.FindProperty("leftLeaf").objectReferenceValue = left;
        so.FindProperty("rightLeaf").objectReferenceValue = right;
        so.FindProperty("openAngle").floatValue = 69f; // from 71 degrees on the cobra's coil would cut into the portal's jamb
        so.FindProperty("openSeconds").floatValue = 18f;
        so.FindProperty("latchJolt").floatValue = 0.8f;
        so.FindProperty("blocker").objectReferenceValue = blocker;
        so.FindProperty("swingSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Dungeon/SFX_Gate4Swing.wav");
        so.FindProperty("slamSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Dungeon/SFX_GateSlam.wav");
        so.ApplyModifiedPropertiesWithoutUndo();
        return go.transform;
    }

    const float LeafW = GateHalf - 0.04f, LeafH = DoorH - 0.12f;
    // the height: the photo's brightness split by scale (big forms deep, a face's masses shallow and never jutting out
    // over what is above them, fine detail only in the normal map), made by gate_height_split.py (variant 3)
    static float ReliefDepth = 1.081f;
    static string ReliefHeightFile = "T_GateRelief_Height_Split.png"; // in GateTexDir, or an absolute path // how far the relief stands proud of its leaf at its highest

    static Material ReliefMaterial(string leaf)
    {
        var color = GateTex("T_GateRelief_Color" + leaf + ".png", false);
        var normal = GateTex("T_GateRelief_Normal" + leaf + ".png", true);
        return Mat("M_GateRelief" + leaf, "Assets/Materials/Dungeon/Room3/M_R3_Iron.mat", m =>
        {
            m.SetTexture("_BaseMap", color);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.9f));
            m.SetFloat("_UseMeshUV", 1f);
            m.SetFloat("_Triplanar", 0f);
            m.SetFloat("_DungeonSpace", 0f);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            m.SetFloat("_GrimeStrength", 0f);
            m.SetFloat("_WearStrength", 0f);
            m.SetFloat("_Dust", 0f);
            m.SetFloat("_GlossMask", 0f);
            m.SetFloat("_Gloss", 0.45f);
            m.SetFloat("_GlossPower", 20f);
            m.SetColor("_SelfLight", Color.black);
        });
    }

    static Material CobraMaterial(string leaf)
    {
        var color = GateTex("T_GateCobra_Color" + leaf + ".png", false);
        var normal = GateTex("T_GateCobra_Normal.png", true);
        return Mat("M_GateCobra" + leaf, MatDir + "/M_GateRelief" + leaf + ".mat", m =>
        {
            m.SetTexture("_BaseMap", color);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_Gloss", 0.3f);
        });
    }

    /// <summary>The cobra about to bite the giant's throat (GateCobra.bytes: a dense model made light, already posed in the
    /// left leaf's space, its neck growing out of the relief's coil; its scales are in the normal map).</summary>
    static Mesh BuildCobra(bool mirrored)
    {
        var v = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); int[] t;
        using (var r = new System.IO.BinaryReader(System.IO.File.OpenRead(GateTexDir + "/GateCobra.bytes")))
        {
            int nv = r.ReadInt32(), nt = r.ReadInt32();
            for (int i = 0; i < nv; i++)
            {
                float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle();
                v.Add(new Vector3(mirrored ? -x : x, y, z));
                nrm.Add(Vector3.back);
                uv.Add(new Vector2(r.ReadSingle(), r.ReadSingle()));
            }
            t = new int[nt];
            for (int i = 0; i < nt; i++) t[i] = r.ReadInt32();
        }
        if (mirrored)
            for (int i = 0; i < t.Length; i += 3) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
        var m = new Mesh { name = "SpiderTunnel_GateCobra" + (mirrored ? "_R" : "_L") };
        // smooth normals, the same on both sides of a UV seam
        var sum = new Dictionary<Vector3, Vector3>();
        for (int i = 0; i < t.Length; i += 3)
        {
            var n = Vector3.Cross((v[t[i + 1]] - v[t[i]]) * 100f, (v[t[i + 2]] - v[t[i]]) * 100f);
            for (int k = 0; k < 3; k++) { Vector3 o; sum.TryGetValue(v[t[i + k]], out o); sum[v[t[i + k]]] = o + n; }
        }
        for (int i = 0; i < v.Count; i++) { Vector3 o; if (sum.TryGetValue(v[i], out o)) nrm[i] = (o * 1000f).normalized; }
        m.SetVertices(v); m.SetNormals(nrm); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }

    static Texture2D GateTex(string file, bool normalMap, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        var path = GateTexDir + "/" + file;
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp != null)
        {
            var type = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != type || imp.maxTextureSize != 2048 || imp.wrapMode != wrap)
            {
                imp.textureType = type;
                imp.maxTextureSize = 2048;
                imp.wrapMode = wrap;
                imp.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>The leaf behind the relief: a thick slab, its sides in the relief's dark frame colour.</summary>
    static Mesh BuildLeafSlab()
    {
        var b = new MeshBuilder();
        AddBox(b, new Vector3(0f, LeafH * 0.5f, 0.16f), Quaternion.identity, new Vector3(LeafW, LeafH, 0.32f));
        for (int i = 0; i < b.uvs.Count; i++) b.uvs[i] = new Vector2(0.005f, 0.005f);
        return b.ToMesh("SpiderTunnel_GateLeafSlab");
    }

    /// <summary>The relief: a grid raised by the height map (the whole leaf, up to 0.3 m proud of it, towards -z), closed
    /// round its edge. Mirrored: the same, flipped left to right.</summary>
    static Mesh BuildRelief(bool mirrored)
    {
        var hm = new Texture2D(2, 2);
        hm.LoadImage(System.IO.File.ReadAllBytes(ReliefHeightFile.StartsWith("/") ? ReliefHeightFile : GateTexDir + "/" + ReliefHeightFile));
        const int NX = 140, NY = 268;
        const float Back = 0.01f;
        var v = new List<Vector3>(); var uvs = new List<Vector2>(); var t = new List<int>();
        float sx = mirrored ? -1f : 1f;
        for (int j = 0; j < NY; j++)
            for (int i = 0; i < NX; i++)
            {
                float a = i / (NX - 1f), b = j / (NY - 1f);
                float h = hm.GetPixelBilinear(a, b).r;
                v.Add(new Vector3(sx * (a - 0.5f) * LeafW, b * LeafH, -(Back + h * ReliefDepth)));
                uvs.Add(new Vector2(a, b));
            }
        System.Action<int, int, int> tri = (p, q, r) =>
        {
            if (mirrored) { t.Add(p); t.Add(r); t.Add(q); }
            else { t.Add(p); t.Add(q); t.Add(r); }
        };
        for (int j = 0; j + 1 < NY; j++)
            for (int i = 0; i + 1 < NX; i++)
            {
                int a = j * NX + i, b = a + 1, c = a + NX, d = c + 1;
                tri(a, c, d); tri(a, d, b);
            }
        // the edge: from the surface down to the leaf
        var ring = new List<int>();
        for (int i = 0; i < NX; i++) ring.Add(i);
        for (int j = 1; j < NY; j++) ring.Add(j * NX + NX - 1);
        for (int i = NX - 2; i >= 0; i--) ring.Add((NY - 1) * NX + i);
        for (int j = NY - 2; j > 0; j--) ring.Add(j * NX);
        int baseIdx = v.Count;
        foreach (int k in ring)
        {
            var p = v[k];
            v.Add(new Vector3(p.x, p.y, -Back));
            uvs.Add(uvs[k]);
        }
        for (int k = 0; k < ring.Count; k++)
        {
            int k2 = (k + 1) % ring.Count;
            int top0 = ring[k], top1 = ring[k2], bot0 = baseIdx + k, bot1 = baseIdx + k2;
            tri(bot0, top0, top1); tri(bot0, top1, bot1);
        }
        Object.DestroyImmediate(hm);
        var m = new Mesh { name = "SpiderTunnel_GateRelief" + (mirrored ? "_R" : "_L"), indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(v); m.SetUVs(0, uvs); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }

    // ---------------------------------------------------------------- the stone portal

    /// <summary>Blocks round the doors, in the door's space (front = -z): jambs of uneven courses (quoins), a flat arch of
    /// wedge stones over the opening with a proud keystone, a threshold. Each block a little off true.</summary>
    static void BuildPortal(Transform root, Transform door)
    {
        var rng = new System.Random(404);
        System.Func<float, float, float> Rr = (a, b) => a + (float)rng.NextDouble() * (b - a);
        var v = new List<Vector3>(); var nrm = new List<Vector3>(); var uvs = new List<Vector2>(); var t = new List<int>();
        System.Action<Vector3[]> hexa = c =>
        {
            // c: 0..3 the front face, 4..7 the back face, in the same order round
            var mid = Vector3.zero;
            foreach (var p in c) mid += p;
            mid /= 8f;
            int[][] faces = { new[] { 0, 1, 2, 3 }, new[] { 7, 6, 5, 4 }, new[] { 0, 4, 5, 1 }, new[] { 1, 5, 6, 2 }, new[] { 2, 6, 7, 3 }, new[] { 3, 7, 4, 0 } };
            foreach (var f in faces)
            {
                Vector3 a = c[f[0]], b = c[f[1]], cc = c[f[2]], d = c[f[3]];
                var n = Vector3.Cross(b - a, cc - a).normalized;
                if (Vector3.Dot(n, (a + b + cc + d) * 0.25f - mid) < 0f)
                {
                    var tmp = b; b = d; d = tmp;
                    n = -n;
                }
                int s = v.Count;
                v.Add(a); v.Add(b); v.Add(cc); v.Add(d);
                for (int k = 0; k < 4; k++) { nrm.Add(n); uvs.Add(Vector2.zero); }
                t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
            }
        };
        const float back = 0.05f, gap = 0.045f;
        float front = PortalFront;
        System.Func<float, Vector3, Vector3> jit = (s, p) => p + new Vector3(Rr(-s, s), Rr(-s, s), Rr(-s, s));
        // jambs: courses of uneven height, alternately wide and narrow, up to the arch
        foreach (float side in new[] { -1f, 1f })
        {
            float y = 0f;
            int course = 0;
            while (y < DoorH - 0.05f)
            {
                float h = Mathf.Min(Rr(1.05f, 1.55f), DoorH - y);
                if (DoorH - y - h < 0.7f) h = DoorH - y;
                float wid = (course % 2 == 0 ? 1.6f : 1.2f) + Rr(-0.08f, 0.08f);
                float x0 = side * (GateHalf - 0.02f), x1 = side * (GateHalf - 0.02f + wid);
                float y0 = y + gap * 0.5f, y1 = y + h - gap * 0.5f;
                float f = front + Rr(-0.07f, 0.06f) - (course == 0 ? 0.1f : 0f);
                hexa(new[] { jit(0.012f, new Vector3(x0, y0, f)), jit(0.012f, new Vector3(x0, y1, f)), jit(0.012f, new Vector3(x1, y1, f)), jit(0.012f, new Vector3(x1, y0, f)),
                    new Vector3(x0, y0, back), new Vector3(x0, y1, back), new Vector3(x1, y1, back), new Vector3(x1, y0, back) });
                y += h;
                course++;
            }
        }
        // the flat arch: wedge stones fanning from a point far below, over the whole width of the jambs
        const int NW = 11;
        float span = GateHalf + 1.6f, archH = 1.8f;
        var fan = new Vector3(0f, DoorH - 12f, 0f);
        for (int i = 0; i < NW; i++)
        {
            bool key = i == NW / 2;
            float xa = -span + 2f * span * i / NW + gap * 0.5f, xb = -span + 2f * span * (i + 1) / NW - gap * 0.5f;
            var b0 = new Vector3(xa, DoorH, 0f); var b1 = new Vector3(xb, DoorH, 0f);
            float k = (12f + archH + (key ? 0.5f : Rr(-0.08f, 0.08f))) / 12f;
            var t0 = fan + (b0 - fan) * k; var t1 = fan + (b1 - fan) * k;
            if (key) { b0.y -= 0.2f; b1.y -= 0.2f; }
            float f = front + Rr(-0.03f, 0.03f) - (key ? 0.12f : 0f);
            hexa(new[] { jit(0.01f, b0 + Vector3.forward * f), jit(0.01f, t0 + Vector3.forward * f), jit(0.01f, t1 + Vector3.forward * f), jit(0.01f, b1 + Vector3.forward * f),
                b0 + Vector3.forward * back, t0 + Vector3.forward * back, t1 + Vector3.forward * back, b1 + Vector3.forward * back });
        }
        // a cornice over the arch
        hexa(new[] { new Vector3(-span - 0.15f, DoorH + archH + 0.33f, front - 0.14f), new Vector3(-span - 0.15f, DoorH + archH + 0.58f, front - 0.16f),
            new Vector3(span + 0.15f, DoorH + archH + 0.58f, front - 0.16f), new Vector3(span + 0.15f, DoorH + archH + 0.33f, front - 0.14f),
            new Vector3(-span - 0.15f, DoorH + archH + 0.33f, back), new Vector3(-span - 0.15f, DoorH + archH + 0.58f, back),
            new Vector3(span + 0.15f, DoorH + archH + 0.58f, back), new Vector3(span + 0.15f, DoorH + archH + 0.33f, back) });
        // a threshold slab under the doors
        hexa(new[] { new Vector3(-GateHalf - 0.3f, -0.05f, front - 0.25f), new Vector3(-GateHalf - 0.3f, 0.06f, front - 0.25f), new Vector3(GateHalf + 0.3f, 0.07f, front - 0.25f), new Vector3(GateHalf + 0.3f, -0.05f, front - 0.25f),
            new Vector3(-GateHalf - 0.3f, -0.05f, back), new Vector3(-GateHalf - 0.3f, 0.06f, back), new Vector3(GateHalf + 0.3f, 0.07f, back), new Vector3(GateHalf + 0.3f, -0.05f, back) });
        var m = new Mesh { name = "SpiderTunnel_GatePortal" };
        m.SetVertices(v); m.SetNormals(nrm); m.SetUVs(0, uvs); m.SetTriangles(t, 0); m.RecalculateBounds();
        // the tunnel's own plain stone, a little cleaner (dressed blocks): only the doors carry room 3's veined dark
        var stone = Mat("M_GateStone", MatDir + "/M_SpiderRock.mat", mm =>
        {
            mm.SetFloat("_TileSize", 1.7f);
            mm.SetFloat("_MossLevel", 0f);
            mm.SetFloat("_GrimeStrength", 0.6f);
        });
        var g = Part("Portal", root, SaveMesh(m), stone, true);
        g.transform.localPosition = door.localPosition;
        g.transform.localRotation = door.localRotation;
    }

    // ---------------------------------------------------------------- the columns

    /// <summary>Fluted columns of old sandstone, engaged in the rock: half of each stands out of the wall, the back
    /// half is in it. A square plinth, a base of two tori round a hollow, a fluted shaft (slight entasis, its flutes
    /// stopping short of the ends), an astragal, and on top, in place of a capital, a bronze bowl with the basilisk's
    /// green fire. The great pair stands against the portal, in the gate's wall; two lower pairs down the hall's walls.
    /// Their fire's light is baked into the glow.</summary>
    static readonly List<float> s_PierDepths = new List<float>();
    static readonly List<Vector4> s_ColumnFeet = new List<Vector4>(); // xyz the foot, w how far round it to keep clear

    static int BuildColumns(Transform root, Transform door)
    {
        s_ColumnFeet.Clear(); s_PierDepths.Clear();
        var rng = new System.Random(808);
        System.Func<float, float, float> Rr = (a, b) => a + (float)rng.NextDouble() * (b - a);
        var cv = new List<Vector3>(); var ct = new List<int>();
        var bowlB = new MeshBuilder();
        var embers = new MeshBuilder();
        var flames = new List<Vector3>(); var fn = new List<Vector3>(); var fuv = new List<Vector2>(); var ft = new List<int>();
        int fireId = 0, count = 0;

        // one column, its foot at foot, its back (local +z) into the rock along back, h tall to the bowl; the bowl sits
        // bowlOut in front of the axis, on a slab that juts out to carry it
        System.Action<Vector3, Vector3, float, float> column = (foot, back, h, bowlOut) =>
        {
            back.y = 0f; back.Normalize();
            var rot = Quaternion.LookRotation(back, Vector3.up) * Quaternion.Euler(Rr(-0.6f, 0.6f), 0f, Rr(-0.6f, 0.6f));
            float r = h * 0.072f;                       // the shaft's radius at its foot
            System.Func<Vector3, Vector3> W = p => foot + rot * p;
            float ph = r * 0.62f, pw = r * 1.48f;
            System.Action<Vector3[]> block = k =>
            {
                int[][] faces = { new[] { 0, 1, 2, 3 }, new[] { 7, 6, 5, 4 }, new[] { 0, 4, 5, 1 }, new[] { 1, 5, 6, 2 }, new[] { 2, 6, 7, 3 }, new[] { 3, 7, 4, 0 } };
                var mid = Vector3.zero; foreach (var q in k) mid += q; mid /= 8f;
                foreach (var f in faces)
                {
                    Vector3 a = k[f[0]], b = k[f[1]], c = k[f[2]], d = k[f[3]];
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c + d) * 0.25f - mid) < 0f) { var tmp = b; b = d; d = tmp; }
                    int s = cv.Count;
                    cv.Add(a); cv.Add(b); cv.Add(c); cv.Add(d);
                    ct.Add(s); ct.Add(s + 1); ct.Add(s + 2); ct.Add(s); ct.Add(s + 2); ct.Add(s + 3);
                }
            };
            // an upright box in the column's space: x0..x1, y0..y1, z0..z1, its top corners a little chipped
            System.Action<float, float, float, float, float, float> box = (x0, x1, y0, y1, z0, z1) =>
            {
                block(new[] { W(new Vector3(x0, y0, z0)), W(new Vector3(x0, y0, z1)), W(new Vector3(x1, y0, z1)), W(new Vector3(x1, y0, z0)),
                    W(new Vector3(x0 + Rr(0f, 0.03f), y1 - Rr(0f, 0.03f), z0 + Rr(0f, 0.03f))), W(new Vector3(x0, y1, z1)), W(new Vector3(x1, y1, z1)), W(new Vector3(x1 - Rr(0f, 0.03f), y1 - Rr(0f, 0.03f), z0 + Rr(0f, 0.03f))) });
            };
            // the plinth: a square block, its edges a little chipped
            {
                var k = new Vector3[8];
                Vector3[] sq = { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) };
                for (int i = 0; i < 4; i++)
                {
                    k[i] = W(new Vector3(sq[i].x * pw, -0.3f, sq[i].z * pw));
                    k[i + 4] = W(new Vector3(sq[i].x * (pw + Rr(-0.04f, 0f)), ph + Rr(-0.03f, 0f), sq[i].z * (pw + Rr(-0.04f, 0f))));
                }
                block(k);
            }
            // a lathe: rings (y, radius) round the axis; radius may vary round (flutes) and the stone is worn unevenly
            const int Sides = 120;
            float wearSeed = Rr(0f, 100f);
            System.Action<List<Vector2>, System.Func<float, float, float>> lathe = (rings, mod) =>
            {
                int s0 = cv.Count;
                for (int j = 0; j < rings.Count; j++)
                    for (int i = 0; i <= Sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / Sides;
                        float rad = rings[j].y;
                        if (mod != null) rad = mod(rings[j].x, a) * rad;
                        // wear: soft dents, more on the edges facing the hall
                        float wn = Noise(new Vector3(Mathf.Cos(a) * 2.2f + wearSeed, rings[j].x * 1.4f, Mathf.Sin(a) * 2.2f));
                        rad *= 1f - 0.012f * Mathf.Max(0f, wn);
                        cv.Add(W(new Vector3(Mathf.Sin(a) * rad, rings[j].x, -Mathf.Cos(a) * rad)));
                    }
                for (int j = 0; j < rings.Count - 1; j++)
                    for (int i = 0; i < Sides; i++)
                    {
                        int a0 = s0 + j * (Sides + 1) + i, b0 = a0 + Sides + 1;
                        ct.Add(a0); ct.Add(b0); ct.Add(a0 + 1);
                        ct.Add(a0 + 1); ct.Add(b0); ct.Add(b0 + 1);
                    }
            };
            // a moulding profile: points (y, radius) along quarter or half rounds
            System.Action<List<Vector2>, float, float, float, float, bool> round = (list, y0, y1, rIn, bulge, convex) =>
            {
                for (int i = 0; i <= 6; i++)
                {
                    float t = i / 6f;
                    float s = Mathf.Sin(t * Mathf.PI);
                    list.Add(new Vector2(Mathf.Lerp(y0, y1, t), rIn + (convex ? bulge : -bulge) * s));
                }
            };
            // the base: torus, fillet, hollow (scotia), fillet, torus, fillet
            var baseRings = new List<Vector2>();
            float y = ph;
            baseRings.Add(new Vector2(y, r * 1.36f));
            round(baseRings, y, y + r * 0.34f, r * 1.36f, r * 0.1f, true); y += r * 0.34f;
            baseRings.Add(new Vector2(y, r * 1.24f)); baseRings.Add(new Vector2(y + r * 0.05f, r * 1.24f)); y += r * 0.05f;
            round(baseRings, y, y + r * 0.2f, r * 1.2f, r * 0.12f, false); y += r * 0.2f;
            baseRings.Add(new Vector2(y, r * 1.16f)); baseRings.Add(new Vector2(y + r * 0.04f, r * 1.16f)); y += r * 0.04f;
            round(baseRings, y, y + r * 0.26f, r * 1.12f, r * 0.08f, true); y += r * 0.26f;
            baseRings.Add(new Vector2(y, r * 1.04f)); baseRings.Add(new Vector2(y + r * 0.07f, r * 1.04f)); y += r * 0.07f;
            baseRings.Add(new Vector2(y, r * 1.0f));
            lathe(baseRings, null);
            // the shaft: entasis (a third of the way up it is fullest), 20 flutes with fillets between, ending in rounds
            float shaftY0 = y, shaftY1 = h - r * 0.55f;
            var shaft = new List<Vector2>();
            const int SR = 36;
            for (int j = 0; j <= SR; j++)
            {
                float t = j / (float)SR;
                float ent = 1f - 0.14f * t * t + 0.025f * Mathf.Sin(t * Mathf.PI);
                shaft.Add(new Vector2(Mathf.Lerp(shaftY0, shaftY1, t), r * ent));
            }
            float flutes = 20f, len = shaftY1 - shaftY0;
            lathe(shaft, (yy, a) =>
            {
                float t = (yy - shaftY0) / len;
                float ends = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.05f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - t) / 0.05f));
                float ph2 = Mathf.Repeat(a * flutes / (Mathf.PI * 2f), 1f);
                float flute = Mathf.Clamp01((Mathf.Abs(ph2 - 0.5f) - 0.0f) / 0.38f);   // 0 mid flute .. 1 fillet
                float depth = Mathf.Sqrt(Mathf.Max(0f, 1f - flute * flute));            // a round groove
                float fillet = Mathf.Abs(ph2 - 0.5f) > 0.38f ? 1f : 0f;
                return 1f - 0.075f * depth * (1f - fillet) * ends;
            });
            // the astragal and the necking under the bowl
            var top = new List<Vector2>();
            y = shaftY1;
            float rt = r * 0.86f;
            top.Add(new Vector2(y, rt));
            round(top, y, y + r * 0.18f, rt, r * 0.1f, true); y += r * 0.18f;
            top.Add(new Vector2(y, rt * 0.98f)); top.Add(new Vector2(y + r * 0.06f, rt * 0.98f)); y += r * 0.06f;
            top.Add(new Vector2(y + r * 0.2f, rt * 0.9f)); y += r * 0.2f;
            round(top, y, y + r * 0.11f, rt * 1.0f, r * 0.05f, true); y += r * 0.11f;
            top.Add(new Vector2(y, rt * 0.6f)); top.Add(new Vector2(y + 0.02f, 0.01f));
            lathe(top, null);
            // the pier behind: the column stands half out of it, and it runs back into the rock; a cap slab on top
            float pier = pw * 0.92f;
            float bs = r / 0.72f;
            // the pier runs back into the rock, but never out of it on the far side (into the nest): it stops 0.3 m short
            // of wherever the rock behind it ends, sounded at its corners from the foot to the top
            float depth = 4.5f;
            foreach (float sy in new[] { 0.3f, y * 0.33f, y * 0.66f, y })
                foreach (float sx in new[] { -pier - r * 0.12f, 0f, pier + r * 0.12f })
                {
                    bool inRock = false;
                    for (float z = 0f; z < 4.5f; z += 0.1f)
                    {
                        float f = Field(W(new Vector3(sx, sy, z)));
                        if (f > 0f) inRock = true;
                        else if (inRock && f < -0.02f) { depth = Mathf.Min(depth, z - 0.3f); break; }
                    }
                }
            depth = Mathf.Max(depth, 0.3f);
            box(-pier, pier, -0.3f, y - r * 0.3f, 0f, depth);
            box(-pier - r * 0.12f, pier + r * 0.12f, y - r * 0.3f, y, -Mathf.Max(r * 0.12f, bowlOut + 0.5f * bs), depth);
            s_PierDepths.Add(depth);
            // the bowl on top: bronze, wide and shallow, sitting on its foot ring
            var bowlFoot = W(new Vector3(0f, y, -bowlOut));
            var prof = new List<Vector3>(); var rad2 = new List<float>();
            float[] ry = { 0f, 0.12f, 0.2f, 0.32f, 0.5f, 0.66f, 0.74f };
            float[] rr = { 0.42f, 0.32f, 0.38f, 0.66f, 0.84f, 0.92f, 0.96f };
            for (int i = 0; i < ry.Length; i++) { prof.Add(bowlFoot + Vector3.up * ry[i] * bs); rad2.Add(rr[i] * bs); }
            bowlB.AddTube(prof, rad2, 24, 0.5f);
            embers.AddDisc(bowlFoot + Vector3.up * 0.6f * bs, Vector3.up, 0.86f * bs, 18, 0.1f);
            for (int k = 0; k < 3; k++)
            {
                var f = bowlFoot + Vector3.up * 0.55f * bs + new Vector3(Rr(-0.25f, 0.25f), 0f, Rr(-0.25f, 0.25f)) * bs;
                int f0 = flames.Count;
                float sz = k == 0 ? 0f : Rr(0.55f, 0.8f);
                for (int q = 0; q < 4; q++) { flames.Add(f); fn.Add(new Vector3(fireId * 5.3f + 2f, sz, 0f)); }
                fuv.Add(new Vector2(0f, 0f)); fuv.Add(new Vector2(0f, 1f)); fuv.Add(new Vector2(1f, 1f)); fuv.Add(new Vector2(1f, 0f));
                ft.Add(f0); ft.Add(f0 + 1); ft.Add(f0 + 2); ft.Add(f0); ft.Add(f0 + 2); ft.Add(f0 + 3);
                fireId++;
            }
            GateLight(bowlFoot + Vector3.up * 1.5f * bs, EmeraldFire, 0.6f, 9f);
            s_ColumnFeet.Add(new Vector4(foot.x, foot.y, foot.z, pw * 1.5f));
            count++;
        };
        // the floor under p
        // the floor under the wall point p, looked for from a little out in the hall (p itself is on the rock)
        System.Func<Vector3, Vector3, float> floorAt = (p, back) =>
        {
            var from = p - new Vector3(back.x, 0f, back.z).normalized * 1.2f;
            return March(new Vector3(from.x, 2.5f, from.z), Vector3.down, 12f).y - 0.25f;
        };

        // the great pair: right against the portal's jambs, half sunk in the gate's own wall (its face is GateDoorBack in
        // front of the door's root); the bowls jut out on their slabs so the fire burns clear of the rock
        foreach (float sd in new[] { -1f, 1f })
        {
            const float great = 10.5f;
            float r = great * 0.072f;
            var hit = door.localPosition + door.localRotation * new Vector3(sd * (GateHalf + 1.7f + r), 0f, -GateDoorBack - 0.05f);
            column(new Vector3(hit.x, floorAt(hit, GateAx), hit.z), GateAx, great, 0.75f);
        }
        // down the hall: two pairs, a little lower, half in the side walls
        var sideDir = GateSide;
        float[] us = { 3.4f, 7.4f };
        foreach (float u in us)
            foreach (float sd in new[] { -1f, 1f })
            {
                const float lower = 9.2f;
                var hitTop = March(GatePoint(u, 0f, lower + 1f), sideDir * sd, 14f);
                var hitLow = March(GatePoint(u, 0f, 2f), sideDir * sd, 14f);
                var n = -Grad(hitLow); n.y = 0f;
                n = n.sqrMagnitude > 1e-6f ? n.normalized : -sideDir * sd;
                // the nearer of the two wall points, then out by the bowl's reach: the fire burns in the air
                var hit = Vector3.Dot(hitTop - hitLow, -n) > 0f ? hitTop : hitLow;
                hit += n * 1.1f;
                column(new Vector3(hit.x, floorAt(hit, -n), hit.z), -n, lower, 0f);
            }

        var cm = new Mesh { name = "SpiderTunnel_GateColumns", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        cm.SetVertices(cv); cm.SetTriangles(ct, 0); cm.RecalculateNormals(); cm.RecalculateBounds();
        Part("Columns", root, SaveMesh(cm), ColumnMaterial(), true);
        var bronze = Mat("M_GateSteleBowl", "Assets/Materials/Dungeon/Room3/M_R3_Rusty.mat", m => { });
        Part("ColumnBowls", root, SaveMesh(bowlB.ToMesh("SpiderTunnel_GateColumnBowls")), bronze, false);
        var emberMat = Mat("M_GateSteleEmbers", "Assets/Materials/Dungeon/Room3/M_Ember.mat", m => m.SetColor("_Color", new Color(0.2f, 1.2f, 0.55f)));
        Part("ColumnEmbers", root, SaveMesh(embers.ToMesh("SpiderTunnel_GateColumnEmbers")), emberMat, false);
        const string roomFlame = "Assets/Materials/Dungeon/Room2/M_TorchFlame.mat";
        var fire = Mat("M_GateSteleFire", roomFlame, m =>
        {
            m.SetVector("_Size", new Vector4(2.6f, 4f, 0f, 0f));
            m.SetColor("_Outer", new Color(0.03f, 0.55f, 0.25f));
            m.SetColor("_Inner", new Color(0.5f, 1f, 0.72f));
            m.SetColor("_Halo", new Color(0.03f, 0.3f, 0.15f));
            m.SetFloat("_Speed", 1.2f);
        });
        var fm = new Mesh { name = "SpiderTunnel_GateColumnFire" };
        fm.SetVertices(flames); fm.SetNormals(fn); fm.SetUVs(0, fuv); fm.SetTriangles(ft, 0);
        Part("ColumnFire", root, Loose(SaveMesh(fm)), fire, false);
        return count;
    }

    /// <summary>White marble with black hairline cracks, like the reliefs (T_GateMarble, triplanar); a little moss low down.</summary>
    static Material ColumnMaterial()
    {
        var tex = GateTex("T_GateMarble.png", false, TextureWrapMode.Repeat);
        return Mat("M_GateColumn", "Assets/Materials/Dungeon/Room3/M_R3_Wall.mat", m =>
        {
            m.SetFloat("_UseMeshUV", 0f);
            m.SetFloat("_DungeonSpace", 1f);
            m.SetFloat("_Triplanar", 1f);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.9f));
            m.SetFloat("_TileSize", 6f);           // the cracks at about the reliefs' scale
            m.SetFloat("_Gloss", 0.3f);
            m.SetFloat("_GlossPower", 16f);
            m.SetFloat("_LightSeams", 0f);
            m.SetFloat("_MossLevel", 0.12f);       // a little moss, more of it low down, like on the reliefs
            m.SetFloat("_MossLow", 0.6f);
        });
    }

    // ---------------------------------------------------------------- the basilisk's light: the seam, rays, damp, mist

    // the palette (sRGB): copper torches #FF7A26, emerald fire #2EE88D, the moon-mint key #BCD8D8, the jade uplight
    // #18B86A, the seam's core #8FFFC4 and its spill #14C46D, the cave's damp dark #081113
    static readonly Color EmeraldFire = new Color(0.18f, 0.91f, 0.553f);
    static readonly Color MoonMint = new Color(0.737f, 0.847f, 0.847f), SeamCore = new Color(0.561f, 1f, 0.769f), SeamSpill = new Color(0.078f, 0.769f, 0.427f);
    public static readonly Color JadeUplight = new Color(0.094f, 0.722f, 0.416f), DampDark = new Color(0.031f, 0.067f, 0.075f);

    /// <summary>A black sheet behind the leaves (the seams show dark; the seam glow and the floor rays are gone for now),
    /// a damp dark patch before the threshold, low mist drifting out. The key light from the vault goes into the baked glow.</summary>
    static void BuildGateFx(Transform root, Transform door)
    {
        var rng = new System.Random(707);
        System.Func<float, float, float> Rr = (a, b) => a + (float)rng.NextDouble() * (b - a);
        // for now the seams show plain black: no light from behind the doors, no rays on the floor
        var behind = Mat("M_GateSeamBlack", MatDir + "/M_SpiderRock.mat", m =>
        {
            m.SetColor("_BaseColor", Color.black);
            m.SetColor("_SelfLight", Color.black);
            m.SetFloat("_GrimeStrength", 0f);
            m.SetFloat("_MossLevel", 0f);
            m.SetFloat("_Gloss", 0f);
            m.SetFloat("_Abyss", 0f);
        });
        var fx = new GameObject("BasiliskLight").transform;
        fx.SetParent(root, false);
        fx.localPosition = door.localPosition;
        fx.localRotation = door.localRotation;
        // the sheet behind the leaves: seen only through the seams
        var b = new MeshBuilder();
        AddQuad(b, new Vector3(-GateHalf, 0f, -0.12f), new Vector3(-GateHalf, DoorH, -0.12f), new Vector3(GateHalf, DoorH, -0.12f), new Vector3(GateHalf, 0f, -0.12f));
        AddQuad(b, new Vector3(GateHalf, 0f, -0.12f), new Vector3(GateHalf, DoorH, -0.12f), new Vector3(-GateHalf, DoorH, -0.12f), new Vector3(-GateHalf, 0f, -0.12f)); // both faces: the stone shader culls
        var sheet = Part("SeamSheet", fx, SaveMesh(b.ToMesh("SpiderTunnel_GateSeamSheet")), behind, false);
        var breath = fx.gameObject.AddComponent<GateBreath>();
        var approach = door.gameObject.AddComponent<GateApproach>();
        var aso = new SerializedObject(approach);
        aso.FindProperty("door").objectReferenceValue = door.GetComponent<SerpentDoor>();
        aso.FindProperty("glow").objectReferenceValue = breath;
        aso.FindProperty("seamSheet").objectReferenceValue = sheet.GetComponent<Renderer>();
        aso.ApplyModifiedPropertiesWithoutUndo();
        var so = new SerializedObject(breath);
        var pr = so.FindProperty("glows");
        pr.arraySize = 0; // nothing glows for now (the sheet is black)
        so.ApplyModifiedPropertiesWithoutUndo();

        // the damp before the threshold: a dark, uneven film over the floor
        var damp = Mat("M_GateDamp", "Assets/Materials/Forest/M_GroundMist.mat", m =>
        {
            m.SetColor("_BaseColor", new Color(0.005f, 0.015f, 0.014f, 0.6f));
            m.SetVector("_ScrollA", Vector4.zero);
            m.SetVector("_ScrollB", Vector4.zero);
            m.SetFloat("_NearFadeStart", 0f);
            m.SetFloat("_NearFadeRange", 0.01f);
        });
        b = new MeshBuilder();
        b.AddDisc(new Vector3(0f, 0.012f, -3.2f), Vector3.up, 1f, 24, 0.18f);
        var dampGo = Part("Damp", fx, SaveMesh(b.ToMesh("SpiderTunnel_GateDamp")), damp, false);
        dampGo.transform.localScale = new Vector3(GateHalf + 0.6f, 1f, 3.4f);
        // low mist drifting out from under the doors
        var mist = Mat("M_GateMist", "Assets/Materials/Forest/M_GroundMist.mat", m =>
        {
            m.SetColor("_BaseColor", new Color(0.32f, 0.45f, 0.4f, 0.22f));
            m.SetVector("_ScrollA", new Vector4(0f, 0.035f, 0f, 0f));
        });
        for (int k = 0; k < 2; k++)
        {
            b = new MeshBuilder();
            b.AddDisc(new Vector3(0f, 0.18f + k * 0.17f, -2.6f - k * 0.8f), Vector3.up, 1f, 24, 0.25f);
            var mg = Part("Mist_" + k, fx, SaveMesh(b.ToMesh("SpiderTunnel_GateMist_" + k)), mist, false);
            mg.transform.localScale = new Vector3(GateHalf + 1.5f, 1f, 3f + k);
        }

        // baked: the seam's spill on the floor and the jambs, the moon-mint key from the vault on the cornice and heads
        GateLight(door.localPosition + door.localRotation * new Vector3(0f, DoorH + 1.6f, -3.4f), MoonMint, 2.4f, 10f);
    }

    // ---------------------------------------------------------------- the floor: stones and bones

    /// <summary>Fallen stones along the foot of the walls and in the corners by the portal, a few bones: the floor is not
    /// bare. Rock blobs in the cave's own rock.</summary>
    static int BuildGateRubble(Transform root)
    {
        var rng = new System.Random(606);
        System.Func<float, float, float> Rr = (a, b) => a + (float)rng.NextDouble() * (b - a);
        var b = new MeshBuilder();
        int made = 0;
        var sideDir = GateSide;
        System.Action<Vector3, float> stone = (at, r) =>
        {
            var c = at + Vector3.up * r * Rr(0.25f, 0.45f);
            b.AddBlob(c, new Vector3(r * Rr(0.9f, 1.4f), r * Rr(0.5f, 0.85f), r * Rr(0.8f, 1.2f)), Quaternion.Euler(Rr(-15f, 15f), Rr(0f, 360f), Rr(-15f, 15f)), 0.22f, rng.Next(1000));
            made++;
        };
        // along both walls: a scatter of small stones round a few bigger ones
        for (int i = 0; i < 40; i++)
        {
            float u = Rr(0.6f, GateDist - 0.9f), sd = rng.NextDouble() < 0.5 ? -1f : 1f;
            var wall = March(GatePoint(u, 0f, 0.3f), sideDir * sd, 8f);
            wall.y = 0f;
            var inward = -sideDir * sd;
            float big = Rr(0.18f, 0.42f);
            stone(wall + inward * Rr(0.15f, 0.4f), big);
            int small = rng.Next(2, 6);
            for (int k = 0; k < small; k++)
                stone(wall + inward * Rr(0.2f, 1.1f) + GateAx * Rr(-0.7f, 0.7f), Rr(0.05f, 0.14f));
        }
        // broken blocks all over the floor, each with a few chips round it: everywhere but where the leaves swing and
        // round the columns' feet
        var door = root.Find("Room4Door");
        System.Func<Vector3, bool> clear = p =>
        {
            var d = door.InverseTransformPoint(root.TransformPoint(p));
            if (d.z < 0.6f && Mathf.Abs(d.x) < GateHalf + 0.6f)
                foreach (float hx in new[] { -GateHalf, GateHalf })
                    if (new Vector2(d.x - hx, d.z + 0.5f).magnitude < LeafW + ReliefDepth + 0.7f)
                        return false;
            foreach (var c in s_ColumnFeet)
                if (new Vector2(p.x - c.x, p.z - c.z).magnitude < c.w + 0.25f)
                    return false;
            return Field(p + Vector3.up * 0.4f) < -0.35f;   // in the air of the hall, not in its walls
        };
        // a way to the doors is left free: it wanders a little (not symmetric) and opens out to the doors' width
        float ph1 = Rr(0f, 6.28f), ph2 = Rr(0f, 6.28f);
        System.Func<float, float> pathMid = u => 0.45f * Mathf.Sin(u * 0.42f + ph1) + 0.2f * Mathf.Sin(u * 1.1f + ph2);
        System.Func<float, float> pathHalf = u => Mathf.Lerp(2.2f, GateHalf - 0.5f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GateDist - 6f, GateDist - 1f, u)))
            + 0.3f * Mathf.Sin(u * 0.9f + ph2);
        System.Func<Vector3, float, bool> offPath = (p, margin) =>
        {
            var uv = GateUV(p);
            float mid = Mathf.Lerp(pathMid(uv.x), 0f, Mathf.InverseLerp(GateDist - 5f, GateDist - 1f, uv.x));
            return Mathf.Abs(uv.y - mid) > pathHalf(uv.x) + margin;
        };
        var colRoot = new GameObject("RubbleColliders").transform;
        colRoot.SetParent(root, false);
        int blocks = 0;
        for (int tries = 0; tries < 2500 && blocks < 60; tries++)
        {
            float u = Rr(0.8f, GateDist + 0.2f);
            // towards the walls: most blocks lie by the sides, fewer nearer the way
            float sd = rng.NextDouble() < 0.5 ? -1f : 1f;
            var p = GatePoint(u, sd * HallHalf * Mathf.Sqrt(Rr(0.04f, 1f)), 0f);
            float r = Rr(0f, 1f) < 0.45f ? Rr(0.5f, 1.0f) : Rr(0.22f, 0.5f);
            if (!offPath(p, r + 0.2f))
                continue;
            if (!clear(p) || !clear(p + GateSide * r) || !clear(p - GateSide * r) || !clear(p + GateAx * r) || !clear(p - GateAx * r))
                continue;
            Vector3 bc, bs; Quaternion br;
            AddBrokenBlock(b, p, r, rng, out bc, out bs, out br);
            if (r >= 0.35f)
            {
                // the big ones are solid: nothing walks or teleports into them
                var cg = new GameObject("Block_" + blocks);
                cg.transform.SetParent(colRoot, false);
                cg.transform.localPosition = bc;
                cg.transform.localRotation = br;
                cg.AddComponent<BoxCollider>().size = bs * 1.8f;
            }
            blocks++;
            made++;
            int chips = rng.Next(2, 6);
            for (int k = 0; k < chips; k++)
            {
                var q = p + Quaternion.Euler(0f, Rr(0f, 360f), 0f) * Vector3.forward * (r + Rr(0.1f, 0.8f));
                if (clear(q) && offPath(q, 0f))
                    stone(q, Rr(0.05f, 0.16f));
            }
        }
        // heaps between the arch and the doors' swing, on both sides: round the first columns' feet and along the rock
        // (on the right the rock itself fills most of that strip)
        // each: along, across, radius, height
        var heapAt = new[] {
            new Vector4(3.3f, -3.0f, 1.2f, 0.8f), new Vector4(3.2f, -6.6f, 1.3f, 1f), new Vector4(5.1f, -8.9f, 1.7f, 1.1f),
            new Vector4(4.6f, 2.7f, 1f, 0.6f), new Vector4(5.0f, 4.6f, 1f, 0.6f), new Vector4(5.6f, 8.6f, 1.6f, 1.1f), new Vector4(6.4f, 9.9f, 1.4f, 1f) };
        for (int heap = 0; heap < heapAt.Length * 24; heap++)
        {
            var hp = heapAt[heap % heapAt.Length];
            int n = heap / heapAt.Length;
            float r = n < 7 ? Rr(0.42f, 0.8f) : n < 15 ? Rr(0.22f, 0.42f) : Rr(0.1f, 0.22f);
            float dist = n < 7 ? Rr(0f, 0.6f) : n < 15 ? Rr(0.1f, 0.9f) : Rr(0.7f, 1.35f);
            float ang = Rr(0f, Mathf.PI * 2f);
            float u = hp.x + Mathf.Cos(ang) * dist * hp.z, v = hp.y + Mathf.Sin(ang) * dist * hp.z, av = Mathf.Abs(v);
            // off the way, out of the leaves' swing, not through a column
            if (av - r * 1.3f < 1.7f) continue;
            if (av < GateHalf + 0.7f + r && new Vector2(av - GateHalf, u - GateDist - GateDoorBack).magnitude < LeafW + 0.65f + r * 1.4f) continue;
            var p = GatePoint(u, v, 0f);
            if (Field(p + Vector3.up * 0.5f) > 0.25f) continue; // half in the rock is well, all of it is waste
            bool foot = false;
            foreach (var c in s_ColumnFeet)
                foot |= new Vector2(p.x - c.x, p.z - c.z).magnitude < c.w * 0.6f + r * 0.6f;
            if (foot) continue;
            p.y = Mathf.Max(0f, 1f - dist) * hp.w * (n < 7 ? 0.35f : 0.8f);
            Vector3 bc, bs; Quaternion br;
            AddBrokenBlock(b, p, r, rng, out bc, out bs, out br);
            if (r >= 0.35f)
            {
                var cg = new GameObject("Heap_" + heap);
                cg.transform.SetParent(colRoot, false);
                cg.transform.localPosition = bc;
                cg.transform.localRotation = br;
                cg.AddComponent<BoxCollider>().size = bs * 1.8f;
            }
            made++;
            for (int k = rng.Next(2, 5); k > 0; k--)
            {
                var q = new Vector3(p.x, 0f, p.z) + Quaternion.Euler(0f, Rr(0f, 360f), 0f) * Vector3.forward * (r + Rr(0.1f, 0.6f));
                if (clear(q) && Mathf.Abs(GateUV(q).y) > 2.3f)
                    stone(q, Rr(0.06f, 0.17f));
            }
        }
        // and loose stones between them
        for (int tries = 0, loose = 0; tries < 1500 && loose < 120; tries++)
        {
            var p = GatePoint(Rr(0.8f, GateDist + 0.2f), Rr(-HallHalf, HallHalf), 0f);
            if (!clear(p) || !offPath(p, -0.3f))
                continue;
            stone(p, Rr(0.04f, 0.2f));
            loose++;
        }
        // heaps in the corners by the portal
        foreach (float sd in new[] { -1f, 1f })
            for (int k = 0; k < 10; k++)
                stone(GatePoint(GateDist - Rr(0.6f, 2.2f), sd * Rr(GateHalf + 4.3f, HallHalf - 0.4f), 0f), Rr(0.15f, 0.6f));
        var rockMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_SpiderRock.mat");
        var mesh = b.ToMesh("SpiderTunnel_GateRubble");
        mesh.RecalculateNormals();
        Part("Rubble", root, SaveMesh(mesh), rockMat, false);
        // bones of what wandered in from the lair, by the walls
        var bones = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Dungeon/Props/BonePile.prefab");
        if (bones != null)
            foreach (var spot in new[] { new Vector2(3.6f, -1f), new Vector2(7.4f, 1f), new Vector2(11.2f, -1f) })
            {
                var wall = March(GatePoint(spot.x, 0f, 0.3f), sideDir * spot.y, 8f);
                wall.y = 0f;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(bones, root);
                g.transform.localPosition = wall - sideDir * spot.y * 0.7f;
                g.transform.localRotation = Quaternion.Euler(0f, Rr(0f, 360f), 0f);
            }
        return made;
    }

    /// <summary>A block broken off the walls: a lopsided box, each face cut into four facets round a chipped middle,
    /// flat-shaded, tilted and a little sunk into the floor.</summary>
    static void AddBrokenBlock(MeshBuilder b, Vector3 at, float r, System.Random rng, out Vector3 center, out Vector3 halfSize, out Quaternion rotation)
    {
        System.Func<float, float, float> Rr = (lo, hi) => lo + (float)rng.NextDouble() * (hi - lo);
        var size = new Vector3(r * Rr(0.8f, 1.3f), r * Rr(0.45f, 0.9f), r * Rr(0.7f, 1.2f));
        var rot = Quaternion.Euler(Rr(-14f, 14f), Rr(0f, 360f), Rr(-14f, 14f));
        var c = at + Vector3.up * (size.y * Rr(0.25f, 0.45f));
        center = c; halfSize = size; rotation = rot;
        var k = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            var sgn = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
            var q = Vector3.Scale(sgn, size) + new Vector3(Rr(-0.22f, 0.22f) * size.x, Rr(-0.25f, 0.2f) * size.y, Rr(-0.22f, 0.22f) * size.z);
            if (sgn.y > 0f && rng.NextDouble() < 0.35) q -= Vector3.Scale(sgn, size) * Rr(0.15f, 0.35f);   // a corner knocked off
            k[i] = c + rot * q;
        }
        int[][] faces = { new[] { 0, 1, 3, 2 }, new[] { 4, 6, 7, 5 }, new[] { 0, 4, 5, 1 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 5, 7, 3 } };
        foreach (var f in faces)
        {
            Vector3 p0 = k[f[0]], p1 = k[f[1]], p2 = k[f[2]], p3 = k[f[3]];
            var mid = (p0 + p1 + p2 + p3) * 0.25f;
            var nrm = Vector3.Cross(p1 - p0, p3 - p0).normalized;
            if (Vector3.Dot(nrm, mid - c) < 0f) { var t = p1; p1 = p3; p3 = t; nrm = -nrm; }
            mid += nrm * r * Rr(-0.12f, 0.06f);
            var ring = new[] { p0, p1, p2, p3 };
            for (int e = 0; e < 4; e++)
            {
                var a0 = ring[e]; var a1 = ring[(e + 1) % 4];
                var n = Vector3.Cross(a1 - a0, mid - a0).normalized;
                if (Vector3.Dot(n, nrm) < 0f) { var t = a0; a0 = a1; a1 = t; n = -n; }
                int s = b.vertices.Count;
                b.vertices.Add(a0); b.vertices.Add(a1); b.vertices.Add(mid);
                for (int z = 0; z < 3; z++) { b.normals.Add(n); b.uvs.Add(Vector2.zero); }
                b.triangles.Add(s); b.triangles.Add(s + 1); b.triangles.Add(s + 2);
            }
        }
    }

    /// <summary>Billboards grow round their foot points in the shader: the bounds must allow for it.</summary>
    static Mesh Loose(Mesh m)
    {
        var bb = m.bounds;
        bb.Expand(4f);
        m.bounds = bb;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void AddQuad(MeshBuilder b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
    {
        var n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
        int s = b.vertices.Count;
        b.vertices.Add(p0); b.vertices.Add(p1); b.vertices.Add(p2); b.vertices.Add(p3);
        for (int k = 0; k < 4; k++) { b.normals.Add(n); b.uvs.Add(Vector2.zero); }
        b.triangles.Add(s); b.triangles.Add(s + 1); b.triangles.Add(s + 2);
        b.triangles.Add(s); b.triangles.Add(s + 2); b.triangles.Add(s + 3);
    }

    static void AddBox(MeshBuilder b, Vector3 center, Quaternion rot, Vector3 size)
    {
        var h = size * 0.5f;
        System.Func<float, float, float, Vector3> P = (x, y, z) => center + rot * new Vector3(x * h.x, y * h.y, z * h.z);
        AddQuad(b, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1));
        AddQuad(b, P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));
        AddQuad(b, P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1));
        AddQuad(b, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
        AddQuad(b, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
        AddQuad(b, P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1));
    }

    /// <summary>The gate's lights in the glow box at p: only on the gate's side of the cracked wall. Each falls off within
    /// its reach, so dark gaps stay between them.</summary>
    static Color LanternLight(Vector3 p)
    {
        var light = Color.black;
        if (s_Lanterns.Count == 0)
            return light;
        float u = GateUV(p).x;
        float side = Mathf.Clamp01((u + 0.5f) / 1.0f);
        if (side <= 0f)
            return light;
        foreach (var l in s_Lanterns)
        {
            float d2 = (p - l.p).sqrMagnitude;
            float w = Mathf.Clamp01(1f - d2 / (l.reach * l.reach));
            light += l.c * (LanternGlow * l.strength * w * w / (0.5f + d2 * 0.6f));
        }
        return light * side;
    }

    const float LanternGlow = 2.4f;
}
