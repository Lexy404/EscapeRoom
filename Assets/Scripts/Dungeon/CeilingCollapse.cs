using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// The ceiling of the passage comes down right in front of the player who wants to walk in: once the wall has opened
/// and they are close, big pieces of masonry fall and block the way, and the player clears it with Wingardium Leviosa.
/// An invisible barrier stops the player just short of the stones until there is a gap to walk through (so nobody
/// squeezes past or climbs over), then it is gone for good; they cannot walk while the stones fall. The fall
/// itself is animated, not simulated, so the pieces always end up where they stand in the prefab and always block the
/// way; after that they are ordinary <see cref="Levitatable"/> objects.
/// </summary>
public class CeilingCollapse : MonoBehaviour
{
    [System.Serializable]
    public class Piece
    {
        public Levitatable block;
        [Tooltip("Breaks off this long after the first crack (s).")]
        public float delay;
        [Tooltip("How much higher it starts (m).")]
        public float height = 2f;
        [Tooltip("...and how far to the side: the hole it comes out of is not right above its place (m).")]
        public Vector3 aside;
        [Tooltip("Turned this much when it breaks off (degrees); it turns into its place on the way down.")]
        public Vector3 turn;
    }

    [SerializeField] private SinkingWall wall;
    [SerializeField] private Piece[] pieces;
    [Tooltip("The whole ceiling; replaced by the broken one when the first piece comes off.")]
    [SerializeField] private GameObject intact;
    [SerializeField] private GameObject broken;
    [Tooltip("Stops the player just short of the stones, from the start until the way is clear.")]
    [SerializeField] private Collider keepOut;
    [SerializeField] private ParticleSystem dust;
    [SerializeField] private ParticleSystem chips;
    [Tooltip("Emitted around every piece the moment it slams down; hangs in the air after the last one.")]
    [SerializeField] private ParticleSystem impactDust;
    [Tooltip("The slams: the sound of the player's own landing, with breaking rock in it, and louder.")]
    [SerializeField] private AudioClip[] slams;

    [Tooltip("It starts when the player's head is in here (local). Ends short of the stones: nobody leaning in gets hit.")]
    [SerializeField] private Bounds near = new Bounds(new Vector3(0f, 1.3f, 7.2f), new Vector3(1.6f, 2.6f, 0.4f));

    [Header("The way is clear when a box of this size passes through somewhere (local, m)")]
    [SerializeField] private Vector3 gapFrom = new Vector3(0f, 1.15f, 7.35f);
    [SerializeField] private Vector3 gapSize = new Vector3(0.42f, 1f, 0.05f);
    [SerializeField] private float gapLength = 2.2f;
    [Tooltip("It is tried this far to both sides of the middle.")]
    [SerializeField] private float gapAside = 0.55f;

    [Header("Timing (s)")]
    [Tooltip("The way is open at least this long before the ceiling cracks.")]
    [SerializeField] private float delay = 0.4f;
    [Tooltip("Near but looking elsewhere: it waits for a look this long, then starts anyway.")]
    [SerializeField] private float waitForLook = 2.5f;
    [Tooltip("From the crack to the first stone.")]
    [SerializeField] private float crackSeconds = 0.3f;
    [Tooltip("A stone rocks this long after it lands.")]
    [SerializeField] private float settleSeconds = 0.35f;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [Tooltip("The roar under the slams: quieter than they are, or they drown in it.")]
    [SerializeField, Range(0f, 1f)] private float roarVolume = 0.5f;
    [Tooltip("Puffs of dust per piece. Big see-through puffs close to the eyes are dear on the Quest.")]
    [SerializeField] private int puffsPerPiece = 5;

    const float Gravity = 9.81f;

    AudioSource m_Audio;
    AudioClip m_Collapse, m_Crack;
    // Each slam has a source of its own: the next one pushes the ones still ringing down, so together they do not clip.
    readonly AudioSource[] m_Slams = new AudioSource[4];
    int m_Slam;
    readonly List<LocomotionProvider> m_Stopped = new List<LocomotionProvider>();

    public bool HasFallen { get; private set; }
    /// <summary>The player has cleared a way through.</summary>
    public bool IsCleared { get; private set; }
    /// <summary>Raised when the stones lie still and can be lifted.</summary>
    public event System.Action Fallen;

