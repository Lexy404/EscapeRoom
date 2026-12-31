using UnityEngine;

/// <summary>
/// One spider of the tunnel (SpiderSwarm makes it when an egg hatches). It runs over the rock (follows the floor and
/// tilts with it, slides along walls), circles the player at a distance and spits web at them (SpiderSpit), bites when
/// close. While the player is frozen (PlayerWebbed) it runs at them with the others. One Incendio kills it: it burns,
/// curls up and stays where it fell. After the player faints SpiderSwarm sends it home, where it waits.
/// </summary>
public class Spider : MonoBehaviour, IIncendioTarget, IIncendioHoming
{
    public enum State { Hatching, Hunting, Spitting, Biting, Swarming, Returning, Waiting, Dying, Dead }

    [SerializeField] private Animator animator;
    [SerializeField] private Renderer body;
    [Tooltip("Leg span (m): everything else (speeds, reach, the bite) scales with it.")]
    [SerializeField] private float size = 1f;
    [SerializeField] private float walkSpeed = 1.1f;
    [SerializeField] private float runSpeed = 3.0f;
    [SerializeField] private Vector2 keepDistance = new Vector2(3.5f, 5.5f);
    [SerializeField] private Vector2 spitRange = new Vector2(2.2f, 9f);
    [SerializeField] private Vector2 spitPause = new Vector2(3.5f, 6.5f);
    [SerializeField] private float turnSpeed = 300f;
    [Tooltip("Incendio hits it takes to die (the nest's spiders 2, the loop's spiderlings 1).")]
    [SerializeField] private int maxHealth = 1;
    [Tooltip("Its health bar (EscapeRoom/WorldBar quad), kept over it and turned to the player; none = no bar.")]
    [SerializeField] private Renderer healthBar;
    [SerializeField] private float barHeight = 0.75f;

    static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int s_Glow = Shader.PropertyToID("_Glow");
    static readonly int s_Fill = Shader.PropertyToID("_Fill");
    static readonly int s_Flash = Shader.PropertyToID("_Flash");
    static readonly RaycastHit[] s_Hits = new RaycastHit[12];

    SpiderSwarm m_Swarm;
    State m_State = State.Hatching;
    Vector3 m_Home, m_Velocity, m_Up = Vector3.up;
    float m_StateTime, m_NextSpit, m_NextBite, m_NextTurn, m_Keep, m_Burn;
    float m_Side = 1f;
    bool m_Acted, m_InNest;
    string m_Anim;
    Collider m_Collider;
    MaterialPropertyBlock m_Block;
    AudioSource m_Audio;
    AudioSource m_Steps;
    int m_Health;
    float m_BarFill = 1f, m_BarFlash, m_StaggerUntil;
    MaterialPropertyBlock m_BarBlock;

    public State Current => m_State;
    public bool Alive => m_State != State.Dying && m_State != State.Dead;
    public bool InNest => m_InNest;
    public float Size => size;

    public Vector3 HomingPoint => transform.position + m_Up * (size * 0.18f);
    public float HomingRadius => size * 0.4f;
    public bool Homeable => Alive && m_State != State.Hatching && isActiveAndEnabled;

    void OnEnable() => IncendioHoming.All.Add(this);
    void OnDisable() => IncendioHoming.All.Remove(this);

    /// <summary>Called right after it is made at an egg: home is where it waits after the player faints.</summary>
    public void Init(SpiderSwarm swarm, bool inNest, Vector3 home, Vector3 awayFrom)
    {
        m_Swarm = swarm;
        m_InNest = inNest;
        m_Home = home;
        m_Collider = GetComponentInChildren<Collider>();
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 1f;
        m_Audio.maxDistance = 18f;
        m_Audio.playOnAwake = false;
        // small legs: the recorded steps pitched up, quieter and heard less far
        m_Steps = swarm.MakeSteps(gameObject, Random.Range(1.3f, 1.6f) / Mathf.Sqrt(Mathf.Max(0.3f, size)), 11f);
        m_Health = Mathf.Max(1, maxHealth);
        m_BarFill = 1f;
        if (healthBar != null)
            healthBar.gameObject.SetActive(true);
        m_Keep = Random.Range(keepDistance.x, keepDistance.y);
        m_Side = Random.value < 0.5f ? -1f : 1f;
        m_NextSpit = Time.time + Random.Range(1.8f, 3.8f);
        var flat = Vector3.ProjectOnPlane(transform.position - awayFrom, Vector3.up);
        if (flat.sqrMagnitude < 0.01f)
            flat = Random.insideUnitSphere;
        flat.y = 0f;
        transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        transform.localScale = Vector3.one * 0.2f;
        Play("run", 0f);
        m_Swarm.Sound(m_Audio, m_Swarm.Attack, 0.4f, 1.6f);
        Enter(State.Hatching);
    }

