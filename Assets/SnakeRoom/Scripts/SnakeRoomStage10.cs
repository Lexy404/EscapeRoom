using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Stage 10 (added to the room by itself when the game starts; nothing is saved in the scene; delete this file to remove all of it).
///  1. The strike-through line of a finished task now covers every word (it is drawn again from the real width of each line of text).
///  2. The sliding covers of the CEILING (and floor) openings take the material of the ceiling (floor) instead of the wall stone.
///  3. More horror, all made by the code: wall writing in blood-red, piles of skulls and bones in the corners.
///     They appear only after Lumos has been cast (the room is dark before).
///     Stage 11: the writing is in a horror font and is measured and placed where all of it fits (see BuildWriting).
/// The torch colour, the darkness, the pedestal, the tail and the task order are in SnakeRoomStage9 / TailPass / SnakeRoomQuests.
/// </summary>
public class SnakeRoomStage10 : MonoBehaviour
{
    [Header("1. Strike-through")]
    public bool fixStrikeThrough = true;

    [Header("2. Ceiling and floor covers")]
    public bool matchCoverMaterials = true;

    [Header("3. Horror props")]
    public bool wallWriting = true;
    public bool skullsAndBones = true;
    public Color writingColour = new Color(0.62f, 0.04f, 0.03f);
    [Tooltip("Stage 11: the wall writing uses a horror-film font (Creepster, free, SIL Open Font License). Off = the default font.")]
    public bool horrorFont = true;

    SnakeRoomController m_Room;
    SnakeRoomStage9 m_S9;
    readonly List<GameObject> m_Props = new List<GameObject>();
    bool m_Built;

