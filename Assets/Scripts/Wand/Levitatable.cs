using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An object that Wingardium Leviosa can lift. Needs a collider and (added automatically) a Rigidbody.
/// Any object becomes liftable by adding this component. If it falls out of the level it returns to its place.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Levitatable : MonoBehaviour
{
    [Tooltip("0 = a feather, follows the wand at once; 1 = a heavy slab, lags behind.")]
    [Range(0f, 1f)]
    [SerializeField] private float heaviness = 0.4f;
    [Tooltip("While carried it turns level, so blocks are easy to place.")]
    [SerializeField] private bool keepLevel = true;
    [Tooltip("A slab: it turns onto its broad side (local y up or down) when lifted, even if it stood on its edge.")]
    [SerializeField] private bool flat;
    [Tooltip("Wood sounds hollow, stone dull.")]
    [SerializeField] private bool wooden;
    [Tooltip("Rubble: once it has fallen into the depths it is gone, instead of returning to its place.")]
    [SerializeField] private bool goneWhenFallen;

    static readonly List<Levitatable> s_All = new List<Levitatable>();
    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");
    static AudioClip s_WoodThud, s_StoneThud;

    Rigidbody m_Body;
    Collider[] m_Colliders;
    Renderer[] m_Renderers;
    Color[] m_BaseGlow;
    MaterialPropertyBlock m_Block;
    AudioSource m_Audio;
    Vector3 m_HomePosition;
    Quaternion m_HomeRotation;
    Collider m_Player;
    bool m_PlayerIgnored;
    float m_Glow, m_LastThud;
    Color m_GlowColor;

    public static IReadOnlyList<Levitatable> All => s_All;
    public Rigidbody Body => m_Body;
    public float Heaviness => heaviness;
    public bool KeepLevel => keepLevel;
    public bool Flat => flat;
    public bool IsCarried { get; private set; }
    /// <summary>When it was last thrown (Leviosa's throw: grip held + the trigger twice).</summary>
    public float ThrownAt { get; private set; } = -10f;
    /// <summary>Still in flight from a throw (or just landed).</summary>
    public bool Thrown => Time.time - ThrownAt < 2f;
    /// <summary>Puzzles can switch this off, e.g. once a block lies where it belongs.</summary>
    public bool CanLift { get; set; } = true;
    /// <summary>Wanted glow, set by the spell: 0 none, ~0.4 aimed at, 1 carried.</summary>
    public float Highlight { get; set; }

    public event System.Action<Levitatable> Lifted, Released;

    public Bounds Bounds
    {
        get
        {
            var b = m_Colliders[0].bounds;
            for (int i = 1; i < m_Colliders.Length; i++)
                b.Encapsulate(m_Colliders[i].bounds);
            return b;
        }
    }

    void Awake()
    {
        m_Body = GetComponent<Rigidbody>();
        m_Body.interpolation = RigidbodyInterpolation.Interpolate;
        m_Colliders = GetComponentsInChildren<Collider>();
        // Only what can glow: a rune on the stone has a glow of its own.
        m_Renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(),
            r => r.sharedMaterial != null && r.sharedMaterial.HasProperty(s_SelfLight));
        m_BaseGlow = new Color[m_Renderers.Length];
        for (int i = 0; i < m_Renderers.Length; i++)
        {
            m_BaseGlow[i] = m_Renderers[i].sharedMaterial.GetColor(s_SelfLight);
        }
        m_Block = new MaterialPropertyBlock();
        m_HomePosition = transform.localPosition;
        m_HomeRotation = transform.localRotation;

        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 0.8f;
        m_Audio.maxDistance = 14f;
        if (s_WoodThud == null)
            s_WoodThud = DungeonSounds.Thud(true, 3);
        if (s_StoneThud == null)
            s_StoneThud = DungeonSounds.Thud(false, 4);
    }

    void OnEnable() => s_All.Add(this);

    void OnDisable()
    {
        s_All.Remove(this);
        if (IsCarried)
            SetCarried(false, null);
    }

    internal void SetCarried(bool carried, Collider player)
    {
        if (carried == IsCarried)
            return;
        IsCarried = carried;
        m_Body.useGravity = !carried;
        m_Body.constraints = RigidbodyConstraints.None;
        m_Body.collisionDetectionMode = carried ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
        m_Body.WakeUp();
        if (carried)
        {
            // The player can neither be pushed by it nor ride on it.
            m_Player = player;
            IgnorePlayer(true);
            Lifted?.Invoke(this);
        }
        else
        {
            m_Body.linearVelocity = Vector3.ClampMagnitude(m_Body.linearVelocity, 2.5f);
            Released?.Invoke(this);
        }
    }

    void IgnorePlayer(bool ignore)
    {
        m_PlayerIgnored = ignore;
        if (m_Player == null)
            return;
        foreach (var c in m_Colliders)
            Physics.IgnoreCollision(c, m_Player, ignore);
    }

    void FixedUpdate()
    {
        if (!IsCarried && m_PlayerIgnored && (m_Player == null || !m_Player.bounds.Intersects(Bounds)))
            IgnorePlayer(false);
        // Fallen through the floor: back home (or gone). Never while it is carried (Leviosa may take it far below where
        // it stood: an orb from a high shelf, carried down on a spirit's back), nor while a script holds it frozen in
        // place (that orb set into a holder on a pillar): neither is falling.
        bool held = Body != null && Body.constraints == RigidbodyConstraints.FreezeAll && !Body.useGravity;
        if (!IsCarried && !held && transform.localPosition.y < m_HomePosition.y - (goneWhenFallen ? 6.5f : 4f))
        {
            if (goneWhenFallen)
                gameObject.SetActive(false);
            else
                ReturnHome();
        }
    }

    /// <summary>Let go with a speed of its own: a throw.</summary>
    internal void Throw(Vector3 velocity)
    {
        if (IsCarried)
            SetCarried(false, null);
        m_Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        m_Body.linearVelocity = velocity;
        m_Body.angularVelocity = Random.insideUnitSphere * 6f;
        ThrownAt = Time.time;
    }

    /// <summary>Where it is now becomes its home (it came down from somewhere: a rock fallen from the ceiling).</summary>
    public void SetHome()
    {
        m_HomePosition = transform.localPosition;
        m_HomeRotation = transform.localRotation;
    }

    /// <summary>Back to where it stood at the start.</summary>
    public void ReturnHome()
    {
        transform.localPosition = m_HomePosition;
        transform.localRotation = m_HomeRotation;
        m_Body.position = transform.position;
        m_Body.rotation = transform.rotation;
        m_Body.linearVelocity = Vector3.zero;
        m_Body.angularVelocity = Vector3.zero;
    }

    internal void SetGlowColor(Color color) => m_GlowColor = color;

    void LateUpdate()
    {
        if (Mathf.Approximately(m_Glow, Highlight) && m_Glow <= 0f)
            return;
        m_Glow = Mathf.MoveTowards(m_Glow, Highlight, Time.deltaTime * 4f);
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 3f);
        for (int i = 0; i < m_Renderers.Length; i++)
        {
            if (m_Glow <= 0f)
            {
                m_Renderers[i].SetPropertyBlock(null);
                continue;
            }
            m_Block.SetColor(s_SelfLight, m_BaseGlow[i] + m_GlowColor * (m_Glow * pulse));
            m_Renderers[i].SetPropertyBlock(m_Block);
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        float speed = collision.relativeVelocity.magnitude;
        // Not while the level is still settling after loading.
        if (speed < 0.7f || Time.timeSinceLevelLoad < 2f || Time.time - m_LastThud < 0.15f)
            return;
        m_LastThud = Time.time;
        m_Audio.pitch = Random.Range(0.92f, 1.08f);
        m_Audio.PlayOneShot(wooden ? s_WoodThud : s_StoneThud, Mathf.Clamp01(speed / 4f));
    }
}
