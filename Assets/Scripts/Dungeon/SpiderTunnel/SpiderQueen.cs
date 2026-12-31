using UnityEngine;

/// <summary>
/// The spider queen, the nest's boss. Once every nest spider is dead she comes down a thread out of the hollow in the
/// ceiling, the Aguamenti book tied to her back. She circles the player, spits big webs (PlayerWebbed, as the spiders),
/// strikes with her front legs up close (the health bar) and now and then charges at the player in a straight line;
/// dodged, she runs on into whatever rock is behind them, is stunned, and rocks come down from the ceiling there
/// (into the cracked wall, QueenWall, it cracks further). A web shield stops every Incendio, until she is stunned:
/// by such a ram, or by a rock thrown at her with Leviosa. While stunned two Incendio take a
/// third of her health; then she wakes in a rage and calls two spiderlings out of the hollow. Lumos up close drives
/// her back. Three such rounds and she dies; the book falls off her back (the real SpellBook appears there).
/// Positions in SpiderSwarm's space are given by it; this object starts inactive and is woken by the swarm.
/// </summary>
public class SpiderQueen : MonoBehaviour, IIncendioTarget, IIncendioHoming
{
    public enum State { Dormant, Descending, Returning, Stalking, Spitting, Striking, Winding, Charging, Ramming, Recoiling, Stunned, Waiting, Dying, Dead }

    [SerializeField] private Animator animator;
    [SerializeField] private Renderer body;
    [SerializeField] private Collider headCollider;
    [SerializeField] private Renderer healthBar;
    [SerializeField] private LineRenderer thread;
    [Tooltip("The book tied to her belly (only a picture of it): she rolls onto her back when she dies, and it stays on top.")]
    [SerializeField] private Transform bookOnBack;
    [Tooltip("The real Glacius book (SpellBook, inactive): takes the picture's place when the player reaches it.")]
    [SerializeField] private GameObject realBook;
    [Header("The strands round her chest and back that hold the book")]
    [Tooltip("Where the strands cross the book, along it (-1 its back end .. 1 its front end).")]
    [SerializeField] private float[] tieSlices = { -0.55f, -0.265f, 0.025f, 0.315f, 0.6f };
    [Tooltip("Off = pulled tight (straight over hollows); on = lying along her skin.")]
    [SerializeField] private bool tieHug;
    [Tooltip("How far off her skin a strand runs (less than 0: cut into her).")]
    [SerializeField] private float tieSkinGap = -0.005f;
    [Tooltip("Over her back (seen from above while she fights): far enough off her skin to stay in sight.")]
    [SerializeField] private float tieBackGap = 0.012f;
    [SerializeField] private float tieBookGap = 0.004f;
    [SerializeField] private float tieWidth = 0.012f;
    [Tooltip("How far in front of the player's eyes the opened book hovers.")]
    [SerializeField] private float bookReadDistance = 0.6f;
    [Tooltip("How far below the eyes it hovers (about the chest).")]
    [SerializeField] private float bookReadDrop = 0.3f;
    [SerializeField] private QueenWall wall;
    [Tooltip("The web disc she raises against Incendio (off until then).")]
    [SerializeField] private GameObject shieldDisc;
    [SerializeField] private float size = 3.5f;
    [SerializeField] private int health = 6;
    [SerializeField] private int hitsPerStun = 2;
    [SerializeField] private float stunSeconds = 5f;
    [SerializeField] private float walkSpeed = 1.6f;
    [SerializeField] private float runSpeed = 3.4f;
    [SerializeField] private float chargeSpeed = 9f;
    [SerializeField] private Vector2 keepDistance = new Vector2(5f, 7.5f);
    [SerializeField] private float strikeDamage = 20f;
    [SerializeField] private float chargeDamage = 30f;
    [SerializeField] private float lumosReach = 4.5f;
    [SerializeField] private float barHeight = 3.3f;

    [Header("Thoughts (Hebrew)")]
    [SerializeField] private string appearsText = "משהו ענק יורד מהתקרה... המלכה! ויש ספר קשור לבטן שלה!";
    [SerializeField] private string shieldText = "היא חוסמת את האש בקורים! צריך קודם להמם אותה.";
    [SerializeField] private string rockHintText = "האבנים הזוהרות! להרים אחת בלביוסה, להחזיק את ההדק שמתחת לאצבע האמצעית (השלט ירטוט), ואז ללחוץ על הדק הלחשים שמתחת לאצבע המורה - אבן שנזרקת בה תהמם אותה.";
    [SerializeField] private string stunnedText = "היא המומה! עכשיו אש!";
    [SerializeField] private string wallText = "היא התנגשה בקיר! הסדק גדל...";
    [SerializeField] private string chargeText = "היא מתכוננת להסתער! לקפוץ הצידה!";
    [SerializeField] private string wallHintText = "אם אעמוד מול הקיר הסדוק ואתחמק ברגע האחרון - היא תתנגש בו!";
    [SerializeField] private string rockSlamText = "היא נכנסה ישר בסלע! היא המומה - ואבנים נפלו מהתקרה.";
    [SerializeField] private string lumosText = "היא נרתעת מהאור!";
    [SerializeField] private string wallBrokeText = "הקיר נפרץ! יש שם מעבר.";
    [SerializeField] private string deadText = "המלכה מתה... הספר עדיין קשור לבטן שלה!";

    static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int s_Glow = Shader.PropertyToID("_Glow");
    static readonly int s_Fill = Shader.PropertyToID("_Fill");
    static readonly int s_Flash = Shader.PropertyToID("_Flash");
    static readonly RaycastHit[] s_Hits = new RaycastHit[16];

    SpiderSwarm m_Swarm;
    State m_State = State.Dormant;
    Vector3 m_Home, m_Velocity, m_Up = Vector3.up, m_ChargeDir, m_HollowTop;
    float m_StateTime, m_NextSpit, m_NextStrike, m_NextCharge, m_NextRecoil, m_NextTurn, m_Keep, m_Side = 1f;
    float m_Flown, m_BarFill = 1f, m_BarFlash, m_Shield, m_Burn;
    int m_Health, m_StunHits, m_Shields;
    float m_ChargeAim, m_ChargeY;
    int m_Rams;
    bool m_ToldCharge, m_ToldWallHint;
    bool m_Acted, m_HitPlayer, m_ToldShield, m_ToldRock, m_ToldStun, m_ToldWall, m_ToldLumos, m_Fighting;
    string m_Anim;
    MaterialPropertyBlock m_Block, m_BarBlock;
    Color m_Skin = Color.white;
    Quaternion m_ModelRot = Quaternion.identity;
    Vector3 m_ModelPos;
    AudioSource m_Audio, m_Steps;
    ParticleSystem m_Stars;
    LumosSpell m_Lumos;
    Collider[] m_Colliders;

    public State Current => m_State;
    public bool Alive => m_State != State.Dying && m_State != State.Dead;
    public bool Fighting => m_Fighting && Alive;

    public Vector3 HomingPoint => transform.position + m_Up * (size * 0.2f);
    public float HomingRadius => size * 0.3f;
    public bool Homeable => isActiveAndEnabled && (m_State == State.Stunned || m_Fighting) && Alive;

    void OnEnable() => IncendioHoming.All.Add(this);

