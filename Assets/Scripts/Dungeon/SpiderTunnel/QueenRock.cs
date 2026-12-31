using UnityEngine;

/// <summary>
/// A rock the queen's rams knock loose: it waits hidden up in the ceiling (or in the cracked wall) until
/// <see cref="Fall"/>, drops with a slam and, once it lies still, smoulders: embers rise from it in the warm light
/// that comes through the crack (as from the spirits' ash in room 3), so it is found in the dark. Leviosa can lift it
/// once it has landed (a yellow outline shows it can be, until it is first lifted), and a throw
/// (<see cref="Levitatable.Thrown"/>) leaves a trail of sparks and breaks it to pieces where it hits; then it is hidden
/// again, ready to come down once more.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class QueenRock : MonoBehaviour
{
    [SerializeField] private Color emberColor = new Color(1f, 0.55f, 0.18f);
    [Tooltip("The stone slams of room 2's falling ceiling.")]
    [SerializeField] private AudioClip[] slams;
    [Tooltip("Lies on the ground from the start, glowing (a rock to try the throw on).")]
    [SerializeField] private bool startLanded;
    [Tooltip("EscapeRoom/Outline: drawn round it while it lies waiting to be lifted.")]
    [SerializeField] private Material outlineMaterial;

    Rigidbody m_Body;
    Levitatable m_Lev;
    ParticleSystem m_Embers, m_Trail;
    float m_FallStart;
    bool m_Falling, m_Slammed, m_Touched, m_Taken, m_Shatter;
    Renderer m_Outline;
    static AudioClip s_Crack;
    static QueenWall s_Wall;

    static QueenWall FindWall()
    {
        if (s_Wall == null)
            s_Wall = FindAnyObjectByType<QueenWall>();
        return s_Wall;
    }
    static ParticleSystem s_Burst;

    public bool Landed { get; private set; }
    public bool Fallen => m_Falling || Landed;
    /// <summary>Can be dropped now: hidden, or lying about (not falling, carried or flying).</summary>
    public bool Free => !m_Falling && (m_Lev == null || !m_Lev.IsCarried && !m_Lev.Thrown);

    void Awake()
    {
        m_Body = GetComponent<Rigidbody>();
        m_Lev = GetComponent<Levitatable>();
        m_Embers = Embers("Embers", 80, false);
        m_Trail = Embers("Trail", 80, true);
        var filter = GetComponent<MeshFilter>();
        if (outlineMaterial != null && filter != null)
        {
            var go = new GameObject("Outline");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = outlineMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            m_Outline = r;
            r.enabled = false;
        }
    }

    void Start()
    {
        if (startLanded)
            Land();
    }

    /// <summary>Drops it from this point (world), with this push.</summary>
    public void Fall(Vector3 from, Vector3 velocity)
    {
        // one lying about can come down again (the pool is small), not one being carried or thrown
        if (m_Falling || m_Lev != null && (m_Lev.IsCarried || m_Lev.Thrown))
            return;
        Landed = false;
        m_Slammed = false;
        m_Touched = false;
        m_Shatter = false;
        if (m_Embers != null)
            m_Embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (m_Outline != null)
            m_Outline.enabled = false;
        transform.position = from;
        transform.rotation = Random.rotation;
        gameObject.SetActive(true);
        m_Body.isKinematic = false;
        m_Body.position = from;
        m_Body.WakeUp();
        m_Body.linearVelocity = velocity + Vector3.down * 0.5f;
        m_Body.angularVelocity = Random.insideUnitSphere * 4f;
        m_Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        // off while it falls: it would take the ceiling for its home and put itself back up there
        if (m_Lev != null)
            m_Lev.enabled = false;
        m_Falling = true;
        m_FallStart = Time.time;
    }

    void Update()
    {
        if (m_Shatter)
        {
            Shatter();
            return;
        }
        // lifted for the first time: it has been found, the outline and the embers go
        if (Landed && !m_Taken && m_Lev != null && m_Lev.IsCarried)
        {
            m_Taken = true;
            if (m_Outline != null)
                m_Outline.enabled = false;
            if (m_Embers != null)
                m_Embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        // lying still on something (not hanging where it came loose)
        if (m_Falling && m_Touched && Time.time - m_FallStart > 0.5f && m_Body.linearVelocity.sqrMagnitude < 0.09f)
            Land();
        else if (m_Falling && !m_Touched && Time.time - m_FallStart > 0.3f && m_Body.linearVelocity.sqrMagnitude < 0.01f)
            m_Body.WakeUp();
        if (m_Trail != null && m_Lev != null)
        {
            var emission = m_Trail.emission;
            emission.rateOverTime = !m_Lev.enabled ? 0f : m_Lev.IsCarried ? 25f : m_Lev.Thrown ? 90f : 0f;
        }
    }

    void Land()
    {
        m_Falling = false;
        Landed = true;
        m_Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        if (m_Lev != null)
        {
            m_Lev.enabled = true;
            m_Lev.SetHome();
        }
        m_Taken = false;
        if (m_Embers != null)
            m_Embers.Play();
        if (m_Outline != null)
            m_Outline.enabled = true;
    }

    void OnCollisionStay(Collision c) => m_Touched = true;

    void OnCollisionEnter(Collision c)
    {
        if (m_Shatter)
            return; // already broken on something this frame: one blow per throw
        m_Touched = true;
        // thrown: it breaks on whatever it hits (next frame, so what it hit gets the blow too)
        if (m_Lev != null && m_Lev.Thrown && !m_Lev.IsCarried && Time.time - m_Lev.ThrownAt > 0.05f && c.relativeVelocity.magnitude > 2.5f)
        {
            m_Shatter = true;
            var wall = c.collider.GetComponentInParent<QueenWall>();
            if (wall == null)
                wall = FindWall();
            if (wall != null && c.contactCount > 0)
                wall.RockHit(c.GetContact(0).point);
            return;
        }
        if (!m_Falling || m_Slammed || c.relativeVelocity.magnitude < 2f)
            return;
        m_Slammed = true;
        if (slams != null && slams.Length > 0)
            AudioSource.PlayClipAtPoint(slams[Random.Range(0, slams.Length)], transform.position, 0.8f);
    }

    /// <summary>Into pieces: a few chips of it fly and are gone, a burst of embers, a crack; it is hidden again.</summary>
    void Shatter()
    {
        m_Shatter = false;
        var at = transform.position;
        var v = m_Body.linearVelocity;
        var filter = GetComponent<MeshFilter>();
        var rend = GetComponent<Renderer>();
        for (int i = 0; i < 6 && filter != null && rend != null; i++)
        {
            var chip = new GameObject("RockChip");
            chip.transform.position = at + Random.insideUnitSphere * 0.08f;
            chip.transform.rotation = Random.rotation;
            chip.transform.localScale = transform.lossyScale * Random.Range(0.22f, 0.4f);
            chip.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            chip.AddComponent<MeshRenderer>().sharedMaterial = rend.sharedMaterial;
            chip.AddComponent<SphereCollider>().radius = 0.35f;
            var body = chip.AddComponent<Rigidbody>();
            body.mass = 0.4f;
            body.linearVelocity = -v * 0.15f + Random.onUnitSphere * Random.Range(1.2f, 3f) + Vector3.up * 1.2f;
            body.angularVelocity = Random.insideUnitSphere * 12f;
            Destroy(chip, Random.Range(1.8f, 2.6f));
        }
        if (s_Burst == null)
        {
            s_Burst = Wand.CreateSparks("RockBurst", null, 300);
            var main = s_Burst.main;
            main.gravityModifier = 0.3f;
        }
        for (int i = 0; i < 40; i++)
            s_Burst.Emit(new ParticleSystem.EmitParams
            {
                position = at + Random.insideUnitSphere * 0.15f,
                velocity = Random.onUnitSphere * Random.Range(0.5f, 2.2f),
                startSize = Random.Range(0.03f, 0.09f),
                startLifetime = Random.Range(0.4f, 1f),
                startColor = Color.Lerp(emberColor, Color.white, Random.value * 0.4f)
            }, 1);
        if (s_Crack == null)
            s_Crack = DungeonSounds.StoneCrack(11);
        AudioSource.PlayClipAtPoint(s_Crack, at, 1f);
        if (slams != null && slams.Length > 0)
            AudioSource.PlayClipAtPoint(slams[Random.Range(0, slams.Length)], at, 0.6f);
        Landed = false;
        m_Taken = false;
        m_Falling = false;
        if (m_Outline != null)
            m_Outline.enabled = false;
        if (m_Embers != null)
            m_Embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        m_Body.linearVelocity = Vector3.zero;
        m_Body.angularVelocity = Vector3.zero;
        gameObject.SetActive(false);
    }

    ParticleSystem Embers(string name, int max, bool trail)
    {
        var ps = Wand.CreateSparks(name, null, max);
        ps.transform.SetParent(transform, false);
        ps.transform.localPosition = Vector3.zero;
        var main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = trail ? new ParticleSystem.MinMaxCurve(0.5f, 1.2f) : new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
        main.startSpeed = trail ? new ParticleSystem.MinMaxCurve(0.02f, 0.15f) : new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
        main.startSize = trail ? new ParticleSystem.MinMaxCurve(0.03f, 0.08f) : new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(emberColor, Color.Lerp(emberColor, Color.white, 0.5f));
        main.gravityModifier = trail ? 0.08f : -0.035f;
        var emission = ps.emission;
        emission.rateOverTime = trail ? 0f : 17f;
        var shape = ps.shape;
        shape.enabled = true;
        if (trail)
        {
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;
        }
        else
        {
            // as the spirits' ash: up out of it in a narrow cone, wandering as they rise
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.12f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }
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
        if (trail)
            ps.Play();
        return ps;
    }
}