    void Awake()
    {
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 0.8f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 3f;
        m_Audio.maxDistance = 22f;
        // Made now, not when it falls: making them takes a moment.
        m_Crack = DungeonSounds.StoneCrack(8);
        m_Collapse = DungeonSounds.Collapse(2.6f, 9);
        for (int i = 0; i < m_Slams.Length; i++)
        {
            var source = m_Slams[i] = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0.3f; // mostly all around, like the player's own landing
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 6f;
            source.maxDistance = 30f;
            source.priority = 10;
        }
        wall.Opened += OnOpened;
    }

    void Start()
    {
        // Not in Awake: the stones have to wake up too, where they will lie in the end.
        foreach (var piece in pieces)
            piece.block.gameObject.SetActive(false);
        broken.SetActive(false);
        keepOut.enabled = true; // already while the wall is shut: it must never appear around the player
    }

    void OnDisable() => LetWalk();

    void OnDestroy()
    {
        if (wall != null)
            wall.Opened -= OnOpened;
    }

    void OnOpened()
    {
        if (!HasFallen)
            StartCoroutine(Fall());
    }

    /// <summary>Skipping the room: the ceiling already lies on the floor, the way through is clear, nothing falls.</summary>
    public void SkipNow()
    {
        if (IsCleared)
            return;
        StopAllCoroutines();
        LetWalk();
        FoveatedRendering.Strong = false;
        intact.SetActive(false);
        broken.SetActive(true);
        foreach (var piece in pieces)
        {
            piece.block.gameObject.SetActive(true);
            piece.block.CanLift = true;
        }
        HasFallen = true;
        IsCleared = true;
        keepOut.enabled = false;
    }

    IEnumerator Fall()
    {
        yield return new WaitForSeconds(delay);
        for (float waited = 0f; ; waited += Time.deltaTime)
        {
            var cam = Camera.main;
            if (cam == null || !near.Contains(transform.InverseTransformPoint(cam.transform.position)))
                waited = 0f;
            else if (waited >= waitForLook || transform.InverseTransformDirection(cam.transform.forward).z > 0.4f)
                break;
            yield return null;
        }
        m_Audio.PlayOneShot(m_Crack, volume);
        chips.Emit(8);
        Shake(0.25f, 0.15f);
        yield return new WaitForSeconds(crackSeconds);

        FoveatedRendering.Strong = true; // the dust is dear
        StopWalking(); // not at the crack: until now they were still coming closer
        intact.SetActive(false);
        broken.SetActive(true);
        m_Audio.PlayOneShot(m_Collapse, volume * roarVolume);
        dust.Play();
        chips.Emit(18);

        int count = pieces.Length;
        var to = new Vector3[count];
        var turned = new Quaternion[count];
        var landed = new bool[count];
        float end = 0f;
        for (int i = 0; i < count; i++)
        {
            var block = pieces[i].block;
            to[i] = block.transform.localPosition;
            turned[i] = block.transform.localRotation;
            block.CanLift = false;
            block.gameObject.SetActive(true);
            block.Body.isKinematic = true;
            block.Body.interpolation = RigidbodyInterpolation.None; // moved here, every frame
            end = Mathf.Max(end, pieces[i].delay + FallSeconds(i) + settleSeconds);
        }
        for (float t = 0f; t < end; t += Time.deltaTime)
        {
            Duck();
            for (int i = 0; i < count; i++)
            {
                float time = t - pieces[i].delay, fall = FallSeconds(i);
                float left = pieces[i].height, rock = 1f, away = 1f; // how high it still is, how far turned and aside
                if (time >= fall)
                {
                    if (!landed[i])
                    {
                        landed[i] = true;
                        Slam(i, to[i]);
                    }
                    // A short hop, then it lies still.
                    float s = Mathf.Clamp01((time - fall) / settleSeconds);
                    left = 0.035f * Mathf.Sin(s * Mathf.PI) * (1f - s);
                    away = 0f;
                    rock = 0.06f * Mathf.Sin(s * Mathf.PI) * (1f - s);
                }
                else if (time > 0f)
                {
                    left -= 0.5f * Gravity * time * time;
                    rock = 1f - time / fall;
                    away = 1f - time * time / (fall * fall); // in a straight line: under the lintel, not through it
                }
                pieces[i].block.transform.localPosition = to[i] + Vector3.up * left + pieces[i].aside * away;
                pieces[i].block.transform.localRotation = turned[i] * Quaternion.Euler(pieces[i].turn * rock);
            }
            yield return null;
        }

        for (int i = 0; i < count; i++)
        {
            var block = pieces[i].block;
            block.transform.localPosition = to[i];
            block.transform.localRotation = turned[i];
        }
        Physics.SyncTransforms();
        foreach (var piece in pieces)
        {
            var body = piece.block.Body;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.isKinematic = false;
            piece.block.CanLift = true;
        }
        LetWalk();
        HasFallen = true;
        Fallen?.Invoke();
        yield return new WaitForSeconds(2.5f); // until the dust has thinned out
        FoveatedRendering.Strong = false;

        var wait = new WaitForSeconds(0.2f);
        while (!WayIsClear())
            yield return wait;
        IsCleared = true;
        keepOut.enabled = false;
    }

