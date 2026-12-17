using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Something Incendio can burn: roots, webs, wood. Give it meshes with the EscapeRoom/BurningWood shader and a collider
/// the fire can hit; call <see cref="Ignite"/>. The fire spreads from the point that was hit, flames dance on it, and once it is
/// all gone <see cref="burnt"/> is raised and it switches itself off.
/// </summary>
public class Burnable : MonoBehaviour
{
    [SerializeField] private MeshRenderer[] wood;
    [Tooltip("What the fire hits and the player cannot pass; off once there is nothing left.")]
    [SerializeField] private Collider[] colliders;
    [Tooltip("Flames stand here while it burns (local).")]
    [SerializeField] private Vector3[] flames;
    [SerializeField] private Material flameMaterial;
    [Tooltip("How fast the fire spreads (m/s).")]
    [SerializeField] private float spread = 0.5f;
    [Tooltip("The wood is gone this far behind the front (m): the material's _Last.")]
    [SerializeField] private float last = 0.6f;
    [SerializeField] private float flameSize = 0.75f;
    [SerializeField] private Color lightColor = new Color(1f, 0.5f, 0.16f);
    [SerializeField] private float lightRange = 6.5f;
    [SerializeField] private float lightIntensity = 1.5f;
    [SerializeField] private UnityEvent burnt;

    static readonly int s_Fire = Shader.PropertyToID("_Fire");
    static readonly int s_Last = Shader.PropertyToID("_Last");

    /// <summary>All that can still be lit.</summary>
    public static readonly List<Burnable> All = new List<Burnable>();
    /// <summary>The one burning now (its light is the only one shown), or null.</summary>
    public static Burnable Burning { get; private set; }

    Vector3 m_From;
    Mesh m_Flames;
    Vector3[] m_Sizes;
    ParticleSystem m_Sparks;
    AudioSource m_Audio;
    AudioClip m_Crackle;

    public bool IsBurning { get; private set; }
    public bool IsBurnt { get; private set; }
    public UnityEvent Burnt => burnt;
    public Vector3 LightPosition { get; private set; }
    public Color LightColor => lightColor;
    public float LightRange => lightRange;
    /// <summary>How brightly the fire shines right now.</summary>
    public float LightIntensity { get; private set; }

    void Awake() => m_Crackle = DungeonSounds.Fire(4f, 71); // now, not when it is lit: making it takes a moment

    void OnEnable()
    {
        if (!IsBurning && !IsBurnt)
            All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
        if (Burning == this)
        {
            Burning = null;
            FoveatedRendering.Strong = false;
        }
    }

    /// <summary>The point of it nearest to a ray, for aiming.</summary>
    public Vector3 Nearest(Ray ray)
    {
        var bounds = wood[0].bounds;
        if (bounds.IntersectRay(ray, out float distance))
            return ray.GetPoint(distance);
        return bounds.ClosestPoint(ray.GetPoint(Mathf.Max(0f, Vector3.Dot(bounds.center - ray.origin, ray.direction))));
    }

    /// <summary>Sets it on fire at a point (world space).</summary>
    public void Ignite(Vector3 point)
    {
        if (IsBurning || IsBurnt)
            return;
        IsBurning = true;
        All.Remove(this);
        m_From = transform.InverseTransformPoint(point);
        // Not from the air in front of it.
        var nearest = flames[0];
        foreach (var f in flames)
            if ((f - m_From).sqrMagnitude < (nearest - m_From).sqrMagnitude)
                nearest = f;
        m_From.z = nearest.z;
        StartCoroutine(Burn());
    }

