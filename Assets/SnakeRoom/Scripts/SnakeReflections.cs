using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum SnakeReflectionMode
{
    RaysOnly,
    RaysAndReflections,
}

/// <summary>
/// Fake reflections of the basilisk, with no extra camera and no render texture:
///   1. A puddle appears on the floor after Aguamenti puts out the green flames. The snake is reflected in it.
///   2. When the shield stands on the pedestal, the snake is reflected in the shield. The reflection follows the
///      shield's tilt, because it is mirrored across the shield's own surface.
/// How: an invisible "mask" (stencil) is stamped where the puddle / the shield is visible. Then the snake's own meshes
/// (the same spheres the real snake is made of) are drawn again, flipped upside down across the mirror, only inside the mask.
/// The copy is not a GameObject: it is just draw commands, so it has no scripts, no colliders and cannot hurt anyone.
/// The copy is the real snake's renderers, so when the placeholder is replaced by the real model, list its renderers in
/// Basilisk > Body Renderers and the reflection follows (as long as each one has a MeshFilter).
/// Stage 4b: the puddle is there from the start of the room (a pool in the middle of the floor). It shows the snake's
/// head, its glowing eyes, its beams (as thin light cones) and the passing tail, so the player can see where the snake is
/// without looking at it. It works also while the snake is still asleep (the tail).
/// "Mode" lets you compare the rays-only version with the reflections version, or switch reflections off.
/// </summary>
[DefaultExecutionOrder(100)]       // after the snake moved its body in its own LateUpdate
public class SnakeReflections : MonoBehaviour
{
    [Header("Version")]
    [Tooltip("RaysOnly = the snake's rays only (no mirror copy, no stencil). RaysAndReflections = rays + reflections in the puddle and on the shield. The puddle itself (a dark patch of water) stays in both modes.")]
    public SnakeReflectionMode mode = SnakeReflectionMode.RaysAndReflections;

    [Header("Links (the upgrade tool fills these in)")]
    public Basilisk basilisk;
    public ShieldTarget shield;
    public GreenFlames flames;
    public SnakeRoomController room;
    [Tooltip("Where the puddle forms (its centre on the floor). Move this object in the Scene view to move the puddle.")]
    public Transform puddlePoint;
    public Shader maskShader;
    public Shader mirrorShader;
    public Shader puddleShader;

    [Header("Stage 4b")]
    [Tooltip("0 = old scene values. Play (or SnakeRoom > Upgrade Room (Stage 4b)) applies the 4b values and sets this to 2.")]
    public int settingsVersion = 0;
    [Tooltip("The puddle is there from the start (not only after Aguamenti).")]
    public bool alwaysThere = true;
    [Tooltip("The tail that passes through the room (found by itself).")]
    public TailPass tailPass;
    [Tooltip("Makes the snake's glowing eyes brighter in the puddle, so the head can be found in the dark.")]
    [Range(1f, 4f)] public float eyeBoost = 2.5f;
    [Tooltip("A faint light added to the body in the puddle, so its shape shows against the dark water.")]
    [Range(0f, 0.3f)] public float bodyGlow = 0.07f;
    [Tooltip("Draw the snake's two beams in the puddle (thin light cones).")]
    public bool showBeams = true;
    public Color beamReflectionColor = new Color(1f, 0.82f, 0.25f);
    [Tooltip("Not drawn when the player is farther than this from the room's centre (saves work in the forest).")]
    public float drawDistance = 14f;

