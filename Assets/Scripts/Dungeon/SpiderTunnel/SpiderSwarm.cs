using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The spiders of the tunnel: makes one at every egg that hatches with a spider in it (big ones in the nest, small
/// ones in the loop), keeps the nest's spiders inside the nest, lets only a few spit at a time, and judges the fight:
/// held fast (PlayerWebbed) with spiders all round = they stay held and the health bar runs down, faster the more
/// spiders are on them; burning every one of those frees them. Health gone = the player faints and wakes at the nest's entrance, the living
/// spiders back home waiting for them (the dead stay dead, the nest stops hatching until they come back in).
/// Positions are in this object's space (the tunnel's).
/// </summary>
public class SpiderSwarm : MonoBehaviour
{
    [SerializeField] private Spider nestSpider;
    [SerializeField] private Spider loopSpider;
    [SerializeField] private SpiderNest nest;
    [Tooltip("The queen (inactive until the last nest spider dies).")]
    [SerializeField] private SpiderQueen queen;
    [Tooltip("Where she lands under the hollow, and the hollow's top she comes down from (this object's space).")]
    [SerializeField] private Vector3 queenHome = new Vector3(-8f, 0f, 112.5f);
    [SerializeField] private Vector3 hollowTop = new Vector3(-8f, 12.5f, 112.5f);
    [SerializeField] private PlayerWebbed webbed;
    [Header("Sounds (recorded)")]
    [Tooltip("Many legs on rock, looped: every spider runs one, louder the faster it goes (the queen's pitched down).")]
    [SerializeField] private AudioClip walkLoop;
    [Tooltip("Short attack shrieks: a spider's bite, the queen's strike and spit.")]
    [SerializeField] private AudioClip[] attacks;
    [Tooltip("The long shriek: the queen winding up for a charge, coming down, waking in a rage.")]
    [SerializeField] private AudioClip screech;
    [Tooltip("A gob of web landing (on the player, on the queen's shield).")]
    [SerializeField] private AudioClip webHit;
    [Tooltip("The queen coming down out of the hollow.")]
    [SerializeField] private AudioClip queenAppear;
    [SerializeField] private CaveMusic music;
    [SerializeField] private Material spitMaterial;
    [Tooltip("The web a spit opens into on the way (EscapeRoom/Glow with a round web).")]
    [SerializeField] private Material spitWebMaterial;
    [Tooltip("The nest: an ellipse on the ground (centre, radii); its spiders stay inside it.")]
    [SerializeField] private Vector2 nestCenter = new Vector2(-8f, 111.5f);
    [SerializeField] private Vector2 nestRadii = new Vector2(10.6f, 12.1f);
    [Tooltip("The nest's spiders wait at the back of the nest: around here, in this radius.")]
    [SerializeField] private Vector3 nestHome = new Vector3(-8f, 0f, 117f);
    [SerializeField] private float nestHomeRadius = 3.5f;
    [Tooltip("The nest's spiders stay inside this part of the nest ellipse (1 = its rim; 0.8 = its mouth in the passage).")]
    [SerializeField] private float nestLeash = 0.8f;
    [Tooltip("The loop's spiderlings stay this close to their egg (m).")]
    [SerializeField] private float loopLeash = 12f;
    [Tooltip("Where the player wakes after fainting (by the burnt web) and the way they face.")]
    [SerializeField] private Vector3 wakePoint = new Vector3(-4.3f, 0f, 98f);
    [SerializeField] private Vector3 wakeForward = new Vector3(-0.4f, 0f, 1f);
    [Tooltip("Spiders this close to the held player's feet count as round them (m).")]
    [SerializeField] private float catchRadius = 1.4f;
    [SerializeField] private int catchCount = 3;
    [Tooltip("Caught: health lost per second for every spider round the player (the more, the faster).")]
    [SerializeField] private float drainPerSpider = 9f;
    [Tooltip("Free again: health back per second; the bar goes away once it is full.")]
    [SerializeField] private float healPerSecond = 12f;
    [Tooltip("The loop's spiderlings drain this many times less than the nest's spiders.")]
    [SerializeField] private float loopSofter = 3f;
    [Tooltip("Caught by the loop's spiderlings only: the player wakes at the start of the cave instead (and the way they face).")]
    [SerializeField] private Vector3 caveStart = new Vector3(0f, 0f, 68.4f);
    [SerializeField] private Vector3 caveStartForward = new Vector3(0f, 0f, 1f);
    [SerializeField] private float faintSeconds = 2.2f;
    [SerializeField] private float darkSeconds = 1.5f;
    [SerializeField] private float wakeSeconds = 1.5f;
    [SerializeField] private string slowedText = "קורים! קשה לזוז... עוד פגיעה ואני אתקע.";
    [SerializeField] private string frozenText = "אני תקוע!";
    [SerializeField] private string caughtText = "הם נוגסים בי! לשרוף אותם, מהר!";
    [SerializeField] private string freeText = "השתחררתי...";
    [SerializeField] private string faintText = "הם עטפו אותי...";
    [SerializeField] private string cameToCaveText = "התעוררתי בתחילת המערה... העכבישונים חזרו לביצים שלהם.";
    [SerializeField] private string cameToText = "התעוררתי ליד הכניסה לקן. העכבישים חזרו פנימה... הפעם אשרוף אותם לפני שיתקרבו.";

    readonly List<Spider> m_Spiders = new List<Spider>();
    readonly List<float> m_SpitTimes = new List<float>();
    ParticleSystem m_Puff, m_Embers;
    IntroSequence m_Intro;
    Camera m_Camera;
    bool m_Fainting, m_ToldSlow, m_HealthShown, m_ToldCaught, m_CaughtInNest;
    PlayerHealth m_Health;
    float m_LastSpit;

    public Vector3 Head { get; private set; }

    public SpiderQueen Queen => queen;

    /// <summary>Where the queen lives (and lies dead after a skip), in the world.</summary>
    public Vector3 QueenHome => transform.TransformPoint(queenHome);

    /// <summary>The queen fight is on: the health bar stays up and does not heal; a death there is ours.</summary>
    public bool BossFight { get; set; }

    bool m_NestCleared;
    public bool PlayerFrozen => webbed != null && webbed.Frozen;
    public IReadOnlyList<Spider> Spiders => m_Spiders;

    void OnEnable() => SpiderEgg.Hatched += OnHatched;

    void Start()
    {
        var h = Health; // listen to the health bar from the start (the queen's blows can kill too)
    }

    void OnDisable() => SpiderEgg.Hatched -= OnHatched;

    void OnHatched(SpiderEgg egg)
    {
        if (!egg.HasSpider || !egg.transform.IsChildOf(transform))
            return;
        bool inNest = InNest(egg.transform.position, 1f);
        var prefab = inNest ? nestSpider : loopSpider;
        if (prefab == null)
            return;
        var at = egg.transform.position + Vector3.up * 0.05f;
        var spider = Instantiate(prefab, at, Quaternion.identity, transform);
        spider.name = (inNest ? "NestSpider_" : "LoopSpider_") + m_Spiders.Count;
        Vector3 home;
        if (inNest)
        {
            var r = Random.insideUnitCircle * nestHomeRadius;
            home = transform.TransformPoint(nestHome + new Vector3(r.x, 0f, r.y));
            home.y = at.y;
        }
        else
            home = at;
        spider.Init(this, inNest, home, egg.transform.position + Random.insideUnitSphere * 0.2f - (Head - egg.transform.position).normalized * 0.5f);
        m_Spiders.Add(spider);
        // hatched while the player lay fainted: it joins the others waiting at home
        if (m_Fainting || (inNest && nest != null && nest.Paused))
            spider.SendHome();
    }

    void Update()
    {
        if (m_Camera == null)
            m_Camera = Camera.main;
        if (m_Camera != null)
            Head = m_Camera.transform.position;
        if (m_Fainting)
            return;
        if (PlayerFrozen)
        {
            int alive = 0, close = 0;
            float drain = 0f;
            bool nestClose = false;
            var feet = Head;
            foreach (var s in m_Spiders)
            {
                if (!s.Alive)
                    continue;
                alive++;
                var d = s.transform.position - feet;
                d.y = 0f;
                if (d.magnitude < catchRadius + s.Size * 0.3f)
                {
                    close++;
                    // the loop's spiderlings bite three times softer than the nest's spiders
                    // the small ones (the loop's, the queen's spiderlings) bite three times softer
                    drain += s.Size >= 0.9f ? drainPerSpider : drainPerSpider / loopSofter;
                    nestClose |= s.InNest;
                }
            }
            if (!webbed.Caught && alive > 0 && close >= Mathf.Min(catchCount, alive))
                BeginCaught();
            if (webbed.Caught)
            {
                if (close > 0)
                    m_CaughtInNest = nestClose;
                Feed(close, drain);
            }
        }
        else if (m_HealthShown)
            Recover();
        // every nest spider dead: the queen comes down
        if (!m_NestCleared && queen != null && nest != null && nest.Finished && (Time.frameCount & 15) == 0)
        {
            bool any = false;
            foreach (var s in m_Spiders)
                if (s.InNest && s.Alive)
                    any = true;
            if (!any)
            {
                m_NestCleared = true;
                queen.Wake(this, transform.TransformPoint(queenHome), transform.TransformPoint(hollowTop));
            }
        }
        // the player came back into the nest: the waiting spiders wake and the eggs start again
        if ((Time.frameCount & 7) == 0 && InNest(Head, 0.8f))
        {
            foreach (var s in m_Spiders)
                if (s.Current == Spider.State.Waiting && s.InNest)
                    s.Wake();
            if (nest != null)
                nest.Paused = false;
        }
        if ((Time.frameCount & 15) == 0)
            foreach (var s in m_Spiders)
                if (s.Current == Spider.State.Waiting && !s.InNest && (s.transform.position - Head).magnitude < 6f)
                    s.Wake();
    }

    // ---------------------------------------------------------------- the nest

    public bool InNest(Vector3 world, float scale)
    {
        var p = transform.InverseTransformPoint(world);
        var e = new Vector2((p.x - nestCenter.x) / (nestRadii.x * scale), (p.z - nestCenter.y) / (nestRadii.y * scale));
        return e.sqrMagnitude < 1f;
    }

    /// <summary>Keeps a spider's wish to move off its fellows and, for the nest's ones, inside the nest.</summary>
    public Vector3 Steer(Spider spider, Vector3 pos, Vector3 want)
    {
        float speed = want.magnitude;
        var push = Vector3.zero;
        foreach (var other in m_Spiders)
        {
            if (other == spider || !other.Alive)
                continue;
            var d = pos - other.transform.position;
            d.y = 0f;
            float min = (spider.Size + other.Size) * 0.5f;
            float m = d.magnitude;
            if (m < min && m > 1e-3f)
                push += d / m * (1f - m / min) * 2.5f;
        }
        if (spider.InNest && spider.Current != Spider.State.Swarming)
        {
            var p = transform.InverseTransformPoint(pos);
            float k = NestK(pos) / nestLeash;
            if (k > 0.9f)
            {
                var back = transform.TransformDirection(new Vector3(nestCenter.x - p.x, 0f, nestCenter.y - p.z)).normalized;
                push += back * (k - 0.9f) * 12f;
                if (Vector3.Dot(want, back) < 0f)
                    want = Vector3.ProjectOnPlane(want, back);
            }
        }
        var result = want + push * speed;
        return result.sqrMagnitude > speed * speed ? result.normalized * speed : result;
    }

    /// <summary>
    /// Whether a spider may step from pos to next: the nest's ones never go out past <see cref="nestLeash"/> of the
    /// nest (its mouth), the loop's ones never farther than <see cref="loopLeash"/> from their egg; stepping back in is
    /// always allowed. Swarming round the held player they may go anywhere.
    /// </summary>
    public bool MayStep(Spider spider, Vector3 pos, Vector3 next, Vector3 home)
    {
        if (spider.Current == Spider.State.Swarming)
            return true;
        if (spider.InNest)
        {
            float k1 = NestK(next);
            return k1 < nestLeash || k1 <= NestK(pos);
        }
        var d1 = next - home; d1.y = 0f;
        var d0 = pos - home; d0.y = 0f;
        return d1.magnitude < loopLeash || d1.magnitude <= d0.magnitude;
    }

    public float NestK(Vector3 world)
    {
        var p = transform.InverseTransformPoint(world);
        return new Vector2((p.x - nestCenter.x) / nestRadii.x, (p.z - nestCenter.y) / nestRadii.y).magnitude;
    }

    /// <summary>Where this spider stands round the held player (spread evenly by their order).</summary>
    public Vector3 SlotFor(Spider spider, Vector3 feet)
    {
        int index = 0, count = 0;
        foreach (var s in m_Spiders)
        {
            if (!s.Alive)
                continue;
            if (s == spider)
                index = count;
            count++;
        }
        float angle = (index + 0.5f) / Mathf.Max(1, count) * Mathf.PI * 2f + 0.7f;
        float r = 0.75f + spider.Size * 0.35f;
        return feet + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
    }

    // ---------------------------------------------------------------- spit and bites

    /// <summary>Whether a spider may spit now: at most two gobs a second and a half, and it must see the player.</summary>
    public bool MaySpit(Vector3 mouth, Vector3 head)
    {
        if (m_Fainting || PlayerFrozen || Time.time - m_LastSpit < 0.8f)
            return false;
        m_SpitTimes.RemoveAll(t => Time.time - t > 1.6f);
        if (m_SpitTimes.Count >= 2)
            return false;
        var chest = head + Vector3.down * 0.45f;
        var d = chest - mouth;
        foreach (var h in Physics.RaycastAll(mouth, d.normalized, d.magnitude - 0.3f, ~0, QueryTriggerInteraction.Ignore))
            if (h.collider.GetComponentInParent<Spider>() == null && !IsPlayer(h.collider))
                return false;
        return true;
    }

    public void Spit(Vector3 mouth, Vector3 target, float size)
    {
        m_LastSpit = Time.time;
        m_SpitTimes.Add(Time.time);
        SpiderSpit.Launch(this, spitMaterial, spitWebMaterial, mouth, target, size);
    }

    /// <summary>A point touches the player: a capsule from just above the head down to the knees.</summary>
    public bool PlayerTouches(Vector3 p, float radius)
    {
        var top = Head + Vector3.up * 0.05f;
        var bottom = Head + Vector3.down * 1.2f;
        var seg = bottom - top;
        float t = Mathf.Clamp01(Vector3.Dot(p - top, seg) / seg.sqrMagnitude);
        return (top + seg * t - p).sqrMagnitude < (0.26f + radius) * (0.26f + radius);
    }

    public bool IsPlayer(Collider c)
    {
        return c is CharacterController || c.gameObject.layer == 2;
    }

    public void Webbed(Vector3 at, Vector3 velocity) => Hit();

    public void Bitten(Vector3 from) => Hit();

    void Hit()
    {
        if (m_Fainting || webbed == null)
            return;
        if (m_Intro == null)
            m_Intro = FindAnyObjectByType<IntroSequence>();
        if (m_Intro != null && !m_Intro.InDungeon)
            return;
        int result = webbed.Hit();
        Sound2D(webHit, 0.9f);
        if (result == 1 && !m_ToldSlow)
        {
            m_ToldSlow = true;
            Thought(slowedText, 4f);
        }
        else if (result == 2)
            Thought(frozenText, 2f);
    }

    public void SpitBurst(Vector3 at, bool wall)
    {
        if (m_Puff == null)
        {
            m_Puff = Wand.CreateSparks("SpitPuff", spitMaterial, 200);
            m_Puff.transform.SetParent(transform, false);
            var main = m_Puff.main;
            main.gravityModifier = 0.3f;
        }
        for (int i = 0; i < (wall ? 14 : 6); i++)
            m_Puff.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = Random.onUnitSphere * Random.Range(0.3f, 1.2f),
                startSize = Random.Range(0.02f, 0.05f),
                startLifetime = Random.Range(0.3f, 0.7f),
                startColor = new Color(0.8f, 0.9f, 0.8f, 0.7f)
            }, 1);
    }

    public void Killed(Spider spider, Vector3 at) => Embers(spider.transform.position, spider.Size, 40);

    /// <summary>Burnt but still alive: a smaller burst of sparks.</summary>
    public void Scorched(Spider spider) => Embers(spider.transform.position, spider.Size, 16);

    public void Killed(Vector3 at, float size) => Embers(at, size, 90);

    public void Scorched(Vector3 at, float size) => Embers(at, size, 40);

    /// <summary>The queen calls spiderlings down out of the hollow: they land under it and hunt at once.</summary>
    public void CallSpiderlings(int count)
    {
        if (loopSpider == null)
            return;
        for (int i = 0; i < count; i++)
        {
            var r = Random.insideUnitCircle * 1.2f;
            var at = transform.TransformPoint(queenHome + new Vector3(r.x, 0f, r.y));
            var spider = Instantiate(loopSpider, at, Quaternion.identity, transform);
            spider.name = "QueenSpiderling_" + m_Spiders.Count;
            spider.Init(this, true, at, at - (Head - at).normalized);
            m_Spiders.Add(spider);
        }
    }

    void Embers(Vector3 at, float size, int count)
    {
        if (m_Embers == null)
        {
            m_Embers = Wand.CreateSparks("SpiderEmbers", null, 400);
            m_Embers.transform.SetParent(transform, false);
            var main = m_Embers.main;
            main.gravityModifier = -0.15f;
        }
        var c = at + Vector3.up * size * 0.15f;
        for (int i = 0; i < count; i++)
            m_Embers.Emit(new ParticleSystem.EmitParams
            {
                position = c + Random.insideUnitSphere * size * 0.35f,
                velocity = Random.insideUnitSphere * 0.6f + Vector3.up * Random.Range(0.3f, 1.2f),
                startSize = Random.Range(0.03f, 0.1f) * Mathf.Min(size, 1.5f),
                startLifetime = Random.Range(0.4f, 1.3f),
                startColor = Color.Lerp(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.85f, 0.4f), Random.value) * 0.6f
            }, 1);
    }

    // ---------------------------------------------------------------- caught: the health bar runs down

    PlayerHealth Health
    {
        get
        {
            if (m_Health == null)
            {
                m_Health = PlayerHealth.Instance;
                if (m_Health != null)
                    m_Health.Died += OnDied;
            }
            return m_Health;
        }
    }

    /// <summary>Spiders all round the held player: they keep them held and bite; health runs down while any is close.</summary>
    void BeginCaught()
    {
        webbed.Caught = true;
        var h = Health;
        if (h != null && !m_HealthShown)
        {
            if (h.IsDead)
                h.Restore();
            h.SetActive(true);
            m_HealthShown = true;
        }
        if (!m_ToldCaught)
        {
            m_ToldCaught = true;
            Thought(caughtText, 3f);
        }
    }

    /// <summary>Health goes as fast as there are spiders on the player; none left close = free.</summary>
    void Feed(int close, float drain)
    {
        if (close <= 0)
        {
            webbed.Caught = false; // PlayerWebbed lets go
            Thought(freeText, 2f);
            return;
        }
        var h = Health;
        if (h != null)
            h.Hurt(drain * Time.deltaTime, PlayerHealth.Blow.Burning);
        else
            StartCoroutine(Faint()); // no health bar in this scene: as before
    }

    void Recover()
    {
        var h = Health;
        if (h == null)
        {
            m_HealthShown = false;
            return;
        }
        if (BossFight)
        {
            m_HealthShown = false; // the queen keeps the bar up, and nothing heals in her fight
            return;
        }
        h.Heal(healPerSecond * Time.deltaTime);
        if (h.Fraction >= 0.999f)
        {
            h.SetActive(false);
            m_HealthShown = false;
        }
    }

    void OnDied()
    {
        // the bar is shared with room 3: only a death while the spiders hold the player is ours
        if (!m_Fainting && webbed != null && (webbed.Caught || BossFight))
        {
            if (BossFight)
                m_CaughtInNest = true; // wake by the burnt web
            StartCoroutine(Faint());
        }
    }

    void OnDestroy()
    {
        if (m_Health != null)
            m_Health.Died -= OnDied;
    }

    // ---------------------------------------------------------------- losing

    IEnumerator Faint()
    {
        m_Fainting = true;
        var cameTo = cameToText;
        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearMessages();
            GameHUD.Instance.ShowMessage(faintText, 2.5f, GameHUD.MessageStyle.Thought);
        }
        if (m_Intro == null)
            m_Intro = FindAnyObjectByType<IntroSequence>();
        if (m_Intro != null && m_Intro.InDungeon)
        {
            // the nest's spiders: wake by the burnt web; only the loop's ones: back at the start of the cave
            bool nest = m_CaughtInNest;
            var at = nest ? wakePoint : caveStart;
            var facing = nest ? wakeForward : caveStartForward;
            yield return m_Intro.Faint(faintSeconds, darkSeconds, wakeSeconds,
                () => new Pose(transform.TransformPoint(at), Quaternion.LookRotation(transform.TransformDirection(facing))), ResetFight);
            if (!nest)
                cameTo = cameToCaveText;
        }
        else
        {
            ResetFight();
            yield return new WaitForSeconds(1f);
        }
        var health = Health;
        if (health != null)
        {
            health.Restore();
            health.SetActive(false);
        }
        m_HealthShown = false;
        Thought(cameTo, 6f);
        m_Fainting = false;
    }

    /// <summary>
    /// Skipping the cave (RoomSkipper): the spiders are gone, their eggs lie burst, the queen lies dead with her book
    /// waiting on her chest. The cracked wall still stands, as after a fight in which she never rammed it (thrown rocks
    /// break it), or is broken open already (breakWall).
    /// </summary>
    public void SkipNow(bool breakWall)
    {
        m_Fainting = false;
        m_NestCleared = true;
        BossFight = false;
        if (webbed != null)
            webbed.Clear();
        foreach (var s in m_Spiders)
            if (s != null)
                Destroy(s.gameObject);
        m_Spiders.Clear();
        foreach (var spit in GetComponentsInChildren<SpiderSpit>())
            Destroy(spit.gameObject);
        if (nest != null)
            nest.SkipNow();
        foreach (var egg in GetComponentsInChildren<SpiderEgg>(true))
            if (egg.Proximity || egg.HasSpider)
                egg.Spent();
        if (queen != null)
            queen.SkipDead(this, transform.TransformPoint(queenHome));
        var wall = GetComponentInChildren<QueenWall>(true);
        if (wall == null)
            wall = FindAnyObjectByType<QueenWall>(FindObjectsInactive.Include);
        if (wall != null && breakWall)
            wall.BreakNow();
        else if (wall != null)
            wall.OpenForRocks();
        var h = PlayerHealth.Instance;
        if (h != null)
        {
            h.Restore();
            h.SetActive(false);
        }
    }

    void ResetFight()
    {
        if (webbed != null)
            webbed.Clear();
        foreach (var s in m_Spiders)
            s.SendHome();
        foreach (var spit in GetComponentsInChildren<SpiderSpit>())
            Destroy(spit.gameObject);
        if (nest != null)
            nest.Paused = true;
        if (queen != null)
            queen.ResetFight();
        BossFight = false;
    }

    // ---------------------------------------------------------------- sound

    public AudioClip Attack => attacks != null && attacks.Length > 0 ? attacks[Random.Range(0, attacks.Length)] : null;
    public AudioClip Screech => screech;
    public AudioClip AttackLoud => attacks != null && attacks.Length > 0 ? attacks[0] : null;
    public AudioClip WebHit => webHit;
    public AudioClip QueenAppear => queenAppear;
    public CaveMusic Music => music;

    /// <summary>A looping source of footsteps on this spider (silent until <see cref="Steps"/> turns it up).</summary>
    public AudioSource MakeSteps(GameObject owner, float pitch, float maxDistance)
    {
        if (walkLoop == null)
            return null;
        var go = new GameObject("Steps");
        go.transform.SetParent(owner.transform, false);
        var s = go.AddComponent<AudioSource>();
        s.clip = walkLoop;
        s.loop = true;
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = maxDistance * 0.12f;
        s.maxDistance = maxDistance;
        s.pitch = pitch;
        s.volume = 0f;
        s.playOnAwake = false;
        s.time = Random.Range(0f, walkLoop.length * 0.9f);
        return s;
    }

    /// <summary>Footsteps as loud as the spider is fast (0: still).</summary>
    public static void Steps(AudioSource steps, float loudness, float dt)
    {
        if (steps == null)
            return;
        steps.volume = Mathf.MoveTowards(steps.volume, Mathf.Clamp01(loudness), dt * 3f);
        if (steps.volume > 0.01f && !steps.isPlaying)
            steps.Play();
        else if (steps.volume <= 0.01f && steps.isPlaying)
            steps.Pause();
    }

    public void Sound(AudioSource source, AudioClip clip, float volume, float pitch)
    {
        if (source == null || clip == null)
            return;
        source.pitch = pitch * Random.Range(0.94f, 1.06f);
        source.PlayOneShot(clip, volume);
    }

    public void Sound(AudioSource source, AudioClip clip, float volume)
    {
        if (source == null || clip == null)
            return;
        source.pitch = Random.Range(0.9f, 1.1f);
        source.PlayOneShot(clip, volume);
    }

    void Sound2D(AudioClip clip, float volume)
    {
        if (clip != null && m_Camera != null)
            AudioSource.PlayClipAtPoint(clip, m_Camera.transform.position, volume);
    }

    void Thought(string text, float seconds)
    {
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(text))
            GameHUD.Instance.ShowMessage(text, seconds, GameHUD.MessageStyle.Thought);
    }

    /// <summary>For tests: the spiders alive now.</summary>
    public int AliveCount
    {
        get
        {
            int n = 0;
            foreach (var s in m_Spiders)
                if (s.Alive) n++;
            return n;
        }
    }
}