    void Enter(State state)
    {
        m_State = state;
        m_StateTime = 0f;
        m_Acted = false;
    }

    void Update()
    {
        if (m_Swarm == null || m_State == State.Dead)
            return;
        float dt = Time.deltaTime;
        m_StateTime += dt;
        var head = m_Swarm.Head;
        var feet = new Vector3(head.x, transform.position.y, head.z);
        var to = feet - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        var want = Vector3.zero; // where to go (flat), length = speed
        var face = dist > 0.01f ? to / dist : transform.forward;

        switch (m_State)
        {
            case State.Hatching:
                transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, m_StateTime / 0.45f));
                want = transform.forward * runSpeed * 0.6f;
                face = transform.forward;
                if (m_StateTime > 0.7f)
                {
                    transform.localScale = Vector3.one;
                    Enter(m_Swarm.PlayerFrozen ? State.Swarming : State.Hunting);
                }
                break;

            case State.Hunting:
                if (m_Swarm.PlayerFrozen)
                {
                    Enter(State.Swarming);
                    break;
                }
                want = Hunt(to, dist, head);
                break;

            case State.Spitting:
                want = Vector3.zero;
                if (!m_Acted && m_StateTime > 0.42f)
                {
                    m_Acted = true;
                    m_Swarm.Spit(Mouth, head + Vector3.down * 0.45f, size);
                    m_Swarm.Sound(m_Audio, m_Swarm.Attack, 0.5f, 1.5f / Mathf.Sqrt(Mathf.Max(0.3f, size)));
                }
                if (m_StateTime > 0.95f)
                    Enter(State.Hunting);
                break;

            case State.Biting:
                want = dist > Reach * 0.8f ? face * walkSpeed : Vector3.zero;
                if (!m_Acted && m_StateTime > 0.5f)
                {
                    m_Acted = true;
                    if (dist < Reach + 0.35f)
                        m_Swarm.Bitten(transform.position);
                }
                if (m_StateTime > 1.1f)
                    Enter(m_Swarm.PlayerFrozen ? State.Swarming : State.Hunting);
                break;

            case State.Swarming:
                if (!m_Swarm.PlayerFrozen)
                {
                    Enter(State.Hunting);
                    break;
                }
                var slot = m_Swarm.SlotFor(this, feet);
                var toSlot = slot - transform.position;
                toSlot.y = 0f;
                if (toSlot.magnitude > 0.15f)
                    want = toSlot.normalized * Mathf.Min(runSpeed * 1.3f, toSlot.magnitude * 4f);
                break;

            case State.Returning:
                var toHome = m_Home - transform.position;
                toHome.y = 0f;
                if (toHome.magnitude < 0.4f)
                {
                    Enter(State.Waiting);
                    break;
                }
                want = toHome.normalized * walkSpeed;
                face = toHome.normalized;
                break;

            case State.Waiting:
                face = transform.forward;
                break;

