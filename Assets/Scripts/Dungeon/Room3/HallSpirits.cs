using System.Collections;
using UnityEngine;

/// <summary>
/// The ambush in room 3's hall. When the player steps into the hall the three summoning circles under the vault light
/// up one after another, each in its beast's colour (<see cref="HallChandelier"/>), then every orb on the shelves wakes with a faint glow
/// (<see cref="HallOrbGlow"/>); a dark spot gathers under each circle and takes the shape of a dark
/// spirit (<see cref="ShadowSpirit"/>). They lap the whole hall, each on its own lane, and attack in turn, one every
/// <see cref="AttackInterval"/> seconds (all take the same time for a lap, so each comes once a lap): the crow and the
/// owl with their claws, the dragon with green fire that keeps burning on the floor. The player has a health bar
/// (<see cref="PlayerHealth"/>); at zero they faint, the fight starts over and they come to at the entrance.
/// Lumos drives a spirit off for a moment; Incendio burns it, and where it burst a heap of ash settles on the floor
/// (<see cref="SpiritAsh"/>), smouldering in the spirit's colour: carried with Leviosa into the bowl of the pillar under
/// its chandelier, it lets that bowl burn with the spirit's words (<see cref="Brazier"/>, <see cref="FlameWords"/>).
/// Positions are local to the room (its parent), so it works wherever the dungeon is put.
/// </summary>
public class HallSpirits : MonoBehaviour
{
    [SerializeField] private HallChandelier[] chandeliers;
    [Tooltip("In the order they attack.")]
    [SerializeField] private ShadowSpirit[] spirits;
    [Tooltip("One heap per spirit, in the same order (hidden until it burns).")]
    [SerializeField] private SpiritAsh[] ashes;
    [SerializeField] private HallOrbGlow orbGlow;
    [SerializeField] private PlayerHealth health;

    [Header("The hall (local to the room)")]
    [Tooltip("The player is in the hall once the head is inside this box.")]
    [SerializeField] private Bounds hall = new Bounds(new Vector3(0f, 7.6f, 20.6f), new Vector3(13.6f, 15.2f, 38.8f));
    [Tooltip("The ambush starts only once the head crosses this line along the hall (local z): the first pillar's.")]
    [SerializeField] private float startLine = 7.3f;
    [Tooltip("The first pillar (optional): its line is used instead of startLine.")]
    [SerializeField] private Transform firstPillar;
    [Tooltip("Where the spirits may fly.")]
    [SerializeField] private Bounds fly = new Bounds(new Vector3(0f, 7.6f, 20f), new Vector3(12.4f, 12.8f, 38f));
    [Tooltip("The lanes: their middle along the hall (z) and half the length of their straights.")]
    [SerializeField] private float laneZ = 20f;
    [SerializeField] private float laneHalf = 13f;
    [Tooltip("Every spirit takes this long for a lap.")]
    [SerializeField] private float lapSeconds = 15f;
    [Tooltip("Where the ash may lie (x, z: half sizes around the hall's middle), so the words are never under a wall.")]
    [SerializeField] private Vector2 ashHalf = new Vector2(5.6f, 18f);
    [SerializeField] private float ashGap = 1.2f;
    [Tooltip("Where the player comes to after fainting (local), facing into the hall.")]
    [SerializeField] private Vector3 wakePoint = new Vector3(0f, 0f, -1.2f);

    [Header("Timing (s)")]
    [SerializeField] private float firstDelay = 0.8f;
    [SerializeField] private float igniteGap = 1.5f;
    [SerializeField] private float formDelay = 1.6f;
    [SerializeField] private float spawnGap = 1.1f;
    [Tooltip("After the first spirit has formed, before the first attack.")]
    [SerializeField] private float firstAttack = 3f;

    [Header("Blows")]
    [SerializeField] private float clawDamage = 20f;
    [SerializeField] private AudioClip clawClip;
    [SerializeField] private AudioSource voice;

    [Header("Fainting")]
    [SerializeField] private float faintSeconds = 1.8f;
    [SerializeField] private float darkSeconds = 2f;
    [SerializeField] private float wakeSeconds = 1.6f;

