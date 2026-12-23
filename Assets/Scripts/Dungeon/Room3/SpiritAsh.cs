using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The heap of ash a burnt spirit leaves on room 3's floor: a small uneven mound (built here at run time) with embers
/// smouldering in it in the spirit's colour. It settles out of a cloud of ash (<see cref="Appear"/>). Leviosa lifts it
/// (<see cref="Levitatable"/>) and a thin trail of sparks streams from it while it flies. Brought to the bowl of its
/// own pillar (<see cref="pillar"/>, the one under the chandelier the spirit was born in) it pours itself in
/// (<see cref="Brazier.TakeAsh"/>) and is gone. Brought to another pillar's bowl, it flinches away in a puff and
/// drops (<see cref="Refused"/>).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class SpiritAsh : MonoBehaviour
{
    [SerializeField] private MeshFilter mound;
    [SerializeField] private float radius = 0.3f;
    [Tooltip("The bowl it belongs in.")]
    [SerializeField] private Brazier pillar;
    [Tooltip("The spirit's colour: the embers in the ash.")]
    [SerializeField] private Color emberColor = new Color(1f, 0.3f, 0.05f);
    [Tooltip("EscapeRoom/DungeonDust, ash grey: the cloud it settles out of.")]
    [SerializeField] private Material dustMaterial;
    [Tooltip("EscapeRoom/Glow (soft round): the embers and the sparks.")]
    [SerializeField] private Material emberMaterial;
    [SerializeField] private AudioClip settleClip;
    [Tooltip("Carried this close (m, level) to a bowl, it reaches it.")]
    [SerializeField] private float bowlReach = 0.55f;

    static readonly List<SpiritAsh> s_All = new List<SpiritAsh>();

    Rigidbody m_Body;
    Levitatable m_Lev;
    ParticleSystem m_Dust, m_Embers, m_Trail;
    Material m_Ember;
    float m_Rise = 1f, m_RefusedAt = -10f;
    bool m_Poured;

    public static IReadOnlyList<SpiritAsh> All => s_All;
    public Brazier Pillar => pillar;
    public bool IsPoured => m_Poured;
    /// <summary>The player has lifted it at least once.</summary>
    public bool WasLifted { get; private set; }
    /// <summary>It was brought to the wrong bowl.</summary>
    public event System.Action<SpiritAsh, Brazier> Refused;
    /// <summary>It poured itself into its own bowl.</summary>
    public event System.Action<SpiritAsh> Poured;

    void Awake()
    {
        m_Body = GetComponent<Rigidbody>();
        m_Lev = GetComponent<Levitatable>();
        if (mound != null && mound.sharedMesh == null)
            mound.sharedMesh = BuildMound(radius, name.GetHashCode());
        m_Embers = MakeEmbers("Embers", 80, false);
        m_Trail = MakeEmbers("Trail", 60, true);
    }

    void OnEnable() => s_All.Add(this);

    void OnDisable() => s_All.Remove(this);

    void OnDestroy()
    {
        if (m_Ember != null)
            Destroy(m_Ember);
    }

    /// <summary>Settles here (a floor point, world) out of a cloud of ash.</summary>
    public void Appear(Vector3 floor, Vector3 readFrom)
    {
        var away = floor - readFrom;
        away.y = 0f;
        transform.position = floor;
        transform.rotation = away.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(away.normalized, Vector3.up) : Quaternion.identity;
        m_Poured = false;
        WasLifted = false;
        gameObject.SetActive(true);
        if (m_Body == null)
            m_Body = GetComponent<Rigidbody>();
        m_Body.isKinematic = true;
        m_Body.position = floor;
        if (m_Lev != null)
            m_Lev.CanLift = false;
        m_Rise = 0f;
        transform.localScale = new Vector3(1f, 0.05f, 1f);
        Dust(floor, 40, radius * 2f);
        if (settleClip != null)
            AudioSource.PlayClipAtPoint(settleClip, floor + Vector3.up * 0.3f, 0.9f);
        if (m_Embers != null)
            m_Embers.Play();
        // Its pillar answers: the crystals in it flare up in the spirit's colour.
        if (pillar != null)
            pillar.Awaken();
    }

    /// <summary>Gone (the fight starts over): it leaves its bowl too.</summary>
    public void ResetAsh()
    {
        StopAllCoroutines();
        if (pillar != null)
            pillar.ClearAsh();
        m_Poured = false;
        transform.localScale = Vector3.one;
        gameObject.SetActive(false);
    }

    void Update()
    {
        if (m_Rise < 1f)
        {
            m_Rise = Mathf.MoveTowards(m_Rise, 1f, Time.deltaTime / 1.2f);
            transform.localScale = new Vector3(1f, Mathf.Lerp(0.05f, 1f, Mathf.SmoothStep(0f, 1f, m_Rise)), 1f);
            if (m_Rise >= 1f)
            {
                m_Body.isKinematic = false;
                if (m_Lev != null)
                    m_Lev.CanLift = true;
            }
        }
        if (m_Poured || m_Lev == null)
            return;
        bool carried = m_Lev.IsCarried;
        if (carried)
            WasLifted = true;
        if (m_Trail != null)
        {
            var emission = m_Trail.emission;
            emission.rateOverTime = carried ? 30f : 0f;
            if (carried && !m_Trail.isPlaying)
                m_Trail.Play();
        }
        // A bowl close enough decides (while it flies, or once let go on or over the bowl).
        if (m_Body.isKinematic)
            return;
        var at = m_Lev.Bounds.center;
        foreach (var b in Brazier.All)
        {
            if (b == null)
                continue;
            var d = at - b.FirePosition;
            if (new Vector2(d.x, d.z).magnitude > bowlReach || d.y < -0.35f || d.y > 0.8f)
                continue;
            if (b == pillar)
                StartCoroutine(Pour(b));
            else if (Time.time - m_RefusedAt > 2f)
                StartCoroutine(Refuse(b));
            return;
        }
    }

    /// <summary>Its own bowl: it slips out of the spell, sinks into the bowl in a whirl of ash and is gone.</summary>
    IEnumerator Pour(Brazier b)
    {
        m_Poured = true;
        if (m_Lev != null)
        {
            // It falls out of the spell (the wand lets go of what it may no longer lift).
            m_Lev.CanLift = false;
            for (int i = 0; i < 30 && m_Lev.IsCarried; i++)
                yield return null;
        }
        m_Body.isKinematic = true;
        var from = transform.position;
        var to = b.FirePosition - Vector3.up * 0.05f;
        var scale = transform.localScale;
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.9f);
            transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.15f;
            transform.Rotate(0f, Time.deltaTime * 400f, 0f, Space.World);
            transform.localScale = Vector3.Lerp(scale, new Vector3(0.5f, 0.1f, 0.5f), k);
            if (Random.value < 0.5f)
                Dust(transform.position, 1, 0.3f);
            yield return null;
        }
        Dust(to + Vector3.up * 0.1f, 14, 0.4f);
        b.TakeAsh();
        Poured?.Invoke(this);
        transform.localScale = Vector3.one;
        gameObject.SetActive(false);
    }

    /// <summary>Not its bowl: it flinches away in a puff of ash and drops out of the spell.</summary>
    IEnumerator Refuse(Brazier b)
    {
        m_RefusedAt = Time.time;
        Refused?.Invoke(this, b);
        if (m_Lev != null)
        {
            m_Lev.CanLift = false;
            for (int i = 0; i < 30 && m_Lev.IsCarried; i++)
                yield return null;
        }
        var away = transform.position - b.FirePosition;
        away.y = 0f;
        away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
        m_Body.linearVelocity = away * 2.2f + Vector3.up * 1.2f;
        Dust(transform.position, 18, 0.5f);
        if (settleClip != null)
            AudioSource.PlayClipAtPoint(settleClip, transform.position, 0.7f);
        yield return new WaitForSeconds(1f);
        if (m_Lev != null && !m_Poured)
            m_Lev.CanLift = true;
    }

    // ---------------------------------------------------------------- particles

    ParticleSystem MakeEmbers(string name, int max, bool trail)
    {
        if (emberMaterial == null)
            return null;
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * 0.06f;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.maxParticles = max;
        // World space: the sparks stay where they rose when the heap is carried off.
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = trail ? new ParticleSystem.MinMaxCurve(0.6f, 1.4f) : new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
        main.startSpeed = trail ? new ParticleSystem.MinMaxCurve(0.02f, 0.15f) : new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
        main.startSize = trail ? new ParticleSystem.MinMaxCurve(0.03f, 0.08f) : new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(emberColor, Color.Lerp(emberColor, Color.white, 0.5f));
        // The embers float up on the heat, faster as they go; the trail drifts down a little.
        main.gravityModifier = trail ? 0.08f : -0.035f;
        var emission = ps.emission;
        emission.rateOverTime = trail ? 0f : 17f;
        var shape = ps.shape;
        shape.enabled = true;
        if (trail)
        {
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.5f;
        }
        else
        {
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = radius * 0.55f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }
        // They wander as they rise, like sparks off a fire.
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = trail ? 0.1f : 0.35f;
        noise.frequency = 0.7f;
        noise.scrollSpeed = 0.4f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.25f)));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        // The shared ember material is orange: a white copy, so the particles take the spirit's colour.
        if (m_Ember == null)
        {
            m_Ember = new Material(emberMaterial);
            m_Ember.SetColor("_Color", new Color(3.2f, 3.2f, 3.2f, 1f));
        }
        r.sharedMaterial = m_Ember;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    void Dust(Vector3 at, int count, float spread)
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
            main.maxParticles = 80;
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
        for (int i = 0; i < count; i++)
        {
            var dir = Random.insideUnitCircle;
            m_Dust.Emit(new ParticleSystem.EmitParams
            {
                position = at + new Vector3(dir.x, 0f, dir.y) * spread * 0.6f + Vector3.up * Random.Range(0.05f, spread),
                velocity = new Vector3(dir.x, Random.Range(-0.4f, 0.3f), dir.y) * Random.Range(0.3f, 1f),
                startSize = Random.Range(0.15f, 0.45f) * Mathf.Max(0.5f, spread),
                startLifetime = Random.Range(1.2f, 2.6f),
                startColor = Color.white,
                rotation = Random.Range(0f, 360f),
                applyShapeToPosition = false
            }, 1);
        }
    }

    /// <summary>A small heap: highest a little off its middle, a ragged rim.</summary>
    public static Mesh BuildMound(float radius, int seed)
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        const int Rings = 6, Spokes = 22;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        float p1 = R(0f, 6.28f), p2 = R(0f, 6.28f);
        var peak = new Vector2(R(-0.15f, 0.15f), R(-0.15f, 0.15f)) * radius;
        float top = radius * 0.55f;
        v.Add(new Vector3(peak.x, top, peak.y));
        uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 1; i <= Rings; i++)
        {
            float k = i / (float)Rings;
            for (int j = 0; j < Spokes; j++)
            {
                float a = j * Mathf.PI * 2f / Spokes;
                float rim = 1f + 0.16f * Mathf.Sin(a * 3f + p1) + 0.09f * Mathf.Sin(a * 7f + p2) + R(-0.05f, 0.05f);
                float r = radius * k * Mathf.Lerp(1f, rim, k);
                // A soft cone, slumped: steep in the middle, a long low skirt.
                float h = top * Mathf.Pow(1f - k, 1.6f) * (1f + R(-0.08f, 0.08f)) + R(0f, 0.006f);
                var p = new Vector3(Mathf.Cos(a) * r + peak.x * (1f - k), Mathf.Max(0.003f, h), Mathf.Sin(a) * r + peak.y * (1f - k));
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