    [Header("Puddle")]
    public float puddleRadius = 1.7f;
    [Tooltip("Multiplies the puddle size (stage 3 fix: a bigger puddle shows the snake from the side holes too). 1 = the old size.")]
    public float puddleSizeScale = 1.5f;
    [Tooltip("How see-through the water is (0 = invisible, 1 = as dark as 'Puddle Color'). Lower = the snake shows better through it.")]
    [Range(0f, 1f)] public float waterOpacity = 0.55f;
    [Tooltip("Makes every reflection (puddle and shield) brighter. 1 = the old brightness.")]
    [Range(0.5f, 4f)] public float reflectionBoost = 1.8f;
    [Tooltip("Seconds between Aguamenti and the first drops of the puddle.")]
    public float puddleDelaySeconds = 1f;
    [Tooltip("Seconds for the puddle to spread to full size.")]
    public float puddleGrowSeconds = 3f;
    public Color puddleColor = new Color(0.03f, 0.07f, 0.1f, 0.7f);
    [Tooltip("How bright the snake looks in the puddle.")]
    [Range(0f, 2f)] public float puddleBrightness = 0.8f;
    public Color puddleTint = new Color(0.6f, 0.8f, 1f);
    [Tooltip("Metres from the puddle after which the reflection is dim.")]
    public float puddleFadeDistance = 7f;

    [Header("Shield")]
    [Range(0f, 2f)] public float shieldBrightness = 1f;
    public Color shieldTint = new Color(0.85f, 0.92f, 1f);
    public float shieldFadeDistance = 12f;
    [Tooltip("0 = the shield reflects the snake as if it always faced you (the snake is always seen on the front). 1 = a real mirror, which shows the snake only when the shield is turned exactly right. Between = the shield's tilt still shifts the picture a little.")]
    [Range(0f, 1f)] public float shieldTiltFollow = 0.3f;

    [Header("When the shield model is replaced (optional)")]
    [Tooltip("An empty object placed on the middle of the new shield's mirror face, with its green (Y) arrow pointing out of the face. Empty = the face is taken from the shield's own size and rotation (right for the builder's flat cylinder).")]
    public Transform shieldMirrorFace;
    [Tooltip("Radius (metres) of the mirror patch when Shield Mirror Face is used. 0 = half the face object's scale X.")]
    public float shieldMirrorRadius = 0f;

    [Header("Room box (the snake is only reflected where the real one is inside the room)")]
    public Vector3 roomHalfSize = new Vector3(8f, 3.5f, 8f);
    public float roomCenterHeight = 3.5f;

    const int PuddleStencil = 1;
    const int ShieldStencil = 2;
    const float MaskScale = 0.85f;            // the stencil patch is smaller than the visible water, so the soft edge hides its hard edge
    const float PuddleLift = 0.012f;         // water sits a hair above the floor

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int PlaneId = Shader.PropertyToID("_Plane");
    static readonly int ClipMinId = Shader.PropertyToID("_ClipMin");
    static readonly int ClipMaxId = Shader.PropertyToID("_ClipMax");
    static readonly int FadeId = Shader.PropertyToID("_FadeDistance");
    static readonly int StencilId = Shader.PropertyToID("_StencilRef");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int SelfLightId = Shader.PropertyToID("_SelfLight");

    Mesh m_ConeMesh;
    MaterialPropertyBlock[] m_ConeBlocks;
    int m_PartsFromBody, m_TailCount = -1;
    Material m_PuddleMaskMat, m_ShieldMaskMat, m_PuddleMirrorMat, m_ShieldMirrorMat, m_WaterMat;
    GameObject m_PuddleMaskGo, m_WaterGo, m_ShieldMaskGo;
    Mesh m_PuddleMesh, m_DiscMesh;
    Renderer[] m_Parts;
    Mesh[] m_PartMeshes;
    bool[] m_IsEye;
    MaterialPropertyBlock[] m_PuddleBlocks, m_ShieldBlocks;
    float m_WetTime, m_Amount;
    bool m_Ready;
    Bounds m_Bounds;
    // stage 4d: where the visible reflecting patch of the puddle is (for "is the player looking at the reflection?")
    bool m_PuddleReflects;
    Vector3 m_PuddleReflectCentre;
    float m_PuddleReflectRadius;

    /// <summary>The reflections of the room that is in the scene (the snake asks it whether the player looks at a reflection).</summary>
    public static SnakeReflections Current { get; private set; }

