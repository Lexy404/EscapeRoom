using UnityEngine;

/// <summary>
/// The cracked wall at the far end of the nest, in front of the way on: a slab of rock already cut into chunks (their
/// seams are where it will split). The queen rams it (<see cref="Hit"/>): each time chunks sink in, more seams glow
/// and dust pours; at the last hit the chunks fly into the passage behind it and the light floods out.
/// If the queen dies before her rams bring it down, rocks thrown at it with Leviosa crack it the same way
/// (<see cref="OpenForRocks"/>), with a hint after a while.
/// Its transform sits at the middle of the front face, forward = out of the wall (into the nest).
/// </summary>
public class QueenWall : MonoBehaviour
{
    [SerializeField] private Transform[] chunks;
    [Tooltip("Glowing seams between the chunks; each shows from the hit given in crackStage (1 or 2).")]
    [SerializeField] private GameObject[] stageCracks;
    [SerializeField] private int[] crackStage;
    [Tooltip("What goes when it breaks: the old crack, its light shafts.")]
    [SerializeField] private GameObject[] goneWhenBroken;
    [Tooltip("Where each chunk lies once the wall is broken (this object's space): to the sides of the hall, off the way to the doors.")]
    [SerializeField] private Vector3[] restPositions;
    [SerializeField] private Quaternion[] restRotations;
    [Tooltip("Smaller pieces, hidden until it breaks: they fly back into the lair, to both sides of the opening.")]
    [SerializeField] private Transform[] debris;
    [SerializeField] private Vector3[] debrisPositions;
    [SerializeField] private Quaternion[] debrisRotations;
    [SerializeField] private Vector2 size = new Vector2(4.6f, 3.8f);
    [SerializeField] private int hitsToBreak = 3;
    [SerializeField] private Color dustColor = new Color(0.55f, 0.5f, 0.44f, 0.6f);
    [Tooltip("Room 2's falling ceiling: its stone slams (with its crack and roar, made by DungeonSounds).")]
    [SerializeField] private AudioClip[] slams;
    [Tooltip("Rocks each ram knocks loose (hidden until then): from the ceiling over the nest's end and out of the wall.")]
    [SerializeField] private QueenRock[] rocks;
    [Tooltip("Where they come down from the ceiling (this object's space).")]
    [SerializeField] private Vector3[] ceilingDrops;
    [Tooltip("At most this many come down at each ram (one or more, the last ram one more).")]
    [SerializeField] private int rocksPerHit = 2;
    [Header("After the queen (if her rams have not brought it down)")]
    [Tooltip("Shown once if the wall still stands this long after she died.")]
    [SerializeField] private float hintAfter = 15f;
    [SerializeField] private string hintText = "מאחורי הסדק יש משהו... איך אפשר לשבור אותו?";
    [SerializeField] private string brokeText = "הקיר נפרץ! יש שם מעבר.";

    ParticleSystem m_Dust;
    AudioSource m_Audio;
    AudioClip m_Crack, m_Roar, m_BigRoar;
    int m_NextDrop;
    AudioSource m_ImpactAudio;

    public int Hits { get; private set; }
    /// <summary>The queen is dead and the wall still stands: thrown rocks crack it (each one a hit).</summary>
    public bool OpenToRocks { get; private set; }
    float m_OpenedAt;
    bool m_Hinted;
    public bool Broken { get; private set; }
    public event System.Action<QueenWall> WasHit, BrokeOpen;

    public Vector3 Center => transform.position;
    public Vector3 Normal => transform.forward;

    /// <summary>A point (on the ground) is this close to the wall's face and in front of it.</summary>
    public bool Near(Vector3 p, float reach)
    {
        var local = transform.InverseTransformPoint(p);
        return local.z < reach && local.z > -1.5f && Mathf.Abs(local.x) < size.x * 0.5f + 0.6f;
    }