    /// <summary>A piece hits the floor or the pile: the blow, dust thrown out all around it, chips.</summary>
    void Slam(int piece, Vector3 at)
    {
        m_Slam = (m_Slam + 1) % m_Slams.Length;
        var source = m_Slams[m_Slam];
        source.clip = slams[piece % slams.Length];
        source.pitch = 0.9f + 0.05f * (piece * 3 % 5); // no two alike
        source.volume = volume;
        source.Play();
        Shake(1f, 0.2f);

        var puff = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < puffsPerPiece; i++)
        {
            float a = (i + Random.value) / puffsPerPiece * 2f * Mathf.PI;
            var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            puff.position = transform.TransformPoint(at + outward * Random.Range(0.3f, 0.6f) + Vector3.up * Random.Range(-0.1f, 0.15f));
            puff.velocity = transform.TransformDirection(outward * Random.Range(0.25f, 0.6f) + Vector3.up * Random.Range(0.1f, 0.35f));
            impactDust.Emit(puff, 1);
        }
        var chip = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < 4; i++)
        {
            var aside = Random.insideUnitCircle.normalized;
            chip.position = transform.TransformPoint(at + new Vector3(aside.x, 0.1f, aside.y) * 0.5f);
            chip.velocity = transform.TransformDirection(new Vector3(aside.x * 1.2f, Random.Range(1.2f, 2.4f), aside.y * 1.2f));
            chips.Emit(chip, 1);
        }
    }

    void Duck()
    {
        for (int i = 0; i < m_Slams.Length; i++)
            if (i != m_Slam)
                m_Slams[i].volume = Mathf.MoveTowards(m_Slams[i].volume, volume * 0.3f, volume * Time.deltaTime / 0.08f);
    }

    /// <summary>Stones lying low do not count: the player steps over them. Layer 2 is the player and the barriers.</summary>
    bool WayIsClear()
    {
        for (int i = 0; i <= 10; i++)
        {
            var from = gapFrom + Vector3.right * Mathf.Lerp(-gapAside, gapAside, i / 10f);
            if (!Physics.BoxCast(transform.TransformPoint(from), gapSize * 0.5f, transform.forward, transform.rotation,
                    gapLength, ~(1 << 2), QueryTriggerInteraction.Ignore))
                return true;
        }
        return false;
    }

    float FallSeconds(int i) => Mathf.Sqrt(2f * pieces[i].height / Gravity);

    /// <summary>No walking or teleporting; looking around and turning still work.</summary>
    void StopWalking()
    {
        foreach (var provider in FindObjectsByType<LocomotionProvider>())
        {
            if (!provider.enabled || !(provider is ContinuousMoveProvider || provider is TeleportationProvider))
                continue;
            provider.enabled = false;
            m_Stopped.Add(provider);
        }
    }

    void LetWalk()
    {
        foreach (var provider in m_Stopped)
            if (provider != null)
                provider.enabled = true;
        m_Stopped.Clear();
    }

    static void Shake(float strength, float seconds)
    {
        if (Wand.Instance != null)
            Wand.Instance.Haptic(strength, seconds);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(near.center, near.size);
    }
}