    void OnEnable() { Current = this; }

    void OnDisable()
    {
        if (Current == this)
            Current = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Current = null; }

    /// <summary>
    /// Stage 4d: is the player's view on the reflection of the snake? True if the view line hits the puddle's reflecting patch
    /// (a margin around it), or points within "angle" degrees of where the real eyes appear mirrored in the puddle.
    /// Used so that looking at the puddle is never counted as a stare at the real eyes. It says nothing about the beams or the tail.
    /// </summary>
    public bool IsViewOnReflection(Vector3 origin, Vector3 forward, Vector3 realEye, float angle)
    {
        if (!m_PuddleReflects)
            return false;
        float planeY = m_PuddleReflectCentre.y;
        if (forward.y < -0.02f && origin.y > planeY)
        {
            float t = (planeY - origin.y) / forward.y;
            Vector3 hit = origin + forward * t;
            hit.y = planeY;
            Vector3 flat = hit - m_PuddleReflectCentre;
            flat.y = 0f;
            if (flat.magnitude <= m_PuddleReflectRadius + 0.5f)
                return true;
        }
        Vector3 mirrored = new Vector3(realEye.x, 2f * planeY - realEye.y, realEye.z);
        Vector3 toMirrored = mirrored - origin;
        return toMirrored.sqrMagnitude > 0.01f && Vector3.Angle(forward, toMirrored) <= angle;
    }

    // ---------------------------------------------------------------- set up

    /// <summary>The stage 4b look (called by Play when the scene still has the old values, and by the upgrade menu).</summary>
    public void ApplyStage4bDefaults()
    {
        puddleSizeScale = 2.0f;        // was 1.5: a bigger pool shows the snake from the side holes too
        puddleFadeDistance = 9f;       // was 7
        waterOpacity = 0.5f;           // was 0.55
        puddleBrightness = 1.0f;       // was 0.8
        settingsVersion = 2;
    }

    /// <summary>
    /// The stage 4c look: a somewhat bigger pool (it shows the head from more places in the room: about 17 of 25 checked
    /// player spots and holes instead of 12) and slightly calmer eyes in the water (the real eyes are dimmer now).
    /// </summary>
    public void ApplyStage4cDefaults()
    {
        if (Mathf.Abs(puddleSizeScale - 2.0f) < 0.001f)
            puddleSizeScale = 2.3f;
        if (Mathf.Abs(eyeBoost - 2.5f) < 0.001f)
            eyeBoost = 1.8f;
        settingsVersion = 3;
    }

    void Awake()
    {
        if (settingsVersion < 2)
            ApplyStage4bDefaults();
        if (settingsVersion < 3)
            ApplyStage4cDefaults();
        if (basilisk == null) basilisk = GetComponent<Basilisk>();
        if (basilisk == null) basilisk = GetComponentInParent<Basilisk>();
        if (room == null && basilisk != null) room = basilisk.room;
        if (shield == null && basilisk != null) shield = basilisk.shield;
        if (flames == null && room != null) flames = room.flames;
        if (tailPass == null && room != null) tailPass = room.tailPass;

        if (maskShader == null) maskShader = Shader.Find("SnakeRoom/StencilMask");
        if (mirrorShader == null) mirrorShader = Shader.Find("SnakeRoom/MirrorSnake");
        if (puddleShader == null) puddleShader = Shader.Find("SnakeRoom/PuddleWater");
        if (basilisk == null || maskShader == null || mirrorShader == null || puddleShader == null)
        {
            Debug.LogWarning("[SnakeRoom] SnakeReflections: something is missing (Basilisk or a shader). Run SnakeRoom > Upgrade Room (Stage 3 - Reflections). Reflections are off.");
            enabled = false;
            return;
        }

        m_PuddleMaskMat = MakeMaterial(maskShader, PuddleStencil);
        m_ShieldMaskMat = MakeMaterial(maskShader, ShieldStencil);
        m_PuddleMirrorMat = MakeMaterial(mirrorShader, PuddleStencil);
        m_ShieldMirrorMat = MakeMaterial(mirrorShader, ShieldStencil);
        m_WaterMat = new Material(puddleShader) { name = "PuddleWater (runtime)" };

        m_PuddleMesh = BuildPuddleMesh();
        m_DiscMesh = BuildDiscMesh();
        m_ConeMesh = BuildConeMesh();
        m_ConeBlocks = new[] { new MaterialPropertyBlock(), new MaterialPropertyBlock() };

        Transform parent = room != null ? room.transform : transform;
        m_PuddleMaskGo = MakeObject("PuddleMask", parent, m_PuddleMesh, m_PuddleMaskMat);
        m_WaterGo = MakeObject("PuddleWater", parent, m_PuddleMesh, m_WaterMat);
        m_ShieldMaskGo = MakeObject("ShieldMirrorMask", parent, m_DiscMesh, m_ShieldMaskMat);
        m_PuddleMaskGo.SetActive(false);
        m_WaterGo.SetActive(false);
        m_ShieldMaskGo.SetActive(false);

        CollectParts();
        if (alwaysThere)
            m_Amount = 1f;                 // already full size when the room starts
        m_Ready = true;
    }