    /// <summary>A point on the rock close round the slab (where her body meets the wall when she rams it askew).</summary>
    public bool Around(Vector3 p)
    {
        var local = transform.InverseTransformPoint(p);
        return local.z < 2.5f && local.z > -1.5f && Mathf.Abs(local.x) < size.x * 0.5f + 2f;
    }

    void Awake()
    {
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 3f;
        m_Audio.maxDistance = 45f;
        m_Audio.playOnAwake = false;
        // as room 2's ceiling coming down
        m_Crack = DungeonSounds.StoneCrack(8);
        m_Roar = DungeonSounds.Collapse(1.4f, 5);
        m_BigRoar = DungeonSounds.Collapse(2.6f, 9);
        if (ceilingDrops != null)
            m_NextDrop = Random.Range(0, Mathf.Max(1, ceilingDrops.Length));
    }

    public void Hit()
    {
        if (Broken)
            return;
        Hits++;
        bool last = Hits >= hitsToBreak;
        Dust(last ? 160 : 70);
        m_Audio.PlayOneShot(m_Crack, 1f);
        if (slams != null && slams.Length > 0)
            m_Audio.PlayOneShot(slams[Random.Range(0, slams.Length)], 1f);
        m_Audio.PlayOneShot(last ? m_BigRoar : m_Roar, last ? 1f : 0.8f);
        // rammed: rocks come down (not when it is the player's rocks breaking it)
        if (!OpenToRocks)
            DropRocks(last ? rocksPerHit + 1 : Random.Range(1, rocksPerHit + 1));
        if (Wand.Instance != null)
            Wand.Instance.Haptic(0.6f, 0.35f);
        if (Hits >= hitsToBreak)
        {
            Break();
            return;
        }
        // the chunks give: they sink in a little, some tilt
        foreach (var c in chunks)
        {
            if (c == null)
                continue;
            c.localPosition += new Vector3(0f, 0f, -Random.Range(0.005f, 0.03f));
            c.localRotation *= Quaternion.Euler(Random.Range(-1.5f, 1.5f), Random.Range(-1.5f, 1.5f), Random.Range(-1f, 1f));
        }
        if (stageCracks != null)
            for (int i = 0; i < stageCracks.Length; i++)
                if (stageCracks[i] != null)
                    stageCracks[i].SetActive(crackStage != null && i < crackStage.Length && crackStage[i] <= Hits);
        WasHit?.Invoke(this);
    }

    /// <summary>The queen died with the wall standing: from now on rocks thrown at it crack it, and some lie ready.</summary>
    public void OpenForRocks()
    {
        if (Broken || OpenToRocks)
            return;
        OpenToRocks = true;
        m_OpenedAt = Time.time;
        // enough rocks lying about to finish it (and one spare)
        int lying = 0;
        if (rocks != null)
            foreach (var r in rocks)
                if (r != null && r.Landed && r.Free)
                    lying++;
        int need = hitsToBreak - Hits + 1 - lying;
        if (need > 0)
            DropRocks(need);
    }

    /// <summary>A thrown rock struck the wall (or the rock right round it).</summary>
    public void RockHit(Vector3 point)
    {
        if (!OpenToRocks || Broken || !Around(point))
            return;
        Hit();
        if (Broken)
            Say(brokeText, 4f);
    }

    void Update()
    {
        if (OpenToRocks && !Broken && !m_Hinted && Time.time - m_OpenedAt > hintAfter)
        {
            m_Hinted = true;
            Say(hintText, 6f);
        }
    }