    [Header("Burst")]
    [Tooltip("A brief fiery flash where a spirit burns (a room light, off otherwise).")]
    [SerializeField] private Room3LocalLight flash;

    [Header("Texts (Hebrew)")]
    [SerializeField] private string task = "השמידו את רוחות האופל";
    [SerializeField] private string lightsUp = "מעגלי הקסם נדלקים מעצמם...";
    [SerializeField] private string formed = "משהו אפל מתעצב בתוך האור... רוחות!";
    [SerializeField] private string firstHit = "הטפרים שלהן חדים... אש אולי תשרוף אותן.";
    [SerializeField] private string firstFire = "אש ירוקה! צריך לזוז ממנה!";
    [SerializeField] private string firstFled = "האור מבריח אותן, אבל רק לרגע.";
    [SerializeField] private string oneBurnt = "היא התפוררה לאפר!";
    [SerializeField] private string allBurnt = "שלוש ערימות אפר, ועדיין לוחשות בצבעי הרוחות... ובראשי העמודים שמתחת למעגלים מחכות שלוש קערות ריקות.";
    [SerializeField] private string fainting = "אין לי יותר כוח...";
    [SerializeField] private string cameTo = "התעוררתי בכניסה... הרוחות חזרו אל המעגלים. הפעם אהיה מהיר יותר.";
    [SerializeField] private float thoughtSeconds = 4.5f;
    [Tooltip("The ash line is only a hint: said this long after the last spirit burns (s, after the sky's own line) if no ash has been lifted yet.")]
    [SerializeField] private float ashHintAfter = 30f;

    const string TaskId = "r3_spirits";

    bool m_Started, m_Hit, m_Fled, m_Fire, m_Fainting, m_Fove;
    int m_Burnt, m_Turn;
    float m_NextAttack;
    Coroutine m_Sequence, m_Hint;
    IntroSequence m_Intro;

    public bool Started => m_Started;
    public bool AllBurnt => spirits != null && m_Burnt >= spirits.Length;
    /// <summary>One attack every this many seconds: each spirit once a lap.</summary>
    public float AttackInterval => lapSeconds / Mathf.Max(1, spirits.Length);
    /// <summary>All the spirits are ash.</summary>
    public event System.Action Cleared;
    /// <summary>The last summoning circle is alight: the spirits are about to be called up.</summary>
    public event System.Action Summoning;

    Transform Room => transform.parent != null ? transform.parent : transform;

    float StartLine => firstPillar != null ? Room.InverseTransformPoint(firstPillar.position).z : startLine;