    /// <summary>Called by the swarm when the last nest spider dies: she comes down out of the hollow above home.</summary>
    public void Wake(SpiderSwarm swarm, Vector3 home, Vector3 hollowTop)
    {
        if (m_State != State.Dormant)
            return;
        m_Swarm = swarm;
        m_Home = home;
        m_HollowTop = hollowTop;
        m_Health = health;
        m_Colliders = GetComponentsInChildren<Collider>(true);
        m_ModelRot = animator.transform.localRotation;
        m_ModelPos = animator.transform.localPosition;
        if (body != null && body.sharedMaterial != null && body.sharedMaterial.HasProperty(s_BaseColor))
            m_Skin = body.sharedMaterial.GetColor(s_BaseColor);
        gameObject.SetActive(true);
        m_Audio = gameObject.GetComponent<AudioSource>();
        if (m_Audio == null)
        {
            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.spatialBlend = 1f;
            m_Audio.rolloffMode = AudioRolloffMode.Linear;
            m_Audio.minDistance = 3f;
            m_Audio.maxDistance = 40f;
            m_Audio.playOnAwake = false;
        }
        if (m_Steps == null)
            m_Steps = swarm.MakeSteps(gameObject, 0.72f, 30f);
        transform.position = new Vector3(home.x, hollowTop.y - 1f, home.z);
        transform.rotation = Quaternion.LookRotation(Flat(m_Swarm.Head - home), Vector3.up);
        if (healthBar != null)
            healthBar.gameObject.SetActive(false);
        if (realBook != null)
            realBook.SetActive(false);
        Tint(1f);
        Play("idle", 0f);
        TieBook();
        Enter(State.Descending);
        Sound(m_Swarm.QueenAppear, 1f);
    }

    void Enter(State state)
    {
        m_State = state;
        m_StateTime = 0f;
        m_Acted = false;
        m_HitPlayer = false;
    }