            case State.Dying:
                // the acid rim and the eyes go out; its colours stay (a scorch from a hit heals back)
                m_Burn = Mathf.Min(1f, m_Burn + dt / 1.4f);
                Tint(new Color(1.15f, 1.1f, 1.05f), 1f - m_Burn);
                if (m_StateTime > 1.4f)
                {
                    animator.enabled = false; // curled up, it stays like that
                    m_State = State.Dead;
                }
                return;
        }

        if (m_State == State.Spitting || m_State == State.Biting || m_State == State.Swarming)
        {
            if (m_State != State.Swarming || want.sqrMagnitude < 0.01f)
                face = dist > 0.01f ? to / dist : transform.forward;
        }
        bool staggered = Time.time < m_StaggerUntil;
        if (staggered)
            want = Vector3.zero; // reeling from the fire
        Move(want, face, dt);
        if (!staggered)
            Animate(want.magnitude, dist);
        SpiderSwarm.Steps(m_Steps, Alive && !staggered ? m_Velocity.magnitude / runSpeed * 0.32f : 0f, dt);
    }

    float Reach => size * 0.55f + 0.45f;

    Vector3 Mouth => transform.position + m_Up * (size * 0.2f) + transform.forward * (size * 0.5f);

    /// <summary>Circling at a distance, spitting now and then, biting when the player comes close.</summary>
    Vector3 Hunt(Vector3 to, float dist, Vector3 head)
    {
        if (Time.time > m_NextTurn)
        {
            m_NextTurn = Time.time + Random.Range(2f, 5f);
            if (Random.value < 0.45f)
                m_Side = -m_Side;
            m_Keep = Random.Range(keepDistance.x, keepDistance.y);
        }
        if (dist < Reach && Time.time > m_NextBite)
        {
            m_NextBite = Time.time + Random.Range(2f, 3f);
            Play("attack2", 0.08f);
            Enter(State.Biting);
            m_Swarm.Sound(m_Audio, m_Swarm.Attack, 0.55f, 1.45f / Mathf.Sqrt(Mathf.Max(0.3f, size)));
            return Vector3.zero;
        }
        if (dist > spitRange.x && dist < spitRange.y && Time.time > m_NextSpit && m_Swarm.MaySpit(Mouth, head))
        {
            m_NextSpit = Time.time + Random.Range(spitPause.x, spitPause.y);
            Play("attack1", 0.08f);
            Enter(State.Spitting);
            return Vector3.zero;
        }
        var radial = dist > 0.01f ? to / dist : transform.forward;
        var tangent = Vector3.Cross(Vector3.up, radial) * m_Side;
        float err = dist - m_Keep;
        var dir = radial * Mathf.Clamp(err * 0.6f, -1f, 1f) + tangent * 0.8f;
        float speed = Mathf.Abs(err) > 1.8f ? runSpeed : walkSpeed;
        // they come in for a bite now and then
        if (Time.time > m_NextBite && dist < m_Keep + 0.5f && Random.value < Time.deltaTime * 0.15f)
            m_Keep = Reach * 0.7f;
        return dir.normalized * speed;
    }

    void Move(Vector3 want, Vector3 face, float dt)
    {
        var pos = transform.position;
        if (want.sqrMagnitude > 1e-4f)
        {
            want = m_Swarm.Steer(this, pos, want);
            want = AvoidWalls(pos, want, dt);
        }
        m_Velocity = Vector3.MoveTowards(m_Velocity, want, runSpeed * 6f * dt);
        var next = pos + m_Velocity * dt;
        if (!m_Swarm.MayStep(this, pos, next, m_Home))
        {
            next = pos;
            m_Velocity = Vector3.zero;
        }
        if (float.IsNaN(next.x) || float.IsNaN(next.y) || float.IsNaN(next.z))
        {
            next = pos;
            m_Velocity = Vector3.zero;
        }
        pos = next;
        // the floor under it
        if (Floor(pos, out var ground, out var normal))
        {
            pos.y = ground.y;
            m_Up = Vector3.Slerp(m_Up, normal, 8f * dt).normalized;
        }
        transform.position = pos;
        if (face.sqrMagnitude > 1e-4f)
        {
            var look = Vector3.ProjectOnPlane(face, m_Up);
            if (look.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look, m_Up), turnSpeed * dt);
        }
    }

    Vector3 AvoidWalls(Vector3 pos, Vector3 want, float dt)
    {
        float speed = want.magnitude;
        if (speed < 1e-3f)
            return Vector3.zero;
        var dir = want / speed;
        float look = size * 0.6f + speed * 0.25f;
        var from = pos + Vector3.up * (size * 0.3f);
        for (int k = 0; k < 7; k++)
        {
            float angle = k == 0 ? 0f : ((k + 1) / 2) * 35f * ((k & 1) == 1 ? m_Side : -m_Side);
            var d = Quaternion.AngleAxis(angle, Vector3.up) * dir;
            if (!Blocked(from, d, look))
                return d * speed * (k == 0 ? 1f : 0.85f);
        }
        return Vector3.zero;
    }

    bool Blocked(Vector3 from, Vector3 dir, float distance)
    {
        int n = Physics.SphereCastNonAlloc(from, size * 0.18f, dir, s_Hits, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = s_Hits[i];
            if (h.distance <= 0f || h.normal.y > 0.65f || h.collider.GetComponentInParent<Spider>() != null || m_Swarm.IsPlayer(h.collider))
                continue;
            return true;
        }
        return false;
    }

    bool Floor(Vector3 pos, out Vector3 point, out Vector3 normal)
    {
        point = pos;
        normal = Vector3.up;
        int n = Physics.RaycastNonAlloc(pos + Vector3.up * 1.2f, Vector3.down, s_Hits, 3f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            var h = s_Hits[i];
            if (h.distance >= best || h.collider.GetComponentInParent<Spider>() != null || m_Swarm.IsPlayer(h.collider))
                continue;
            best = h.distance;
            point = h.point;
            normal = h.normal.y > 0.5f ? h.normal : Vector3.up;
            found = true;
        }
        return found;
    }

    void Animate(float speed, float dist)
    {
        if (m_State == State.Spitting || m_State == State.Biting)
        {
            animator.speed = 1f;
            return;
        }
        if (m_State == State.Swarming && speed < 0.2f)
        {
            if (m_Anim != "attack2" || m_StateTime % 1.3f < Time.deltaTime)
                Play("attack2", 0.1f);
            animator.speed = 1f;
            return;
        }
        // the clips' own stride (at size 1): walk ~0.9 m/s, run ~2.6 m/s
        if (speed < 0.12f)
        {
            Play("idle", 0.2f);
            animator.speed = 1f;
        }
        else if (speed < walkSpeed * 1.4f)
        {
            Play("walk", 0.15f);
            animator.speed = Mathf.Clamp(speed / (0.9f * size), 0.5f, 2.5f);
        }
        else
        {
            Play("run", 0.12f);
            animator.speed = Mathf.Clamp(speed / (2.6f * size), 0.6f, 2.2f);
        }
    }

    void Play(string state, float fade)
    {
        if (m_Anim == state && state != "attack1" && state != "attack2")
            return;
        m_Anim = state;
        if (fade <= 0f)
            animator.Play(state, 0, 0f);
        else
            animator.CrossFadeInFixedTime(state, fade, 0, 0f);
    }

    void Tint(Color c, float glow)
    {
        if (body == null)
            return;
        if (m_Block == null)
            m_Block = new MaterialPropertyBlock();
        body.GetPropertyBlock(m_Block);
        m_Block.SetColor(s_BaseColor, c);
        m_Block.SetFloat(s_Glow, glow); // the acid rim and the eyes go out as it burns
        body.SetPropertyBlock(m_Block);
    }

    // ---------------------------------------------------------------- from outside

    public void OnIncendio(Vector3 point, Vector3 direction)
    {
        if (!Alive)
            return;
        m_Health--;
        m_BarFlash = 1f;
        if (m_Health > 0)
        {
            Wounded();
            return;
        }
        if (healthBar != null)
            healthBar.gameObject.SetActive(false);
        Enter(State.Dying);
        SpiderSwarm.Steps(m_Steps, 0f, 1f);
        animator.speed = 1f;
        Play("die", 0.05f);
        if (m_Collider != null)
            m_Collider.enabled = false;
        IncendioHoming.All.Remove(this);
        m_Swarm.Sound(m_Audio, m_Swarm.Screech, 0.8f, 1.6f / Mathf.Sqrt(Mathf.Max(0.3f, size)));
        m_Swarm.Killed(this, point);
    }

    /// <summary>Burnt but alive: it reels back (whatever it was doing), singed for good, screeching.</summary>
    void Wounded()
    {
        if (m_State == State.Spitting || m_State == State.Biting || m_State == State.Hatching)
        {
            transform.localScale = Vector3.one;
            Enter(m_Swarm.PlayerFrozen ? State.Swarming : State.Hunting);
        }
        m_StaggerUntil = Time.time + 0.6f;
        m_Velocity = -transform.forward * runSpeed * 0.6f; // knocked back a step
        animator.speed = 1f;
        Play("hit", 0.05f);
        m_Anim = "hit";
        m_Burn = 0.35f;
        Tint(Color.Lerp(new Color(1.15f, 1.1f, 1.05f), new Color(0.13f, 0.09f, 0.07f), m_Burn), 1f);
        m_NextSpit = Mathf.Max(m_NextSpit, Time.time + 1.5f);
        m_Swarm.Sound(m_Audio, m_Swarm.AttackLoud, 0.5f, 1.5f / Mathf.Sqrt(Mathf.Max(0.3f, size)));
        m_Swarm.Scorched(this);
    }

    void LateUpdate()
    {
        if (healthBar == null || !healthBar.gameObject.activeSelf || m_Swarm == null)
            return;
        var t = healthBar.transform;
        t.position = transform.position + Vector3.up * barHeight;
        var to = t.position - m_Swarm.Head;
        if (to.sqrMagnitude > 1e-4f)
            t.rotation = Quaternion.LookRotation(to, Vector3.up);
        float want = (float)m_Health / Mathf.Max(1, maxHealth);
        m_BarFill = Mathf.MoveTowards(m_BarFill, want, Time.deltaTime * 1.5f);
        m_BarFlash = Mathf.Max(0f, m_BarFlash - Time.deltaTime * 3f);
        if (m_BarBlock == null)
            m_BarBlock = new MaterialPropertyBlock();
        m_BarBlock.SetFloat(s_Fill, m_BarFill);
        m_BarBlock.SetFloat(s_Flash, m_BarFlash);
        healthBar.SetPropertyBlock(m_BarBlock);
    }

    /// <summary>The player fainted: back to its home at once (in the dark) and wait there.</summary>
    public void SendHome()
    {
        if (!Alive)
            return;
        transform.position = m_Home;
        transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        m_Velocity = Vector3.zero;
        transform.localScale = Vector3.one;
        Play("idle", 0f);
        animator.speed = 1f;
        Enter(State.Waiting);
    }

    /// <summary>The player is back: hunt again.</summary>
    public void Wake()
    {
        if (m_State != State.Waiting && m_State != State.Returning)
            return;
        m_NextSpit = Time.time + Random.Range(1.5f, 4f);
        Enter(State.Hunting);
    }
}
