using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural, endless night forest streamed in square chunks around the player: ground (with a hole that can
/// open under the player), gnarled trees with roots, rocks, fallen logs, undergrowth and "eyes in the dark".
/// Every chunk is generated deterministically from the seed and its coordinates, so walking away and coming
/// back shows the same forest. Trees are placed on a global jittered grid, which keeps spacing consistent
/// across chunk borders. Meshes are combined per chunk and material (cheap on Quest 2).
/// In edit mode a preview around the origin is generated that is never saved into the scene.
/// To swap in real art later, fill <see cref="treePrefabs"/>: they replace the procedural trees.
/// </summary>
[ExecuteAlways]
public class DarkForest : MonoBehaviour
{
    [Header("Layout")]
    [SerializeField] private int seed = 1337;
    [Tooltip("Side of a streamed chunk (m).")]
    [SerializeField] private float chunkSize = 16f;
    [Tooltip("Chunks with trees, ground and props are kept within this distance of the player (m).")]
    [SerializeField] private float treeRange = 30f;
    [Tooltip("Undergrowth only exists this close to the player: further out it is lost in the fog anyway.")]
    [SerializeField] private float vegetationRange = 16f;
    [Tooltip("Roots and twigs exist this close to the player (they fade in with the undergrowth, see M_TreeDetail).")]
    [SerializeField] private float treeDetailRange = 16f;
    [Tooltip("Milliseconds per frame spent building streamed chunks (the rest continues next frame).")]
    [SerializeField] private float buildBudgetMs = 2.5f;
    [Tooltip("Trees sit on a jittered grid with this cell size (m): one tree per cell at most.")]
    [SerializeField] private float treeCellSize = 4f;
    [Range(0f, 1f)]
    [SerializeField] private float treeChance = 0.78f;
    [Tooltip("No trees closer than this to the start point (scene origin).")]
    [SerializeField] private float spawnClearRadius = 3f;
    [SerializeField] private int rocksPerChunk = 4;
    [Range(0f, 1f)]
    [SerializeField] private float logChance = 0.75f;
    [SerializeField] private int eyePairs = 7;
    [Tooltip("Share of trees with dark needle clumps. 0 = a dead, bare forest.")]
    [Range(0f, 1f)]
    [SerializeField] private float foliageChance = 0f;

    [Header("Undergrowth (per chunk)")]
    [SerializeField] private int grassPerChunk = 80;
    [SerializeField] private int fernsPerChunk = 22;
    [SerializeField] private int bushesPerChunk = 10;
    [SerializeField] private int broadleavesPerChunk = 12;
    [SerializeField] private int flowersPerChunk = 8;
    [SerializeField] private int mushroomsPerChunk = 10;
    [Range(0f, 1f)]
    [SerializeField] private float glowingMushroomShare = 0.45f;

    [Header("Materials")]
    [SerializeField] private Material barkMaterial;
    [SerializeField] private Material foliageMaterial;
    [SerializeField] private Material groundMaterial;
    [SerializeField] private Material rockMaterial;
    [SerializeField] private Material eyeMaterial;
    [SerializeField] private Material grassMaterial;
    [SerializeField] private Material fernMaterial;
    [SerializeField] private Material mushroomCapMaterial;
    [SerializeField] private Material mushroomStemMaterial;
    [Tooltip("Unlit glowing mushroom materials (one is picked per cluster).")]
    [SerializeField] private Material[] glowMushroomMaterials;
    [SerializeField] private Material bushLeafMaterial;
    [SerializeField] private Material broadleafMaterial;
    [Tooltip("Bush twigs: bark that fades out with the undergrowth (falls back to bark).")]
    [SerializeField] private Material bushTwigMaterial;
    [Tooltip("Tree roots and twigs: bark that fades in with the undergrowth (falls back to bark).")]
    [SerializeField] private Material treeDetailMaterial;
    [Tooltip("Unlit glowing petal materials for the magic flowers (one per cluster).")]
    [SerializeField] private Material[] glowFlowerMaterials;

    [Header("Optional art (replaces procedural trees)")]
    [SerializeField] private GameObject[] treePrefabs;

    [Header("Night atmosphere")]
    [SerializeField] private Light moonLight;
    [SerializeField] private Color moonColor = new Color(0.62f, 0.72f, 1f);
    [SerializeField] private float moonIntensity = 2f;
    [Tooltip("Rotation of the moon light. The visible moon (see Moon) sits opposite its direction.")]
    [SerializeField] private Vector3 moonRotation = new Vector3(28f, 160f, 0f);
    [SerializeField] private Color ambientColor = new Color(0.3f, 0.34f, 0.45f);
    [Tooltip("Lighter than the lit trees, so distant trunks fade into a moonlit mist rather than into darkness.")]
    [SerializeField] private Color fogColor = new Color(0.2f, 0.235f, 0.3f);
    [Tooltip("Exponential fog: starts right at the player (unlike exponential squared).")]
    [SerializeField] private float fogDensity = 0.1f;
    [SerializeField] private float cameraFarClip = 50f;

    const float GroundCell = 1f;
    const float HoleClearFactor = 1.9f;

    struct Tree
    {
        public Vector3 position;
        public float radius;
        public int seed;
    }

    struct Log
    {
        public Vector3 center;
        public Vector3 dir;
        public float length;
    }

    enum PlantKind : byte { Grass, Fern, Mushrooms, GlowMushrooms, Bush, Broadleaf, Flowers }

    struct Plant
    {
        public PlantKind kind;
        public Vector3 position;
        public float size;
        public int seed;
        public int material; // glow material index (mushrooms, flowers)
    }

    class Chunk
    {
        public Vector2Int coord;
        public GameObject root;
        public GameObject vegetation;
        public GameObject treeDetail;
        public bool detailedTrees;
        public readonly List<Mesh> treeDetailMeshes = new List<Mesh>();
        public Mesh groundMesh;
        public MeshCollider groundCollider;
        public readonly List<Tree> trees = new List<Tree>();
        public readonly List<Log> logs = new List<Log>();
        public readonly List<Mesh> meshes = new List<Mesh>();
        public readonly List<Mesh> vegetationMeshes = new List<Mesh>();
    }

    readonly Dictionary<Vector2Int, Chunk> m_Chunks = new Dictionary<Vector2Int, Chunk>();
    readonly List<(Vector3 center, float radius)> m_Holes = new List<(Vector3, float)>();
    readonly List<GameObject> m_EyePairs = new List<GameObject>();
    readonly List<Vector2Int> m_Scratch = new List<Vector2Int>();
    float[] m_EyeTimers;
    GameObject m_Root;
    readonly System.Diagnostics.Stopwatch m_Clock = new System.Diagnostics.Stopwatch();
    IEnumerator<object> m_Job;
    Chunk m_JobChunk;
    // Spawn time written into new meshes (UV2.x) for the ForestLit fade-in; 0 = visible at once.
    float m_SpawnTime;
    System.Random m_EyeRng;

    void OnEnable()
    {
        Generate();
        if (Application.isPlaying)
            ApplyNightAtmosphere();
    }

    void OnDisable()
    {
        DestroyGenerated();
    }

    [ContextMenu("Regenerate")]
    public void Generate()
    {
        DestroyGenerated();
        m_Holes.Clear();
        m_EyePairs.Clear();

        m_Root = new GameObject("Generated");
        m_Root.transform.SetParent(transform, false);
        if (!Application.isPlaying)
            m_Root.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;

        // Everything in reach of the start point is built right away (behind the start fade-in).
        var center = PlayerLocal();
        m_SpawnTime = 0f;
        while (PickJob(center, out var job, out m_JobChunk))
            RunToEnd(job);
        m_JobChunk = null;
        BuildEyes(center);
    }

    void DestroyGenerated()
    {
        m_Job = null;
        m_JobChunk = null;
        foreach (var chunk in m_Chunks.Values)
            DestroyChunk(chunk);
        m_Chunks.Clear();
        if (m_Root != null)
            DestroySafe(m_Root);
        m_Root = null;
    }

    static void DestroySafe(Object o)
    {
        if (o == null)
            return;
        if (Application.isPlaying)
            Destroy(o);
        else
            DestroyImmediate(o);
    }

    Vector3 PlayerLocal()
    {
        var cam = Application.isPlaying ? Camera.main : null;
        return cam != null ? transform.InverseTransformPoint(cam.transform.position) : Vector3.zero;
    }

    // ---------------------------------------------------------------- streaming

    void Update()
    {
        if (!Application.isPlaying || m_Root == null)
            return;
        var center = PlayerLocal();
        Unload(center);

        // Build work is time-sliced: a few milliseconds per frame, so streaming never causes a visible hitch.
        // New chunks fade in out of the fog (see ForestLit), so it does not matter that they take a few frames.
        m_Clock.Restart();
        while (m_Clock.Elapsed.TotalMilliseconds < buildBudgetMs)
        {
            if (m_Job == null)
            {
                if (!PickJob(center, out m_Job, out m_JobChunk))
                    break;
            }
            // URP feeds shaders _Time.y = Time.time (NOT timeSinceLevelLoad, which differs by the scene load time
            // on device and made the fade finish before the chunk was even visible).
            m_SpawnTime = Time.time;
            if (!m_Job.MoveNext())
            {
                m_Job = null;
                m_JobChunk = null;
            }
        }
        UpdateEyes(center);
    }

    static void RunToEnd(IEnumerator<object> job)
    {
        while (job.MoveNext()) { }
    }

    float ChunkDistance(Vector2Int c, Vector3 p)
    {
        float x0 = c.x * chunkSize, z0 = c.y * chunkSize;
        float dx = Mathf.Max(x0 - p.x, 0f, p.x - (x0 + chunkSize));
        float dz = Mathf.Max(z0 - p.z, 0f, p.z - (z0 + chunkSize));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>Unloads far chunks (with some hysteresis, so walking along a border does not thrash).</summary>
    void Unload(Vector3 center)
    {
        m_Scratch.Clear();
        foreach (var pair in m_Chunks)
        {
            if (pair.Value == m_JobChunk)
                continue;
            float d = ChunkDistance(pair.Key, center);
            if (d > treeRange + 8f)
                m_Scratch.Add(pair.Key);
            else
            {
                if (pair.Value.vegetation != null && d > vegetationRange + 6f)
                    ClearVegetation(pair.Value);
                if (pair.Value.detailedTrees && d > treeDetailRange + 6f)
                    ClearTreeDetail(pair.Value);
            }
        }
        foreach (var key in m_Scratch)
        {
            DestroyChunk(m_Chunks[key]);
            m_Chunks.Remove(key);
        }
    }

    /// <summary>
    /// Picks the most urgent piece of work (nearest first): a new chunk, the undergrowth of a near chunk,
    /// or switching a chunk's trees to the other level of detail.
    /// </summary>
    bool PickJob(Vector3 center, out IEnumerator<object> job, out Chunk jobChunk)
    {
        int reach = Mathf.CeilToInt(treeRange / chunkSize) + 1;
        int cx = Mathf.FloorToInt(center.x / chunkSize), cz = Mathf.FloorToInt(center.z / chunkSize);
        float best = float.MaxValue;
        Vector2Int bestCoord = default;
        int bestKind = 0; // 0 = new chunk, 1 = undergrowth, 2 = tree roots and twigs
        for (int z = cz - reach; z <= cz + reach; z++)
        {
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                var c = new Vector2Int(x, z);
                float d = ChunkDistance(c, center);
                if (d > treeRange || d >= best)
                    continue;
                if (!m_Chunks.TryGetValue(c, out var chunk))
                {
                    best = d;
                    bestCoord = c;
                    bestKind = 0;
                }
                else if (chunk.vegetation == null && d <= vegetationRange)
                {
                    best = d;
                    bestCoord = c;
                    bestKind = 1;
                }
                else if (!chunk.detailedTrees && d <= treeDetailRange)
                {
                    best = d;
                    bestCoord = c;
                    bestKind = 2;
                }
            }
        }

        if (best == float.MaxValue)
        {
            job = null;
            jobChunk = null;
            return false;
        }

        if (bestKind == 0)
        {
            jobChunk = new Chunk { coord = bestCoord };
            m_Chunks[bestCoord] = jobChunk;
            job = BuildChunk(jobChunk);
        }
        else
        {
            jobChunk = m_Chunks[bestCoord];
            job = bestKind == 1 ? BuildVegetation(jobChunk, true) : BuildTreeDetail(jobChunk, true);
        }
        return true;
    }

    IEnumerator<object> BuildChunk(Chunk chunk)
    {
        var coord = chunk.coord;
        chunk.root = new GameObject($"Chunk_{coord.x}_{coord.y}");
        chunk.root.transform.SetParent(m_Root.transform, false);
        BuildGround(chunk, true);
        yield return null;
        PlaceTrees(chunk);
        yield return null;
        var trees = BuildTreeMeshes(chunk);
        while (trees.MoveNext())
            yield return null;
        BuildRocksAndLogs(chunk);
    }

    void DestroyChunk(Chunk chunk)
    {
        ClearVegetation(chunk);
        ClearTreeDetail(chunk);
        foreach (var mesh in chunk.meshes)
            DestroySafe(mesh);
        chunk.meshes.Clear();
        DestroySafe(chunk.root);
    }

    void ClearVegetation(Chunk chunk)
    {
        foreach (var mesh in chunk.vegetationMeshes)
            DestroySafe(mesh);
        chunk.vegetationMeshes.Clear();
        DestroySafe(chunk.vegetation);
        chunk.vegetation = null;
    }

    int Hash(int a, int b, int salt)
    {
        unchecked
        {
            uint h = (uint)seed * 0x9E3779B1u;
            h ^= (uint)a * 0x85EBCA77u;
            h = (h << 13) | (h >> 19);
            h ^= (uint)b * 0xC2B2AE3Du;
            h = (h << 11) | (h >> 21);
            h ^= (uint)salt * 0x27D4EB2Fu;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            return (int)(h & 0x7FFFFFFF);
        }
    }

    System.Random ChunkRng(Vector2Int c, int salt) => new System.Random(Hash(c.x, c.y, salt));

    // ---------------------------------------------------------------- ground

    /// <summary>Ground height (world Y) at a world XZ position.</summary>
    public float GroundHeight(float x, float z)
    {
        var local = transform.InverseTransformPoint(new Vector3(x, 0f, z));
        return transform.position.y + LocalHeight(local.x, local.z);
    }

    float LocalHeight(float x, float z)
    {
        float d = Mathf.Sqrt(x * x + z * z);
        float flat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 9f, d));
        float big = (Mathf.PerlinNoise(x * 0.07f + seed * 0.01f, z * 0.07f) - 0.5f) * 0.6f;
        float small = (Mathf.PerlinNoise(x * 0.35f, z * 0.35f + seed * 0.02f) - 0.5f) * 0.12f;
        return (big + small) * flat;
    }

    /// <summary>Visible ground surface: the terrain, sagging around opened holes.</summary>
    float SurfaceHeight(float x, float z)
    {
        float y = LocalHeight(x, z);
        foreach (var hole in m_Holes)
        {
            float d = new Vector2(x - hole.center.x, z - hole.center.z).magnitude;
            float t = Mathf.InverseLerp(hole.radius * 1.8f, hole.radius * 0.9f, d);
            if (t > 0f)
                y -= 0.35f * t * t;
        }
        return y;
    }

    void BuildGround(Chunk chunk, bool fade)
    {
        int cells = Mathf.Max(1, Mathf.RoundToInt(chunkSize / GroundCell));
        float step = chunkSize / cells;
        int n = cells + 1;
        float x0 = chunk.coord.x * chunkSize, z0 = chunk.coord.y * chunkSize;
        var vertices = new Vector3[n * n];
        var normals = new Vector3[n * n];
        var uvs = new Vector2[n * n];
        for (int z = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                float px = x0 + x * step, pz = z0 + z * step;
                vertices[z * n + x] = new Vector3(px, SurfaceHeight(px, pz), pz);
                // Normals from the height function itself, so neighbouring chunks match without seams.
                const float e = 0.25f;
                float hx = SurfaceHeight(px + e, pz) - SurfaceHeight(px - e, pz);
                float hz = SurfaceHeight(px, pz + e) - SurfaceHeight(px, pz - e);
                normals[z * n + x] = new Vector3(-hx, 2f * e, -hz).normalized;
                uvs[z * n + x] = new Vector2(px, pz) * 0.25f;
            }
        }

        var tris = new List<int>(cells * cells * 6);
        for (int z = 0; z < cells; z++)
        {
            for (int x = 0; x < cells; x++)
            {
                if (IsInHole(x0 + (x + 0.5f) * step, z0 + (z + 0.5f) * step))
                    continue;
                int a = z * n + x;
                tris.Add(a); tris.Add(a + n); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(a + n); tris.Add(a + n + 1);
            }
        }

        if (chunk.groundMesh == null)
        {
            chunk.groundMesh = new Mesh { name = "ForestGround" };
            chunk.meshes.Add(chunk.groundMesh);
            var go = new GameObject("Ground");
            go.transform.SetParent(chunk.root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = chunk.groundMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = groundMaterial;
            chunk.groundCollider = go.AddComponent<MeshCollider>();
        }
        var mesh = chunk.groundMesh;
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        if (fade && m_SpawnTime > 0f)
        {
            var spawn = new Vector2[n * n];
            for (int i = 0; i < spawn.Length; i++)
                spawn[i] = new Vector2(m_SpawnTime, 0f);
            mesh.uv2 = spawn;
        }
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        chunk.groundCollider.sharedMesh = null;
        chunk.groundCollider.sharedMesh = mesh;
    }

    bool IsInHole(float x, float z)
    {
        foreach (var hole in m_Holes)
        {
            var d = new Vector2(x - hole.center.x, z - hole.center.z);
            float angle = Mathf.Atan2(d.y, d.x);
            float jag = 1f + 0.22f * (Mathf.PerlinNoise(Mathf.Cos(angle) * 1.5f + 7f, Mathf.Sin(angle) * 1.5f + seed * 0.1f) - 0.5f) * 2f;
            if (d.magnitude < hole.radius * jag)
                return true;
        }
        return false;
    }

    /// <summary>Opens a jagged hole in the ground (world position, radius in meters).</summary>
    public void OpenHole(Vector3 worldCenter, float radius)
    {
        var local = transform.InverseTransformPoint(worldCenter);
        m_Holes.Add((local, radius));

        // Rebuild the ground (hole + sagging rim) and the undergrowth (plants over the hole would hang in the
        // air) of every chunk the hole touches.
        float reach = radius * HoleClearFactor + 1.5f;
        foreach (var chunk in m_Chunks.Values)
        {
            if (ChunkDistance(chunk.coord, local) > reach)
                continue;
            if (chunk == m_JobChunk)
            {
                // Half-built chunk: finish it first, so the rebuild below sees all of it.
                if (m_Job != null)
                    RunToEnd(m_Job);
                m_Job = null;
                m_JobChunk = null;
            }
            BuildGround(chunk, false);
            if (chunk.vegetation != null)
            {
                ClearVegetation(chunk);
                RunToEnd(BuildVegetation(chunk, false));
            }
        }
    }

    bool NearHole(Vector3 local, float margin)
    {
        foreach (var hole in m_Holes)
        {
            float d = new Vector2(local.x - hole.center.x, local.z - hole.center.z).magnitude;
            if (d < hole.radius * HoleClearFactor + margin)
                return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- trees

    /// <summary>The tree of a global grid cell, if it has one (deterministic, so it works for any chunk).</summary>
    bool TryGetTree(int i, int j, out Tree tree)
    {
        tree = default;
        var rng = new System.Random(Hash(i, j, 101));
        if (rng.NextDouble() > treeChance)
            return false;
        // Jitter inside the cell, leaving a margin so neighbours are never closer than ~45% of a cell.
        float jitter = 0.55f;
        float x = (i + 0.5f + ((float)rng.NextDouble() - 0.5f) * jitter) * treeCellSize;
        float z = (j + 0.5f + ((float)rng.NextDouble() - 0.5f) * jitter) * treeCellSize;
        if (x * x + z * z < spawnClearRadius * spawnClearRadius)
            return false;
        tree.position = new Vector3(x, LocalHeight(x, z), z);
        tree.radius = Mathf.Lerp(0.22f, 0.45f, (float)rng.NextDouble());
        tree.seed = rng.Next();
        return true;
    }

    /// <summary>Calls <paramref name="visit"/> for each tree whose cell overlaps the XZ box around p (local space).</summary>
    void ForTreesNear(Vector3 p, float range, System.Func<Tree, bool> visit)
    {
        int i0 = Mathf.FloorToInt((p.x - range) / treeCellSize), i1 = Mathf.FloorToInt((p.x + range) / treeCellSize);
        int j0 = Mathf.FloorToInt((p.z - range) / treeCellSize), j1 = Mathf.FloorToInt((p.z + range) / treeCellSize);
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
                if (TryGetTree(i, j, out var t) && !visit(t))
                    return;
    }

    /// <summary>True if no tree trunk is within <paramref name="clearance"/> of the world position.</summary>
    public bool IsClearOfTrees(Vector3 worldPosition, float clearance)
    {
        var local = transform.InverseTransformPoint(worldPosition);
        bool clear = true;
        ForTreesNear(local, clearance + 1f, t =>
        {
            float d = new Vector2(t.position.x - local.x, t.position.z - local.z).magnitude;
            if (d < clearance + t.radius)
                clear = false;
            return clear;
        });
        return clear;
    }

    bool InsideTrunk(Vector3 p, float margin)
    {
        bool inside = false;
        ForTreesNear(p, margin + 1f, t =>
        {
            float dx = t.position.x - p.x, dz = t.position.z - p.z;
            float r = t.radius * 1.3f + margin;
            inside = dx * dx + dz * dz < r * r;
            return !inside;
        });
        return inside;
    }

    /// <summary>Finds the chunk's trees and adds their colliders (and prefab instances, if art is assigned).</summary>
    void PlaceTrees(Chunk chunk)
    {
        var colliderRoot = new GameObject("TreeColliders");
        colliderRoot.transform.SetParent(chunk.root.transform, false);
        bool usePrefabs = treePrefabs != null && treePrefabs.Length > 0;

        // Cells whose centre lies inside this chunk (cell size need not divide the chunk size).
        float x0 = chunk.coord.x * chunkSize, z0 = chunk.coord.y * chunkSize;
        int i0 = Mathf.CeilToInt(x0 / treeCellSize - 0.5f), i1 = Mathf.CeilToInt((x0 + chunkSize) / treeCellSize - 0.5f);
        int j0 = Mathf.CeilToInt(z0 / treeCellSize - 0.5f), j1 = Mathf.CeilToInt((z0 + chunkSize) / treeCellSize - 0.5f);
        var scratch = new MeshBuilder();
        for (int j = j0; j < j1; j++)
        {
            for (int i = i0; i < i1; i++)
            {
                if (!TryGetTree(i, j, out var tree))
                    continue;
                chunk.trees.Add(tree);
                var rng = new System.Random(tree.seed);
                List<Vector3> trunk = null;
                List<float> trunkRadii = null;
                if (usePrefabs)
                {
                    var prefab = treePrefabs[rng.Next(treePrefabs.Length)];
                    var inst = Instantiate(prefab, chunk.root.transform);
                    inst.transform.localPosition = tree.position;
                    inst.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    inst.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.25f, (float)rng.NextDouble());
                }
                else
                {
                    // Only the trunk path is needed here (cheap): the meshes are built by BuildTreeMeshes.
                    TreeTrunk(tree.position, tree.radius, rng, out trunk, out trunkRadii, out _, out _, out _);
                }
                AddTrunkCollider(colliderRoot.transform, tree.position, tree.radius, trunk, trunkRadii);
            }
        }
    }

    /// <summary>Trunks and main branches of the chunk's trees (the same at every distance).</summary>
    IEnumerator<object> BuildTreeMeshes(Chunk chunk)
    {
        if (treePrefabs != null && treePrefabs.Length > 0)
            yield break;
        var bark = new MeshBuilder();
        var leaves = new MeshBuilder();
        for (int i = 0; i < chunk.trees.Count; i++)
        {
            var tree = chunk.trees[i];
            BuildTree(bark, null, leaves, tree.position, tree.radius, new System.Random(tree.seed));
            yield return null;
        }
        AddMesh(chunk.root.transform, "Trees", bark, barkMaterial, chunk.meshes, true);
        AddMesh(chunk.root.transform, "Foliage", leaves, foliageMaterial, chunk.meshes, true);
    }

    /// <summary>
    /// Roots and twigs of the chunk's trees, only near the player. Their material fades them in with the
    /// undergrowth (by distance), so they never pop in.
    /// </summary>
    IEnumerator<object> BuildTreeDetail(Chunk chunk, bool fade)
    {
        chunk.detailedTrees = true;
        if (treePrefabs != null && treePrefabs.Length > 0)
            yield break;
        var detail = new MeshBuilder();
        for (int i = 0; i < chunk.trees.Count; i++)
        {
            var tree = chunk.trees[i];
            BuildTree(null, detail, null, tree.position, tree.radius, new System.Random(tree.seed));
            yield return null;
        }
        if (chunk.root == null || !chunk.detailedTrees)
            yield break;
        chunk.treeDetail = new GameObject("TreeDetail");
        chunk.treeDetail.transform.SetParent(chunk.root.transform, false);
        AddMesh(chunk.treeDetail.transform, "RootsAndTwigs", detail,
            treeDetailMaterial != null ? treeDetailMaterial : barkMaterial, chunk.treeDetailMeshes, fade);
    }

    void ClearTreeDetail(Chunk chunk)
    {
        foreach (var mesh in chunk.treeDetailMeshes)
            DestroySafe(mesh);
        chunk.treeDetailMeshes.Clear();
        DestroySafe(chunk.treeDetail);
        chunk.treeDetail = null;
        chunk.detailedTrees = false;
    }

    /// <summary>
    /// Capsules following the visible trunk up to head height (the trunk leans and wanders, so a single
    /// vertical capsule at the base used to stick out into thin air next to the bark).
    /// </summary>
    void AddTrunkCollider(Transform parent, Vector3 basePos, float r0, List<Vector3> trunk, List<float> radii)
    {
        if (trunk == null || trunk.Count < 3)
        {
            var col = new GameObject("TreeCollider");
            col.transform.SetParent(parent, false);
            col.transform.localPosition = basePos + Vector3.up * 1.5f;
            var capsule = col.AddComponent<CapsuleCollider>();
            capsule.radius = r0;
            capsule.height = 3f;
            return;
        }
        for (int i = 0; i + 1 < trunk.Count && trunk[i].y < basePos.y + 2.4f; i++)
        {
            var a = trunk[i];
            var b = trunk[i + 1];
            var col = new GameObject("TreeCollider");
            col.transform.SetParent(parent, false);
            col.transform.localPosition = (a + b) * 0.5f;
            col.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            var capsule = col.AddComponent<CapsuleCollider>();
            // Slightly thinner than the bark (which has noise), so it never blocks where nothing is visible.
            capsule.radius = Mathf.Min(radii[i], radii[i + 1]) * 0.85f;
            capsule.height = Vector3.Distance(a, b) + capsule.radius * 2f;
        }
    }

    /// <summary>Trunk polyline and radii of a tree; consumes the tree's random numbers in a fixed order.</summary>
    static void TreeTrunk(Vector3 basePos, float r0, System.Random rng, out List<Vector3> trunk, out List<float> trunkRadii,
        out float height, out float noiseSeed, out int trunkPoints)
    {
        height = Mathf.Lerp(7f, 14f, (float)rng.NextDouble());
        noiseSeed = (float)rng.NextDouble() * 100f;
        var lean = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.25f;
        trunkPoints = 9;
        trunk = new List<Vector3>(trunkPoints);
        trunkRadii = new List<float>(trunkPoints);
        for (int i = 0; i < trunkPoints; i++)
        {
            float t = (float)i / (trunkPoints - 1);
            float y = Mathf.Lerp(-0.3f, height, t);
            var wander = new Vector3(
                (Mathf.PerlinNoise(noiseSeed, t * 2.5f) - 0.5f),
                0f,
                (Mathf.PerlinNoise(noiseSeed + 13f, t * 2.5f) - 0.5f)) * 1.4f * t;
            trunk.Add(basePos + new Vector3(0f, y, 0f) + wander + lean * y);
            float radius = r0 * Mathf.Pow(1f - 0.85f * t, 1.2f) + 0.03f;
            if (t < 0.12f)
                radius *= 1f + 0.7f * (1f - t / 0.12f);
            trunkRadii.Add(radius);
        }
    }

    /// <summary>
    /// Adds a gnarled tree: trunk and main branches into <paramref name="bark"/>, roots and twigs into
    /// <paramref name="detail"/>. Any builder may be null; the random numbers are consumed the same way
    /// regardless, so both parts always belong to the same tree.
    /// </summary>
    void BuildTree(MeshBuilder bark, MeshBuilder detail, MeshBuilder leaves, Vector3 basePos, float r0, System.Random rng)
    {
        TreeTrunk(basePos, r0, rng, out var trunk, out var trunkRadii, out _, out float noiseSeed, out int trunkPoints);
        bark?.AddTube(trunk, trunkRadii, 7, 0.25f,
            radiusNoise: (i, a) => (Mathf.PerlinNoise(a * 6f + noiseSeed, i * 0.7f) - 0.5f) * r0 * 0.35f,
            capEnd: true);

        // Roots spreading over the ground.
        int rootCount = 3 + rng.Next(3);
        for (int k = 0; k < rootCount; k++)
        {
            float angle = (k + (float)rng.NextDouble() * 0.6f) / rootCount * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float length = Mathf.Lerp(1.0f, 2.4f, (float)rng.NextDouble());
            var pts = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                var p = basePos + dir * (r0 * 0.6f + length * t);
                p.y = basePos.y + 0.22f * Mathf.Sqrt(1f - t) + Mathf.Sin(t * Mathf.PI) * 0.06f - 0.12f * t;
                pts.Add(p);
                radii.Add(Mathf.Lerp(r0 * 0.38f, 0.03f, t));
            }
            detail?.AddTube(pts, radii, 5, 0.4f, capEnd: true);
        }

        // Gnarled, mostly bare branches.
        int branchCount = 3 + rng.Next(5);
        var tips = new List<Vector3>();
        for (int k = 0; k < branchCount; k++)
        {
            float t0 = Mathf.Lerp(0.35f, 0.92f, (float)rng.NextDouble());
            int idx = Mathf.Clamp(Mathf.RoundToInt(t0 * (trunkPoints - 1)), 1, trunkPoints - 2);
            var start = trunk[idx];
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Cos(angle), Mathf.Lerp(0.25f, 1.0f, (float)rng.NextDouble()), Mathf.Sin(angle)).normalized;
            float length = Mathf.Lerp(1.5f, 4f, (float)rng.NextDouble()) * (1f - t0 * 0.4f);
            AddBranch(bark, detail, start, dir, length, trunkRadii[idx] * 0.45f, rng, tips, 0);
        }

        // Sparse, dark foliage clumps on some trees: just enough to block the moon in places.
        if (rng.NextDouble() < foliageChance)
        {
            int clumps = 1 + rng.Next(3);
            for (int k = 0; k < clumps && tips.Count > 0; k++)
            {
                var tip = tips[rng.Next(tips.Count)];
                var scale = new Vector3(Mathf.Lerp(0.6f, 1.2f, (float)rng.NextDouble()),
                    Mathf.Lerp(0.25f, 0.5f, (float)rng.NextDouble()),
                    Mathf.Lerp(0.6f, 1.2f, (float)rng.NextDouble()));
                var tilt = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 40f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 40f);
                leaves?.AddBlob(tip, scale, tilt, 0.8f, rng.Next(1000), 4, 6);
            }
        }
    }

    /// <summary>Main branches go into <paramref name="bark"/>, twigs into <paramref name="detail"/> (either may be null).</summary>
    void AddBranch(MeshBuilder bark, MeshBuilder detail, Vector3 start, Vector3 dir, float length, float r, System.Random rng, List<Vector3> tips, int depth)
    {
        var pts = new List<Vector3>();
        var radii = new List<float>();
        var p = start;
        var d = dir;
        const int segments = 5;
        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            pts.Add(p);
            radii.Add(Mathf.Lerp(r, 0.025f, t));
            // Gnarl: random kinks, slight droop.
            d = (d + new Vector3((float)rng.NextDouble() - 0.5f, ((float)rng.NextDouble() - 0.6f) * 0.6f, (float)rng.NextDouble() - 0.5f) * 0.7f).normalized;
            p += d * (length / segments);
        }
        if (depth == 0)
            bark?.AddTube(pts, radii, 4, 0.5f, capEnd: true);
        else
            detail?.AddTube(pts, radii, 4, 0.5f, capEnd: true);
        tips.Add(pts[pts.Count - 1]);

        if (depth == 0)
        {
            int twigs = rng.Next(3);
            for (int k = 0; k < twigs; k++)
            {
                int idx = 2 + rng.Next(segments - 2);
                var twigDir = (d + new Vector3((float)rng.NextDouble() - 0.5f, 0.3f, (float)rng.NextDouble() - 0.5f) * 1.5f).normalized;
                AddBranch(bark, detail, pts[idx], twigDir, length * 0.45f, radii[idx] * 0.6f, rng, tips, depth + 1);
            }
        }
    }

    // ---------------------------------------------------------------- props

    void BuildRocksAndLogs(Chunk chunk)
    {
        var rng = ChunkRng(chunk.coord, 202);
        var rocks = new MeshBuilder();
        var logs = new MeshBuilder();
        var colliderRoot = new GameObject("PropColliders");
        colliderRoot.transform.SetParent(chunk.root.transform, false);

        int rockCount = Mathf.Max(0, rocksPerChunk + rng.Next(3) - 1);
        for (int i = 0; i < rockCount; i++)
        {
            if (!RandomFreeSpot(chunk, rng, 1.2f, out var p))
                continue;
            float size = Mathf.Lerp(0.25f, 1.1f, Mathf.Pow((float)rng.NextDouble(), 2f));
            var scale = new Vector3(size * Mathf.Lerp(1f, 1.6f, (float)rng.NextDouble()), size * 0.6f, size);
            p.y = LocalHeight(p.x, p.z) - size * 0.25f;
            rocks.AddBlob(p, scale, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), 0.35f, rng.Next(1000));
            // Only big boulders block the player; the collider matches the visible part (no invisible bumps).
            if (size > 0.85f)
            {
                var col = new GameObject("RockCollider");
                col.transform.SetParent(colliderRoot.transform, false);
                col.transform.localPosition = p;
                col.AddComponent<SphereCollider>().radius = size * 0.6f;
            }
        }

        if (rng.NextDouble() < logChance && RandomFreeSpot(chunk, rng, 3f, out var lp))
        {
            float length = Mathf.Lerp(3f, 6f, (float)rng.NextDouble());
            float radius = Mathf.Lerp(0.2f, 0.35f, (float)rng.NextDouble());
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            var pts = new List<Vector3>();
            var radii = new List<float>();
            for (int k = 0; k < 6; k++)
            {
                float t = k / 5f;
                var q = lp + dir * (t - 0.5f) * length;
                q.y = LocalHeight(q.x, q.z) + radius * 0.7f + Mathf.Sin(t * Mathf.PI) * 0.08f;
                pts.Add(q);
                radii.Add(radius * (1f - 0.3f * t));
            }
            logs.AddTube(pts, radii, 7, 0.3f, capEnd: false);
            // Close both ends: open tubes looked hollow (backfaces are culled).
            logs.AddDisc(pts[0], pts[0] - pts[1], radii[0] * 1.02f, 10);
            logs.AddDisc(pts[pts.Count - 1], pts[pts.Count - 1] - pts[pts.Count - 2], radii[radii.Count - 1] * 1.02f, 10);
            // No collider: logs are low enough to step over, and the player should never get stuck on them.
            chunk.logs.Add(new Log { center = lp, dir = dir, length = length });
        }

        AddMesh(chunk.root.transform, "Rocks", rocks, rockMaterial, chunk.meshes, true);
        AddMesh(chunk.root.transform, "Logs", logs, barkMaterial, chunk.meshes, true);
    }

    Vector3 RandomInChunk(Chunk chunk, System.Random rng)
    {
        return new Vector3((chunk.coord.x + (float)rng.NextDouble()) * chunkSize, 0f,
            (chunk.coord.y + (float)rng.NextDouble()) * chunkSize);
    }

    bool RandomFreeSpot(Chunk chunk, System.Random rng, float clearance, out Vector3 p)
    {
        for (int tries = 0; tries < 30; tries++)
        {
            p = RandomInChunk(chunk, rng);
            if (p.magnitude < spawnClearRadius + 1f)
                continue;
            if (IsClearLocal(p, clearance))
                return true;
        }
        p = default;
        return false;
    }

    bool IsClearLocal(Vector3 p, float clearance)
    {
        bool clear = true;
        ForTreesNear(p, clearance + 1f, t =>
        {
            float d = new Vector2(t.position.x - p.x, t.position.z - p.z).magnitude;
            clear = d >= clearance + t.radius;
            return clear;
        });
        return clear;
    }

    // ---------------------------------------------------------------- undergrowth

    List<Plant> PlacePlants(Chunk chunk)
    {
        var plants = new List<Plant>();
        var rng = ChunkRng(chunk.coord, 303);

        // Tall grass in patches.
        for (int attempt = 0; attempt < grassPerChunk * 3 && plants.Count < grassPerChunk; attempt++)
        {
            var p = RandomInChunk(chunk, rng);
            float n = Mathf.PerlinNoise(p.x * 0.11f + seed * 0.013f, p.z * 0.11f + 5f);
            if ((float)rng.NextDouble() > Mathf.SmoothStep(0.25f, 0.7f, n) * 0.9f + 0.05f || InsideTrunk(p, 0.2f))
                continue;
            AddPlant(plants, PlantKind.Grass, p, Mathf.Lerp(0.6f, 1.15f, (float)rng.NextDouble()) * (0.7f + 0.5f * n), rng);
        }

        // Ferns, mostly around tree bases.
        for (int i = 0; i < fernsPerChunk; i++)
        {
            Vector3 p;
            if (chunk.trees.Count > 0 && rng.NextDouble() < 0.6)
            {
                var tree = chunk.trees[rng.Next(chunk.trees.Count)];
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = tree.radius + Mathf.Lerp(0.6f, 2.5f, (float)rng.NextDouble());
                p = tree.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            }
            else
            {
                p = RandomInChunk(chunk, rng);
            }
            if (InsideTrunk(p, 0.3f))
                continue;
            AddPlant(plants, PlantKind.Fern, p, Mathf.Lerp(0.8f, 1.5f, (float)rng.NextDouble()), rng);
        }

        // Leafy shrubs and broad-leaved plants.
        for (int i = 0; i < bushesPerChunk + broadleavesPerChunk; i++)
        {
            bool bush = i < bushesPerChunk;
            var p = RandomInChunk(chunk, rng);
            if (InsideTrunk(p, 0.5f) || p.magnitude < spawnClearRadius)
                continue;
            AddPlant(plants, bush ? PlantKind.Bush : PlantKind.Broadleaf, p,
                bush ? Mathf.Lerp(0.6f, 1.1f, (float)rng.NextDouble()) : Mathf.Lerp(0.7f, 1.2f, (float)rng.NextDouble()), rng);
        }

        // Magic flowers: small glowing clusters.
        if (glowFlowerMaterials != null && glowFlowerMaterials.Length > 0)
        {
            for (int i = 0; i < flowersPerChunk; i++)
            {
                var p = RandomInChunk(chunk, rng);
                if (InsideTrunk(p, 0.4f))
                    continue;
                var plant = AddPlant(plants, PlantKind.Flowers, p, Mathf.Lerp(0.35f, 0.55f, (float)rng.NextDouble()), rng);
                plant.material = rng.Next(glowFlowerMaterials.Length);
                plants[plants.Count - 1] = plant;
            }
        }

        // Mushroom clusters at tree bases and on fallen logs; some of them glow.
        bool canGlow = glowMushroomMaterials != null && glowMushroomMaterials.Length > 0;
        for (int i = 0; i < mushroomsPerChunk; i++)
        {
            Vector3 p;
            if (chunk.logs.Count > 0 && rng.NextDouble() < 0.3)
            {
                var log = chunk.logs[rng.Next(chunk.logs.Count)];
                var side = Vector3.Cross(Vector3.up, log.dir) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                p = log.center + log.dir * ((float)rng.NextDouble() - 0.5f) * log.length * 0.8f + side * 0.35f;
            }
            else if (chunk.trees.Count > 0)
            {
                var tree = chunk.trees[rng.Next(chunk.trees.Count)];
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                p = tree.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (tree.radius * 1.4f + Mathf.Lerp(0.1f, 0.6f, (float)rng.NextDouble()));
            }
            else
            {
                p = RandomInChunk(chunk, rng);
            }
            bool glow = canGlow && rng.NextDouble() < glowingMushroomShare;
            var plant = AddPlant(plants, glow ? PlantKind.GlowMushrooms : PlantKind.Mushrooms, p, Mathf.Lerp(0.09f, 0.18f, (float)rng.NextDouble()), rng);
            if (glow)
            {
                plant.material = rng.Next(glowMushroomMaterials.Length);
                plants[plants.Count - 1] = plant;
            }
        }
        return plants;
    }

    Plant AddPlant(List<Plant> plants, PlantKind kind, Vector3 p, float size, System.Random rng)
    {
        p.y = LocalHeight(p.x, p.z) - 0.03f; // slightly sunk, so nothing hovers on gentle slopes
        var plant = new Plant { kind = kind, position = p, size = size, seed = rng.Next() };
        plants.Add(plant);
        return plant;
    }

    /// <summary>Builds the combined undergrowth meshes of a chunk, skipping plants near opened holes.</summary>
    IEnumerator<object> BuildVegetation(Chunk chunk, bool fade)
    {
        var root = new GameObject("Undergrowth");
        root.transform.SetParent(chunk.root.transform, false);
        chunk.vegetation = root;

        var grass = new MeshBuilder();
        var ferns = new MeshBuilder();
        var caps = new MeshBuilder();
        var stems = new MeshBuilder();
        int glowCount = glowMushroomMaterials != null ? glowMushroomMaterials.Length : 0;
        var glow = new MeshBuilder[glowCount];
        for (int i = 0; i < glowCount; i++)
            glow[i] = new MeshBuilder();
        var bushLeaves = new MeshBuilder();
        var twigs = new MeshBuilder();
        var broadleaves = new MeshBuilder();
        int flowerCount = glowFlowerMaterials != null ? glowFlowerMaterials.Length : 0;
        var flowers = new MeshBuilder[flowerCount];
        for (int i = 0; i < flowerCount; i++)
            flowers[i] = new MeshBuilder();

        var plants = PlacePlants(chunk);
        yield return null;
        for (int p = 0; p < plants.Count; p++)
        {
            var plant = plants[p];
            if (p % 8 == 7)
                yield return null;
            if (NearHole(plant.position, 0.3f))
                continue;
            var rng = new System.Random(plant.seed);
            switch (plant.kind)
            {
                case PlantKind.Grass:
                    Flora.AddGrassClump(grass, plant.position, plant.size, rng);
                    break;
                case PlantKind.Fern:
                    Flora.AddFern(ferns, plant.position, plant.size, rng);
                    break;
                case PlantKind.Mushrooms:
                    Flora.AddMushroomCluster(caps, stems, plant.position, Vector3.up, plant.size, 0.3f, rng);
                    break;
                case PlantKind.GlowMushrooms:
                    if (plant.material < glowCount)
                        Flora.AddMushroomCluster(glow[plant.material], glow[plant.material], plant.position, Vector3.up, plant.size * 0.85f, 0.3f, rng);
                    break;
                case PlantKind.Bush:
                    Flora.AddBush(bushLeaves, twigs, plant.position, plant.size, rng);
                    break;
                case PlantKind.Broadleaf:
                    Flora.AddBroadleaf(broadleaves, plant.position, plant.size, rng);
                    break;
                case PlantKind.Flowers:
                    if (plant.material < flowerCount)
                        Flora.AddFlowerCluster(flowers[plant.material], grass, plant.position, plant.size, rng);
                    break;
            }
        }

        var t = root.transform;
        var list = chunk.vegetationMeshes;
        var parts = new List<(string name, MeshBuilder mb, Material material)>
        {
            ("Grass", grass, grassMaterial),
            ("Ferns", ferns, fernMaterial),
            ("MushroomCaps", caps, mushroomCapMaterial),
            ("MushroomStems", stems, mushroomStemMaterial),
            ("BushLeaves", bushLeaves, bushLeafMaterial),
            ("BushTwigs", twigs, bushTwigMaterial != null ? bushTwigMaterial : barkMaterial),
            ("Broadleaves", broadleaves, broadleafMaterial),
        };
        for (int i = 0; i < glowCount; i++)
            parts.Add(("GlowMushrooms_" + i, glow[i], glowMushroomMaterials[i]));
        for (int i = 0; i < flowerCount; i++)
            parts.Add(("GlowFlowers_" + i, flowers[i], glowFlowerMaterials[i]));
        foreach (var part in parts)
        {
            if (root == null)
                yield break; // unloaded meanwhile
            AddMesh(t, part.name, part.mb, part.material, list, fade);
            yield return null;
        }
    }

    void AddMesh(Transform parent, string name, MeshBuilder mb, Material material, List<Mesh> owner, bool fade)
    {
        if (mb.VertexCount == 0 || material == null)
            return;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var mesh = mb.ToMesh(name);
        if (fade && m_SpawnTime > 0f)
        {
            var spawn = new List<Vector2>(mb.VertexCount);
            for (int i = 0; i < mb.VertexCount; i++)
                spawn.Add(new Vector2(m_SpawnTime, 0f));
            mesh.SetUVs(1, spawn);
        }
        owner.Add(mesh);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    // ---------------------------------------------------------------- eyes

    void BuildEyes(Vector3 center)
    {
        m_EyeRng = new System.Random(seed + 77);
        if (eyeMaterial == null)
            return;
        var mb = new MeshBuilder();
        for (int i = 0; i < eyePairs; i++)
        {
            mb.Clear();
            float spacing = Mathf.Lerp(0.09f, 0.16f, (float)m_EyeRng.NextDouble());
            mb.AddBlob(Vector3.right * spacing * 0.5f, new Vector3(0.035f, 0.025f, 0.02f), Quaternion.identity, 0f, 0, 3, 5);
            mb.AddBlob(Vector3.left * spacing * 0.5f, new Vector3(0.035f, 0.025f, 0.02f), Quaternion.identity, 0f, 0, 3, 5);

            var go = new GameObject("Eyes_" + i);
            go.transform.SetParent(m_Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("Eyes");
            go.AddComponent<MeshRenderer>().sharedMaterial = eyeMaterial;
            m_EyePairs.Add(go);
            PlaceEyes(go, center);
        }
        m_EyeTimers = new float[m_EyePairs.Count];
    }

    /// <summary>Puts a pair of eyes somewhere in the dark around the player, looking at them.</summary>
    void PlaceEyes(GameObject go, Vector3 center)
    {
        for (int tries = 0; tries < 10; tries++)
        {
            float a = (float)m_EyeRng.NextDouble() * Mathf.PI * 2f;
            float r = Mathf.Lerp(14f, 24f, (float)m_EyeRng.NextDouble());
            var p = new Vector3(center.x + Mathf.Cos(a) * r, 0f, center.z + Mathf.Sin(a) * r);
            if (InsideTrunk(p, 0.3f))
                continue;
            p.y = LocalHeight(p.x, p.z) + Mathf.Lerp(0.5f, 1.7f, (float)m_EyeRng.NextDouble());
            go.transform.localPosition = p;
            var toPlayer = new Vector3(center.x - p.x, 0f, center.z - p.z);
            go.transform.localRotation = Quaternion.LookRotation(-toPlayer.normalized, Vector3.up);
            return;
        }
    }

    void UpdateEyes(Vector3 center)
    {
        if (m_EyeTimers == null)
            return;
        // Eyes blink and vanish, then reappear somewhere else around the player.
        for (int i = 0; i < m_EyePairs.Count; i++)
        {
            m_EyeTimers[i] -= Time.deltaTime;
            if (m_EyeTimers[i] > 0f)
                continue;
            var go = m_EyePairs[i];
            bool visible = go.activeSelf;
            if (!visible)
            {
                // Short blinks reappear in place; after a longer absence they have moved.
                var offset = go.transform.localPosition - center;
                offset.y = 0f;
                if (offset.magnitude > 26f || offset.magnitude < 10f || Random.value < 0.5f)
                    PlaceEyes(go, center);
            }
            go.SetActive(!visible);
            m_EyeTimers[i] = visible ? Random.Range(0.12f, 6f) : Random.Range(2f, 9f);
        }
    }

    // ---------------------------------------------------------------- atmosphere

    /// <summary>
    /// Sets flat ambient light AND the ambient SH probe. In a player build without generated lighting data the
    /// probe is never rebuilt from <see cref="RenderSettings.ambientLight"/>, so URP would render ambient as black.
    /// </summary>
    public static void SetAmbient(Color color)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = color;
        var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
        sh.AddAmbientLight(color);
        RenderSettings.ambientProbe = sh;
    }

    [ContextMenu("Apply Night Atmosphere")]
    public void ApplyNightAtmosphere()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.fogColor = fogColor;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.skybox = null;
        SetAmbient(ambientColor);

        if (moonLight != null)
        {
            moonLight.color = moonColor;
            moonLight.intensity = moonIntensity;
            moonLight.shadows = LightShadows.None;
            moonLight.transform.rotation = Quaternion.Euler(moonRotation);
        }

        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fogColor;
            cam.farClipPlane = cameraFarClip;
        }
    }
}
