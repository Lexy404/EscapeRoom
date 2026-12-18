using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The heap of ash a burnt spirit leaves on room 3's floor: a low uneven mound (built here at run time) with a few
/// embers in it. Words are written in it in invisible ink (EscapeRoom/RevealInk on <see cref="ink"/>, read through
/// <see cref="HiddenInscription"/>): Lumos makes them glow. Once read, they keep smouldering faintly.
/// Hidden until <see cref="Appear"/>: then it settles out of a cloud of ash.
/// </summary>
public class SpiritAsh : MonoBehaviour
{
    [SerializeField] private MeshFilter mound;
    [SerializeField] private Renderer ink;
    [SerializeField] private HiddenInscription inscription;
    [SerializeField] private float radius = 0.95f;
    [Tooltip("EscapeRoom/DungeonDust, ash grey: the cloud it settles out of.")]
    [SerializeField] private Material dustMaterial;
    [SerializeField] private AudioClip settleClip;
    [SerializeField] private float afterglow = 0.35f;

    static readonly int s_Afterglow = Shader.PropertyToID("_Afterglow");

    float m_Rise = 1f;
    Material m_Ink;
    ParticleSystem m_Dust;

    public HiddenInscription Inscription => inscription;

    void Awake()
    {
        if (mound != null && mound.sharedMesh == null)
            mound.sharedMesh = BuildMound(radius, name.GetHashCode());
    }

    /// <summary>Settle here (a floor point, world) with the writing's top turned to <paramref name="readFrom"/>'s far side.</summary>
    public void Appear(Vector3 floor, Vector3 readFrom)
    {
        var away = floor - readFrom;
        away.y = 0f;
        transform.position = floor;
        if (away.sqrMagnitude > 1e-4f)
            transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        gameObject.SetActive(true);
        m_Rise = 0f;
        transform.localScale = new Vector3(1f, 0.05f, 1f);
        if (ink != null)
            m_Ink = ink.material;
        Dust(floor);
        if (settleClip != null)
            AudioSource.PlayClipAtPoint(settleClip, floor + Vector3.up * 0.3f, 0.9f);
    }

    void Update()
    {
        if (m_Rise < 1f)
        {
            m_Rise = Mathf.MoveTowards(m_Rise, 1f, Time.deltaTime / 1.2f);
            transform.localScale = new Vector3(1f, Mathf.Lerp(0.05f, 1f, Mathf.SmoothStep(0f, 1f, m_Rise)), 1f);
        }
        if (m_Ink != null && inscription != null && inscription.IsRead)
            m_Ink.SetFloat(s_Afterglow, Mathf.MoveTowards(m_Ink.GetFloat(s_Afterglow), afterglow, Time.deltaTime * 0.3f));
    }

    void Dust(Vector3 at)
    {
        if (dustMaterial == null)
            return;
        if (m_Dust == null)
        {
            var go = new GameObject("AshCloud");
            go.transform.SetParent(transform.parent, false);
            m_Dust = go.AddComponent<ParticleSystem>();
            m_Dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = m_Dust.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            main.gravityModifier = 0.05f;
            var emission = m_Dust.emission;
            emission.enabled = false;
            var shape = m_Dust.shape;
            shape.enabled = false;
            var size = m_Dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.6f)));
            var color = m_Dust.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.1f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dustMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Dust.Play();
        }
        for (int i = 0; i < 40; i++)
        {
            var dir = Random.insideUnitCircle;
            m_Dust.Emit(new ParticleSystem.EmitParams
            {
                position = at + new Vector3(dir.x, 0f, dir.y) * radius * 0.6f + Vector3.up * Random.Range(0.05f, 1.2f),
                velocity = new Vector3(dir.x, Random.Range(-0.6f, 0.2f), dir.y) * Random.Range(0.3f, 1.1f),
                startSize = Random.Range(0.3f, 0.7f),
                startLifetime = Random.Range(1.6f, 3f),
                startColor = Color.white,
                rotation = Random.Range(0f, 360f),
                applyShapeToPosition = false
            }, 1);
        }
    }

    /// <summary>A low heap: highest a little off its middle, a flat-ish top where the words lie, a ragged rim.</summary>
    public static Mesh BuildMound(float radius, int seed)
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        const int Rings = 7, Spokes = 28;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        float p1 = R(0f, 6.28f), p2 = R(0f, 6.28f);
        v.Add(new Vector3(0f, 0.07f, 0f));
        uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 1; i <= Rings; i++)
        {
            float k = i / (float)Rings;
            for (int j = 0; j < Spokes; j++)
            {
                float a = j * Mathf.PI * 2f / Spokes;
                float rim = 1f + 0.18f * Mathf.Sin(a * 3f + p1) + 0.1f * Mathf.Sin(a * 7f + p2) + R(-0.06f, 0.06f);
                float r = radius * k * (i == Rings ? rim : Mathf.Lerp(1f, rim, k));
                // Flat-ish where the words lie (inner ~60%), then sloping down to nothing.
                float h = k < 0.62f ? 0.07f + R(-0.004f, 0.004f) : 0.07f * Mathf.SmoothStep(1f, 0f, (k - 0.62f) / 0.38f) + R(0f, 0.012f) * (1f - k);
                var p = new Vector3(Mathf.Cos(a) * r, Mathf.Max(0.002f, h), Mathf.Sin(a) * r);
                v.Add(p);
                uv.Add(new Vector2(p.x / (radius * 2.4f) + 0.5f, p.z / (radius * 2.4f) + 0.5f));
            }
        }
        for (int j = 0; j < Spokes; j++)
            t.AddRange(new[] { 0, 1 + (j + 1) % Spokes, 1 + j });
        for (int i = 0; i < Rings - 1; i++)
            for (int j = 0; j < Spokes; j++)
            {
                int a = 1 + i * Spokes + j, b = 1 + i * Spokes + (j + 1) % Spokes;
                int c = a + Spokes, d = b + Spokes;
                t.AddRange(new[] { a, b, c, b, d, c });
            }
        var mesh = new Mesh { name = "SpiritAsh_Mound" };
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