    // ---------------------------------------------------------------- start

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room == null)
        {
            enabled = false;
            return;
        }
        StartCoroutine(Setup());
        if (fixStrikeThrough)
            StartCoroutine(StrikeLoop());
    }

    IEnumerator Setup()
    {
        yield return new WaitForSeconds(3.0f);
        m_S9 = GetComponent<SnakeRoomStage9>();
        if (matchCoverMaterials)
            MatchCovers();
        Material bone = BoneSource();
        if (wallWriting)
            BuildWriting();
        if (skullsAndBones && bone != null)
            BuildBones(bone);
        m_Built = true;
    }

    void Update()
    {
        if (!m_Built)
            return;
        bool show = m_S9 != null ? m_S9.Revealed : SnakeRoomUtil.LumosOn();
        foreach (var go in m_Props)
            if (go != null && go.activeSelf != show)
                go.SetActive(show);
    }

    // ---------------------------------------------------------------- 2. covers of ceiling / floor openings

    void MatchCovers()
    {
        Material ceiling = null, floor = null;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r.sharedMaterial == null)
                continue;
            string n = r.sharedMaterial.name;
            if (ceiling == null && n.IndexOf("Ceiling", System.StringComparison.OrdinalIgnoreCase) >= 0)
                ceiling = r.sharedMaterial;
            if (floor == null && (n == "Floor" || n.IndexOf("Stage6_Floor", System.StringComparison.OrdinalIgnoreCase) >= 0))
                floor = r.sharedMaterial;
        }
        int changed = 0;
        foreach (var h in GetComponentsInChildren<SnakeHatch>(true))
        {
            if (h == null || h.cover == null)
                continue;
            Material m = h.kind == HatchKind.Ceiling ? ceiling : (h.kind == HatchKind.Floor ? floor : null);
            if (m == null)
                continue;
            foreach (var r in h.cover.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = m;
                changed++;
            }
        }
        Debug.Log("[SnakeRoom 10] Ceiling / floor covers recoloured: " + changed + " (ceiling material " + (ceiling != null ? ceiling.name : "NOT FOUND") + ", floor material " + (floor != null ? floor.name : "NOT FOUND") + ").");
    }

    // ---------------------------------------------------------------- 1. strike-through

    IEnumerator StrikeLoop()
    {
        var wait = new WaitForSeconds(0.12f);
        while (true)
        {
            yield return wait;
            // stage 17 (integration): only while the player is in this room, and only OUR tasks (ids "sr6e_..."): the other rooms' HUD is not touched
            var room = SnakeRoomController.Current;
            if (room == null || !room.PlayerInside)
                continue;
            foreach (var t in FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None))
            {
                if (t == null || !t.gameObject.activeInHierarchy)
                    continue;
                if (!t.name.StartsWith("Task_sr6e_") && t.transform.Find("Stage10_Strike") == null)
                    continue;
                Transform existing = t.transform.Find("Stage10_Strike");
                bool struck = (t.fontStyle & FontStyles.Strikethrough) != 0;
                if (struck && existing == null)
                    MakeStrike(t);
                else if (existing != null)
                    FollowStrike(t, existing);
            }
        }
    }

    void MakeStrike(TextMeshPro t)
    {
        t.fontStyle &= ~FontStyles.Strikethrough;          // the built-in line is drawn only between some of the letters in right-to-left text
        t.ForceMeshUpdate();
        var info = t.textInfo;
        if (info == null || info.lineCount == 0)
            return;
        var shader = Shader.Find("SnakeRoom/Flame");
        if (shader == null)
            return;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var cols = new List<Color>();
        var tris = new List<int>();
        for (int i = 0; i < info.lineCount; i++)
        {
            var li = info.lineInfo[i];
            if (li.characterCount <= 0)
                continue;
            float x0 = li.lineExtents.min.x, x1 = li.lineExtents.max.x;
            float height = Mathf.Max(0.001f, li.ascender - li.descender);
            float y = li.baseline + (li.ascender - li.baseline) * 0.42f;
            float pad = height * 0.12f;
            float th = height * 0.055f;
            int v = verts.Count;
            verts.Add(new Vector3(x0 - pad, y - th, 0f)); verts.Add(new Vector3(x1 + pad, y - th, 0f));
            verts.Add(new Vector3(x0 - pad, y + th, 0f)); verts.Add(new Vector3(x1 + pad, y + th, 0f));
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));
            for (int k = 0; k < 4; k++)
                cols.Add(Color.white);
            tris.AddRange(new[] { v, v + 2, v + 1, v + 2, v + 3, v + 1 });
        }
        if (verts.Count == 0)
            return;
        var mesh = new Mesh { name = "Stage10_Strike" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        var go = new GameObject("Stage10_Strike");
        go.transform.SetParent(t.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.002f);      // a hair in front of the text (the text faces the viewer from its back side)
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        var m = new Material(shader);
        m.SetFloat("_Round", 1f);
        m.SetFloat("_Soft", 0.3f);
        m.SetFloat("_Intensity", 1.0f);
        m.SetColor("_Color", new Color(0.6f, 0.95f, 0.65f, 1f));
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        FollowStrike(t, go.transform);
    }

    // the line fades together with the text
    static void FollowStrike(TextMeshPro t, Transform strike)
    {
        var r = strike.GetComponent<Renderer>();
        if (r == null || r.sharedMaterial == null)
            return;
        float a = t.color.a * t.alpha;
        r.sharedMaterial.SetColor("_Color", new Color(0.6f, 0.95f, 0.65f, a));
    }

    // ---------------------------------------------------------------- 3. horror props

    Material BoneSource()
    {
        // any room material with the room's own lit shader, so the bones are lit by the fire like everything else
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (!(r is ParticleSystemRenderer) && r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "SnakeRoom/FireLit")
                return r.sharedMaterial;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (!(r is ParticleSystemRenderer) && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor"))
                return r.sharedMaterial;
        Debug.LogWarning("[SnakeRoom 10] No room material found, so the skulls and bones are skipped.");
        return null;
    }

    static Material Surface(Material src, Color albedo, Color self)
    {
        var m = new Material(src);
        if (m.HasProperty("_BaseMap"))
            m.SetTexture("_BaseMap", Texture2D.whiteTexture);
        if (m.HasProperty("_BaseColor"))
            m.SetColor("_BaseColor", albedo);
        if (m.HasProperty("_SelfLight"))
            m.SetColor("_SelfLight", self);
        return m;
    }

    static GameObject Prim(Transform parent, string n, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale)
    {
        var go = GameObject.CreatePrimitive(type);
        var c = go.GetComponent<Collider>();
        if (c != null)
            Destroy(c);
        go.name = n;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    // A skull lying on the floor (about 22 cm long). yaw turns it, tilt rolls it onto its side.
    static void Skull(Transform parent, Vector3 pos, float yaw, float tilt, Material bone, Material dark)
    {
        var root = new GameObject("Skull").transform;
        root.SetParent(parent, false);
        root.localPosition = pos;
        root.localRotation = Quaternion.Euler(0f, yaw, tilt);
        Prim(root, "Cranium", PrimitiveType.Sphere, bone, new Vector3(0f, 0.10f, 0f), new Vector3(0.17f, 0.18f, 0.2f));
        Prim(root, "Jaw", PrimitiveType.Cube, bone, new Vector3(0f, 0.035f, 0.075f), new Vector3(0.095f, 0.05f, 0.09f));
        Prim(root, "Cheek", PrimitiveType.Sphere, bone, new Vector3(0f, 0.065f, 0.07f), new Vector3(0.12f, 0.06f, 0.08f));
        foreach (float side in new[] { -1f, 1f })
            Prim(root, "Eye", PrimitiveType.Sphere, dark, new Vector3(side * 0.045f, 0.105f, 0.08f), new Vector3(0.05f, 0.055f, 0.04f));
        Prim(root, "Nose", PrimitiveType.Sphere, dark, new Vector3(0f, 0.07f, 0.1f), new Vector3(0.025f, 0.035f, 0.03f));
        Prim(root, "Teeth", PrimitiveType.Cube, dark, new Vector3(0f, 0.052f, 0.118f), new Vector3(0.07f, 0.012f, 0.012f));
    }

    static void Bone(Transform parent, Vector3 pos, float yaw, float length, Material bone)
    {
        var root = new GameObject("Bone").transform;
        root.SetParent(parent, false);
        root.localPosition = pos;
        root.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var shaft = Prim(root, "Shaft", PrimitiveType.Cylinder, bone, new Vector3(0f, 0.03f, 0f), new Vector3(0.035f, length * 0.5f, 0.035f));
        shaft.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        foreach (float side in new[] { -1f, 1f })
        {
            Prim(root, "End", PrimitiveType.Sphere, bone, new Vector3(side * length * 0.5f, 0.03f, 0.012f), Vector3.one * 0.06f);
            Prim(root, "End", PrimitiveType.Sphere, bone, new Vector3(side * length * 0.5f, 0.03f, -0.012f), Vector3.one * 0.06f);
        }
    }

    void BuildBones(Material src)
    {
        var bone = Surface(src, new Color(0.72f, 0.67f, 0.54f), new Color(0.012f, 0.011f, 0.008f));
        var dark = Surface(src, new Color(0.02f, 0.02f, 0.02f), Color.black);
        var holder = new GameObject("Stage10_Bones");
        holder.transform.SetParent(transform, false);
        m_Props.Add(holder);
        // corner piles: (x, z) in room coordinates; the walls are at +-8
        Vector2[] piles = { new Vector2(-7.0f, -7.1f), new Vector2(7.0f, -7.0f), new Vector2(-7.1f, 7.1f), new Vector2(7.1f, 7.2f), new Vector2(-7.2f, -0.6f), new Vector2(7.2f, -2.2f) };
        var rnd = new System.Random(1234);
        for (int p = 0; p < piles.Length; p++)
        {
            Vector2 c = piles[p];
            int skulls = 2 + (p % 2);
            for (int i = 0; i < skulls; i++)
            {
                Vector3 pos = new Vector3(c.x + (float)(rnd.NextDouble() - 0.5) * 0.9f, 0.02f, c.y + (float)(rnd.NextDouble() - 0.5) * 0.9f);
                Skull(holder.transform, pos, (float)rnd.NextDouble() * 360f, (float)(rnd.NextDouble() - 0.5) * 50f, bone, dark);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 pos = new Vector3(c.x + (float)(rnd.NextDouble() - 0.5) * 1.3f, 0.0f, c.y + (float)(rnd.NextDouble() - 0.5) * 1.3f);
                Bone(holder.transform, pos, (float)rnd.NextDouble() * 180f, 0.35f + (float)rnd.NextDouble() * 0.3f, bone);
            }
        }
        Debug.Log("[SnakeRoom 10] Skulls and bones added in " + piles.Length + " places.");
    }

    // ---------------------------------------------------------------- wall writing (stage 11: whole sentences, never on a hatch)

    // Blood-red writing on the walls, in a horror-film font (Creepster, SIL Open Font License: Resources/SnakeRoomFonts).
    // Stage 11: each text is MEASURED, then put on a stretch of wall where all of it fits: away from the corners, away from every hidden
    // opening (and the stretch its stone cover slides over when it opens), away from the exit gate and from anything fixed to the wall.
    // If there is no such place the text is made smaller; if there is still none, it is left out (a missing text is better than a cut one).

    const float WallPlane = 8f;          // the inner face of the walls, in room coordinates (x or z = +-8)
    const float WallTextGap = 0.06f;     // how far in front of the wall the writing floats
    const float WallHeight = 7f;

    struct WallRect
    {
        public float a0, a1, y0, y1;     // along the wall (z on the east / west walls, x on the north / south walls) and height
        public WallRect(float a0, float a1, float y0, float y1) { this.a0 = a0; this.a1 = a1; this.y0 = y0; this.y1 = y1; }
        public bool Overlaps(WallRect o) { return a0 < o.a1 && o.a0 < a1 && y0 < o.y1 && o.y0 < y1; }
    }

    // [0] east (x=+8), [1] west (x=-8), [2] north (z=+8), [3] south (z=-8)
    readonly List<WallRect>[] m_Blocked = { new List<WallRect>(), new List<WallRect>(), new List<WallRect>(), new List<WallRect>() };

    static int WallIndexOf(Vector3 local, float tolerance, out float along, out float height)
    {
        along = 0f;
        height = local.y;
        if (Mathf.Abs(Mathf.Abs(local.x) - WallPlane) <= tolerance && Mathf.Abs(local.x) >= Mathf.Abs(local.z))
        {
            along = local.z;
            return local.x > 0f ? 0 : 1;
        }
        if (Mathf.Abs(Mathf.Abs(local.z) - WallPlane) <= tolerance)
        {
            along = local.x;
            return local.z > 0f ? 2 : 3;
        }
        return -1;
    }

    void BlockPoint(Vector3 local, float halfAlong, float halfHeight, float tolerance)
    {
        int w = WallIndexOf(local, tolerance, out float a, out float y);
        if (w >= 0)
            m_Blocked[w].Add(new WallRect(a - halfAlong, a + halfAlong, y - halfHeight, y + halfHeight));
    }

    void CollectObstacles(Transform ignoreRoot)
    {
        foreach (var l in m_Blocked)
            l.Clear();
        // 1. the hidden openings: the opening itself, and everything its cover passes over while it slides open
        int hatches = 0;
        foreach (var h in GetComponentsInChildren<SnakeHatch>(true))
        {
            if (h == null || h.kind != HatchKind.Wall)
                continue;
            Vector3 c0 = transform.InverseTransformPoint(h.Center);
            Vector3 c1 = transform.InverseTransformPoint(h.Center + h.transform.TransformVector(h.slide));
            int w = WallIndexOf(c0, 1.2f, out float a0, out float y0);
            if (w < 0)
                continue;
            WallIndexOf(c1, 6f, out float a1, out float y1);
            const float half = 1.1f + 0.5f;                       // half of the 2.2 m opening, and a margin
            m_Blocked[w].Add(new WallRect(Mathf.Min(a0, a1) - half, Mathf.Max(a0, a1) + half, Mathf.Min(y0, y1) - half, Mathf.Max(y0, y1) + half));
            hatches++;
        }
        // 2. the exit gate (east wall, z from 2.5 to 5.5; it slides up inside the wall)
        float gateZ = m_Room != null && m_Room.gate != null ? transform.InverseTransformPoint(m_Room.gate.position).z : 4f;
        m_Blocked[0].Add(new WallRect(gateZ - 2.2f, gateZ + 2.2f, -1f, WallHeight + 1f));
        // 3. anything else fixed near a wall (torches, frames, the statue...): the renderer's box, plus a margin
        int others = 0;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                continue;
            if (ignoreRoot != null && r.transform.IsChildOf(ignoreRoot))
                continue;
            if (r.GetComponentInParent<SnakeHatch>() != null)
                continue;                                         // (done above)
            Bounds b = r.bounds;
            if (b.size.magnitude > 9f)
                continue;                                         // the walls, the floor and the ceiling themselves
            Vector3 c = transform.InverseTransformPoint(b.center);
            Vector3 e = b.extents;
            int w = WallIndexOf(c, Mathf.Max(e.x, e.z) + 0.6f, out float a, out float y);
            if (w < 0)
                continue;
            float ea = w < 2 ? e.z : e.x;
            m_Blocked[w].Add(new WallRect(a - ea - 0.35f, a + ea + 0.35f, y - e.y - 0.35f, y + e.y + 0.35f));
            others++;
        }
        Debug.Log("[SnakeRoom 11] Wall writing: keeping clear of " + hatches + " hidden openings, the gate and " + others + " other things on the walls.");
    }

    // Looks for a free place for a text of this size (preferred wall first). Returns false if there is none.
    bool FindSpot(float width, float height, float roll, int preferredWall, float preferredAlong, float preferredHeight, out int wall, out float along, out float y)
    {
        float tilt = Mathf.Abs(Mathf.Sin(roll * Mathf.Deg2Rad));
        float halfA = width * 0.5f + height * 0.5f * tilt + 0.25f;
        float halfY = height * 0.5f + width * 0.5f * tilt + 0.25f;
        float maxAlong = WallPlane - 0.9f - halfA;             // keep out of the corners
        wall = -1; along = 0f; y = 0f;
        if (maxAlong <= 0f)
            return false;
        float[] heights = { preferredHeight, 2.2f, 1.7f, 2.8f, 1.3f, 3.4f };
        for (int k = 0; k < 4; k++)
        {
            int w = (preferredWall + k) % 4;
            foreach (float h in heights)
            {
                if (h - halfY < 0.35f || h + halfY > WallHeight - 1.2f)
                    continue;
                for (int step = 0; step <= 28; step++)
                {
                    foreach (float sign in new[] { 1f, -1f })
                    {
                        float a = Mathf.Clamp(preferredAlong, -maxAlong, maxAlong) + sign * step * 0.5f;
                        if (step == 0 && sign < 0f)
                            continue;
                        if (Mathf.Abs(a) > maxAlong)
                            continue;
                        var rect = new WallRect(a - halfA, a + halfA, h - halfY, h + halfY);
                        bool free = true;
                        foreach (var o in m_Blocked[w])
                            if (rect.Overlaps(o)) { free = false; break; }
                        if (!free)
                            continue;
                        wall = w; along = a; y = h;
                        m_Blocked[w].Add(rect);                    // the next text keeps clear of this one
                        return true;
                    }
                }
            }
        }
        return false;
    }

    TMP_FontAsset LoadHorrorFont()
    {
        if (!horrorFont)
            return null;
        try
        {
            var font = Resources.Load<Font>("SnakeRoomFonts/Creepster-Regular");
            if (font == null)
            {
                Debug.LogWarning("[SnakeRoom 11] The horror font (Assets/SnakeRoom/Resources/SnakeRoomFonts/Creepster-Regular.ttf) was not found: the default font is used.");
                return null;
            }
            return TMP_FontAsset.CreateFontAsset(font);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[SnakeRoom 11] The horror font could not be made, the default font is used: " + e.Message);
            return null;
        }
    }

    void BuildWriting()
    {
        var holder = new GameObject("Stage10_Writing");
        holder.transform.SetParent(transform, false);
        m_Props.Add(holder);
        CollectObstacles(holder.transform);
        var font = LoadHorrorFont();
        // text, preferred wall (0 east, 1 west, 2 north, 3 south), preferred place along the wall, preferred height, letter size, tilt in degrees
        int placed = 0;
        placed += AddWriting(holder.transform, font, "THE CHAMBER OF SECRETS\nHAS BEEN OPENED", 0, -1.9f, 2.3f, 0.36f, -4f) ? 1 : 0;
        placed += AddWriting(holder.transform, font, "ENEMIES OF THE HEIR,\nBEWARE", 1, 3.9f, 2.0f, 0.34f, 3f) ? 1 : 0;
        placed += AddWriting(holder.transform, font, "HER SKELETON WILL LIE\nIN THE CHAMBER FOREVER", 3, -2.5f, 2.6f, 0.30f, -3f) ? 1 : 0;
        placed += AddWriting(holder.transform, font, "ssssss...", 2, -3.0f, 1.4f, 0.42f, 6f) ? 1 : 0;
        Debug.Log("[SnakeRoom 11] Wall writing: " + placed + " of 4 texts placed (font " + (font != null ? "Creepster" : "default") + ").");
    }

    bool AddWriting(Transform parent, TMP_FontAsset font, string text, int preferredWall, float preferredAlong, float preferredHeight, float size, float roll)
    {
        var go = new GameObject("Writing");
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshPro>();
        if (font != null)
            t.font = font;
        t.text = text;
        t.alignment = TextAlignmentOptions.Center;
        t.color = writingColour;
        t.fontStyle = FontStyles.Normal;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.rectTransform.sizeDelta = new Vector2(10f, 3f);
        t.outlineWidth = 0.16f;
        t.outlineColor = new Color32(18, 0, 0, 255);

        int wall = -1; float along = 0f, y = 0f, scale = 1f;
        bool found = false;
        for (int attempt = 0; attempt < 4 && !found; attempt++, scale *= 0.85f)
        {
            t.fontSize = size * 10f * scale;
            t.ForceMeshUpdate();
            Vector3 box = t.textBounds.size;
            if (box.x < 0.05f)
                break;
            found = FindSpot(box.x, box.y, roll, preferredWall, preferredAlong, preferredHeight, out wall, out along, out y);
        }
        if (!found)
        {
            Debug.Log("[SnakeRoom 11] No free place on the walls for \"" + text.Replace("\n", " ") + "\": left out.");
            Destroy(go);
            return false;
        }
        Vector3 pos, into;
        switch (wall)
        {
            case 0: pos = new Vector3(WallPlane - WallTextGap, y, along); into = Vector3.right; break;
            case 1: pos = new Vector3(-WallPlane + WallTextGap, y, along); into = Vector3.left; break;
            case 2: pos = new Vector3(along, y, WallPlane - WallTextGap); into = Vector3.forward; break;
            default: pos = new Vector3(along, y, -WallPlane + WallTextGap); into = Vector3.back; break;
        }
        go.transform.localPosition = pos;
        go.transform.rotation = Quaternion.LookRotation(transform.TransformDirection(into), Vector3.up) * Quaternion.Euler(0f, 0f, roll);
        var r = go.GetComponent<MeshRenderer>();
        if (r != null)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return true;
    }

    // ---------------------------------------------------------------- boot

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        new GameObject("SnakeRoom10_Boot").AddComponent<SnakeRoomStage10Boot>();
    }
}

public class SnakeRoomStage10Boot : MonoBehaviour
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
            if (room.GetComponent<SnakeRoomStage10>() == null)
                room.gameObject.AddComponent<SnakeRoomStage10>();
            Destroy(gameObject);
        }
        else if (m_GiveUp <= 0f)
        {
            Destroy(gameObject);
        }
    }
}
