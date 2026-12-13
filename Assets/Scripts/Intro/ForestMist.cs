using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Moving mist on top of the scene fog: two low layers of ground mist that flow with the wind (world-space
/// scrolling noise on discs that follow the player) and soft mist puffs drifting between the trees,
/// slowly turning and breathing. Puffs that drift too far are recycled on the upwind side, fading in.
/// </summary>
public class ForestMist : MonoBehaviour
{
    [SerializeField] private DarkForest forest;
    [SerializeField] private Material groundMistMaterial;
    [SerializeField] private Material puffMaterial;

    [Header("Ground mist")]
    [SerializeField] private float[] layerHeights = { 0.25f, 0.6f, 1.05f };
    [SerializeField] private float[] layerOpacity = { 1f, 0.75f, 0.45f };
    [SerializeField] private float layerRadius = 30f;

    [Header("Puffs")]
    [SerializeField] private int puffCount = 32;
    [SerializeField] private float puffArea = 20f;
    [SerializeField] private Vector2 puffSize = new Vector2(4f, 8f);
    [SerializeField] private Vector2 puffHeight = new Vector2(0.6f, 2.4f);
    [SerializeField] private float puffOpacity = 0.5f;
    [SerializeField] private Vector3 wind = new Vector3(0.6f, 0f, 0.25f);

    class Puff
    {
        public Transform transform;
        public MeshRenderer renderer;
        public float roll, spin, size, phase, fade, seed, height;
    }

    readonly List<Puff> m_Puffs = new List<Puff>();
    readonly List<Transform> m_Layers = new List<Transform>();
    MaterialPropertyBlock m_Block;
    Mesh m_Quad;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    Color m_PuffColor;
    bool m_Built;

    void OnEnable()
    {
        if (!Application.isPlaying || m_Built)
            return;
        Build();
    }

    void Build()
    {
        m_Built = true;
        m_Block = new MaterialPropertyBlock();
        m_Quad = BuildQuad();
        var cam = Camera.main;
        var center = cam != null ? cam.transform.position : transform.position;

        if (groundMistMaterial != null)
        {
            var disc = BuildDisc(layerRadius, 48);
            for (int i = 0; i < layerHeights.Length; i++)
            {
                var go = new GameObject("GroundMist_" + i);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = disc;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = groundMistMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                // Upper layers fainter and flowing at a slightly different speed.
                if (i < layerOpacity.Length && layerOpacity[i] < 1f)
                {
                    var block = new MaterialPropertyBlock();
                    var c = groundMistMaterial.GetColor(BaseColor);
                    c.a *= layerOpacity[i];
                    block.SetColor(BaseColor, c);
                    block.SetVector("_ScrollA", groundMistMaterial.GetVector("_ScrollA") * 1.4f);
                    r.SetPropertyBlock(block);
                }
                m_Layers.Add(go.transform);
            }
        }

        if (puffMaterial != null)
        {
            m_PuffColor = puffMaterial.GetColor(BaseColor);
            m_PuffColor.a = puffOpacity;
            for (int i = 0; i < puffCount; i++)
            {
                var go = new GameObject("MistPuff");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m_Quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = puffMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                var puff = new Puff { transform = go.transform, renderer = r };
                Respawn(puff, center, anywhere: true);
                puff.fade = 1f;
                m_Puffs.Add(puff);
            }
        }
    }

    void Respawn(Puff puff, Vector3 center, bool anywhere)
    {
        Vector3 offset;
        if (anywhere)
        {
            var d = Random.insideUnitCircle * puffArea;
            offset = new Vector3(d.x, 0f, d.y);
        }
        else
        {
            // Upwind edge, so the puff drifts back across the player.
            var w = new Vector3(wind.x, 0f, wind.z);
            w = w.sqrMagnitude > 1e-4f ? w.normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, w);
            offset = -w * puffArea * 0.9f + side * Random.Range(-puffArea, puffArea) * 0.8f;
        }
        var p = center + offset;
        puff.height = Random.Range(puffHeight.x, puffHeight.y);
        p.y = Ground(p) + puff.height;
        puff.transform.position = p;
        puff.size = Random.Range(puffSize.x, puffSize.y);
        puff.roll = Random.Range(0f, 360f);
        puff.spin = Random.Range(-12f, 12f);
        puff.phase = Random.Range(0f, Mathf.PI * 2f);
        puff.seed = Random.Range(0f, 100f);
        puff.fade = 0f;
    }

    float Ground(Vector3 p) => forest != null ? forest.GroundHeight(p.x, p.z) : transform.position.y;

    void Update()
    {
        if (!m_Built)
            return;
        var cam = Camera.main;
        if (cam == null)
            return;
        var camPos = cam.transform.position;
        float t = Time.time;

        // Ground mist follows the player horizontally; its noise is in world space, so it flows, not slides.
        float baseY = forest != null ? forest.transform.position.y : transform.position.y;
        for (int i = 0; i < m_Layers.Count; i++)
            m_Layers[i].position = new Vector3(camPos.x, baseY + layerHeights[i], camPos.z);

        foreach (var puff in m_Puffs)
        {
            var p = puff.transform.position;
            float swirlX = Mathf.PerlinNoise(puff.seed, t * 0.08f) - 0.5f;
            float swirlZ = Mathf.PerlinNoise(puff.seed + 17f, t * 0.08f) - 0.5f;
            p += (wind + new Vector3(swirlX, 0f, swirlZ) * 1.2f) * Time.deltaTime;
            p.y = Ground(p) + puff.height + Mathf.Sin(t * 0.2f + puff.phase) * 0.25f;
            puff.transform.position = p;

            var flat = new Vector3(p.x - camPos.x, 0f, p.z - camPos.z);
            if (flat.magnitude > puffArea)
            {
                Respawn(puff, camPos, anywhere: false);
                continue;
            }

            // Billboard facing the camera, slowly rolling and breathing.
            puff.roll += puff.spin * Time.deltaTime;
            var toCam = camPos - p;
            if (toCam.sqrMagnitude > 1e-4f)
                puff.transform.rotation = Quaternion.LookRotation(-toCam, Vector3.up) * Quaternion.Euler(0f, 0f, puff.roll);
            float breathe = 1f + 0.2f * Mathf.Sin(t * 0.3f + puff.phase);
            puff.transform.localScale = Vector3.one * puff.size * breathe;

            puff.fade = Mathf.MoveTowards(puff.fade, 1f, Time.deltaTime / 4f);
            float edge = 1f - Mathf.SmoothStep(0.7f, 1f, flat.magnitude / puffArea);
            var c = m_PuffColor;
            c.a *= puff.fade * edge;
            m_Block.SetColor(BaseColor, c);
            puff.renderer.SetPropertyBlock(m_Block);
        }
    }

    static Mesh BuildQuad()
    {
        var mesh = new Mesh { name = "MistQuad" };
        mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Flat disc in XZ with vertex alpha fading to 0 at the rim.</summary>
    static Mesh BuildDisc(float radius, int sides)
    {
        const int rings = 4;
        var verts = new List<Vector3>();
        var colors = new List<Color>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        verts.Add(Vector3.zero);
        colors.Add(Color.white);
        uvs.Add(Vector2.zero);
        for (int r = 1; r <= rings; r++)
        {
            float rr = radius * r / rings;
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rings - 2, rings, r));
            for (int s = 0; s < sides; s++)
            {
                float a = (float)s / sides * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr));
                colors.Add(new Color(1f, 1f, 1f, alpha));
                uvs.Add(Vector2.zero);
            }
        }
        for (int s = 0; s < sides; s++)
        {
            tris.Add(0); tris.Add(1 + (s + 1) % sides); tris.Add(1 + s);
        }
        for (int r = 1; r < rings; r++)
        {
            int inner = 1 + (r - 1) * sides, outer = 1 + r * sides;
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                tris.Add(inner + s); tris.Add(inner + s1); tris.Add(outer + s);
                tris.Add(inner + s1); tris.Add(outer + s1); tris.Add(outer + s);
            }
        }
        var mesh = new Mesh { name = "MistDisc" };
        mesh.SetVertices(verts);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(radius * 2f, 1f, radius * 2f));
        return mesh;
    }
}
