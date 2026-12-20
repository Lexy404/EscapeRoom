using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One of the three dark spirits of room 3's hall (a crow, an owl, a dragon; bodies from models or from
/// <see cref="SpiritMeshes"/>, drawn by EscapeRoom/ShadowSpirit). <see cref="HallSpirits"/> runs them:
///  - Forming: a dark spot gathers in the heart of a chandelier, smoke streams into it, and the beast takes shape;
///  - Circling: laps round the whole hall along its own lane (straights along the long walls, half circles at the ends),
///    rising and sinking smoothly; every few laps it turns and goes the other way. All take the same time for a lap;
///  - sent at the player (<see cref="Attack"/>): the crow and the owl scream, rear up and swoop, throwing their claws
///    forward for the blow (<see cref="HitPlayer"/>); the dragon hangs off to the side above the player and spits
///    gouts of green fire (<see cref="DragonBreath"/>);
///  - Lumos held on it drives it off for a moment (Fleeing), even in the middle of an attack;
///  - Incendio burns it: it bursts into fire and smoke and leaves a heap of ash on the floor below
///    (<see cref="Died"/>). The fire steers towards it a little (<see cref="IIncendioHoming"/>), as it never sits still.
/// Everything stays inside the hall's flying box (local to the room).
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class ShadowSpirit : MonoBehaviour, IIncendioTarget, IIncendioHoming
{
    /// <summary>Raven: a crow's body with torn wings of smoke; Hound: the owl (its own wings beat in the shader);
    /// Serpent: the coiled dragon (it writhes in the shader). The names stay for the saved data.</summary>
    public enum Kind { Raven, Hound, Serpent }
    enum Mode { Dormant, Forming, Circling, Windup, Swoop, Strike, Approach, Breath, Retreat, Fleeing, Dying, Dead, Tame }

    [SerializeField] private Kind kind;
    [SerializeField] private float scale = 1f;
    [SerializeField] private Material bodyMaterial;
    [Tooltip("EscapeRoom/Glow with a soft round texture: the eyes and the fire.")]
    [SerializeField] private Material glowMaterial;
    [Tooltip("EscapeRoom/DungeonDust, dark: the smoke.")]
    [SerializeField] private Material smokeMaterial;
    [SerializeField] private Color eyeColor = new Color(1f, 0.08f, 0.03f);
    [Tooltip("The glow round its outline (alpha 0 = the material's own).")]
    [SerializeField] private Color rimColor = new Color(0f, 0f, 0f, 0f);
    [Tooltip("The dark form's outline: how bright its brightest channel is (its hue kept; above 1 it would clip).")]
    [SerializeField] private float rimBrightness = 1f;
    [Tooltip("The dark form's outline width: the rim falloff power (3 = thin, as purified; lower = wider).")]
    [SerializeField] private float darkRimPower = 3.5f;
    [Tooltip("The dark form carries its own light like a lantern: it lights the walls, floor and shelves around it in its "
        + "outline's colour (the room's shader light, cheap on the Quest), so it is seen coming.")]
    [SerializeField] private float lanternIntensity = 8f;
    [SerializeField] private float lanternRange = 7f;

    [Header("Body from a model (else built in code)")]
    [Tooltip("The body (+z forward, +y up, metres; vertex colour R = wing beat, G = body wave, A = wispy).")]
    [SerializeField] private Mesh model;
    [SerializeField] private Vector3 modelEyeL, modelEyeR;
    [SerializeField] private float modelEyeSize = 0.12f;
    [Tooltip("A painted eye (almond, slit pupil): the eyes sit on the head, turned this far out to the sides (degrees), instead of soft glowing dots.")]
    [SerializeField] private Texture2D eyeTexture;
    [SerializeField] private float eyeYaw = 55f;
    [Tooltip("Eyeballs shaped to the model's sockets (vertices around modelEyeL / R): set into the head instead of painted cards.")]
    [SerializeField] private Mesh eyeMeshL, eyeMeshR;
    [Tooltip("EscapeRoom/SpiritEye: for the shaped eyeballs.")]
    [SerializeField] private Material eyeMaterial;
    [Tooltip("The model's wispiness (vertex alpha) around the sockets: the eyes sway with the head by the same amount.")]
    [SerializeField] private float eyeWisp = 0.05f;
    [SerializeField] private Vector3 modelHitCenter;
    [SerializeField] private float modelHitRadius = 0.9f;
    [Tooltip("Raven only: where the torn smoke wings grow from.")]
    [SerializeField] private Vector3 wingShoulderL, wingShoulderR;
    [Tooltip("Owl: the shoulder's distance from the middle (m), for the shader's wing beat.")]
    [SerializeField] private float flapPivot = 0.16f;
    [Tooltip("Dragon: how far the body writhes (m).")]
    [SerializeField] private float undulate = 0f;
    [Tooltip("Dragon: the model is built straight along -z and is bent along the path its head has flown.")]
    [SerializeField] private bool spine;
    // The long body's head, pitched down from its flight direction (the model's head is raised in its rest pose).
    [SerializeField] private float headPitch = 80f;
    public float HeadPitch { get => headPitch; set => headPitch = value; }
    // Lower still while it spits fire: its head bowed at the player.
    [SerializeField] private float breathHeadDrop = 25f;
    float m_HeadDrop;
    [Tooltip("The straight body's length (model metres).")]
    [SerializeField] private float spineLength = 7.5f;
    [Tooltip("The wave that runs down the body: sideways (m) and how many waves along it.")]
    [SerializeField] private float spineWave = 0.45f;
    [SerializeField] private float spineWaves = 1.6f;

    [Header("Flight: laps round the whole hall")]
    [Tooltip("Half the width of its lane (m): the lane runs along both long walls and round at the ends.")]
    [SerializeField] private float orbitRadius = 4.5f;
    [Tooltip("The lane's middle height above the floor (m).")]
    [SerializeField] private float orbitHeight = 6f;
    [Tooltip("How far it rises and sinks along the lap (m), smoothly.")]
    [SerializeField] private float heightSwing = 1.8f;
    [Tooltip("It turns round after this many laps (random between).")]
    [SerializeField] private Vector2Int lapsPerTurn = new Vector2Int(3, 5);
    [SerializeField] private float cruiseSpeed = 5f;
    [SerializeField] private float swoopSpeed = 11f;
    [SerializeField] private float fleeSpeed = 6f;
    [SerializeField] private float acceleration = 9f;
    [SerializeField] private float formSeconds = 4.5f;
    [SerializeField] private float windupSeconds = 0.7f;

    [Header("Claws (crow, owl)")]
    [Tooltip("From this close (m) it throws its claws forward for the blow.")]
    [SerializeField] private float strikeReach = 1.8f;
    [Tooltip("The claws reach the player when the beast's front comes this close to the head (m).")]
    [SerializeField] private float hitReach = 0.75f;

    [Header("Fire (dragon)")]
    [SerializeField] private DragonBreath breath;
    [Tooltip("It hangs this far from the player (m, level) and this high above the head while it breathes fire.")]
    [SerializeField] private Vector2 breathFrom = new Vector2(8f, 3.5f);
    [SerializeField] private int gouts = 3;
    [SerializeField] private float goutGap = 0.38f;

    [Header("Lumos")]
    [SerializeField] private float fleeSeconds = 2.6f;
    [Tooltip("The beam scares it from up to this far (m).")]
    [SerializeField] private float lumosReach = 14f;

    [Header("Sounds")]
    [SerializeField] private AudioClip drone;
    [SerializeField] private AudioClip screech;
    [SerializeField] private AudioClip whoosh;
    [SerializeField] private AudioClip hiss;
    [SerializeField] private AudioClip burst;
    [SerializeField] private AudioClip gather;

    static readonly int s_Form = Shader.PropertyToID("_Form");
    static readonly int s_Burn = Shader.PropertyToID("_Burn");
    static readonly int s_Fear = Shader.PropertyToID("_Fear");
    static readonly int s_Color = Shader.PropertyToID("_Color");
    static readonly int s_Flap = Shader.PropertyToID("_Flap");
    static readonly int s_FlapPivot = Shader.PropertyToID("_FlapPivot");
    static readonly int s_Undulate = Shader.PropertyToID("_Undulate");
    static readonly int s_SpineOn = Shader.PropertyToID("_SpineOn");
    static readonly int s_SpineStep = Shader.PropertyToID("_SpineStep");
    static readonly int s_SpineScale = Shader.PropertyToID("_SpineScale");
    static readonly int s_HeadBow = Shader.PropertyToID("_HeadBow");
    static readonly int s_SpinePos = Shader.PropertyToID("_SpinePos");
    static readonly int s_SpineFwd = Shader.PropertyToID("_SpineFwd");
    static readonly int s_SpineUp = Shader.PropertyToID("_SpineUp");
    static readonly int s_ManeLag = Shader.PropertyToID("_ManeLag");
    const int SpinePoints = 24;
    readonly Vector4[] m_SpinePos = new Vector4[SpinePoints], m_SpineFwd = new Vector4[SpinePoints], m_SpineUp = new Vector4[SpinePoints];
    readonly Vector3[] m_SpineRaw = new Vector3[SpinePoints];
    SphereCollider[] m_BodyColliders;

    SpiritMeshes.Parts m_Parts;
    Material m_Body, m_Eye;
    readonly List<Renderer> m_Renderers = new List<Renderer>();
    Transform m_WingL, m_WingR, m_OuterL, m_OuterR, m_Jaw, m_EyeL, m_EyeR;
    Transform[] m_Segments;
    readonly List<Vector3> m_Path = new List<Vector3>();
    ParticleSystem m_Smoke, m_Fire;
    AudioSource m_Audio, m_Loop;
    SphereCollider m_Collider;

    Transform m_Room;
    Bounds m_Fly;
    Mode m_Mode = Mode.Dormant;
    Vector3 m_Velocity, m_Birth, m_Hover;
    float m_ModeTime, m_Form, m_Burn, m_Fear, m_FleeLeft, m_Flap, m_JawOpen, m_EyeLevel, m_Smoked;
    float m_Bank, m_Seed, m_Pitch;
    int m_Spat;
    bool m_Built, m_Struck;

    // The lap: a lane of two straights along the long walls and two half circles at the ends (room space).
    float m_LaneZ, m_LaneHalf, m_LapSeconds = 15f;
    float m_S, m_Dir = 1f, m_DirSmooth = 1f, m_Walked;
    int m_TurnAfter = 4;

    /// <summary>It has taken shape (raised once).</summary>
    public event System.Action<ShadowSpirit> Formed;
    /// <summary>Burnt by Incendio: where it was.</summary>
    public event System.Action<ShadowSpirit, Vector3> Died;
    /// <summary>Its claws reached the player's head.</summary>
    public event System.Action<ShadowSpirit> HitPlayer;
    /// <summary>Lumos drove it off (raised when it starts to flee).</summary>
    public event System.Action<ShadowSpirit> Fled;

    public Kind Type => kind;
    public bool IsDead => m_Mode == Mode.Dying || m_Mode == Mode.Dead;
    public bool IsFormed => m_Mode >= Mode.Circling && m_Mode <= Mode.Fleeing;
    /// <summary>Purified by its pillar's fire: a friend now, moved by <see cref="SpiritRide"/>.</summary>
    public bool IsTame => m_Mode == Mode.Tame;
    /// <summary>Lapping the hall and ready to be sent at the player.</summary>
    public bool CanAttack => m_Mode == Mode.Circling && m_ModeTime > 0.8f;
    /// <summary>On its way to the player, at them, or coming back.</summary>
    public bool IsAttacking => m_Mode >= Mode.Windup && m_Mode <= Mode.Retreat;
    public bool BreathesFire => breath != null;
    public Vector3 Center => transform.TransformPoint(m_Parts != null ? m_Parts.hitCenter : Vector3.zero);

    public Vector3 HomingPoint => Center;
    public float HomingRadius => (m_Parts != null ? m_Parts.hitRadius : 0.5f) * transform.lossyScale.x;
    public bool Homeable => IsFormed && isActiveAndEnabled;

    // ---------------------------------------------------------------- set up

    /// <summary>
    /// The hall: the room's transform, the box (local to it) the spirit flies in, and its lap: the lane's middle along
    /// the hall (z) and half the length of its straights; every spirit takes <paramref name="lapSeconds"/> for a lap.
    /// </summary>
    public void Setup(Transform room, Bounds fly, float laneZ, float laneHalf, float lapSeconds, float direction)
    {
        m_Room = room;
        m_Fly = fly;
        m_LaneZ = laneZ;
        m_LaneHalf = laneHalf;
        m_LapSeconds = Mathf.Max(4f, lapSeconds);
        m_Dir = m_DirSmooth = direction >= 0f ? 1f : -1f;
        if (breath != null)
            breath.Setup(room, fly);
    }

    void Awake()
    {
        m_Seed = Random.value * 10f;
        Build();
    }

    void OnEnable() => IncendioHoming.All.Add(this);
    void OnDisable() => IncendioHoming.All.Remove(this);

    void Build()
    {
        if (m_Built)
            return;
        m_Built = true;
        m_Parts = model != null ? FromModel() : kind == Kind.Raven ? SpiritMeshes.Raven() : kind == Kind.Hound ? SpiritMeshes.Hound() : SpiritMeshes.Serpent();
        m_Body = bodyMaterial != null ? new Material(bodyMaterial) : null;
        if (m_Body != null)
        {
            m_Body.SetColor("_Rim", DarkRim());
            m_Body.SetFloat("_RimPower", darkRimPower);
            m_Body.SetFloat("_Tame", 0f);
        }
        if (lanternIntensity > 0f)
        {
            var go = new GameObject("Lantern");
            go.transform.SetParent(transform, false);
            m_Lantern = go.AddComponent<Room3LocalLight>();
            m_Lantern.Configure(DarkRim(), lanternIntensity, lanternRange);
            m_Lantern.SetOn(false);
        }
        if (m_Body != null)
        {
            m_Body.SetFloat(s_FlapPivot, flapPivot);
            m_Body.SetFloat(s_Undulate, model != null && !spine ? undulate : 0f);
            m_Body.SetFloat(s_SpineOn, spine ? 1f : 0f);
        }
        transform.localScale = Vector3.one * scale;

        Part("Body", transform, Vector3.zero, m_Parts.body);
        if (m_Parts.wingL != null)
        {
            m_WingL = Part("WingL", transform, m_Parts.shoulderL, m_Parts.wingL);
            m_WingR = Part("WingR", transform, m_Parts.shoulderR, m_Parts.wingR);
            m_OuterL = Part("WingOuterL", m_WingL, m_Parts.elbowL, m_Parts.wingOuterL);
            m_OuterR = Part("WingOuterR", m_WingR, m_Parts.elbowR, m_Parts.wingOuterR);
            if (model != null)
            {
                // The model's shoulders flow into the wings along a concave sleeve.
                Part("WingRootL", m_WingL, Vector3.zero, SpiritMeshes.RavenWingRoot(-1f));
                Part("WingRootR", m_WingR, Vector3.zero, SpiritMeshes.RavenWingRoot(1f));
            }
        }
        if (m_Parts.jaw != null)
            m_Jaw = Part("Jaw", transform, m_Parts.jawPivot, m_Parts.jaw);
        if (m_Parts.segment != null)
        {
            // The serpent's body follows the head's path: its segments are moved in world space every frame.
            m_Segments = new Transform[m_Parts.segments + 1];
            for (int i = 0; i < m_Parts.segments; i++)
            {
                m_Segments[i] = Part("Segment_" + i, transform, Vector3.zero, m_Parts.segment);
                m_Segments[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.32f, i / (float)(m_Parts.segments - 1));
            }
            m_Segments[m_Parts.segments] = Part("Tail", transform, Vector3.zero, m_Parts.tailTip);
        }

        m_Shaped = model != null && eyeMeshL != null && eyeMeshR != null && eyeMaterial != null;
        m_Eye = m_Shaped ? new Material(eyeMaterial) : glowMaterial != null ? new Material(glowMaterial) : null;
        if (m_Eye != null && eyeTexture != null)
            m_Eye.mainTexture = eyeTexture;
        m_NextBlink = Time.time + Random.Range(2f, 5f);
        var quad = QuadMesh();
        m_EyeL = Eye("EyeL", m_Parts.eyeL, m_Shaped ? eyeMeshL : quad);
        m_EyeR = Eye("EyeR", m_Parts.eyeR, m_Shaped ? eyeMeshR : quad);
        if (m_Shaped)
            m_EyeL.localScale = m_EyeR.localScale = Vector3.one;

        m_Smoke = Particles("Smoke", smokeMaterial, 160);
        m_Fire = Particles("Fire", glowMaterial, 120);

        m_Audio = GetComponent<AudioSource>();
        Spatial(m_Audio, 2f, 30f);
        var loopGo = new GameObject("Breath");
        loopGo.transform.SetParent(transform, false);
        m_Loop = loopGo.AddComponent<AudioSource>();
        Spatial(m_Loop, 1.5f, 18f);
        m_Loop.clip = drone;
        m_Loop.loop = true;

        if (spine)
        {
            // The body can be hit too: a few spheres that follow the spine.
            m_BodyColliders = new SphereCollider[4];
            for (int i = 0; i < m_BodyColliders.Length; i++)
            {
                var go = new GameObject("BodyHit_" + i);
                go.transform.SetParent(transform, false);
                m_BodyColliders[i] = go.AddComponent<SphereCollider>();
                m_BodyColliders[i].radius = 0.45f;
                m_BodyColliders[i].enabled = false;
            }
        }

        m_Collider = gameObject.AddComponent<SphereCollider>();
        m_Collider.center = m_Parts.hitCenter;
        m_Collider.radius = m_Parts.hitRadius;
        m_Collider.enabled = false;
        var body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        Show(false);
    }

    /// <summary>The parts when the body is a model: the raven keeps only the code-built wings.</summary>
    SpiritMeshes.Parts FromModel()
    {
        var p = new SpiritMeshes.Parts
        {
            body = model, eyeL = modelEyeL, eyeR = modelEyeR, eyeSize = modelEyeSize,
            hitCenter = modelHitCenter, hitRadius = modelHitRadius
        };
        if (kind == Kind.Raven)
        {
            var wings = SpiritMeshes.Raven();
            p.wingL = wings.wingL;
            p.wingR = wings.wingR;
            p.wingOuterL = wings.wingOuterL;
            p.wingOuterR = wings.wingOuterR;
            p.elbowL = wings.elbowL;
            p.elbowR = wings.elbowR;
            p.shoulderL = wingShoulderL;
            p.shoulderR = wingShoulderR;
        }
        return p;
    }

    Transform Part(string name, Transform parent, Vector3 at, Mesh mesh)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m_Body;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        m_Renderers.Add(r);
        return go.transform;
    }

    Transform Eye(string name, Vector3 at, Mesh quad)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        go.transform.localScale = Vector3.one * m_Parts.eyeSize;
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m_Eye;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Renderers.Add(r);
        return go.transform;
    }

    static Mesh s_Quad;
    bool m_Shaped;

    static Mesh QuadMesh()
    {
        if (s_Quad != null)
            return s_Quad;
        s_Quad = new Mesh { name = "SpiritEye" };
        s_Quad.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) });
        s_Quad.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
        s_Quad.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
        s_Quad.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
        s_Quad.RecalculateBounds();
        return s_Quad;
    }

    ParticleSystem Particles(string name, Material material, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true; // emission is off: only what Emit sends
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.startSpeed = 0f;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.4f)));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    static void Spatial(AudioSource a, float min, float max)
    {
        a.playOnAwake = false;
        a.spatialBlend = 1f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = min;
        a.maxDistance = max;
        a.dopplerLevel = 0f;
    }

    void Show(bool on)
    {
        foreach (var r in m_Renderers)
            r.enabled = on;
    }

    // ---------------------------------------------------------------- commands

    /// <summary>Start to take shape at <paramref name="heart"/> (world): a chandelier's heart.</summary>
    public void Begin(Vector3 heart)
    {
        if (m_Mode != Mode.Dormant)
            return;
        Build();
        m_Birth = heart;
        transform.position = heart;
        transform.rotation = Quaternion.LookRotation(Flat(Head() - heart, Vector3.forward), Vector3.up);
        m_Form = 0f;
        ResetPath();
        Show(true);
        SetMode(Mode.Forming);
        if (gather != null)
            m_Audio.PlayOneShot(gather, 0.9f);
    }

    /// <summary>At the player: a scream, then claws (crow, owl) or green fire from afar (dragon).</summary>
    public void Attack()
    {
        if (!CanAttack)
            return;
        if (breath != null)
        {
            SetMode(Mode.Approach);
            m_Hover = HoverPoint(Head());
        }
        else
            SetMode(Mode.Windup);
        m_Struck = false;
        m_Spat = 0;
        if (screech != null)
            m_Audio.PlayOneShot(screech, 1f);
    }

    /// <summary>Back to nothing, hidden, waiting for <see cref="Begin"/> again (the fight starts over).</summary>
    public void ResetSpirit()
    {
        SetMode(Mode.Dormant);
        Show(false);
        if (m_Collider != null)
            m_Collider.enabled = false;
        BodyHits(false);
        if (m_Loop != null && m_Loop.isPlaying)
            m_Loop.Stop();
        if (m_Audio != null)
            m_Audio.Stop();
        if (m_Smoke != null)
            m_Smoke.Clear();
        if (m_Fire != null)
            m_Fire.Clear();
        if (breath != null)
            breath.Clear();
        m_Form = m_Burn = m_Fear = m_EyeLevel = m_Pitch = 0f;
        m_Velocity = Vector3.zero;
        transform.localScale = Vector3.one * scale;
        TameFade = 1f;
        if (m_Body != null && bodyMaterial != null)
        {
            // dark again, if it had been purified
            m_Body.SetColor("_Body", bodyMaterial.GetColor("_Body"));
            m_Body.SetColor("_Rim", DarkRim());
            m_Body.SetFloat("_RimPower", darkRimPower);
            m_Body.SetFloat("_Tame", 0f);
        }
        Apply();
    }

    /// <summary>
    /// Reborn out of its pillar's fire, purified: the body filled with its own colour (<paramref name="fill"/>, a
    /// little darker than the <paramref name="rim"/>), no claws, no fear of the light; it can't be hurt. From now on
    /// whoever drives it (<see cref="SpiritRide"/>) sets its pose every frame; it only lives (wings, body, eyes) and
    /// sheds sparks of its colour. <paramref name="size"/> scales it up so a rider fits on its back.
    /// </summary>
    public void Purify(Vector3 at, Color fill, Color rim, float size)
    {
        Build();
        SetMode(Mode.Tame);
        m_Birth = at;
        m_LastPos = at;
        transform.position = at;
        m_TameScale = scale * size;
        transform.localScale = Vector3.one * m_TameScale * 0.2f;
        m_Form = m_Burn = m_Fear = m_EyeLevel = 0f;
        m_Velocity = Vector3.zero;
        m_TameColor = rim;
        ResetPath();
        if (m_Body != null)
        {
            m_Body.SetColor("_Body", fill);
            m_Body.SetColor("_Rim", rim * 1.6f);
            m_Body.SetFloat("_RimPower", 3f); // purified: the outline as it was tuned
            m_Body.SetFloat("_Tame", 1f);
        }
        if (m_Collider != null)
            m_Collider.enabled = false;
        BodyHits(false);
        Show(true);
        if (gather != null)
            m_Audio.PlayOneShot(gather, 0.7f);
    }

    /// <summary>A long body that follows its head's path (the dragon).</summary>
    public bool IsLong => spine;

    /// <summary>Its glow (the fire puffs' material).</summary>
    public Material GlowMaterial => glowMaterial;

    /// <summary>A random point in its body (along the spine for a long one).</summary>
    public Vector3 BodyPoint()
    {
        if (spine)
            return (Vector3)m_SpinePos[Random.Range(0, SpinePoints)] + Random.insideUnitSphere * 0.15f * m_TameScale;
        float r = m_Parts != null ? m_Parts.hitRadius : 0.4f;
        return Center + Random.insideUnitSphere * r * 0.6f * m_TameScale;
    }

    /// <summary>Tame: fades away (0 = gone) when its work is done.</summary>
    public float TameFade { get; set; } = 1f;

    float m_TameScale = 1f;
    Color m_TameColor;
    Vector3 m_LastPos;

    void TameUpdate(float dt)
    {
        m_Form = Mathf.Min(Mathf.Clamp01(m_ModeTime / 2.2f), TameFade);
        m_EyeLevel = Mathf.Clamp01((m_Form - 0.6f) * 2.5f);
        transform.localScale = Vector3.one * m_TameScale * Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_ModeTime / 2.2f)));
        var v = (transform.position - m_LastPos) / Mathf.Max(dt, 1e-4f);
        m_LastPos = transform.position;
        m_Velocity = Vector3.Lerp(m_Velocity, v, dt * 6f);
        m_JawOpen = Mathf.MoveTowards(m_JawOpen, 0.1f, dt * 2f);
        Animate(dt);
        // Sparks of its colour drift off it (fire puffs; few: cheap on the Quest).
        if (m_Fire != null && m_Form > 0.05f)
            for (m_Smoked += dt * (4f + m_Velocity.magnitude * 2f) * m_Form; m_Smoked >= 1f; m_Smoked -= 1f)
            {
                var at = spine ? (Vector3)m_SpinePos[Random.Range(0, SpinePoints)] : Center + Random.insideUnitSphere * m_Parts.hitRadius * 0.6f * m_TameScale;
                Puff(m_Fire, at, Vector3.up * 0.3f - m_Velocity * 0.1f + Random.insideUnitSphere * 0.2f, Random.Range(0.06f, 0.16f) * m_TameScale,
                    Random.Range(0.8f, 1.6f), Color.Lerp(m_TameColor, Color.white, Random.Range(0.1f, 0.5f)));
            }
        Apply();
    }

    public void OnIncendio(Vector3 point, Vector3 direction)
    {
        if (!IsFormed)
            return;
        SetMode(Mode.Dying);
        m_Collider.enabled = false;
        BodyHits(false);
        if (burst != null)
            m_Audio.PlayOneShot(burst, 1f);
        if (m_Loop.isPlaying)
            m_Loop.Stop();
        var c = Center;
        for (int i = 0; i < 70; i++)
            Puff(m_Fire, c + Random.insideUnitSphere * 0.5f * scale, Random.onUnitSphere * Random.Range(1.5f, 5f) + direction * 1.5f,
                Random.Range(0.15f, 0.45f), Random.Range(0.4f, 1.1f), Color.Lerp(new Color(1f, 0.35f, 0.05f), new Color(1f, 0.8f, 0.4f), Random.value));
        for (int i = 0; i < 45; i++)
            Puff(m_Smoke, c + Random.insideUnitSphere * 0.7f * scale, Random.onUnitSphere * Random.Range(0.6f, 2.4f),
                Random.Range(0.7f, 1.6f), Random.Range(1.4f, 2.8f), Color.white);
    }

    void SetMode(Mode mode)
    {
        m_Mode = mode;
        m_ModeTime = 0f;
    }

    // ---------------------------------------------------------------- per frame

    static Vector3 Head()
    {
        var cam = Camera.main;
        return cam != null ? cam.transform.position : Vector3.zero;
    }

    static Vector3 Flat(Vector3 v, Vector3 fallback)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-4f ? v.normalized : fallback;
    }

    void Update()
    {
        if (m_Mode == Mode.Dormant || m_Mode == Mode.Dead || m_Room == null)
            return;
        float dt = Time.deltaTime;
        m_ModeTime += dt;
        if (m_Mode == Mode.Tame)
        {
            TameUpdate(dt);
            return;
        }
        var head = Head();
        Vector3 want = Vector3.zero;
        float accel = acceleration;
        Vector3? face = null;

        if (IsFormed)
            CheckLumos();

        switch (m_Mode)
        {
            case Mode.Forming:
                m_Form = Mathf.Clamp01(m_ModeTime / formSeconds);
                // Out of the chandelier's heart, slowly down into the hall.
                transform.position = m_Birth + Vector3.down * (1.4f * Mathf.SmoothStep(0f, 1f, m_Form));
                transform.localScale = Vector3.one * scale * Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, m_Form));
                var look = Quaternion.LookRotation(Flat(head - transform.position, transform.forward), Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, dt * 1.5f);
                Gathering();
                m_EyeLevel = Mathf.Clamp01((m_Form - 0.8f) * 5f);
                if (m_Form >= 1f)
                    Born(head);
                break;
            case Mode.Circling:
                want = Lap(dt);
                break;
            case Mode.Windup:
                {
                    // It brakes, rears up and glares, then goes for the head.
                    want = Vector3.up * 1.2f + Flat(transform.position - head, -transform.forward) * 0.8f;
                    accel = acceleration * 1.3f;
                    face = head - transform.position;
                    m_JawOpen = 1f;
                    if (m_ModeTime >= windupSeconds)
                    {
                        SetMode(Mode.Swoop);
                        if (whoosh != null)
                            m_Audio.PlayOneShot(whoosh, 1f);
                    }
                    break;
                }
            case Mode.Swoop:
                {
                    var to = head - Front();
                    float dist = to.magnitude;
                    // Homes in on the head for most of the way, then commits.
                    var dir = dist > 2.5f ? to / dist : (m_Velocity.sqrMagnitude > 0.01f ? m_Velocity.normalized : to / Mathf.Max(dist, 0.01f));
                    want = dir * swoopSpeed;
                    accel = acceleration * 3f;
                    m_JawOpen = 1f;
                    if (dist < strikeReach)
                        SetMode(Mode.Strike);
                    else if (m_ModeTime > 4f)
                        SetMode(Mode.Retreat);
                    break;
                }
            case Mode.Strike:
                {
                    // Claws thrown forward: the body rears back and lunges the last metre.
                    var to = head - Front();
                    float dist = to.magnitude;
                    want = (dist > 0.05f ? to / dist : transform.forward) * swoopSpeed * 0.8f;
                    accel = acceleration * 4f;
                    face = to;
                    m_JawOpen = 1f;
                    if (!m_Struck && dist < hitReach)
                    {
                        m_Struck = true;
                        HitPlayer?.Invoke(this);
                    }
                    if (m_Struck || m_ModeTime > 0.45f || Vector3.Dot(to, m_Velocity) < 0f)
                        SetMode(Mode.Retreat);
                    break;
                }
            case Mode.Approach:
                {
                    // To a spot some way off the player, above them, facing them.
                    m_Hover = Vector3.Lerp(m_Hover, HoverPoint(head), dt * 0.8f);
                    var to = m_Hover - transform.position;
                    want = Vector3.ClampMagnitude(to * 1.6f, swoopSpeed * 0.75f);
                    accel = acceleration * 1.5f;
                    face = head - transform.position;
                    m_JawOpen = 0.6f;
                    if (to.magnitude < 1.2f || m_ModeTime > 3.2f)
                        SetMode(Mode.Breath);
                    break;
                }
            case Mode.Breath:
                {
                    want = Vector3.ClampMagnitude((m_Hover - transform.position) * 1.2f, 2f);
                    face = head - transform.position;
                    m_JawOpen = 1f;
                    float first = 0.45f;
                    while (m_Spat < gouts && m_ModeTime >= first + m_Spat * goutGap)
                    {
                        // At the body, not the eyes: a step aside and it misses.
                        breath.Spit(Mouth(), head + Vector3.down * 0.55f + Random.insideUnitSphere * 0.2f);
                        m_Spat++;
                    }
                    if (m_ModeTime >= first + gouts * goutGap + 0.4f)
                        SetMode(Mode.Retreat);
                    break;
                }
            case Mode.Retreat:
                {
                    var away = Flat(transform.position - head, transform.forward);
                    want = (away + Vector3.up * 0.9f).normalized * cruiseSpeed * 1.3f;
                    if (m_ModeTime > 1.3f)
                        Rejoin();
                    break;
                }
            case Mode.Fleeing:
                {
                    var from = WandLighting.IsOn ? WandLighting.Position : head;
                    var away = (transform.position - from);
                    away.y = Mathf.Max(away.y, 0.5f);
                    want = away.normalized * fleeSpeed;
                    accel = acceleration * 2f;
                    face = Vector3.Lerp(m_Velocity, head - transform.position, 0.5f); // backs off, still glaring
                    m_FleeLeft -= dt;
                    if (m_FleeLeft <= 0f)
                        Rejoin();
                    break;
                }
            case Mode.Dying:
                m_Burn = Mathf.Clamp01(m_ModeTime / 0.9f);
                m_EyeLevel = Mathf.Max(0f, 1f - m_ModeTime * 3f);
                want = Vector3.down * 0.6f;
                if (m_Burn >= 1f)
                {
                    Show(false);
                    SetMode(Mode.Dead);
                    Died?.Invoke(this, transform.position);
                }
                break;
        }

        if (m_Mode != Mode.Forming && m_Mode != Mode.Dead)
            Fly(want, accel, dt, face);

        m_Fear = Mathf.MoveTowards(m_Fear, m_Mode == Mode.Fleeing ? 1f : 0f, dt * 3f);
        if (m_Mode != Mode.Windup && m_Mode != Mode.Swoop && m_Mode != Mode.Strike && m_Mode != Mode.Breath)
            m_JawOpen = Mathf.MoveTowards(m_JawOpen, m_Mode == Mode.Fleeing ? 0.7f : 0.15f + 0.15f * Mathf.Sin(Time.time * 1.3f + m_Seed), dt * 3f);
        Animate(dt);
        Trail(dt);
        Apply();
    }

    void BodyHits(bool on)
    {
        if (m_BodyColliders == null)
            return;
        foreach (var c in m_BodyColliders)
            c.enabled = on;
    }

    void Born(Vector3 head)
    {
        m_Collider.enabled = true;
        BodyHits(true);
        m_Velocity = Vector3.down * 1.5f + Flat(head - transform.position, transform.forward) * 1.5f;
        for (int i = 0; i < 30; i++)
            Puff(m_Smoke, Center + Random.insideUnitSphere * 0.4f * scale, Random.onUnitSphere * Random.Range(1.5f, 3.5f),
                Random.Range(0.6f, 1.2f), Random.Range(0.9f, 1.8f), Color.white);
        if (screech != null)
            m_Audio.PlayOneShot(screech, 1f);
        if (drone != null)
            m_Loop.Play();
        m_TurnAfter = Random.Range(lapsPerTurn.x, lapsPerTurn.y + 1);
        m_Walked = 0f;
        Rejoin();
        Formed?.Invoke(this);
    }

    /// <summary>Lumos held on it: off it goes (the cone is widened by the size of the beast).</summary>
    void CheckLumos()
    {
        if (!WandLighting.IsOn || WandLighting.BeamReach <= 0f)
            return;
        var to = Center - WandLighting.Position;
        float dist = to.magnitude;
        if (dist > Mathf.Min(lumosReach, WandLighting.BeamReach) || dist < 0.01f)
            return;
        float allowed = 14f + Mathf.Rad2Deg * Mathf.Atan2(m_Parts.hitRadius * scale, dist);
        if (Vector3.Angle(to, WandLighting.BeamDirection) > allowed)
            return;
        if (m_Mode != Mode.Fleeing)
        {
            SetMode(Mode.Fleeing);
            if (hiss != null)
                m_Audio.PlayOneShot(hiss, 1f);
            Fled?.Invoke(this);
        }
        m_FleeLeft = fleeSeconds;
    }

    /// <summary>The front of the beast (world): what must reach the head.</summary>
    Vector3 Front() => transform.TransformPoint(m_Parts.hitCenter + Vector3.forward * (m_Parts.hitRadius * 0.6f));

    /// <summary>Where the fire comes from (world): just before the eyes.</summary>
    Vector3 Mouth()
    {
        var eyes = (m_Parts.eyeL + m_Parts.eyeR) * 0.5f;
        return transform.TransformPoint(eyes + new Vector3(0f, -0.12f, 0.3f));
    }

    /// <summary>Where the dragon hangs to breathe fire: off the player on its own side, above the head, inside the hall.</summary>
    Vector3 HoverPoint(Vector3 head)
    {
        var side = Flat(transform.position - head, -transform.forward);
        var at = head + side * breathFrom.x + Vector3.up * breathFrom.y;
        var local = Clamp(m_Room.InverseTransformPoint(at));
        return m_Room.TransformPoint(local);
    }

    // ---------------------------------------------------------------- the lap

    float RadiusOfLane => orbitRadius;
    float Perimeter => 4f * m_LaneHalf + 2f * Mathf.PI * RadiusOfLane;

    /// <summary>A point of the lane (room space, at floor level) and its direction, s metres along it.</summary>
    Vector3 LanePoint(float s, out Vector3 tangent)
    {
        float r = RadiusOfLane, h = m_LaneHalf, p = Perimeter;
        s = Mathf.Repeat(s, p);
        float straight = 2f * h, arc = Mathf.PI * r;
        if (s < straight)
        {
            tangent = Vector3.forward;
            return new Vector3(r, 0f, m_LaneZ - h + s);
        }
        s -= straight;
        if (s < arc)
        {
            float a = s / r;
            tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            return new Vector3(r * Mathf.Cos(a), 0f, m_LaneZ + h + r * Mathf.Sin(a));
        }
        s -= arc;
        if (s < straight)
        {
            tangent = Vector3.back;
            return new Vector3(-r, 0f, m_LaneZ + h - s);
        }
        s -= straight;
        {
            float a = Mathf.PI + s / r;
            tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            return new Vector3(r * Mathf.Cos(a), 0f, m_LaneZ - h + r * Mathf.Sin(a));
        }
    }

    /// <summary>Its height along the lap: two slow swells and a ripple, the same each time round.</summary>
    float LaneHeight(float s)
    {
        float u = s / Perimeter * Mathf.PI * 2f;
        return orbitHeight + heightSwing * (0.75f * Mathf.Sin(u * 2f + m_Seed) + 0.25f * Mathf.Sin(u * 5f + m_Seed * 1.7f));
    }

    /// <summary>Back onto the lane where it is nearest.</summary>
    void Rejoin()
    {
        var local = m_Room.InverseTransformPoint(transform.position);
        float best = float.MaxValue, p = Perimeter;
        for (int i = 0; i < 96; i++)
        {
            float s = p * i / 96f;
            var at = LanePoint(s, out _);
            at.y = LaneHeight(s);
            float d = (at - local).sqrMagnitude;
            if (d < best)
            {
                best = d;
                m_S = s;
            }
        }
        SetMode(Mode.Circling);
    }

    /// <summary>Round and round the hall along its lane; every few laps it turns and goes the other way.</summary>
    Vector3 Lap(float dt)
    {
        float p = Perimeter, speed = p / m_LapSeconds;
        m_DirSmooth = Mathf.MoveTowards(m_DirSmooth, m_Dir, dt / 1.6f);
        float ds = m_DirSmooth * speed * dt;
        m_S = Mathf.Repeat(m_S + ds, p);
        m_Walked += Mathf.Abs(ds);
        if (m_Walked >= m_TurnAfter * p)
        {
            m_Walked = 0f;
            m_Dir = -m_Dir;
            m_TurnAfter = Random.Range(lapsPerTurn.x, lapsPerTurn.y + 1);
        }
        var on = LanePoint(m_S, out var tangent);
        on.y = LaneHeight(m_S);
        float ahead = m_S + Mathf.Sign(m_DirSmooth) * 0.5f;
        float rise = (LaneHeight(ahead) - on.y) / 0.5f;
        var world = m_Room.TransformPoint(Clamp(on));
        var along = m_Room.TransformDirection((tangent + Vector3.up * rise).normalized) * (m_DirSmooth * speed);
        return Vector3.ClampMagnitude(along + (world - transform.position) * 1.4f, speed * 1.8f);
    }

    Vector3 Clamp(Vector3 local)
    {
        var min = m_Fly.min;
        var max = m_Fly.max;
        return new Vector3(Mathf.Clamp(local.x, min.x, max.x), Mathf.Clamp(local.y, min.y, max.y), Mathf.Clamp(local.z, min.z, max.z));
    }

    void Fly(Vector3 want, float accel, float dt, Vector3? face)
    {
        m_Velocity = Vector3.MoveTowards(m_Velocity, want, accel * dt);
        var pos = transform.position + m_Velocity * dt;
        // Never out of the hall: through walls, floor or vault.
        var local = m_Room.InverseTransformPoint(pos);
        var clamped = Clamp(local);
        if (clamped != local)
        {
            pos = m_Room.TransformPoint(clamped);
            var n = m_Room.TransformDirection(clamped - local).normalized;
            m_Velocity -= n * Mathf.Min(0f, Vector3.Dot(m_Velocity, n));
        }
        transform.position = pos;

        // Claws forward: the body rears back for the blow.
        m_Pitch = Mathf.MoveTowards(m_Pitch, m_Mode == Mode.Strike ? -40f : 0f, dt * (m_Mode == Mode.Strike ? 240f : 90f));
        var look = face ?? m_Velocity;
        if (look.sqrMagnitude > 0.04f)
        {
            float turn = Vector3.SignedAngle(Flat(transform.forward, Vector3.forward), Flat(look, Vector3.forward), Vector3.up);
            m_Bank = Mathf.Lerp(m_Bank, Mathf.Clamp(-turn * 0.6f, -35f, 35f), dt * 2f);
            var rot = Quaternion.LookRotation(look.normalized, Vector3.up) * Quaternion.Euler(m_Pitch, 0f, m_Bank);
            bool quick = m_Mode == Mode.Swoop || m_Mode == Mode.Strike;
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, dt * (quick ? 7f : 3f));
        }
    }

    void Gathering()
    {
        // Smoke streams into the dark spot from all around.
        float rate = Mathf.Lerp(12f, 70f, m_Form);
        for (m_Smoked += Time.deltaTime * rate; m_Smoked >= 1f; m_Smoked -= 1f)
        {
            var dir = Random.onUnitSphere;
            float r = Random.Range(1.4f, 2.2f);
            float life = Random.Range(0.9f, 1.3f);
            Puff(m_Smoke, transform.position + dir * r, -dir * (r / life), Random.Range(0.35f, 0.7f), life, Color.white);
        }
    }

    void Trail(float dt)
    {
        if (!IsFormed)
            return;
        float rate = 5f + m_Velocity.magnitude * 1.5f; // few, big puffs: cheap on the Quest
        for (m_Smoked += dt * rate; m_Smoked >= 1f; m_Smoked -= 1f)
        {
            var at = m_Segments != null ? m_Segments[Random.Range(0, m_Segments.Length)].position
                : spine ? (Vector3)m_SpinePos[Random.Range(0, SpinePoints)] + Random.insideUnitSphere * 0.3f * scale
                : Center + Random.insideUnitSphere * m_Parts.hitRadius * 0.6f * scale;
            Puff(m_Smoke, at, -m_Velocity * 0.15f + Random.insideUnitSphere * 0.25f, Random.Range(0.5f, 1f) * scale, Random.Range(0.9f, 1.5f), Color.white);
        }
    }

    static void Puff(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color color)
    {
        ps.Emit(new ParticleSystem.EmitParams
        {
            position = at,
            velocity = velocity,
            startSize = size,
            startLifetime = life,
            startColor = color,
            rotation = Random.Range(0f, 360f),
            applyShapeToPosition = false
        }, 1);
    }

    void Animate(float dt)
    {
        float speed = m_Velocity.magnitude;
        if (m_WingL != null)
        {
            bool glide = m_Mode == Mode.Swoop || m_Mode == Mode.Approach;
            float freq = (kind == Kind.Raven ? 1.4f : 1.05f) * (m_Mode == Mode.Fleeing ? 1.6f : 1f);
            m_Flap += dt * freq * Mathf.PI * 2f;
            float amp = glide ? 6f : (kind == Kind.Raven ? 38f : 32f);
            float raise = glide ? -14f : Mathf.Sin(m_Flap) * amp + 6f;
            float outer = glide ? 10f : Mathf.Sin(m_Flap - 0.9f) * amp * 0.7f;
            float sweep = glide ? 28f : 0f;
            if (m_Mode == Mode.Strike)
            {
                // Wings flung up and back as the claws come forward.
                raise = 50f;
                outer = 28f;
                sweep = -12f;
            }
            m_WingL.localRotation = Quaternion.Euler(0f, -sweep, -raise);
            m_WingR.localRotation = Quaternion.Euler(0f, sweep, raise);
            m_OuterL.localRotation = Quaternion.Euler(0f, -sweep * 0.6f, -outer);
            m_OuterR.localRotation = Quaternion.Euler(0f, sweep * 0.6f, outer);
            // The model's shoulders (vertex colour R) rise and fall with the wings that grow out of them.
            if (model != null && m_Body != null)
                m_Body.SetFloat(s_Flap, raise * Mathf.Deg2Rad);
        }
        if (model != null && kind == Kind.Hound && m_Body != null)
        {
            // The owl's own wings: slow deep beats, held out while it dives.
            bool glide = m_Mode == Mode.Swoop || m_Mode == Mode.Approach;
            m_Flap += dt * 1.1f * Mathf.PI * 2f * (m_Mode == Mode.Fleeing ? 1.6f : 1f);
            float raise = glide ? 0.2f : Mathf.Sin(m_Flap) * 0.62f + 0.08f;
            if (m_Mode == Mode.Strike)
                raise = 0.75f;
            m_Body.SetFloat(s_Flap, raise);
        }
        if (m_Jaw != null)
            m_Jaw.localRotation = Quaternion.Euler(Mathf.Lerp(4f, kind == Kind.Serpent ? 42f : 34f, m_JawOpen), 0f, 0f);
        if (m_Segments != null)
            FollowPath(speed);
        if (spine)
        {
            bool spitting = m_Mode == Mode.Approach || m_Mode == Mode.Breath;
            m_HeadDrop = Mathf.MoveTowards(m_HeadDrop, spitting ? breathHeadDrop : 0f, dt * 40f);
            Spine();
        }
    }

    /// <summary>
    /// The dragon's body: 24 points back along the path its head has flown, a wave running down them from the neck to
    /// the tail; the shader bends the straight model along them.
    /// </summary>
    void Spine()
    {
        var head = transform.position;
        if (m_Path.Count == 0 || (m_Path[0] - head).sqrMagnitude > 0.0025f)
            m_Path.Insert(0, head);
        // Its current size (a purified spirit grows out of the fire): the body bends at the same scale as the head.
        float size = transform.localScale.x;
        float total = spineLength * size, step = total / (SpinePoints - 1);
        float need = total + 1f, walked = 0f;
        for (int i = 1; i < m_Path.Count; i++)
        {
            walked += (m_Path[i] - m_Path[i - 1]).magnitude;
            if (walked > need)
            {
                m_Path.RemoveRange(i + 1, m_Path.Count - i - 1);
                break;
            }
        }
        if (m_Mode == Mode.Tame)
            Relax(need, size);
        float t = Time.time;
        for (int i = 0; i < SpinePoints; i++)
            m_SpineRaw[i] = i == 0 ? head : PathPoint(i * step);
        var up = Vector3.up;
        for (int i = 1; i < SpinePoints; i++)
        {
            var fwd = m_SpineRaw[i - 1] - m_SpineRaw[i];
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : transform.forward;
            var side = Vector3.Cross(up, fwd);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : transform.right;
            // The neck stays steadier than the tail; the wave travels from the head backwards.
            float k = Mathf.SmoothStep(0f, 1f, i / 5f) * (1f + 0.4f * i / SpinePoints);
            float phase = t * 2.4f - (i * step / total) * spineWaves * Mathf.PI * 2f + m_Seed;
            m_SpinePos[i] = m_SpineRaw[i] + (side * Mathf.Sin(phase) + up * (0.35f * Mathf.Cos(phase * 0.8f))) * (spineWave * size * k);
        }
        m_SpinePos[0] = head;
        // A stiff neck: the first stretch of the body runs straight back from the head, the bend starts behind it.
        // Else, rising steeply (out of the fire), the neck points up right behind the head and the head, lying between
        // those two points of the spine, is bent up with it: its face thrown back to the ceiling.
        // The neck as far as the mane runs down it (four points) turns with the head, as one piece: else the mane
        // followed the body, not the head.
        var back = -transform.forward;
        for (int i = 1; i <= 4; i++)
            m_SpinePos[i] = head + back * (i * step);
        m_SpinePos[5] = Vector3.Lerp((Vector3)m_SpinePos[5], head + back * (5f * step), 0.6f);
        m_SpinePos[6] = Vector3.Lerp((Vector3)m_SpinePos[6], head + back * (6f * step), 0.25f);
        for (int i = 0; i < SpinePoints; i++)
        {
            Vector3 fwd, u;
            if (i == 0)
            {
                // The head's bow is turned in the shader (Bow), the whole head at once: not here, where it bent
                // only the front of the head and left the mane behind.
                fwd = transform.forward;
                u = transform.up;
            }
            else
            {
                fwd = (Vector3)(m_SpinePos[i - 1] - m_SpinePos[i]);
                fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : (Vector3)m_SpineFwd[i - 1];
                // Its back up, as far as the body's direction allows: where the body runs straight up or down (out of
                // the fire) "up" is along it, so the previous point's up is carried on instead (never zero: a zero up
                // turned the body inside out).
                var want = Vector3.Lerp(transform.up, Vector3.up, Mathf.Clamp01(i / 4f));
                var prevUp = (Vector3)m_SpineUp[i - 1];
                var a = want - fwd * Vector3.Dot(want, fwd);
                var b = prevUp - fwd * Vector3.Dot(prevUp, fwd);
                float trust = Mathf.Clamp01((a.magnitude - 0.25f) / 0.35f);
                u = Vector3.Slerp(b.sqrMagnitude > 1e-6f ? b.normalized : Vector3.Cross(fwd, transform.right).normalized,
                    a.sqrMagnitude > 1e-6f ? a.normalized : b.normalized, trust);
                if (u.sqrMagnitude < 1e-6f)
                    u = Vector3.Cross(fwd, transform.right).normalized;
            }
            m_SpineFwd[i] = fwd;
            m_SpineUp[i] = u;
        }
        if (m_Body != null)
        {
            // Through a property block, not the material: the spine arrays live outside the material's constant
            // buffer, and the SRP Batcher, drawing all spirits in one batch, would bend this body by another
            // spirit's spine (it then vanished at times). A renderer with a block is drawn on its own.
            if (m_SpineBlock == null)
            {
                m_SpineBlock = new MaterialPropertyBlock();
                m_SpineRenderers = new List<Renderer>();
                foreach (var r in m_Renderers)
                    if (r != null && r.sharedMaterial == m_Body)
                        m_SpineRenderers.Add(r);
            }
            m_SpineStep = step;
            m_SpineBlock.SetFloat(s_SpineStep, step);
            m_SpineBlock.SetFloat(s_SpineScale, size);
            m_SpineBlock.SetFloat(s_HeadBow, headPitch + m_HeadDrop);
            ManeLag();
            m_SpineBlock.SetVector(s_ManeLag, m_ManeLag);
            m_SpineBlock.SetVectorArray(s_SpinePos, m_SpinePos);
            m_SpineBlock.SetVectorArray(s_SpineFwd, m_SpineFwd);
            m_SpineBlock.SetVectorArray(s_SpineUp, m_SpineUp);
            foreach (var r in m_SpineRenderers)
                r.SetPropertyBlock(m_SpineBlock);
        }
        if (m_BodyColliders != null)
            for (int c = 0; c < m_BodyColliders.Length; c++)
            {
                var at = (Vector3)m_SpinePos[Mathf.Min(SpinePoints - 1, 4 + c * 5)];
                m_BodyColliders[c].transform.position = at;
                m_BodyColliders[c].radius = 0.45f; // in the spirit's scale
            }
    }

    readonly List<Vector3> m_Relaxed = new List<Vector3>();

    /// <summary>
    /// A purified dragon hovering in place (waiting by its pillar, by its orbs): its head's path would pile up into a
    /// crumpled knot, so the body slowly lays itself out behind the head instead - a long gentle S, the tail sagging.
    /// </summary>
    void Relax(float length, float size)
    {
        float still = 1f - Mathf.Clamp01(m_Velocity.magnitude / 0.8f);
        if (still <= 0f || m_Path.Count == 0)
            return;
        float w = Mathf.Clamp01(Time.deltaTime * 1.4f * still);
        var head = transform.position;
        var fwd = transform.forward;
        fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
        var side = Vector3.Cross(Vector3.up, fwd);
        m_Relaxed.Clear();
        for (float d = 0f; d <= length; d += 0.15f)
        {
            float k = d / Mathf.Max(size, 0.1f);
            var rest = head - fwd * d + side * (Mathf.Sin(k * 0.55f + m_Seed) * 0.45f * size * Mathf.Min(1f, d / 2f))
                + Vector3.down * Mathf.Min(0.0085f * d * d, 0.9f);
            m_Relaxed.Add(Vector3.Lerp(PathPoint(d), rest, w));
        }
        m_Path.Clear();
        m_Path.AddRange(m_Relaxed);
    }

    MaterialPropertyBlock m_SpineBlock;
    // The mane's tips trail the head: as the head turns, they swing the other way and spring back (x sideways, y up,
    // in the head's own frame), a spring driven by how fast the head turns.
    Vector4 m_ManeLag;
    Vector2 m_ManeLagVel;
    Quaternion m_LastHeadRot = Quaternion.identity;
    bool m_HaveHeadRot;

    void ManeLag()
    {
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        var rot = transform.rotation;
        if (!m_HaveHeadRot) { m_LastHeadRot = rot; m_HaveHeadRot = true; }
        // The turn since the last frame, in the head's frame: yaw about its up, pitch about its right.
        var delta = Quaternion.Inverse(m_LastHeadRot) * rot;
        m_LastHeadRot = rot;
        float angle; Vector3 axis;
        delta.ToAngleAxis(out angle, out axis);
        if (angle > 180f) angle -= 360f;
        var w = axis * (angle * Mathf.Deg2Rad / dt);
        if (float.IsNaN(w.x)) w = Vector3.zero;
        // The tips are pushed against the turn (turning right swings them left), the push capped so a sudden snap of
        // the head does not fling them.
        var push = new Vector2(Mathf.Clamp(-w.y, -3f, 3f), Mathf.Clamp(w.x, -3f, 3f)) * 0.14f;
        var x = new Vector2(m_ManeLag.x, m_ManeLag.y);
        var acc = (push - x) * 28f - m_ManeLagVel * 6f;
        m_ManeLagVel += acc * dt;
        x += m_ManeLagVel * dt;
        x = Vector2.ClampMagnitude(x, 0.35f);
        m_ManeLag = new Vector4(x.x, x.y, 0f, 0f);
    }
    float m_SpineStep = 0.4f;
    List<Renderer> m_SpineRenderers;

    void ResetPath()
    {
        m_Path.Clear();
        if (m_Segments == null && !spine)
            return;
        // At first the body trails up into the chandelier, coiled out of sight; a purified one is born out of a fire:
        // its body still down in the flame, coiling below the bowl.
        float length = spine ? spineLength * scale * Mathf.Max(1f, m_TameScale / scale) + 1f : (m_Parts.segments + 2) * m_Parts.segmentGap * scale;
        bool tame = m_Mode == Mode.Tame;
        for (float d = 0f; d <= length + 0.5f; d += 0.1f)
            m_Path.Add(tame ? m_Birth + Vector3.down * d * 0.05f // hidden, folded up inside the flame
                : m_Birth + Vector3.up * d * 0.5f + new Vector3(Mathf.Sin(d * 2.2f), 0f, Mathf.Cos(d * 2.2f)) * 0.35f * Mathf.Min(1f, d));
    }

    void FollowPath(float speed)
    {
        // The head's path, newest first; a sideways wave runs down the body while it flies.
        var neck = transform.TransformPoint(new Vector3(0f, 0f, -0.3f));
        if (m_Path.Count == 0 || (m_Path[0] - neck).sqrMagnitude > 0.01f)
            m_Path.Insert(0, neck);
        float gap = m_Parts.segmentGap * scale;
        float need = (m_Segments.Length + 1) * gap + 0.5f;
        float walked = 0f;
        int cut = m_Path.Count;
        for (int i = 1; i < m_Path.Count; i++)
        {
            walked += (m_Path[i] - m_Path[i - 1]).magnitude;
            if (walked > need)
            {
                cut = i + 1;
                break;
            }
        }
        if (cut < m_Path.Count)
            m_Path.RemoveRange(cut, m_Path.Count - cut);

        var prev = neck;
        for (int s = 0; s < m_Segments.Length; s++)
        {
            var at = PathPoint((s + 1) * gap);
            var side = Vector3.Cross(Vector3.up, (prev - at).sqrMagnitude > 1e-6f ? (prev - at).normalized : transform.forward);
            at += side * (Mathf.Sin(Time.time * 4f - s * 0.7f) * 0.12f * scale * Mathf.Clamp01(s / 3f));
            var fwd = prev - at;
            m_Segments[s].SetPositionAndRotation(at, Quaternion.LookRotation(fwd.sqrMagnitude > 1e-6f ? fwd : transform.forward, Vector3.up));
            prev = at;
        }
    }

    Vector3 PathPoint(float distance)
    {
        float walked = 0f;
        for (int i = 1; i < m_Path.Count; i++)
        {
            float step = (m_Path[i] - m_Path[i - 1]).magnitude;
            if (walked + step >= distance)
                return Vector3.Lerp(m_Path[i - 1], m_Path[i], (distance - walked) / Mathf.Max(step, 1e-5f));
            walked += step;
        }
        return m_Path.Count > 0 ? m_Path[m_Path.Count - 1] : transform.position;
    }

    Room3LocalLight m_Lantern;

    void Apply()
    {
        if (m_Lantern != null)
        {
            // Lit while the dark spirit is there (it gathers and burns away with its body); out once purified.
            m_Lantern.transform.position = Center;
            m_Lantern.Target = m_Mode == Mode.Tame || m_Mode == Mode.Dead ? 0f : m_Form * (1f - m_Burn);
        }
        if (m_Body != null)
        {
            m_Body.SetFloat(s_Form, m_Form);
            m_Body.SetFloat(s_Burn, m_Burn);
            m_Body.SetFloat(s_Fear, m_Fear);
        }
        if (m_Eye != null)
        {
            float flare = (IsAttacking && m_Mode != Mode.Retreat ? 1.6f : 1f) * (1f - 0.5f * m_Fear);
            if (m_Shaped)
            {
                // The eyeball in its socket: it fades in with the body, blazes when it strikes, and blinks (the ball
                // squeezes shut top to bottom, as a lid would).
                // A dark spirit's eyes are the same shapes, filled with one solid glow of its rim colour; purified,
                // they open into the painted eye.
                bool dark = m_Mode != Mode.Tame;
                Color c;
                if (dark)
                {
                    var rim = m_Body != null && m_Body.HasProperty(s_Rim) ? m_Body.GetColor(s_Rim) : eyeColor;
                    float peak = Mathf.Max(rim.r, Mathf.Max(rim.g, rim.b), 0.01f);
                    c = rim / peak * Mathf.Min(1.3f, flare); // the brightest channel at 1: brighter would clip the hue (violet to pink)
                }
                else
                    c = Color.white * Mathf.Min(1.6f, 1.15f * flare);
                c.a = Mathf.Clamp01(m_EyeLevel);
                m_Eye.SetColor(s_Color, c);
                m_Eye.SetFloat(s_Solid, dark ? 1f : 0f);
                float open = Mathf.Max(0.08f, Blink());
                m_EyeL.localScale = m_EyeR.localScale = new Vector3(1f, open, 1f);
                EyeSway(m_EyeL, m_Parts.eyeL, -1f, open);
                EyeSway(m_EyeR, m_Parts.eyeR, 1f, open);
            }
            else if (eyeTexture != null)
            {
                // The painted eye has its own colours: only its brightness changes (it blazes when it strikes).
                m_Eye.SetColor(s_Color, Color.white * (m_EyeLevel * 1.25f * flare));
                float size = m_Parts.eyeSize * (IsAttacking && m_Mode != Mode.Retreat ? 1.15f : 1f);
                float open = Blink();
                m_EyeL.localScale = new Vector3(-size * 1.25f, size * 0.62f * open, size);
                m_EyeR.localScale = new Vector3(size * 1.25f, size * 0.62f * open, size);
            }
            else
            {
                m_Eye.SetColor(s_Color, eyeColor * (m_EyeLevel * 2.2f * flare));
                float size = m_Parts.eyeSize * (IsAttacking && m_Mode != Mode.Retreat ? 1.5f : 1f);
                m_EyeL.localScale = m_EyeR.localScale = Vector3.one * size;
            }
        }
    }

    /// <summary>The dark form's outline colour: its own hue (or the material's), brought up to rimBrightness.</summary>
    Color DarkRim()
    {
        var c = rimColor.a > 0f ? rimColor : bodyMaterial != null ? bodyMaterial.GetColor("_Rim") : eyeColor;
        float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b), 0.01f);
        var o = c * (Mathf.Max(peak, rimBrightness) / peak);
        o.a = 1f;
        return o;
    }

    static readonly int s_EyeCenter = Shader.PropertyToID("_EyeCenter"), s_EyeOut = Shader.PropertyToID("_EyeOut"),
        s_Rim = Shader.PropertyToID("_Rim"), s_Solid = Shader.PropertyToID("_Solid"),
        s_Wisp = Shader.PropertyToID("_Wisp"), s_Wobble = Shader.PropertyToID("_Wobble"), s_Open = Shader.PropertyToID("_Open");
    MaterialPropertyBlock m_EyeBlock;

    /// <summary>The shaped eye sways exactly as the body's shader moves the head at its socket.</summary>
    void EyeSway(Transform eye, Vector3 socket, float side, float open)
    {
        if (m_EyeBlock == null)
            m_EyeBlock = new MaterialPropertyBlock();
        var r = eye.GetComponent<Renderer>();
        r.GetPropertyBlock(m_EyeBlock);
        m_EyeBlock.SetVector(s_EyeCenter, socket);
        m_EyeBlock.SetVector(s_EyeOut, Quaternion.Euler(0f, side * eyeYaw, 0f) * Vector3.forward);
        m_EyeBlock.SetFloat(s_Wisp, eyeWisp);
        m_EyeBlock.SetFloat(s_Wobble, m_Body != null && m_Body.HasProperty(s_Wobble) ? m_Body.GetFloat(s_Wobble) : 0f);
        m_EyeBlock.SetFloat(s_Open, open);
        // A long body is bent along its spine: the eye goes through the same bend (else it sits askew of its socket).
        bool bent = spine && m_SpineBlock != null;
        m_EyeBlock.SetFloat(s_SpineOn, bent ? 1f : 0f);
        if (bent)
        {
            m_EyeBlock.SetFloat(s_SpineStep, m_SpineStep);
            m_EyeBlock.SetFloat(s_SpineScale, transform.localScale.x);
            m_EyeBlock.SetFloat(s_HeadBow, headPitch + m_HeadDrop);
            m_EyeBlock.SetVectorArray(s_SpinePos, m_SpinePos);
            m_EyeBlock.SetVectorArray(s_SpineFwd, m_SpineFwd);
            m_EyeBlock.SetVectorArray(s_SpineUp, m_SpineUp);
        }
        r.SetPropertyBlock(m_EyeBlock);
    }

    float m_NextBlink, m_BlinkTime = -1f;

    /// <summary>How open the eyes are: now and then they shut for a moment (both at once).</summary>
    float Blink()
    {
        if (m_BlinkTime < 0f && Time.time >= m_NextBlink && !IsAttacking)
            m_BlinkTime = 0f;
        if (m_BlinkTime < 0f)
            return 1f;
        m_BlinkTime += Time.deltaTime;
        const float length = 0.16f;
        if (m_BlinkTime >= length)
        {
            m_BlinkTime = -1f;
            m_NextBlink = Time.time + Random.Range(2.5f, 6f);
            return 1f;
        }
        return Mathf.Lerp(1f, 0.06f, Mathf.Sin(m_BlinkTime / length * Mathf.PI));
    }

    void LateUpdate()
    {
        if (m_EyeL == null || !m_EyeL.gameObject.activeInHierarchy || m_Mode == Mode.Dormant)
            return;
        if (m_Shaped)
        {
            m_EyeL.localPosition = m_Parts.eyeL;
            m_EyeR.localPosition = m_Parts.eyeR;
            m_EyeL.localRotation = m_EyeR.localRotation = Quaternion.identity;
            return;
        }
        if (eyeTexture != null)
        {
            // Set into the head, looking out to each side and a little forward, a touch above the surface.
            m_EyeL.localRotation = Quaternion.Euler(0f, -eyeYaw, 0f);
            m_EyeR.localRotation = Quaternion.Euler(0f, eyeYaw, 0f);
            float lift = m_Parts.eyeSize * 0.18f;
            m_EyeL.localPosition = m_Parts.eyeL + m_EyeL.localRotation * Vector3.forward * lift;
            m_EyeR.localPosition = m_Parts.eyeR + m_EyeR.localRotation * Vector3.forward * lift;
            return;
        }
        var cam = Camera.main;
        if (cam == null)
            return;
        var rot = cam.transform.rotation;
        m_EyeL.rotation = rot;
        m_EyeR.rotation = rot;
    }
}