    void OnDestroy()
    {
        foreach (var m in new[] { m_PuddleMaskMat, m_ShieldMaskMat, m_PuddleMirrorMat, m_ShieldMirrorMat, m_WaterMat })
            if (m != null) Destroy(m);
        if (m_PuddleMesh != null) Destroy(m_PuddleMesh);
        if (m_DiscMesh != null) Destroy(m_DiscMesh);
        if (m_ConeMesh != null) Destroy(m_ConeMesh);
        if (m_PuddleMaskGo != null) Destroy(m_PuddleMaskGo);
        if (m_WaterGo != null) Destroy(m_WaterGo);
        if (m_ShieldMaskGo != null) Destroy(m_ShieldMaskGo);
    }

    static Material MakeMaterial(Shader shader, int stencil)
    {
        var m = new Material(shader) { name = shader.name + " (runtime " + stencil + ")" };
        m.SetFloat(StencilId, stencil);
        return m;
    }

    static GameObject MakeObject(string objectName, Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;       // no collider, no scripts: it is only a picture
    }

    // The snake's own renderers (head, body parts) and its eyes. Only their meshes are used: nothing is copied.
    void CollectParts()
    {
        var parts = new List<Renderer>();
        var eyes = new List<bool>();
        if (basilisk.bodyRenderers != null)
            foreach (var r in basilisk.bodyRenderers)
                if (r != null && r.GetComponent<MeshFilter>() != null)
                {
                    parts.Add(r);
                    eyes.Add(false);
                }
        foreach (var eye in new[] { basilisk.eyeLeft, basilisk.eyeRight })
            if (eye != null && eye.GetComponent<Renderer>() != null && eye.GetComponent<MeshFilter>() != null)
            {
                parts.Add(eye.GetComponent<Renderer>());
                eyes.Add(true);
            }
        m_PartsFromBody = parts.Count;
        // the tail's round parts (they are copies made at runtime, so they are collected again when their number changes)
        m_TailCount = tailPass != null && tailPass.Renderers != null ? tailPass.Renderers.Length : 0;
        if (m_TailCount > 0)
            foreach (var r in tailPass.Renderers)
                if (r != null && r.GetComponent<MeshFilter>() != null)
                {
                    parts.Add(r);
                    eyes.Add(false);
                }
        m_Parts = parts.ToArray();
        m_IsEye = eyes.ToArray();
        m_PartMeshes = new Mesh[m_Parts.Length];
        m_PuddleBlocks = new MaterialPropertyBlock[m_Parts.Length];
        m_ShieldBlocks = new MaterialPropertyBlock[m_Parts.Length];
        for (int i = 0; i < m_Parts.Length; i++)
        {
            m_PartMeshes[i] = m_Parts[i].GetComponent<MeshFilter>().sharedMesh;
            m_PuddleBlocks[i] = new MaterialPropertyBlock();     // one each: nothing is shared between draw calls
            m_ShieldBlocks[i] = new MaterialPropertyBlock();
        }
    }