    static void Say(string text, float seconds)
    {
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(text))
            GameHUD.Instance.ShowMessage(text, seconds, GameHUD.MessageStyle.Thought);
    }

    /// <summary>Breaks it open now (the last ram, or the last rock thrown at it).</summary>
    public void Break()
    {
        if (Broken)
            return;
        Broken = true;
        if (stageCracks != null)
            foreach (var s in stageCracks)
                if (s != null)
                    s.SetActive(false);
        if (goneWhenBroken != null)
            foreach (var g in goneWhenBroken)
                if (g != null)
                    g.SetActive(false);
        for (int i = 0; i < chunks.Length; i++)
            if (chunks[i] != null && i < restPositions.Length)
                StartCoroutine(FlyOut(chunks[i], restPositions[i], restRotations[i]));
        for (int i = 0; i < debris.Length; i++)
        {
            debris[i].gameObject.SetActive(true);
            StartCoroutine(FlyOut(debris[i], debrisPositions[i], debrisRotations[i]));
        }
        Dust(220);
        BrokeOpen?.Invoke(this);
    }

    /// <summary>
    /// A chunk is blown into the hall and comes down on its place at the side, tumbling, with a thud and dust. Flown by
    /// hand, not by physics: loose chunks piled up in the opening and under the doors' leaves.
    /// </summary>
    System.Collections.IEnumerator FlyOut(Transform chunk, Vector3 to, Quaternion rest)
    {
        var col = chunk.GetComponent<Collider>();
        if (col != null)
            col.enabled = false; // it must not push the player or the queen on its way
        var from = chunk.localPosition;
        var fromRot = chunk.localRotation;
        float time = 0.75f + 0.07f * Vector3.Distance(from, to) + Random.Range(0f, 0.2f);
        float arc = Random.Range(0.5f, 1.3f);
        var axis = Random.onUnitSphere;
        float spin = Random.Range(200f, 420f) * (Random.value < 0.5f ? -1f : 1f);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            // through the opening first, then out to the side; down as a falling thing
            float side = k * k * k;
            var p = new Vector3(Mathf.Lerp(from.x, to.x, side), Mathf.Lerp(from.y, to.y, k * k) + arc * 4f * k * (1f - k), Mathf.Lerp(from.z, to.z, k));
            chunk.localPosition = p;
            chunk.localRotation = Quaternion.AngleAxis(spin * (1f - k), axis) * Quaternion.Slerp(fromRot, rest, k);
            yield return null;
        }
        chunk.localPosition = to;
        chunk.localRotation = rest;
        if (col != null)
            col.enabled = true;
        Dust(14, chunk.position, Vector3.up, new Vector3(1.2f, 0.3f, 0f), transform.right);
        if (slams != null && slams.Length > 0 && Random.value < 0.5f)
            AudioSource.PlayClipAtPoint(slams[Random.Range(0, slams.Length)], chunk.position, 0.7f);
    }

    /// <summary>Skipping the cave: broken open already, its chunks lying as rubble on the far side, no dust.</summary>
    public void BreakNow()
    {
        if (Broken)
            return;
        Broken = true;
        if (stageCracks != null)
            foreach (var s in stageCracks)
                if (s != null)
                    s.SetActive(false);
        if (goneWhenBroken != null)
            foreach (var g in goneWhenBroken)
                if (g != null)
                    g.SetActive(false);
        for (int i = 0; i < chunks.Length; i++)
            if (chunks[i] != null && i < restPositions.Length)
            {
                chunks[i].localPosition = restPositions[i];
                chunks[i].localRotation = restRotations[i];
            }
        for (int i = 0; i < debris.Length; i++)
        {
            debris[i].gameObject.SetActive(true);
            debris[i].localPosition = debrisPositions[i];
            debris[i].localRotation = debrisRotations[i];
        }
        BrokeOpen?.Invoke(this);
    }

    /// <summary>Knocks loose the next rocks: one out of the wall's face, the rest down from the ceiling.</summary>
    void DropRocks(int count)
    {
        for (int k = 0; k < count; k++)
        {
            var rock = NextRock(transform.position);
            if (rock == null)
                return;
            if (k == 0 || ceilingDrops == null || ceilingDrops.Length == 0)
            {
                // out of the wall, high up, tumbling forward
                var at = transform.TransformPoint(new Vector3(Random.Range(-0.3f, 0.3f) * size.x, Random.Range(0.1f, 0.35f) * size.y, 0.5f));
                rock.Fall(at, Normal * Random.Range(1.5f, 2.5f) + Vector3.up * 0.5f);
            }
            else
            {
                var at = transform.TransformPoint(ceilingDrops[m_NextDrop++ % ceilingDrops.Length]);
                rock.Fall(at, Random.insideUnitSphere * 0.3f);
            }
        }
    }

    /// <summary>
    /// The queen ran into the cave's rock (or a pillar) somewhere else: a slam and dust where she hit, and rocks come
    /// down from the ceiling just in front of it.
    /// </summary>
    public void RockSlam(Vector3 point, Vector3 runDir, int count)
    {
        if (m_ImpactAudio == null)
        {
            var go = new GameObject("ImpactAudio");
            go.transform.SetParent(transform, false);
            m_ImpactAudio = go.AddComponent<AudioSource>();
            m_ImpactAudio.spatialBlend = 1f;
            m_ImpactAudio.rolloffMode = AudioRolloffMode.Linear;
            m_ImpactAudio.minDistance = 3f;
            m_ImpactAudio.maxDistance = 45f;
            m_ImpactAudio.playOnAwake = false;
        }
        m_ImpactAudio.transform.position = point;
        if (slams != null && slams.Length > 0)
            m_ImpactAudio.PlayOneShot(slams[Random.Range(0, slams.Length)], 1f);
        m_ImpactAudio.PlayOneShot(m_Roar, 0.7f);
        if (Wand.Instance != null)
            Wand.Instance.Haptic(0.5f, 0.3f);
        runDir.y = 0f;
        runDir.Normalize();
        var side = Vector3.Cross(Vector3.up, runDir);
        Dust(70, point, -runDir, new Vector3(1.5f, 1.2f, 0f), side);
        for (int k = 0; k < count; k++)
        {
            var rock = NextRock(point);
            if (rock == null)
                return;
            // the ceiling a little way back from where she hit (in the open, not inside the rock)
            var under = point - runDir * Random.Range(1.2f, 3.2f) + side * Random.Range(-1.6f, 1.6f);
            under.y = point.y;
            var at = under + Vector3.up * 5f;
            int n = Physics.RaycastNonAlloc(under, Vector3.up, s_Hits, 12f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (s_Hits[i].distance < best && s_Hits[i].rigidbody == null)
                {
                    best = s_Hits[i].distance;
                    at = s_Hits[i].point - Vector3.up * 0.5f;
                }
            rock.Fall(at, Random.insideUnitSphere * 0.3f);
        }
    }

    static readonly RaycastHit[] s_Hits = new RaycastHit[8];

    /// <summary>A rock to drop: a hidden one while any are left, then the one lying farthest from here.</summary>
    QueenRock NextRock(Vector3 near)
    {
        if (rocks == null)
            return null;
        QueenRock far = null;
        float farDist = -1f;
        foreach (var r in rocks)
        {
            if (r == null || !r.Free)
                continue;
            if (!r.Landed)
                return r;
            float d = (r.transform.position - near).sqrMagnitude;
            if (d > farDist)
            {
                farDist = d;
                far = r;
            }
        }
        return far;
    }

    void Dust(int count) => Dust(count, transform.position, Normal, new Vector3(size.x, size.y, 0f), transform.right);

    void Dust(int count, Vector3 centre, Vector3 outward, Vector3 extent, Vector3 across)
    {
        if (m_Dust == null)
        {
            m_Dust = Wand.CreateSparks("WallDust", null, 600);
            m_Dust.transform.SetParent(transform, false);
            var main = m_Dust.main;
            main.gravityModifier = 0.15f;
        }
        for (int i = 0; i < count; i++)
        {
            var at = centre + across * Random.Range(-0.5f, 0.5f) * extent.x + Vector3.up * Random.Range(-0.4f, 0.5f) * extent.y + outward * 0.1f;
            m_Dust.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = outward * Random.Range(0.3f, 2f) + Random.insideUnitSphere * 0.6f,
                startSize = Random.Range(0.12f, 0.45f),
                startLifetime = Random.Range(1f, 2.6f),
                startColor = dustColor * Random.Range(0.6f, 1f)
            }, 1);
        }
    }
}