    void Awake()
    {
        for (int i = 0; i < spirits.Length; i++)
        {
            var s = spirits[i];
            if (s == null)
                continue;
            s.Setup(Room, fly, laneZ, laneHalf, lapSeconds, i % 2 == 0 ? 1f : -1f);
            s.Formed += OnFormed;
            s.Died += OnDied;
            s.HitPlayer += OnHit;
            s.Fled += OnFled;
        }
        foreach (var a in ashes)
            if (a != null)
                a.gameObject.SetActive(false);
        if (health != null)
            health.Died += OnPlayerDied;
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam == null || m_Fainting)
            return;
        var head = Room.InverseTransformPoint(cam.transform.position);
        bool inside = hall.Contains(head);
        // The fight fills the view with fire and smoke: the edges of the lenses get drawn coarser meanwhile.
        bool fove = m_Started && inside && !AllBurnt;
        if (fove != m_Fove)
        {
            m_Fove = fove;
            FoveatedRendering.Strong = fove;
        }
        if (!m_Started && inside && head.z >= StartLine - 0.4f)
        {
            m_Started = true;
            m_Sequence = StartCoroutine(Sequence());
        }
        if (m_Started && m_NextAttack > 0f && Time.time >= m_NextAttack && !AllBurnt)
        {
            if (!inside)
                m_NextAttack = Time.time + 0.5f; // they wait for the player to come back in
            else
                SendNext();
        }
    }

    IEnumerator Sequence()
    {
        Task();
        yield return new WaitForSeconds(firstDelay);
        Thought(lightsUp);
        foreach (var c in chandeliers)
        {
            if (c != null)
                c.Ignite();
            yield return new WaitForSeconds(igniteGap);
        }
        Summoning?.Invoke();
        if (orbGlow != null)
            orbGlow.Wake();
        yield return new WaitForSeconds(formDelay);
        for (int i = 0; i < spirits.Length; i++)
        {
            if (spirits[i] != null && chandeliers.Length > 0)
            {
                var c = chandeliers[Mathf.Min(i, chandeliers.Length - 1)];
                spirits[i].Begin(c.Heart);
                c.Shake(0.4f);
            }
            yield return new WaitForSeconds(spawnGap);
        }
        m_Sequence = null;
    }

    void OnFormed(ShadowSpirit s)
    {
        int i = System.Array.IndexOf(spirits, s);
        if (i >= 0 && i < chandeliers.Length && chandeliers[i] != null)
            chandeliers[i].Shake(1f);
        if (i == 0)
        {
            Thought(formed);
            if (health != null)
            {
                health.Restore();
                health.SetActive(true);
            }
        }
        if (m_NextAttack <= 0f)
            m_NextAttack = Time.time + firstAttack;
    }

    /// <summary>The next spirit in turn goes at the player; the next attack comes one interval later.</summary>
    void SendNext()
    {
        int n = spirits.Length;
        for (int k = 0; k < n; k++)
        {
            var s = spirits[(m_Turn + k) % n];
            if (s == null || !s.CanAttack)
                continue;
            s.Attack();
            m_Turn = (m_Turn + k + 1) % n;
            if (s.BreathesFire && !m_Fire)
            {
                m_Fire = true;
                Thought(firstFire, 3f);
            }
            m_NextAttack += AttackInterval;
            if (m_NextAttack < Time.time)
                m_NextAttack = Time.time + AttackInterval * 0.5f;
            return;
        }
        // Nobody is free (all forming, fleeing or busy): try again in a moment.
        m_NextAttack = Time.time + 0.4f;
    }

    void OnHit(ShadowSpirit s)
    {
        if (voice != null && clawClip != null)
            voice.PlayOneShot(clawClip, 1f);
        if (health != null)
            health.Hurt(clawDamage, PlayerHealth.Blow.Claws);
        if (!m_Hit)
        {
            m_Hit = true;
            Thought(firstHit, 5f);
        }
    }

    void OnFled(ShadowSpirit s)
    {
        if (m_Fled)
            return;
        m_Fled = true;
        Thought(firstFled);
    }

    void OnDied(ShadowSpirit s, Vector3 where)
    {
        m_Burnt++;
        int i = System.Array.IndexOf(spirits, s);
        if (flash != null)
            StartCoroutine(Flash(where));
        if (i >= 0 && i < ashes.Length && ashes[i] != null)
            StartCoroutine(Settle(ashes[i], where));
        if (AllBurnt)
        {
            if (GameHUD.Instance != null && GameHUD.Instance.HasObjective(TaskId))
                GameHUD.Instance.CompleteObjective(TaskId);
            m_Hint = StartCoroutine(AshHint());
            if (health != null)
                health.SetActive(false);
            Cleared?.Invoke();
        }
        else
            Thought(oneBurnt, 3f);
    }

    /// <summary>The ash line, only for a player who doesn't think of lifting the ash himself.</summary>
    IEnumerator AshHint()
    {
        float until = Time.time + ashHintAfter;
        while (Time.time < until)
        {
            if (AshTouched())
            {
                m_Hint = null;
                yield break;
            }
            yield return null;
        }
        m_Hint = null;
        Thought(allBurnt, 7f);
    }

    bool AshTouched()
    {
        foreach (var a in ashes)
            if (a != null && (a.WasLifted || a.IsPoured))
                return true;
        return false;
    }

    // ---------------------------------------------------------------- losing

    void OnPlayerDied()
    {
        // the health bar is shared (the spider nest uses it too): only a death in this hall is ours
        var cam = Camera.main;
        if (cam == null || !hall.Contains(Room.InverseTransformPoint(cam.transform.position)))
            return;
        if (!m_Fainting)
            StartCoroutine(Faint());
    }

    IEnumerator Faint()
    {
        m_Fainting = true;
        m_NextAttack = 0f;
        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearMessages();
            GameHUD.Instance.ShowMessage(fainting, 2.5f, GameHUD.MessageStyle.Thought);
        }
        if (m_Intro == null)
            m_Intro = FindAnyObjectByType<IntroSequence>();
        if (m_Intro != null && m_Intro.InDungeon)
            yield return m_Intro.Faint(faintSeconds, darkSeconds, wakeSeconds, () =>
                new Pose(Room.TransformPoint(wakePoint), Room.rotation), ResetFight);
        else
        {
            ResetFight();
            yield return new WaitForSeconds(1f);
        }
        if (health != null)
            health.Restore();
        Thought(cameTo, 5f);
        m_Fainting = false;
    }

    /// <summary>Everything as before the player first stepped in: dark chandeliers, no spirits, no ash.</summary>
    void ResetFight()
    {
        if (m_Sequence != null)
        {
            StopCoroutine(m_Sequence);
            m_Sequence = null;
        }
        if (m_Hint != null)
        {
            StopCoroutine(m_Hint);
            m_Hint = null;
        }
        foreach (var s in spirits)
            if (s != null)
                s.ResetSpirit();
        foreach (var c in chandeliers)
            if (c != null)
                c.Extinguish();
        foreach (var a in ashes)
            if (a != null)
                a.ResetAsh();
        if (orbGlow != null)
            orbGlow.Sleep();
        if (flash != null)
            flash.Target = 0f;
        if (health != null)
            health.SetActive(false);
        m_Started = false;
        m_Burnt = 0;
        m_Turn = 0;
        m_NextAttack = 0f;
    }

    // ---------------------------------------------------------------- ash

    IEnumerator Flash(Vector3 at)
    {
        flash.transform.position = at;
        flash.Target = 1f;
        yield return new WaitForSeconds(0.35f);
        flash.Target = 0f;
    }

    /// <summary>The ash falls to the floor under where the spirit burst, kept inside the hall and apart from the others.</summary>
    IEnumerator Settle(SpiritAsh ash, Vector3 where)
    {
        yield return new WaitForSeconds(0.7f);
        var local = Room.InverseTransformPoint(where);
        var mid = hall.center;
        local.x = Mathf.Clamp(local.x, mid.x - ashHalf.x, mid.x + ashHalf.x);
        local.z = Mathf.Clamp(local.z, mid.z - ashHalf.y, mid.z + ashHalf.y);
        local.y = 0f;
        for (int pass = 0; pass < 4; pass++)
            foreach (var other in ashes)
            {
                if (other == null || other == ash || !other.gameObject.activeSelf)
                    continue;
                var o = Room.InverseTransformPoint(other.transform.position);
                o.y = 0f;
                var d = local - o;
                if (d.magnitude >= ashGap)
                    continue;
                var push = d.sqrMagnitude > 1e-4f ? d.normalized : new Vector3(Mathf.Sign(mid.x - local.x + 0.01f), 0f, 0f);
                local = o + push * ashGap;
                local.x = Mathf.Clamp(local.x, mid.x - ashHalf.x, mid.x + ashHalf.x);
                local.z = Mathf.Clamp(local.z, mid.z - ashHalf.y, mid.z + ashHalf.y);
            }
        var cam = Camera.main;
        var from = cam != null ? cam.transform.position : Room.TransformPoint(new Vector3(0f, 1.6f, 0f));
        ash.Appear(Room.TransformPoint(local), from);
    }

    void Thought(string text, float seconds = -1f)
    {
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(text))
            GameHUD.Instance.ShowMessage(text, seconds < 0f ? thoughtSeconds : seconds, GameHUD.MessageStyle.Thought);
    }

    void Task()
    {
        if (GameHUD.Instance != null && !GameHUD.Instance.HasObjective(TaskId))
            GameHUD.Instance.AddObjective(TaskId, task, GameHUD.PriorityRoom);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = Room.localToWorldMatrix;
        Gizmos.color = new Color(0.3f, 1f, 0.8f, 0.6f);
        Gizmos.DrawWireCube(hall.center, hall.size);
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
        Gizmos.DrawWireCube(fly.center, fly.size);
    }
}