    IEnumerator Burn()
    {
        Burning = this;
        FoveatedRendering.Strong = true;
        BuildFlames();
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.clip = m_Crackle;
        m_Audio.loop = true;
        m_Audio.spatialBlend = 0.8f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 2f;
        m_Audio.maxDistance = 16f;
        m_Audio.volume = 0f;
        m_Audio.Play();
        var materials = new Material[wood.Length];
        for (int i = 0; i < wood.Length; i++)
        {
            materials[i] = wood[i].material;
            materials[i].SetFloat(s_Last, last);
        }
        float far = 0f;
        foreach (var r in wood)
        {
            var b = r.localBounds;
            for (int c = 0; c < 8; c++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                far = Mathf.Max(far, Vector3.Distance(transform.InverseTransformPoint(r.transform.TransformPoint(corner)), m_From));
            }
        }

        float total = far + last + 0.25f, spark = 0f;
        for (float radius = 0f; radius < total; radius += spread * (0.6f + Mathf.Min(1f, radius)) * Time.deltaTime)
        {
            foreach (var m in materials)
                m.SetVector(s_Fire, new Vector4(m_From.x, m_From.y, m_From.z, radius));
            float burning = MoveFlames(radius, out var middle);
            LightPosition = transform.TransformPoint(middle + Vector3.back * 0.5f);
            float flicker = 0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 7f, 0.3f);
            LightIntensity = lightIntensity * flicker * Mathf.Clamp01(burning / 4f);
            m_Audio.volume = Mathf.Clamp01(burning / 3f);
            for (spark += burning * 4f * Time.deltaTime; spark >= 1f; spark -= 1f)
                Spark(radius);
            yield return null;
        }
        LightIntensity = 0f;
        m_Audio.Stop();
        foreach (var c in colliders)
            c.enabled = false;
        foreach (var r in wood)
            r.enabled = false;
        foreach (var m in materials)
            Destroy(m);
        IsBurning = false;
        IsBurnt = true;
        Burning = null;
        FoveatedRendering.Strong = false;
        burnt?.Invoke();
        yield return new WaitForSeconds(2f); // the last sparks
        Destroy(m_Flames);
        Destroy(m_Sparks.gameObject);
        gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- flames and sparks

    void BuildFlames()
    {
        int count = flames.Length;
        var vertices = new Vector3[count * 4];
        var uvs = new Vector2[count * 4];
        var triangles = new int[count * 6];
        m_Sizes = new Vector3[count * 4];
        for (int i = 0; i < count; i++)
            for (int k = 0; k < 4; k++)
            {
                vertices[i * 4 + k] = flames[i];
                uvs[i * 4 + k] = new Vector2(k == 1 || k == 2 ? 1f : 0f, k >= 2 ? 1f : 0f);
            }
        for (int i = 0; i < count; i++)
        {
            int v = i * 4, t = i * 6;
            triangles[t] = triangles[t + 3] = v;
            triangles[t + 1] = triangles[t + 5] = v + 2;
            triangles[t + 2] = v + 1;
            triangles[t + 4] = v + 3;
        }
        m_Flames = new Mesh { name = "Flames" };
        m_Flames.MarkDynamic();
        m_Flames.vertices = vertices;
        m_Flames.normals = m_Sizes;
        m_Flames.uv = uvs;
        m_Flames.triangles = triangles;
        var bounds = m_Flames.bounds;
        bounds.Expand(1.5f);
        m_Flames.bounds = bounds;
        var go = new GameObject("Flames");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = m_Flames;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = flameMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        m_Sparks = Wand.CreateSparks("FireSparks", null, 120);
        var main = m_Sparks.main;
        main.gravityModifier = -0.12f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
    }

    /// <summary>Each flame leaps up when the front reaches it and dies down before the wood under it is gone.</summary>
    float MoveFlames(float radius, out Vector3 middle)
    {
        float sum = 0f;
        middle = Vector3.zero;
        for (int i = 0; i < flames.Length; i++)
        {
            float passed = radius - Vector3.Distance(flames[i], m_From);
            float size = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.05f, 0.2f, passed)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(last * 0.7f, last + 0.15f, passed));
            sum += size;
            middle += flames[i] * size;
            size *= flameSize * (0.75f + 0.5f * ((i * 37) % 11) / 10f);
            for (int k = 0; k < 4; k++)
                m_Sizes[i * 4 + k] = new Vector3(i + 1, Mathf.Max(size, 0.0001f), 0f);
        }
        m_Flames.normals = m_Sizes;
        middle = sum > 0.01f ? middle / sum : m_From;
        return sum;
    }

    void Spark(float radius)
    {
        var at = flames[Random.Range(0, flames.Length)];
        float passed = radius - Vector3.Distance(at, m_From);
        if (passed < 0f || passed > last)
            return;
        m_Sparks.Emit(new ParticleSystem.EmitParams
        {
            position = transform.TransformPoint(at) + Random.insideUnitSphere * 0.15f,
            velocity = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.3f, 1.1f), Random.Range(-0.25f, 0.25f)),
            startColor = Color.Lerp(new Color(1f, 0.35f, 0.05f), new Color(1f, 0.75f, 0.3f), Random.value),
            startSize = Random.Range(0.012f, 0.03f)
        }, 1);
    }
}
