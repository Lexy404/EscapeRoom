using UnityEngine;

/// <summary>
/// An iron brazier of room 3. Incendio lights it, Aguamenti puts it out. While it burns, the fire shines through a
/// prophecy orb sitting in one of its <see cref="OrbSocket"/>s and a beam goes on from the orb.
/// The fire is layered particles (flame core, flames, smoke, sparks), the coals' glow and a strong warm local light
/// (<see cref="Room3LocalLight"/>: a shader light that shows on Quest, plus a Unity Point Light) that fades in and out.
/// </summary>
public class Brazier : MonoBehaviour, IIncendioTarget, IAguamentiTarget
{
    [SerializeField] private Transform firePoint;
    [SerializeField] private ParticleSystem[] fireFx;
    [SerializeField] private OrbSocket[] sockets;
    [SerializeField] private AudioSource fireLoop;
    [Tooltip("Optional: a recorded fire loop; empty = generated.")]
    [SerializeField] private AudioClip fireSound;
    [Tooltip("The bowl glows while it burns (EscapeRoom/DungeonStone _SelfLight).")]
    [SerializeField] private Renderer bowl;
    [SerializeField] private Color bowlGlow = new Color(0.55f, 0.18f, 0.03f);
    [SerializeField] private bool startLit;
    [Tooltip("The fire's warm light on the room around it (fades in when lit, out when put out).")]
    [SerializeField] private Room3LocalLight fireLight;

    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");

    Material m_BowlMaterial;
    Color m_BowlBase;

    public bool IsLit { get; private set; }
    public Vector3 FirePosition => firePoint != null ? firePoint.position : transform.position + Vector3.up * 1.1f;
    public OrbSocket[] Sockets => sockets;
    public event System.Action<Brazier> LitChanged;

    void Awake()
    {
        if (bowl != null)
        {
            m_BowlMaterial = bowl.material;
            m_BowlBase = m_BowlMaterial.HasProperty(s_SelfLight) ? m_BowlMaterial.GetColor(s_SelfLight) : Color.black;
        }
        if (fireLoop != null)
        {
            fireLoop.playOnAwake = false;
            fireLoop.loop = true;
            fireLoop.spatialBlend = 1f;
            fireLoop.rolloffMode = AudioRolloffMode.Linear;
            fireLoop.minDistance = 0.6f;
            fireLoop.maxDistance = 9f;
            fireLoop.volume = 0.45f;
        }
        Apply(false);
    }

    void Start()
    {
        if (startLit)
            SetLit(true);
    }

    void OnDestroy()
    {
        if (m_BowlMaterial != null)
            Destroy(m_BowlMaterial);
    }

    public void OnIncendio(Vector3 point, Vector3 direction) => SetLit(true);

    public void OnAguamenti(Vector3 point, Vector3 direction) => SetLit(false);

    public void SetLit(bool lit)
    {
        if (lit == IsLit)
            return;
        IsLit = lit;
        Apply(lit);
        if (sockets != null)
            foreach (var s in sockets)
                if (s != null)
                    s.Refresh();
        LitChanged?.Invoke(this);
    }

    void Apply(bool lit)
    {
        if (fireLight != null)
            fireLight.SetOn(lit);
        if (fireFx != null)
            foreach (var fx in fireFx)
            {
                if (fx == null)
                    continue;
                if (lit)
                    fx.Play(true);
                else
                    fx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        if (fireLoop != null)
        {
            if (lit)
            {
                if (fireLoop.clip == null)
                    fireLoop.clip = fireSound != null ? fireSound : ProphecySounds.FireLoop();
                fireLoop.time = Random.Range(0f, Mathf.Max(0f, fireLoop.clip.length - 0.1f));
                fireLoop.Play();
            }
            else
                fireLoop.Stop();
        }
    }

    void Update()
    {
        if (m_BowlMaterial == null)
            return;
        float flicker = IsLit ? 0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 6f, transform.position.x) : 0f;
        m_BowlMaterial.SetColor(s_SelfLight, m_BowlBase + bowlGlow * flicker);
    }
}