    static Vector3 Flat3(Vector3 v) => new Vector3(v.x, 0f, v.z);

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
    }

    void Update()
    {
        if (m_Swarm == null || m_State == State.Dormant || m_State == State.Dead)
            return;
        float dt = Time.deltaTime;
        m_StateTime += dt;
        // still (coming down, waiting, stunned, dying): no steps
        if (m_State == State.Descending || m_State == State.Waiting || m_State == State.Stunned || m_State == State.Dying)
            SpiderSwarm.Steps(m_Steps, 0f, dt);
        var head = m_Swarm.Head;
        var to = head - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        var face = dist > 0.01f ? to / dist : transform.forward;
        var want = Vector3.zero;
        bool moveFree = false;

        switch (m_State)
        {
            case State.Descending:
            {
                float k = Mathf.SmoothStep(0f, 1f, m_StateTime / 3.5f);
                var top = new Vector3(m_Home.x, m_HollowTop.y - 1f, m_Home.z);
                transform.position = Vector3.Lerp(top, m_Home, k);
                if (thread != null)
                {
                    thread.enabled = true;
                    thread.SetPosition(0, m_HollowTop);
                    thread.SetPosition(1, transform.position + Vector3.up * size * 0.25f);
                }
                if (m_StateTime >= 3.5f)
                {
                    if (thread != null)
                        thread.enabled = false;
                    StartFight();
                }
                UpdateBar();
                return;
            }

            case State.Waiting:
                Play("idle", 0.2f);
                if (m_Swarm.InNest(head, 0.8f))
                    StartFight();
                UpdateBar();
                return;

            case State.Stalking:
                // out of the nest (into the passage): not just by its walls
                if (m_Swarm.NestK(head) > 1.06f)
                {
                    // the player ran out of the nest: she goes back under her hollow and waits there, hurt as she is
                    m_Fighting = false;
                    m_Swarm.BossFight = false;
                    if (healthBar != null)
                        healthBar.gameObject.SetActive(false);
                    Enter(State.Returning);
                    break;
                }
                want = Stalk(to, dist, head);
                break;

            case State.Returning:
            {
                var back = m_Home - transform.position;
                back.y = 0f;
                if (back.magnitude < 0.6f)
                {
                    m_Velocity = Vector3.zero;
                    Enter(State.Waiting);
                    break;
                }
                want = back.normalized * walkSpeed;
                face = back.normalized;
                break;
            }

            case State.Spitting:
                if (!m_Acted && m_StateTime > 0.45f)
                {
                    m_Acted = true;
                    m_Swarm.Spit(Mouth, head + Vector3.down * 0.45f, 2f);
                    Sound(m_Swarm.Attack, 0.7f, 0.75f);
                }
                if (m_StateTime > 1f)
                    Enter(State.Stalking);
                break;

            case State.Striking:
                want = dist > Reach * 0.8f ? face * walkSpeed : Vector3.zero;
                if (!m_Acted && m_StateTime > 0.55f)
                {
                    m_Acted = true;
                    if (dist < Reach + 0.5f)
                        HurtPlayer(strikeDamage);
                }
                if (m_StateTime > 1.3f)
                    Enter(State.Stalking);
                break;

            case State.Winding:
                // she crouches and trembles, scraping the ground: a second to get out of the way
                animator.speed = 2.5f;
                Play("idle", 0.1f);
                if (m_StateTime > 1.1f)
                {
                    m_ChargeDir = face;
                    m_ChargeAim = dist;
                    m_ChargeY = transform.position.y;
                    m_Flown = 0f;
                    Play("run", 0.05f);
                    animator.speed = 2.6f;
                    Enter(State.Charging);
                }
                break;

            case State.Charging:
            {
                face = m_ChargeDir;
                want = m_ChargeDir * chargeSpeed;
                moveFree = true;
                m_Flown += chargeSpeed * dt;
                // past the spot where the player stood: if the cracked wall is roughly ahead, she veers into it
                if (wall != null && !wall.Broken && m_Flown > m_ChargeAim - 1.5f)
                {
                    var toWall = wall.Center - transform.position;
                    toWall.y = 0f;
                    if (toWall.magnitude < 12f && Vector3.Angle(m_ChargeDir, toWall) < 25f)
                        m_ChargeDir = Vector3.RotateTowards(m_ChargeDir, toWall.normalized, 1.6f * dt, 0f);
                }
                var front = transform.position + m_ChargeDir * size * 0.7f; // her front legs
                if (!m_HitPlayer && m_Swarm.PlayerTouches(front + Vector3.up * 0.8f, size * 0.3f))
                {
                    m_HitPlayer = true;
                    HurtPlayer(chargeDamage);
                }
                if (wall != null && !wall.Broken && wall.Near(front, 0.4f))
                {
                    Rammed();
                    return;
                }
                bool blocked = Blocked(transform.position + Vector3.up * size * 0.35f, m_ChargeDir, size * 0.4f + chargeSpeed * dt);
                // the rock round the slab counts as the wall: she is that wide
                if (blocked && wall != null && !wall.Broken && wall.Around(s_LastPoint))
                {
                    Rammed();
                    return;
                }
                // past the player she runs on until the rock stops her: any wall or pillar (or the cave's wall
                // curving up under her feet) - she hits it head first and is stunned, rocks come down
                bool climbing = transform.position.y > m_ChargeY + 0.9f;
                if ((blocked || climbing) && m_Flown > 2.5f)
                {
                    RamRock(blocked ? s_LastPoint : front + Vector3.up * size * 0.3f);
                    return;
                }
                if (blocked || m_Flown > 20f)
                {
#if UNITY_EDITOR
                    Debug.Log("[Queen] charge stopped after " + m_Flown.ToString("F1") + " m by " + (s_LastBlock != null ? s_LastBlock.name : "distance"));
#endif
                    // into a pillar or the rock: she stops, shakes her head
                    m_Velocity = Vector3.zero;
                    animator.speed = 1f;
                    Play("hit", 0.05f);
                    m_NextCharge = Time.time + NextChargePause();
                    Enter(State.Stalking);
                    m_NextStrike = Time.time + 1.2f;
                    return;
                }
                break;
            }

            case State.Ramming:
            {
                // head first into the rock, thrown back, rearing up with her legs thrashing, then down
                float t = m_StateTime;
                float pitch, lift, back;
                if (t < 0.12f)
                {
                    float k = t / 0.12f;
                    pitch = 22f * k;          // head down into it
                    lift = 0f;
                    back = -2.5f * (1f - k);  // the last of her run
                }
                else
                {
                    if (m_Anim != "hit")
                    {
                        animator.speed = 0.8f;
                        Play("hit", 0.03f);
                    }
                    float k = (t - 0.12f) / 0.75f;
                    pitch = Mathf.Lerp(22f, -34f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2.2f)));
                    if (k > 0.45f)
                        pitch = Mathf.Lerp(-34f, -8f, Mathf.SmoothStep(0f, 1f, (k - 0.45f) / 0.55f));
                    lift = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * 0.45f;
                    back = Mathf.Lerp(5.5f, 0f, Mathf.Clamp01(k * 1.4f));
                }
                float roll = Mathf.Sin(t * 26f) * 7f * Mathf.Clamp01(1f - t / 0.9f);
                animator.transform.localRotation = m_ModelRot * Quaternion.Euler(pitch, 0f, roll);
                animator.transform.localPosition = m_ModelPos + Vector3.up * lift;
                want = -m_ChargeDir * back;
                m_Velocity = want;
                face = m_ChargeDir;
                moveFree = true;
                if (t > 0.87f)
                {
                    Stun();
                    return;
                }
                break;
            }

            case State.Recoiling:
                want = -face * runSpeed;
                if (m_StateTime > 1.4f || dist > keepDistance.y + 1f)
                    Enter(State.Stalking);
                break;

            case State.Stunned:
                animator.transform.localRotation = Quaternion.Slerp(animator.transform.localRotation, m_ModelRot, dt * 4f);
                animator.transform.localPosition = Vector3.Lerp(animator.transform.localPosition, m_ModelPos, dt * 4f);
                if (m_StateTime > 0.6f)
                    animator.speed = 0f; // lies there, legs curled
                if (m_Stars != null && Random.value < dt * 30f)
                    m_Stars.Emit(new ParticleSystem.EmitParams
                    {
                        position = transform.position + Vector3.up * size * 0.3f + Random.insideUnitSphere * size * 0.25f,
                        velocity = Random.insideUnitSphere * 0.3f + Vector3.up * 0.3f,
                        startSize = Random.Range(0.04f, 0.1f),
                        startLifetime = Random.Range(0.5f, 1f),
                        startColor = new Color(1f, 0.85f, 0.35f, 1f)
                    }, 1);
                if (m_StateTime > stunSeconds)
                    Recover(false);
                UpdateBar();
                return;

            case State.Dying:
                // her red rim and eyes go out; her colours stay
                m_Burn = Mathf.Min(1f, m_Burn + dt / 2f);
                Tint(1f - m_Burn, 1f);
                if (m_StateTime > 2.4f)
                {
                    animator.enabled = false;
                    m_State = State.Dead;
                }
                return;
        }

        // Lumos up close: she shrinks back from the light
        if (m_State == State.Stalking || m_State == State.Striking || m_State == State.Spitting)
            CheckLumos();

        if (m_State == State.Recoiling)
            face = dist > 0.01f ? to / dist : transform.forward;
        Move(want, face, dt, moveFree);
        // her steps: slow and heavy, faster and louder in a charge
        if (m_Steps != null)
        {
            m_Steps.pitch = m_State == State.Charging ? 0.95f : 0.72f;
            SpiderSwarm.Steps(m_Steps, m_State == State.Charging ? 1f : m_Velocity.magnitude / runSpeed * 0.8f, dt);
        }
        if (m_State == State.Stalking || m_State == State.Recoiling || m_State == State.Returning)
            Animate(want.magnitude, m_State == State.Recoiling);
        UpdateBar();
        if (m_Shield > 0f)
            UpdateShield(dt);
    }

    /// <summary>Pause before her next charge: shorter while the player stands near the cracked wall (a chance to use it).</summary>
    float NextChargePause()
    {
        bool byWall = wall != null && !wall.Broken && Vector3.Distance(m_Swarm.Head, wall.Center) < 7f;
        return byWall ? Random.Range(4f, 6f) : Random.Range(7f, 10f);
    }

    float Reach => size * 0.7f + 0.9f;

    Vector3 Mouth => transform.position + m_Up * (size * 0.3f) + transform.forward * (size * 0.5f);

    void StartFight()
    {
        if (headCollider != null && !LeviosaSpell.ThrowTargets.Contains(headCollider.transform))
            LeviosaSpell.ThrowTargets.Add(headCollider.transform);
        m_Fighting = true;
        m_Swarm.BossFight = true;
        var h = PlayerHealth.Instance;
        if (h != null)
        {
            h.Restore();
            h.SetActive(true);
        }
        if (healthBar != null)
            healthBar.gameObject.SetActive(true);
        m_NextSpit = Time.time + Random.Range(2f, 3.5f);
        m_NextCharge = Time.time + Random.Range(6f, 9f);
        m_NextStrike = Time.time + 1.5f;
        m_Keep = Random.Range(keepDistance.x, keepDistance.y);
        Thought(appearsText, 5f);
        if (m_Swarm.Music != null)
            m_Swarm.Music.Battle();
        Sound(m_Swarm.Screech, 1f, 0.55f);
        Enter(State.Stalking);
    }

    Vector3 Stalk(Vector3 to, float dist, Vector3 head)
    {
        if (Time.time > m_NextTurn)
        {
            m_NextTurn = Time.time + Random.Range(2.5f, 5f);
            if (Random.value < 0.5f)
                m_Side = -m_Side;
            m_Keep = Random.Range(keepDistance.x, keepDistance.y);
        }
        // a charge is due and the player is too close for one: she backs off to get her run
        if (Time.time > m_NextCharge - 2f && dist < 6.5f && !m_Swarm.PlayerFrozen)
        {
            // away from the player, or askew if the rock or the nest's edge is right behind her
            var away = dist > 0.01f ? -to / dist : -transform.forward;
            float[] turns = { 0f, 40f * m_Side, -40f * m_Side, 80f * m_Side, -80f * m_Side };
            foreach (float turn in turns)
            {
                var d = Quaternion.AngleAxis(turn, Vector3.up) * away;
                if (m_Swarm.NestK(transform.position + d * 1.5f) > 0.85f)
                    continue;
                if (!Blocked(transform.position + Vector3.up * size * 0.35f, d, size * 0.5f + 0.5f))
                    return d * runSpeed;
            }
            // nowhere to back off to: she charges from where she is (if the player is not right on her)
        }
        if (dist < Reach && Time.time > m_NextStrike)
        {
            m_NextStrike = Time.time + Random.Range(2.6f, 3.6f);
            animator.speed = 1f;
            Play("attack2", 0.08f);
            Enter(State.Striking);
            Sound(m_Swarm.Attack, 1f, 0.68f);
            return Vector3.zero;
        }
        // never while the player is held in web: a charge must be dodgeable
        if (Time.time > m_NextCharge && dist > 3f && dist < 14f && !m_Swarm.PlayerFrozen)
        {
            // only with a clear run at them (behind a pillar they are safe from it)
            if (Blocked(transform.position + Vector3.up * size * 0.35f, to / Mathf.Max(dist, 0.01f), dist))
            {
                m_NextCharge = Time.time + 0.7f;
                return Stalk2(to, dist);
            }
            m_NextCharge = Time.time + NextChargePause() + 2f;
            if (!m_ToldCharge)
            {
                m_ToldCharge = true;
                Thought(chargeText, 3f);
            }
            Enter(State.Winding);
            // the clacking of her mandibles, and a loud shriek: get out of the way
            Sound(SpiderSounds.Chitter(Random.Range(0, 3)), 1f, 0.5f);
            Sound(m_Swarm.AttackLoud, 1f, 0.62f);
            return Vector3.zero;
        }
        if (Time.time > m_NextSpit && dist > 3.5f && dist < 13f && !m_Swarm.PlayerFrozen)
        {
            m_NextSpit = Time.time + Random.Range(3.5f, 5.5f);
            animator.speed = 1f;
            Play("attack1", 0.08f);
            Enter(State.Spitting);
            return Vector3.zero;
        }
        return Stalk2(to, dist);
    }

    /// <summary>Circling the player at her distance (closing in when they are held in web).</summary>
    Vector3 Stalk2(Vector3 to, float dist)
    {
        var radial = dist > 0.01f ? to / dist : transform.forward;
        var tangent = Vector3.Cross(Vector3.up, radial) * m_Side;
        float err = dist - m_Keep;
        // the player held fast in web: she comes for them
        if (m_Swarm.PlayerFrozen)
            err = dist - Reach * 0.7f;
        var dir = radial * Mathf.Clamp(err * 0.5f, -1f, 1f) + tangent * 0.7f;
        float speed = Mathf.Abs(err) > 2.5f || m_Swarm.PlayerFrozen ? runSpeed : walkSpeed;
        return dir.normalized * speed;
    }

    void CheckLumos()
    {
        if (Time.time < m_NextRecoil || Wand.Instance == null || Wand.Instance.Tip == null)
            return;
        if (m_Lumos == null)
            m_Lumos = FindAnyObjectByType<LumosSpell>();
        if (m_Lumos == null || !m_Lumos.IsShining)
            return;
        var d = Wand.Instance.Tip.position - (transform.position + Vector3.up * size * 0.2f);
        if (d.magnitude > lumosReach + size * 0.3f)
            return;
        m_NextRecoil = Time.time + 4f;
        m_NextStrike = Time.time + 3f;
        animator.speed = 1f;
        Play("hit", 0.05f);
        Sound(m_Swarm.Attack, 0.8f, 0.55f);
        Enter(State.Recoiling);
        if (!m_ToldLumos)
        {
            m_ToldLumos = true;
            Thought(lumosText, 3f);
        }
    }

    void HurtPlayer(float amount)
    {
        var h = PlayerHealth.Instance;
        if (h != null)
            h.Hurt(amount, PlayerHealth.Blow.Claws);
    }

    // ---------------------------------------------------------------- stun and damage

    void Rammed()
    {
        wall.Hit();
        m_Rams++;
        Sound(m_Swarm.Screech, 0.9f, 0.6f);
        if (wall.Broken)
            Thought(wallBrokeText, 4f);
        else if (!m_ToldWall)
        {
            m_ToldWall = true;
            Thought(wallText, 4f);
        }
        animator.speed = 2.6f;
        Enter(State.Ramming);
    }

    /// <summary>Head first into the cave's rock or a pillar (not the cracked wall): stunned, rocks fall.</summary>
    void RamRock(Vector3 point)
    {
        m_Rams++;
        if (wall != null)
            wall.RockSlam(point, m_ChargeDir, Random.Range(1, 3));
        Sound(m_Swarm.Screech, 0.9f, 0.6f);
        if (m_Rams == 1)
            Thought(rockSlamText, 4f);
        else if (!m_ToldWallHint && m_Rams >= 2 && wall != null && !wall.Broken)
        {
            m_ToldWallHint = true;
            Thought(wallHintText, 5f);
        }
        animator.speed = 2.6f;
        Enter(State.Ramming);
    }

    void Stun()
    {
        if (!Fighting || m_State == State.Stunned)
            return;
        if (m_State != State.Ramming)
        {
            animator.transform.localRotation = m_ModelRot;
            animator.transform.localPosition = m_ModelPos;
        }
        m_StunHits = 0;
        animator.speed = 1f;
        Play("die", 0.1f);
        Enter(State.Stunned);
        if (m_Stars == null)
        {
            m_Stars = Wand.CreateSparks("QueenStars", null, 200);
            m_Stars.transform.SetParent(transform, false);
        }
        if (!m_ToldStun)
        {
            m_ToldStun = true;
            Thought(stunnedText, 3f);
        }
    }

    /// <summary>Up from the stun: in a rage after being burnt, with two spiderlings called down.</summary>
    void Recover(bool enraged)
    {
        animator.speed = 1f;
        Play("idle", 0.2f);
        Enter(State.Stalking);
        m_NextStrike = Time.time + 1f;
        m_NextCharge = Time.time + Random.Range(5f, 8f);
        animator.transform.localRotation = m_ModelRot;
        animator.transform.localPosition = m_ModelPos;
        if (enraged)
        {
            Sound(m_Swarm.Screech, 1f, 0.7f);
            m_Swarm.CallSpiderlings(2);
        }
        // by now rocks have come down: how to use them
        if (!m_ToldRock && m_Rams > 0)
        {
            m_ToldRock = true;
            Thought(rockHintText, 7f);
        }
    }

    public void OnIncendio(Vector3 point, Vector3 direction)
    {
        if (!Alive || m_State == State.Dormant || m_State == State.Descending)
            return;
        if (m_State != State.Stunned)
        {
            RaiseShield(point, direction);
            return;
        }
        m_Health--;
        m_StunHits++;
        m_BarFlash = 1f;
        m_Swarm.Scorched(transform.position, size);
        Sound(m_Swarm.Screech, 1f, 0.66f);
        if (m_Health <= 0)
        {
            Die();
            return;
        }
        if (m_StunHits >= hitsPerStun)
            Recover(true);
    }

    void RaiseShield(Vector3 point, Vector3 direction)
    {
        m_Shields++;
        m_Shield = 1f;
        if (shieldDisc != null)
        {
            shieldDisc.SetActive(true);
            var at = transform.position + Vector3.up * size * 0.25f - Flat(direction) * size * 0.45f;
            shieldDisc.transform.position = at;
            shieldDisc.transform.rotation = Quaternion.LookRotation(direction.normalized) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }
        Sound(m_Swarm.WebHit, 1f, 0.7f);
        if (!m_ToldShield)
        {
            m_ToldShield = true;
            Thought(shieldText, 4f);
        }
        else if (!m_ToldRock && m_Shields >= 3)
        {
            m_ToldRock = true;
            Thought(rockHintText, 5f);
        }
    }

    void UpdateShield(float dt)
    {
        m_Shield = Mathf.Max(0f, m_Shield - dt / 0.8f);
        if (shieldDisc == null)
            return;
        float k = 1f - m_Shield;
        shieldDisc.transform.localScale = Vector3.one * size * Mathf.Lerp(0.55f, 0.85f, k);
        if (m_Shield <= 0f)
            shieldDisc.SetActive(false);
    }

    void OnCollisionEnter(Collision c)
    {
        if (!Fighting || m_State == State.Stunned || c.rigidbody == null)
            return;
        var rock = c.rigidbody.GetComponent<Levitatable>();
        // only a thrown rock (Leviosa's throw), not one carried into her or lying in her way
        if (rock == null || !rock.Thrown || c.relativeVelocity.magnitude < 3f)
            return;
        if (Wand.Instance != null)
            Wand.Instance.Haptic(0.5f, 0.2f);
        Stun();
    }

    void OnDisable()
    {
        IncendioHoming.All.Remove(this);
        if (headCollider != null)
            LeviosaSpell.ThrowTargets.Remove(headCollider.transform);
    }

    void Die()
    {
        if (headCollider != null)
            LeviosaSpell.ThrowTargets.Remove(headCollider.transform);
        Enter(State.Dying);
        m_Fighting = false;
        m_Swarm.BossFight = false;
        animator.speed = 1f;
        Play("die", 0.05f);
        if (healthBar != null)
            healthBar.gameObject.SetActive(false);
        foreach (var c in m_Colliders)
            if (c != null)
                c.enabled = false;
        IncendioHoming.All.Remove(this);
        Sound(m_Swarm.Screech, 1f, 0.45f);
        if (m_Swarm.Music != null)
            m_Swarm.Music.Victory();
        m_Swarm.Killed(transform.position, size);
        // the cracked wall still stands: thrown rocks can break it now (QueenWall hints at it if the player is stuck)
        if (wall != null && !wall.Broken)
            wall.OpenForRocks();
        m_BookRoutine = StartCoroutine(BookWaits());
        var h = PlayerHealth.Instance;
        if (h != null)
        {
            h.Restore();
            h.SetActive(false);
        }
        Thought(deadText, 5f);
    }

    // ---------------------------------------------------------------- the book tied to her belly

    LineRenderer[] m_Ties;
    Bounds m_PicBounds;
    bool m_BookWaits;
    Coroutine m_BookRoutine;
    Light m_BookLight;
    ParticleSystem m_BookMotes;
    float m_Pointing;
    PlayerHands m_Hands;

    /// <summary>
    /// A few strands of web wound right round her abdomen and over the book (it must not fall off while she runs), shaped
    /// on her body's cross-sections there: made once, on the picture's anchor, so they follow her body.
    /// </summary>
    void TieBook()
    {
        if (m_Ties != null || bookOnBack == null)
            return;
        var right = Flat(transform.right);
        var fwd = Flat(transform.forward);
        var corners = BookCorners();
        if (corners.Count == 0)
            return;
        // the book's box along her: across, along, up
        Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
        foreach (var w in corners)
        {
            var q = new Vector3(Vector3.Dot(w, right), Vector3.Dot(w, fwd), w.y);
            lo = Vector3.Min(lo, q);
            hi = Vector3.Max(hi, q);
        }
        float hl = (hi.y - lo.y) * 0.5f;
        float midX = (hi.x + lo.x) * 0.5f, midF = (hi.y + lo.y) * 0.5f;
        // her body as it is now (the same bones the picture hangs on), as a collider turned inside out: a ray from
        // inside her abdomen meets its own wall first, never a leg beyond it
        var verts = new System.Collections.Generic.List<Vector3>();
        MeshCollider inside = null;
        Mesh baked = null;
        var smr = body as SkinnedMeshRenderer;
        if (smr != null)
        {
            baked = new Mesh();
            smr.BakeMesh(baked, false); // without the scale: then position + rotation gives the world (checked)
            var t = smr.transform;
            foreach (var v in baked.vertices)
                verts.Add(t.position + t.rotation * v);
            var tris = baked.triangles;
            for (int i = 0; i < tris.Length; i += 3)
            {
                int k = tris[i + 1];
                tris[i + 1] = tris[i + 2];
                tris[i + 2] = k;
            }
            baked.triangles = tris;
            var cgo = new GameObject("BellyProbe");
            cgo.transform.SetPositionAndRotation(t.position, t.rotation);
            inside = cgo.AddComponent<MeshCollider>();
            inside.sharedMesh = baked;
        }
        Material mat = thread != null ? thread.sharedMaterial : null;
        var rings = new System.Collections.Generic.List<Vector3[]>();
        foreach (float f in tieSlices)
        {
            float sliceF = midF + hl * f;
            // the abdomen's top here, over the book's middle line
            float top = hi.z;
            foreach (var w in verts)
                if (Mathf.Abs(Vector3.Dot(w, fwd) - sliceF) < 0.15f && Mathf.Abs(Vector3.Dot(w, right) - midX) < 0.35f)
                    top = Mathf.Max(top, w.y);
            float centreY = (top + hi.z) * 0.5f;
            var centre = right * midX + fwd * sliceF + Vector3.up * centreY;
            const int N = 36;
            var radius = new float[N];
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N;
                var dir = right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                radius[i] = -1f;
                if (inside != null && inside.Raycast(new Ray(centre, dir), out var hit, 1.5f))
                    radius[i] = hit.distance;
                // under the book: the strand runs on its cover (her skin is open there: a ray would fly past it)
                if (Mathf.Sin(a) < -0.2f)
                {
                    float toBottom = (centreY - lo.z + 0.012f) / -Mathf.Sin(a);
                    if (Mathf.Abs(Mathf.Cos(a) * toBottom) < (hi.x - lo.x) * 0.5f + 0.02f)
                        radius[i] = -1f; // the book's own corners hold the strand there
                }
            }
            // a ray that ran down a leg (they join her chest at the sides) is far longer than the rest: a gap
            var sorted = new System.Collections.Generic.List<float>();
            foreach (var r in radius)
                if (r > 0f)
                    sorted.Add(r);
            if (sorted.Count > 0)
            {
                sorted.Sort();
                float median = sorted[sorted.Count / 2];
                for (int i = 0; i < N; i++)
                    if (radius[i] > median * 1.5f && Mathf.Sin(i * Mathf.PI * 2f / N) >= -0.2f)
                        radius[i] = -1f;
            }
            // a strand pulled tight: the convex hull of her skin here and the book, in this slice (across, up)
            var pts = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < N; i++)
                if (radius[i] > 0f)
                {
                    float a = i * Mathf.PI * 2f / N;
                    pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius[i] + (Mathf.Sin(a) > 0.1f ? tieBackGap : tieSkinGap)));
                }
            var bookMid = new Vector2(0f, (lo.z + hi.z) * 0.5f - centreY);
            foreach (var w in corners)
            {
                var c = new Vector2(Vector3.Dot(w, right) - midX, w.y - centreY);
                var d = c - bookMid;
                pts.Add(c + new Vector2(Mathf.Sign(d.x), Mathf.Sign(d.y)) * tieBookGap);
            }
            // pulled tight (the hull), or lying along her skin (the points round the middle, in turn)
            System.Collections.Generic.List<Vector2> hull;
            if (tieHug)
            {
                pts.Sort((x, y) => Mathf.Atan2(x.y, x.x).CompareTo(Mathf.Atan2(y.y, y.x)));
                hull = pts;
            }
            else
                hull = Hull(pts);
            var ring = Resample(hull, 48);
            var ring3 = new Vector3[ring.Count];
            for (int i = 0; i < ring.Count; i++)
                ring3[i] = right * (midX + ring[i].x) + fwd * sliceF + Vector3.up * (centreY + ring[i].y);
            rings.Add(ring3);
        }
        if (inside != null)
            Destroy(inside.gameObject);
        if (baked != null)
            Destroy(baked);
        m_Ties = new LineRenderer[rings.Count];
        for (int i = 0; i < rings.Count; i++)
        {
            var go = new GameObject("Tie" + i);
            go.transform.SetParent(bookOnBack, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = rings[i].Length;
            for (int k = 0; k < rings[i].Length; k++)
                lr.SetPosition(k, bookOnBack.InverseTransformPoint(rings[i][k]));
            lr.widthMultiplier = tieWidth;
            lr.numCornerVertices = 2;
            if (mat != null)
                lr.sharedMaterial = mat;
            lr.startColor = lr.endColor = new Color(0.92f, 0.92f, 0.88f, 0.9f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            m_Ties[i] = lr;
        }
    }

    /// <summary>The convex hull of points, counter-clockwise (Andrew's monotone chain).</summary>
    static System.Collections.Generic.List<Vector2> Hull(System.Collections.Generic.List<Vector2> p)
    {
        p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        var h = new System.Collections.Generic.List<Vector2>();
        System.Func<Vector2, Vector2, Vector2, float> cross = (o, a, b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
        for (int pass = 0; pass < 2; pass++)
        {
            int start = h.Count;
            for (int n = 0; n < p.Count; n++)
            {
                var q = pass == 0 ? p[n] : p[p.Count - 1 - n];
                while (h.Count >= start + 2 && cross(h[h.Count - 2], h[h.Count - 1], q) <= 0f)
                    h.RemoveAt(h.Count - 1);
                h.Add(q);
            }
            h.RemoveAt(h.Count - 1);
        }
        return h;
    }

    /// <summary>A closed outline as this many points, evenly spaced along it.</summary>
    static System.Collections.Generic.List<Vector2> Resample(System.Collections.Generic.List<Vector2> loop, int count)
    {
        var result = new System.Collections.Generic.List<Vector2>();
        if (loop.Count < 2)
            return loop;
        float total = 0f;
        for (int i = 0; i < loop.Count; i++)
            total += Vector2.Distance(loop[i], loop[(i + 1) % loop.Count]);
        float step = total / count;
        int seg = 0;
        float segStart = 0f;
        for (int k = 0; k < count; k++)
        {
            float at = k * step;
            while (seg < loop.Count - 1 && segStart + Vector2.Distance(loop[seg], loop[seg + 1]) < at)
            {
                segStart += Vector2.Distance(loop[seg], loop[seg + 1]);
                seg++;
            }
            var a = loop[seg];
            var b = loop[(seg + 1) % loop.Count];
            float len = Vector2.Distance(a, b);
            result.Add(len > 1e-5f ? Vector2.Lerp(a, b, (at - segStart) / len) : a);
        }
        return result;
    }

    /// <summary>The corners of the picture's covers and spine, in the world (not its pages' texts: their boxes are wide).</summary>
    System.Collections.Generic.List<Vector3> BookCorners()
    {
        var list = new System.Collections.Generic.List<Vector3>();
        foreach (var mf in bookOnBack.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || (mf.name != "Cover" && mf.name != "BackCover" && mf.name != "Spine"))
                continue;
            var b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                list.Add(mf.transform.TransformPoint(p));
            }
        }
        return list;
    }

    /// <summary>
    /// After her death: she has rolled onto her back (the die clip, ~1.3 s), the book still tied on top. It calls from
    /// afar (a cold glow, rising motes) until a hand or the wand touches it, or the wand points at it a moment: then the
    /// strands snap and the real book rises off her and opens, right there.
    /// </summary>
    System.Collections.IEnumerator BookWaits()
    {
        yield return new WaitForSeconds(1.5f);
        if (bookOnBack == null || realBook == null)
            yield break;
        var book = realBook.GetComponentInChildren<SpellBook>(true);
        if (book != null && book.IsLearned)
            yield break;
        UpdatePicBounds();
        var light = Beacon(m_PicBounds.center, book, out var motes);
        m_BookLight = light;
        m_BookMotes = motes;
        m_BookWaits = true;
        // she may still be settling (dying after a stun or a charge takes longer): where the book is, every frame
        while (true)
        {
            UpdatePicBounds();
            if (light != null)
                light.transform.position = m_PicBounds.center + Vector3.up * 0.6f;
            if (motes != null)
                motes.transform.position = m_PicBounds.center + Vector3.up * 0.05f;
            if (BookReached())
                break;
            yield return null;
        }
        m_BookWaits = false;
        // the strands snap
        Sound(m_Swarm.WebHit, 0.9f, 1.25f);
        if (m_Ties != null)
            foreach (var t in m_Ties)
                if (t != null)
                    t.gameObject.SetActive(false);
        m_Swarm.SpitBurst(m_PicBounds.center, false);
        // the real book takes the picture's place, its reading side (-Z) towards the player, then flies up to him
        // and opens in front of his chest
        var bookTr = book != null ? book.transform.Find("Book") : null;
        var root = realBook.transform;
        var toPlayer = Flat(m_Swarm.Head - m_PicBounds.center);
        root.rotation = Quaternion.LookRotation(-toPlayer, Vector3.up);
        realBook.SetActive(true);
        if (bookTr != null)
        {
            var picBook = bookOnBack.Find("Book");
            if (picBook != null && bookTr.lossyScale.x > 1e-4f)
                root.localScale *= picBook.lossyScale.x / bookTr.lossyScale.x;
            root.position += m_PicBounds.center - BookCenter(bookTr);
        }
        else
            root.position = m_PicBounds.center;
        bookOnBack.gameObject.SetActive(false);
        if (book != null && book.HoverPoint != null)
        {
            float away = Mathf.Min(bookReadDistance, Vector3.Distance(Flat3(m_Swarm.Head), Flat3(m_PicBounds.center)));
            var at = m_Swarm.Head - toPlayer * away + Vector3.down * bookReadDrop;
            // the book's pivot is not its middle: move the point so the middle ends up there
            if (bookTr != null)
                at -= root.rotation * (book.HoverPoint.localRotation * Quaternion.Inverse(bookTr.localRotation)
                    * Quaternion.Inverse(root.rotation) * (BookCenter(bookTr) - bookTr.position));
            book.HoverPoint.position = at;
        }
        if (book != null)
        {
            book.Beckon = 0f;
            book.Open();
        }
        StartCoroutine(Glow(light, book, motes));
    }

    static Vector3 BookCenter(Transform book)
    {
        var rs = book.GetComponentsInChildren<MeshRenderer>();
        if (rs.Length == 0)
            return book.position;
        var b = rs[0].bounds;
        foreach (var r in rs)
            b.Encapsulate(r.bounds);
        return b.center;
    }

    void UpdatePicBounds()
    {
        m_PicBounds = new Bounds(bookOnBack.position, Vector3.zero);
        bool first = true;
        foreach (var w in BookCorners())
        {
            if (first) { m_PicBounds = new Bounds(w, Vector3.zero); first = false; }
            else m_PicBounds.Encapsulate(w);
        }
    }

    /// <summary>A hand (wrist to fingertips, as SpellBook) or the wand on the book, or the wand pointed at it a moment.</summary>
    bool HandNear(Transform controller, Bounds near)
    {
        if (controller == null)
            return false;
        for (int i = 0; i <= 4; i++)
            if (near.Contains(controller.TransformPoint(0f, -0.02f, Mathf.Lerp(-0.11f, 0.09f, i / 4f))))
                return true;
        return false;
    }

    /// <summary>A hand or the wand on the book, or the wand pointed at it for a moment.</summary>
    bool BookReached()
    {
        var near = m_PicBounds;
        near.Expand(0.2f);
        if (m_Hands == null)
            m_Hands = FindAnyObjectByType<PlayerHands>();
        if (m_Hands != null)
        {
            if (HandNear(m_Hands.LeftController, near) || HandNear(m_Hands.RightController, near))
                return true;
        }
        var tip = Wand.Instance != null ? Wand.Instance.Tip : null;
        if (tip == null)
            return false;
        for (int i = 0; i <= 4; i++)
            if (near.Contains(tip.position - tip.forward * (0.1f * i)))
                return true;
        var to = m_PicBounds.center - tip.position;
        bool pointing = to.magnitude < 3.5f && Vector3.Angle(tip.forward, to) < 9f;
        m_Pointing = Mathf.MoveTowards(m_Pointing, pointing ? 1f : 0f, Time.deltaTime / 0.9f);
        return m_Pointing >= 1f;
    }

    /// <summary>
    /// The book in the dark cave: a cold glow over it and a slow column of cold and gold motes, seen from across it.
    /// </summary>
    Light Beacon(Vector3 at, SpellBook book, out ParticleSystem motes)
    {
        var go = new GameObject("BookGlow");
        go.transform.SetParent(transform.parent, false);
        go.transform.position = at + Vector3.up * 0.6f;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.68f, 0.88f, 1f);
        light.range = 2.6f;
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        Material template = null;
        if (realBook != null)
            foreach (var ps in realBook.GetComponentsInChildren<ParticleSystemRenderer>(true))
                if (ps.name == "Sparks")
                    template = ps.sharedMaterial;
        motes = Wand.CreateSparks("BookMotes", template, 160);
        motes.transform.SetParent(transform.parent, false);
        motes.transform.SetPositionAndRotation(at + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.up));
        var mm = motes.main;
        mm.loop = true;
        mm.duration = 2f;
        mm.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3f);
        mm.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
        mm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        mm.gravityModifier = -0.02f;
        mm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.86f, 1f), new Color(1f, 0.84f, 0.5f));
        var me = motes.emission;
        me.rateOverTime = 22f;
        var msh = motes.shape;
        msh.angle = 10f;
        msh.radius = 0.2f;
        motes.Play();
        StartCoroutine(Breathe(light));
        return light;
    }

    /// <summary>The glow comes up and breathes while the book waits.</summary>
    System.Collections.IEnumerator Breathe(Light light)
    {
        for (float t = 0f; light != null && m_BookWaits || t < 0.1f; t += Time.deltaTime)
        {
            if (light == null)
                yield break;
            float k = 1f + 0.18f * Mathf.Sin(t * 1.7f) + 0.08f * Mathf.Sin(t * 4.1f + 1f);
            light.intensity = 1.6f * Mathf.Clamp01(t / 1.2f) * k;
            yield return null;
        }
    }

    /// <summary>Once the book is read: the glow and the motes die away.</summary>
    System.Collections.IEnumerator Glow(Light light, SpellBook book, ParticleSystem motes)
    {
        while (book != null && !book.IsLearned)
            yield return null;
        if (motes != null)
        {
            motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(motes.gameObject, 3.5f);
        }
        for (float f = light != null ? light.intensity : 0f; f > 0f && light != null; f -= Time.deltaTime * 0.8f)
        {
            light.intensity = f;
            yield return null;
        }
        if (light != null)
            Destroy(light.gameObject);
    }

    /// <summary>
    /// Skipping past her book (RoomSkipper, once she is dead): Glacius is known, the book is gone from her chest (the
    /// strands with it) and its glow is out.
    /// </summary>
    public void TakeBookNow()
    {
        if (m_BookRoutine != null)
        {
            StopCoroutine(m_BookRoutine);
            m_BookRoutine = null;
        }
        m_BookWaits = false;
        if (m_BookLight != null)
            Destroy(m_BookLight.gameObject);
        if (m_BookMotes != null)
            Destroy(m_BookMotes.gameObject);
        if (bookOnBack != null)
            bookOnBack.gameObject.SetActive(false); // the strands hang on it
        if (realBook != null)
        {
            var book = realBook.GetComponentInChildren<SpellBook>(true);
            if (book != null)
                book.LearnNow();
            realBook.SetActive(false);
        }
    }

    /// <summary>
    /// Skipping the cave (RoomSkipper): she is already dead, lying on her back at home, the book still tied to her chest
    /// and waiting to be touched, as after the fight.
    /// </summary>
    public void SkipDead(SpiderSwarm swarm, Vector3 home)
    {
        if (m_State == State.Dying || m_State == State.Dead)
            return;
        m_Swarm = swarm;
        m_Home = home;
        gameObject.SetActive(true);
        IncendioHoming.All.Remove(this);
        if (headCollider != null)
            LeviosaSpell.ThrowTargets.Remove(headCollider.transform);
        m_Fighting = false;
        swarm.BossFight = false;
        transform.position = home;
        transform.rotation = Quaternion.LookRotation(Flat(swarm.Head - home), Vector3.up);
        animator.enabled = true;
        animator.speed = 1f;
        m_Anim = "idle";
        animator.Play("idle", 0, 0f);
        animator.Update(0f);
        TieBook();
        if (thread != null)
            thread.enabled = false;
        if (healthBar != null)
            healthBar.gameObject.SetActive(false);
        foreach (var c in GetComponentsInChildren<Collider>(true))
            c.enabled = false;
        if (m_Steps != null)
            m_Steps.Stop();
        if (body != null && body.sharedMaterial != null && body.sharedMaterial.HasProperty(s_BaseColor) && m_Skin == default)
            m_Skin = body.sharedMaterial.GetColor(s_BaseColor);
        Tint(0f, 1f);
        m_Anim = "die";
        animator.Play("die", 0, 1f);
        animator.Update(0f);
        animator.enabled = false;
        m_State = State.Dead;
        // the book waits on her chest as after a real fight: the player opens it (and learns Glacius) by touching it
        m_BookRoutine = StartCoroutine(BookWaits());
    }

    public void ResetFight()
    {
        if (!Alive || m_State == State.Dormant)
            return;
        m_Fighting = false;
        m_Health = health;
        m_BarFill = 1f;
        transform.position = m_Home;
        m_Velocity = Vector3.zero;
        animator.speed = 1f;
        animator.transform.localRotation = m_ModelRot;
        animator.transform.localPosition = m_ModelPos;
        Play("idle", 0f);
        if (healthBar != null)
            healthBar.gameObject.SetActive(false);
        if (thread != null)
            thread.enabled = false;
        Enter(State.Waiting);
    }

    // ---------------------------------------------------------------- moving

    void Move(Vector3 want, Vector3 face, float dt, bool free)
    {
        var pos = transform.position;
        if (!free && want.sqrMagnitude > 1e-4f)
        {
            float speed = want.magnitude;
            var dir = want / speed;
            if (Blocked(pos + Vector3.up * size * 0.35f, dir, size * 0.45f + speed * 0.3f))
            {
                // slide round pillars: try turning either way
                var alt = Quaternion.AngleAxis(60f * m_Side, Vector3.up) * dir;
                want = Blocked(pos + Vector3.up * size * 0.35f, alt, size * 0.45f) ? Vector3.zero : alt * speed * 0.8f;
                if (want == Vector3.zero)
                    m_Side = -m_Side;
            }
        }
        m_Velocity = Vector3.MoveTowards(m_Velocity, want, (free ? 30f : runSpeed * 4f) * dt);
        var next = pos + m_Velocity * dt;
        if (!free && m_Swarm.NestK(next) > 0.85f && m_Swarm.NestK(next) > m_Swarm.NestK(pos))
        {
            next = pos;
            m_Velocity = Vector3.zero;
        }
        if (Floor(next, out var ground, out var normal))
        {
            next.y = ground.y;
            m_Up = Vector3.Slerp(m_Up, normal, 5f * dt).normalized;
        }
        if (!float.IsNaN(next.x))
            transform.position = next;
        if (face.sqrMagnitude > 1e-4f)
        {
            var look = Vector3.ProjectOnPlane(face, m_Up);
            if (look.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look, m_Up), (free ? 60f : 160f) * dt);
        }
    }

    bool Own(Collider c)
    {
        if (m_Colliders != null)
            foreach (var o in m_Colliders)
                if (o == c)
                    return true;
        return false;
    }

    bool Ignored(RaycastHit h)
    {
        return Own(h.collider) || h.collider.GetComponentInParent<Spider>() != null || m_Swarm.IsPlayer(h.collider)
            || (h.rigidbody != null && !h.rigidbody.isKinematic);
    }

    static Collider s_LastBlock;
    static Vector3 s_LastPoint;

    bool Blocked(Vector3 from, Vector3 dir, float distance)
    {
        s_LastBlock = null;
        int n = Physics.SphereCastNonAlloc(from, size * 0.15f, dir, s_Hits, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = s_Hits[i];
            if (h.distance <= 0f || h.normal.y > 0.65f || Ignored(h))
                continue;
            if (wall != null && h.collider.transform.IsChildOf(wall.transform))
                continue; // the wall is handled by the charge itself
            if (h.collider.GetComponentInParent<SpiderEgg>() != null)
                continue; // she strides over her eggs
            s_LastBlock = h.collider;
            s_LastPoint = h.point;
            return true;
        }
        return false;
    }

    bool Floor(Vector3 pos, out Vector3 point, out Vector3 normal)
    {
        point = pos;
        normal = Vector3.up;
        int n = Physics.RaycastNonAlloc(pos + Vector3.up * 2f, Vector3.down, s_Hits, 4.5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            var h = s_Hits[i];
            if (h.distance >= best || Ignored(h))
                continue;
            best = h.distance;
            point = h.point;
            normal = h.normal.y > 0.6f ? h.normal : Vector3.up;
            found = true;
        }
        return found;
    }

    void Animate(float speed, bool backwards)
    {
        if (speed < 0.15f)
        {
            Play("idle", 0.25f);
            animator.speed = 1f;
        }
        else if (speed < walkSpeed * 1.4f)
        {
            Play("walk", 0.2f);
            animator.speed = Mathf.Clamp(speed / (0.9f * size), 0.4f, 2f);
        }
        else
        {
            Play("run", 0.15f);
            animator.speed = Mathf.Clamp(speed / (2.6f * size), 0.5f, 2f);
        }
    }

    void Play(string state, float fade)
    {
        if (m_Anim == state && state != "attack1" && state != "attack2" && state != "hit" && state != "die")
            return;
        m_Anim = state;
        if (fade <= 0f)
            animator.Play(state, 0, 0f);
        else
            animator.CrossFadeInFixedTime(state, fade, 0, 0f);
    }

    void Tint(float glow) => Tint(glow, glow);

    /// <summary>The rim's and eyes' glow, and how much of her own skin shows (0: charred dark).</summary>
    void Tint(float glow, float skin)
    {
        if (body == null)
            return;
        if (m_Block == null)
            m_Block = new MaterialPropertyBlock();
        body.GetPropertyBlock(m_Block);
        m_Block.SetColor(s_BaseColor, Color.Lerp(new Color(0.12f, 0.08f, 0.07f), m_Skin, skin));
        m_Block.SetFloat(s_Glow, glow);
        body.SetPropertyBlock(m_Block);
    }

    void UpdateBar()
    {
        if (healthBar == null || !healthBar.gameObject.activeSelf)
            return;
        var t = healthBar.transform;
        t.position = transform.position + Vector3.up * barHeight;
        var to = t.position - m_Swarm.Head;
        if (to.sqrMagnitude > 1e-4f)
            t.rotation = Quaternion.LookRotation(to, Vector3.up);
        m_BarFill = Mathf.MoveTowards(m_BarFill, (float)m_Health / health, Time.deltaTime);
        m_BarFlash = Mathf.Max(0f, m_BarFlash - Time.deltaTime * 2.5f);
        if (m_BarBlock == null)
            m_BarBlock = new MaterialPropertyBlock();
        m_BarBlock.SetFloat(s_Fill, m_BarFill);
        // stunned: the bar pulses white, now she can be hurt
        float flash = m_State == State.Stunned ? 0.25f + 0.25f * Mathf.Sin(Time.time * 8f) : 0f;
        m_BarBlock.SetFloat(s_Flash, Mathf.Max(m_BarFlash, flash));
        healthBar.SetPropertyBlock(m_BarBlock);
    }

    void Sound(AudioClip clip, float volume, float pitch = 1f)
    {
        if (m_Audio == null || clip == null)
            return;
        m_Audio.pitch = pitch * Random.Range(0.95f, 1.05f);
        m_Audio.PlayOneShot(clip, volume);
    }

    static void Thought(string text, float seconds)
    {
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(text))
            GameHUD.Instance.ShowMessage(text, seconds, GameHUD.MessageStyle.Thought);
    }
}