    // An uneven blob, radius about 1. uv.x = 0 in the middle and 1 at the edge (the water fades out towards the edge).
    static Mesh BuildPuddleMesh()
    {
        const int N = 40;
        var vertices = new Vector3[N + 1];
        var uvs = new Vector2[N + 1];
        var triangles = new List<int>();
        vertices[0] = Vector3.zero;
        uvs[0] = Vector2.zero;
        for (int k = 0; k < N; k++)
        {
            float a = k * Mathf.PI * 2f / N;
            float r = 1f + 0.12f * Mathf.Sin(3f * a + 1.3f) + 0.08f * Mathf.Sin(5f * a + 0.4f) + 0.04f * Mathf.Sin(7f * a);
            vertices[k + 1] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            uvs[k + 1] = new Vector2(1f, 0f);
        }
        for (int k = 0; k < N; k++)
        {
            int a = k + 1, b = (k + 1) % N + 1;
            triangles.AddRange(new[] { 0, a, b });          // the shaders do not cull, so the winding does not matter
        }
        var mesh = new Mesh { name = "Puddle" };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    // A flat round disc, radius 1, facing up (+Y).
    static Mesh BuildDiscMesh()
    {
        const int N = 32;
        var vertices = new Vector3[N + 1];
        var triangles = new List<int>();
        vertices[0] = Vector3.zero;
        for (int k = 0; k < N; k++)
        {
            float a = k * Mathf.PI * 2f / N;
            vertices[k + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            triangles.AddRange(new[] { 0, k + 1, (k + 1) % N + 1 });
        }
        var mesh = new Mesh { name = "MirrorDisc" };
        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    // A thin cone along +Z, length 1: radius 0.1 at the start and 0.6 at the end (like the beam's 0.2 .. 1.2 width).
    static Mesh BuildConeMesh()
    {
        const int N = 8;
        var vertices = new Vector3[N * 2];
        var triangles = new List<int>();
        for (int k = 0; k < N; k++)
        {
            float a = k * Mathf.PI * 2f / N;
            vertices[k] = new Vector3(Mathf.Cos(a) * 0.1f, Mathf.Sin(a) * 0.1f, 0f);
            vertices[N + k] = new Vector3(Mathf.Cos(a) * 0.6f, Mathf.Sin(a) * 0.6f, 1f);
        }
        for (int k = 0; k < N; k++)
        {
            int k2 = (k + 1) % N;
            triangles.AddRange(new[] { k, N + k, N + k2, k, N + k2, k2 });
        }
        var mesh = new Mesh { name = "BeamCone" };
        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Is the player (the camera) close enough to the room for any of this to matter?
    bool PlayerNearRoom()
    {
        var cam = Camera.main;
        if (cam == null)
            return false;
        Vector3 centre = (room != null ? room.transform.position : transform.position) + Vector3.up * roomCenterHeight;
        return Vector3.Distance(cam.transform.position, centre) < drawDistance + roomHalfSize.x;
    }

    // ---------------------------------------------------------------- every frame

    void LateUpdate()
    {
        if (!m_Ready)
            return;
        if (!PlayerNearRoom())
        {
            // far away (e.g. in the forest): nothing is drawn or stamped
            m_WaterGo.SetActive(false);
            m_PuddleMaskGo.SetActive(false);
            m_ShieldMaskGo.SetActive(false);
            return;
        }
        int tailNow = tailPass != null && tailPass.Renderers != null ? tailPass.Renderers.Length : 0;
        if (tailNow != m_TailCount)
            CollectParts();
        bool mirrors = mode == SnakeReflectionMode.RaysAndReflections;
        bool puddleOn = UpdatePuddle(mirrors, out Vector3 puddleCentre);
        bool shieldOn = UpdateShieldMask(mirrors, out Vector3 shieldCentre, out Vector3 shieldNormal);
        if (!mirrors || basilisk == null)
            return;

        // The room's box, in world space (the snake is only reflected where it is inside the room).
        Vector3 centre = (room != null ? room.transform.position : transform.position) + Vector3.up * roomCenterHeight;
        Vector4 clipMin = centre - roomHalfSize;
        Vector4 clipMax = centre + roomHalfSize;
        m_Bounds = new Bounds(centre, roomHalfSize * 6f);

        if (puddleOn)
        {
            DrawMirror(m_PuddleMirrorMat, m_PuddleBlocks, puddleCentre, Vector3.up, puddleBrightness, puddleTint, puddleFadeDistance, clipMin, clipMax, bodyGlow);
            if (showBeams)
                DrawBeamCones(puddleCentre, clipMin, clipMax);
        }
        if (shieldOn)
            DrawMirror(m_ShieldMirrorMat, m_ShieldBlocks, shieldCentre, ShieldMirrorNormal(shieldCentre, shieldNormal), shieldBrightness, shieldTint, shieldFadeDistance, clipMin, clipMax, 0f);
    }

    // The direction the shield "mirrors" along. A real mirror turned 40 degrees away shows a place 80 degrees away, never the
    // snake, so (stage 3 fix) the plane is mostly the "perfect" one: halfway between the direction to the snake and the
    // direction to the player's head. Then the snake is always seen on the shield's front. shieldTiltFollow blends back
    // towards the real tilt, so a tilted shield still shifts the picture a little.
    Vector3 ShieldMirrorNormal(Vector3 centre, Vector3 realNormal)
    {
        Vector3 snake = (basilisk.eyeLeft.position + basilisk.eyeRight.position) * 0.5f;
        Vector3 ideal = (snake - centre).normalized + (SnakeRoomUtil.PlayerHead() - centre).normalized;
        if (ideal.sqrMagnitude < 0.0001f)
            return realNormal;
        ideal.Normalize();
        Vector3 n = Vector3.Slerp(ideal, realNormal, shieldTiltFollow);
        return n.sqrMagnitude < 0.0001f ? ideal : n.normalized;
    }

    // Grows the puddle after Aguamenti (the flames are out) and removes it when the room is reset. Returns true while the
    // snake should be reflected in it.
    bool UpdatePuddle(bool mirrors, out Vector3 centre)
    {
        float dt = Time.deltaTime;
        bool wet = alwaysThere || (flames != null && flames.Extinguished);
        m_WetTime = wet ? m_WetTime + dt : 0f;
        bool grow = wet && (alwaysThere || m_WetTime >= puddleDelaySeconds);
        m_Amount = Mathf.MoveTowards(m_Amount, grow ? 1f : 0f, dt / (grow ? Mathf.Max(0.1f, puddleGrowSeconds) : 0.5f));
        float size = Mathf.SmoothStep(0f, 1f, m_Amount);

        Vector3 point;
        if (puddlePoint != null)
            point = puddlePoint.position;
        else if (room != null)
            point = room.transform.TransformPoint(new Vector3(0f, 0f, -1.5f));
        else
            point = transform.position;
        centre = new Vector3(point.x, point.y + PuddleLift, point.z);

        bool visible = size > 0.01f;
        m_PuddleReflects = mirrors && size > 0.05f;
        m_PuddleReflectCentre = centre;
        m_PuddleReflectRadius = puddleRadius * puddleSizeScale * size * MaskScale;
        m_WaterGo.SetActive(visible);
        m_PuddleMaskGo.SetActive(visible && mirrors);
        if (!visible)
            return false;

        m_WaterGo.transform.SetPositionAndRotation(centre, Quaternion.identity);
        m_WaterGo.transform.localScale = Vector3.one * (puddleRadius * puddleSizeScale * size);
        m_PuddleMaskGo.transform.SetPositionAndRotation(centre, Quaternion.identity);
        m_PuddleMaskGo.transform.localScale = Vector3.one * (puddleRadius * puddleSizeScale * size * MaskScale);
        Color water = puddleColor;
        water.a *= waterOpacity * Mathf.Clamp01(size * 2f);
        m_WaterMat.SetColor(ColorId, water);
        return mirrors && size > 0.05f;
    }

    // The shield's mask: a thin round patch just in front of the shield's face (the face that looks at the snake).
    bool UpdateShieldMask(bool mirrors, out Vector3 centre, out Vector3 normal)
    {
        centre = Vector3.zero;
        normal = Vector3.up;
        bool on = mirrors && shield != null && shield.IsPlaced && basilisk != null && basilisk.eyeLeft != null && basilisk.eyeRight != null;
        m_ShieldMaskGo.SetActive(on);
        if (!on)
            return false;

        Transform s = shield.transform;
        Vector3 eye = (basilisk.eyeLeft.position + basilisk.eyeRight.position) * 0.5f;
        float radius;
        if (shieldMirrorFace != null)
        {
            // a replaced shield model: the face is given by a marker object (no dependence on the model's shape or scale)
            normal = shieldMirrorFace.up;
            if (Vector3.Dot(normal, eye - shieldMirrorFace.position) < 0f)
                normal = -normal;
            centre = shieldMirrorFace.position + normal * 0.008f;
            radius = (shieldMirrorRadius > 0f ? shieldMirrorRadius : Mathf.Abs(shieldMirrorFace.lossyScale.x) * 0.5f) * 0.97f;
        }
        else
        {
            normal = s.up;
            if (Vector3.Dot(normal, eye - s.position) < 0f)
                normal = -normal;                                  // the face that looks at the snake
            float halfThickness = Mathf.Abs(s.lossyScale.y);       // the shield is a squashed cylinder: its face is this far from the middle
            centre = s.position + normal * (halfThickness + 0.008f);
            radius = Mathf.Abs(s.lossyScale.x) * 0.5f * 0.97f;
        }
        m_ShieldMaskGo.transform.SetPositionAndRotation(centre, Quaternion.FromToRotation(Vector3.up, normal));
        m_ShieldMaskGo.transform.localScale = Vector3.one * radius;
        return true;
    }

    // Draws the snake's parts again, flipped across the plane (point + normal).
    void DrawMirror(Material material, MaterialPropertyBlock[] blocks, Vector3 planePoint, Vector3 normal,
                    float brightness, Color tint, float fadeDistance, Vector4 clipMin, Vector4 clipMax, float glow)
    {
        normal.Normalize();
        float d = -Vector3.Dot(normal, planePoint);
        Matrix4x4 flip = ReflectionMatrix(normal, d);
        var plane = new Vector4(normal.x, normal.y, normal.z, d);

        var rp = new RenderParams(material);
        rp.layer = 0;
        rp.shadowCastingMode = ShadowCastingMode.Off;
        rp.receiveShadows = false;
        rp.worldBounds = m_Bounds;
        for (int i = 0; i < m_Parts.Length; i++)
        {
            var part = m_Parts[i];
            if (part == null || m_PartMeshes[i] == null || !part.enabled || !part.gameObject.activeInHierarchy)
                continue;
            if (!NearBox(part.transform.position, clipMin, clipMax))
                continue;                                  // a part that is hidden outside the room: nothing to draw
            var block = blocks[i];
            Color colour = PartColor(i);
            if (m_IsEye[i])
                colour *= eyeBoost;
            else
                colour += new Color(glow, glow, glow, 0f);
            block.SetColor(ColorId, colour * tint * (brightness * reflectionBoost));
            block.SetVector(PlaneId, plane);
            block.SetVector(ClipMinId, clipMin);
            block.SetVector(ClipMaxId, clipMax);
            block.SetFloat(FadeId, fadeDistance);
            rp.matProps = block;
            Graphics.RenderMesh(rp, m_PartMeshes[i], 0, flip * part.localToWorldMatrix);
        }
    }

    static bool NearBox(Vector3 p, Vector4 min, Vector4 max)
    {
        const float margin = 1.5f;
        return p.x > min.x - margin && p.x < max.x + margin && p.y > min.y - margin && p.y < max.y + margin
            && p.z > min.z - margin && p.z < max.z + margin;
    }

    // The snake's two beams as thin light cones, mirrored like the body (so the player sees where it is looking).
    void DrawBeamCones(Vector3 planePoint, Vector4 clipMin, Vector4 clipMax)
    {
        var flip = ReflectionMatrix(Vector3.up, -planePoint.y);
        var plane = new Vector4(0f, 1f, 0f, -planePoint.y);
        var rp = new RenderParams(m_PuddleMirrorMat);
        rp.layer = 0;
        rp.shadowCastingMode = ShadowCastingMode.Off;
        rp.receiveShadows = false;
        rp.worldBounds = m_Bounds;
        for (int i = 0; i < 2; i++)
        {
            if (!basilisk.TryGetBeam(i, out Vector3 from, out Vector3 to, out float widthScale))
                continue;
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.5f)
                continue;
            var block = m_ConeBlocks[i];
            // Stage 4d: the marker turns orange-red and thicker when this beam is close to the player (time to step away).
            float threat = basilisk.BeamThreat;
            Color markerColor = Color.Lerp(beamReflectionColor, new Color(1f, 0.35f, 0.12f), threat);
            block.SetColor(ColorId, markerColor * (puddleBrightness * reflectionBoost * 0.8f * (1f + 0.4f * threat)));
            block.SetVector(PlaneId, plane);
            block.SetVector(ClipMinId, clipMin);
            block.SetVector(ClipMaxId, clipMax);
            block.SetFloat(FadeId, puddleFadeDistance);
            rp.matProps = block;
            float thin = 0.5f * Mathf.Clamp(widthScale, 0.5f, 1.7f) * (1f + 0.5f * threat);          // thinner than the real beam: a marker, not a floodlight
            var trs = Matrix4x4.TRS(from, Quaternion.LookRotation(d / length, Vector3.up), new Vector3(thin, thin, length));
            Graphics.RenderMesh(rp, m_ConeMesh, 0, flip * trs);
        }
    }

    // The colour of a part right now: the same as the real one (so it turns grey with the snake).
    // (The real eyes are dimmed in stage 4c; the reflection uses their full colour, so the puddle shows them clearly.)
    Color PartColor(int i)
    {
        var mat = m_Parts[i].sharedMaterial;
        if (mat == null)
            return Color.black;
        if (m_IsEye[i])
            return basilisk != null ? basilisk.EyeFullColor : (mat.HasProperty(ColorId) ? mat.GetColor(ColorId) : Color.yellow);
        Color baseColor = mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.gray;
        Color self = mat.HasProperty(SelfLightId) ? mat.GetColor(SelfLightId) : Color.black;
        return baseColor * 0.6f + self;
    }

    // Mirror across the plane  normal . x + d = 0   :   x' = x - 2 (normal . x + d) normal
    static Matrix4x4 ReflectionMatrix(Vector3 n, float d)
    {
        var m = Matrix4x4.identity;
        m.m00 = 1f - 2f * n.x * n.x; m.m01 = -2f * n.x * n.y;     m.m02 = -2f * n.x * n.z;     m.m03 = -2f * n.x * d;
        m.m10 = -2f * n.y * n.x;     m.m11 = 1f - 2f * n.y * n.y; m.m12 = -2f * n.y * n.z;     m.m13 = -2f * n.y * d;
        m.m20 = -2f * n.z * n.x;     m.m21 = -2f * n.z * n.y;     m.m22 = 1f - 2f * n.z * n.z; m.m23 = -2f * n.z * d;
        return m;
    }
}
