using System.Collections;
using UnityEngine;

/// <summary>
/// The broken bridge over the pit: its piers still stand, and the pieces of the ceiling that came down in the passage
/// (<see cref="CeilingCollapse"/>) fit on them. The player carries a piece with Wingardium Leviosa; its outline glimmers
/// over the nearest free place, and close to it the piece slips out of the spell and settles on the piers. Until the
/// bridge is right it can be lifted off again and put elsewhere, unless the player stands on it.
/// Any piece fits any place, but four of them bear the symbols of room 1 in invisible ink (<see cref="HiddenRune"/>) and
/// belong on the bridge in the order of room 1, counted from the near edge. Nothing tells a wrong piece until the player
/// steps on it: it throws them back, and all the pieces come flying after them, to where they lay when the player first
/// walked into the hall. A piece without a symbol does not bear the step at all: it bursts, its shards and the player
/// fall into the pit, and it is gone for good; the rest of the bridge stays as it is. Into an empty place the player falls
/// too (<see cref="PitFall"/>).
/// No piece is ever lost: one let go of over the pit lands at its near edge.
/// </summary>
public class StoneBridge : MonoBehaviour
{
    [System.Serializable]
    public class Place
    {
        [Tooltip("Centre of the slab when it lies here; its axes = the slab's.")]
        public Transform point;
        [Tooltip("What the player walks on once a slab lies here: level, however rough the slab is. Without it they fall (PitFall).")]
        public Collider deck;
        [System.NonSerialized] public Slab slab;
    }

    [System.Serializable]
    public class Slab
    {
        public Levitatable stone;
        [Tooltip("The edge of this slab, shown where it would go.")]
        public Mesh outline;
        [Tooltip("The symbol on it; none = it belongs nowhere.")]
        public HiddenRune rune;
        [Tooltip("The place it belongs in (0 = the nearest one, -1 = nowhere).")]
        public int belongs = -1;
        [Tooltip("What it bursts into when stepped on (switched off, at the same place); none = it stays whole.")]
        public GameObject shards;
        [System.NonSerialized] public bool busy;      // settling or on its way back
        [System.NonSerialized] public Place place;     // where it lies on the bridge
        [System.NonSerialized] public float settledAt;
        // Lifted off this place: it must not snap right back while it is carried away.
        [System.NonSerialized] public Place left;
        [System.NonSerialized] public float leftAt;
        [System.NonSerialized] public Vector3 landing; // where it is going back to (local)
        // Where it lay when the player first walked into the hall (local).
        [System.NonSerialized] public Vector3 home;
        [System.NonSerialized] public Quaternion homeTurn;
        [System.NonSerialized] public bool hasHome, homeKept;
    }

    [SerializeField] private Place[] places;
    [SerializeField] private Slab[] slabs;
    [SerializeField] private Renderer outline;
    [SerializeField] private Color outlineColor = new Color(0.75f, 0.5f, 0.12f);

    [Header("Catching a slab (m)")]
    [Tooltip("The slab's centre is this close to the place, seen from above...")]
    [SerializeField] private float catchDistance = 0.45f;
    [Tooltip("...and no lower / higher than this.")]
    [SerializeField] private Vector2 catchHeight = new Vector2(-0.3f, 1.2f);
    [Tooltip("...and it is not just passing over it on the way to another place (m/s).")]
    [SerializeField] private float catchSpeed = 1f;
    [Tooltip("Let go of this close to the place it settles too, however fast it is.")]
    [SerializeField] private float catchDropped = 0.65f;
    [Tooltip("The outline starts to show at this distance and is brightest at the place.")]
    [SerializeField] private float outlineDistance = 4f;

    [Header("Settling")]
    [Tooltip("It first glides to this far above its place, then drops (m).")]
    [SerializeField] private float hover = 0.18f;
    [SerializeField] private float glideSeconds = 0.55f;
    [SerializeField] private float dropSeconds = 0.16f;
    [Tooltip("It can be lifted off again this long after it has settled: a late press of the trigger must not pull it up at once (s).")]
    [SerializeField] private float liftAgainAfter = 1f;

    [Header("A step on a wrong piece")]
    [Tooltip("The player has entered the hall once their head is beyond this z (local).")]
    [SerializeField] private float hallZ = 9.3f;
    [Tooltip("Half the width and length of the part of a piece that counts as stepped on (m).")]
    [SerializeField] private Vector2 stepSize = new Vector2(0.65f, 0.45f);
    [SerializeField] private float stepSeconds = 0.12f;
    [Tooltip("Where the player may land: x = half the width, y..z = along the hall (local).")]
    [SerializeField] private Vector3 landingArea = new Vector3(2.2f, 9.9f, 11.4f);
    [SerializeField] private float throwSeconds = 0.8f;
    [SerializeField] private float throwHeight = 0.55f;
    [Tooltip("The pieces set off this long after the player, one after another, and fly this long (s).")]
    [SerializeField] private float followDelay = 0.3f;
    [SerializeField] private float followStagger = 0.13f;
    [SerializeField] private float followSeconds = 0.75f;
    [SerializeField] private ParticleSystem dust;
    [Tooltip("A piece without a symbol trembles this long before it bursts (s).")]
    [SerializeField] private float trembleSeconds = 0.3f;
    [Tooltip("How fast the shards fly apart, and up (m/s).")]
    [SerializeField] private Vector2 burstSpeed = new Vector2(1.9f, 2.6f);
    [Tooltip("After this many wrong steps (throws and bursts together) the player gets an idea.")]
    [SerializeField] private int hintAfter = 3;
    [TextArea(2, 4)]
    [SerializeField] private string hint = "שוב האבן הלא נכונה! אולי האבנים מסתירות משהו שרק לומוס יגלה.";

    [Header("The pit swallows nothing (local, m)")]
    [Tooltip("A slab let go of between these z goes back to the near edge; before the bridge is whole also beyond them.")]
    [SerializeField] private Vector2 pit = new Vector2(12.2f, 17.8f);
    [Tooltip("Where it lands: this z, or one row further from the edge if there is no room.")]
    [SerializeField] private float landingZ = 11.6f;
    [SerializeField] private float landingAside = 2.6f;
    [SerializeField] private float returnSeconds = 0.75f;

    const float SlabSize = 1.2f;
    const int PlayerLayer = 2;

    static readonly int s_Color = Shader.PropertyToID("_Color");

    AudioSource m_Audio;
    AudioClip m_Thud, m_Clunk, m_Crack, m_Burst, m_Solved;
    MaterialPropertyBlock m_Block;
    MeshFilter m_OutlineMesh;
    Place m_Shown;
    Slab m_ShownSlab;
    float m_Glow, m_Stepped;
    int m_Moving; // pieces settling or on their way back
    bool m_Entered, m_Throwing;
    Place m_StandsOn;
    IntroSequence m_Sequence;

    /// <summary>How many slabs lie in their places.</summary>
    public int Placed { get; private set; }
    /// <summary>Every piece lies where it belongs.</summary>
    public bool IsSolved { get; private set; }
    /// <summary>How many times the bridge has thrown the player back.</summary>
    public int Thrown { get; private set; }
    /// <summary>How many pieces have burst under the player.</summary>
    public int Burst { get; private set; }
    /// <summary>Raised each time a slab has settled.</summary>
    public event System.Action SlabPlaced;
    public event System.Action Solved;
    /// <summary>Raised when the player steps onto a piece that lies where it belongs; the number of the place, 0 = the nearest.</summary>
    public event System.Action<int> SteppedOnRight;

    void Awake()
    {
        var sound = new GameObject("BridgeSound"); // its own object: it moves to where the slab lands
        sound.transform.SetParent(transform, false);
        m_Audio = sound.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 0.8f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 3f;
        m_Audio.maxDistance = 20f;
        m_Thud = DungeonSounds.Thud(false, 21);
        m_Clunk = DungeonSounds.Clunk(22);
        m_Crack = DungeonSounds.StoneCrack(23);
        m_Burst = DungeonSounds.Collapse(1.1f, 24);
        m_Solved = DungeonSounds.Solved();
        m_Block = new MaterialPropertyBlock();
        m_OutlineMesh = outline.GetComponent<MeshFilter>();
        outline.enabled = false;
        foreach (var place in places)
            place.deck.enabled = false;
        foreach (var slab in slabs)
        {
            var lifted = slab;
            slab.stone.Lifted += _ => TakeOff(lifted);
        }
    }

    void Update()
    {
        if (m_Throwing)
        {
            ShowOutline(null, null, 0f);
            return;
        }
        RememberHomes();
        if (SteppedOnWrong(out var trap))
        {
            StartCoroutine(trap.slab.shards != null ? GiveWay(trap) : ThrowBack(trap));
            return;
        }
        WatchSteps();
        foreach (var place in places)
            if (place.slab != null && !place.slab.busy)
                place.slab.stone.CanLift = !IsSolved && Time.time - place.slab.settledAt > liftAgainAfter && !IsOver(place, Head, 0.15f);
        Place wanted = null;
        Slab carried = null;
        float brightness = 0f;
        foreach (var slab in slabs)
        {
            var stone = slab.stone;
            if (slab.busy || slab.place != null || !stone.isActiveAndEnabled || !stone.CanLift)
                continue; // the ceiling has not come down yet, or it lies in its place
            var place = NearestFree(stone, out float distance, out float height);
            if (slab.left != null)
                Leave(slab);
            if (place != null && place != slab.left && height > catchHeight.x && height < catchHeight.y)
            {
                var speed = stone.Body.linearVelocity;
                speed.y = 0f;
                if (stone.IsCarried ? distance < catchDistance && speed.magnitude < catchSpeed : distance < catchDropped)
                {
                    StartCoroutine(Settle(slab, place));
                    continue;
                }
            }
            if (stone.IsCarried)
            {
                if (place != null && distance < outlineDistance)
                {
                    wanted = place;
                    carried = slab;
                    brightness = Mathf.Lerp(1f, 0.3f, distance / outlineDistance);
                }
            }
            else if (IsLost(stone))
                StartCoroutine(Return(slab));
        }
        ShowOutline(wanted, carried, brightness);
    }

    /// <summary>The spell has lifted a piece off the bridge: its place is empty again.</summary>
    void TakeOff(Slab slab)
    {
        var place = slab.place;
        if (place == null || slab.busy)
            return;
        slab.place = null;
        place.slab = null;
        place.deck.enabled = false;
        Placed--;
        slab.left = place;
        slab.leftAt = Time.time;
        var body = slab.stone.Body;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.detectCollisions = false; // until it is clear of the piers it rested on
        m_Audio.transform.position = place.point.position;
        m_Audio.PlayOneShot(m_Clunk, 0.4f);
        Puff(place.point.position, 2);
    }

    void Leave(Slab slab)
    {
        var offset = slab.stone.Body.position - slab.left.point.position;
        float flat = new Vector2(offset.x, offset.z).magnitude;
        bool carried = slab.stone.IsCarried;
        if (!carried || offset.y > 0.22f || Time.time - slab.leftAt > 0.8f)
            slab.stone.Body.detectCollisions = true;
        if (!carried || flat > catchDistance + 0.15f)
            slab.left = null; // let go of right here it settles again
    }

    bool IsOver(Place place, Vector3 head, float margin)
    {
        var at = transform.InverseTransformPoint(place.deck.transform.position);
        return Mathf.Abs(head.x - at.x) < SlabSize * 0.5f + margin && Mathf.Abs(head.z - at.z) < SlabSize * 0.5f + margin;
    }

    void WatchSteps()
    {
        var head = Head;
        Place on = null;
        int number = 0;
        if (head.y > 0.3f && (m_Sequence == null || m_Sequence.InDungeon))
            for (int i = 0; i < places.Length; i++)
                if (places[i].slab != null && !places[i].slab.busy && places[i].slab.belongs == i && IsOver(places[i], head, -0.15f))
                {
                    on = places[i];
                    number = i;
                }
        if (on == m_StandsOn)
            return;
        m_StandsOn = on;
        if (on != null)
            SteppedOnRight?.Invoke(number);
    }

    bool IsLost(Levitatable stone)
    {
        var at = transform.InverseTransformPoint(stone.Body.worldCenterOfMass);
        return at.y < -1f || at.z > pit.x && (at.z < pit.y || !IsSolved);
    }

    Place NearestFree(Levitatable slab, out float distance, out float height)
    {
        Place best = null;
        distance = float.MaxValue;
        height = 0f;
        foreach (var place in places)
        {
            if (place.slab != null)
                continue;
            var offset = slab.Body.position - place.point.position;
            float flat = new Vector2(offset.x, offset.z).magnitude;
            if (flat >= distance)
                continue;
            best = place;
            distance = flat;
            height = offset.y;
        }
        return best;
    }

    void ShowOutline(Place place, Slab slab, float brightness)
    {
        // Fades out where it is before it appears at another place.
        bool here = place != null && (place == m_Shown && slab == m_ShownSlab || m_Glow <= 0f);
        m_Glow = Mathf.MoveTowards(m_Glow, here ? brightness : 0f, Time.deltaTime * 4f);
        if (here)
        {
            m_Shown = place;
            m_ShownSlab = slab;
            m_OutlineMesh.sharedMesh = slab.outline;
            outline.transform.SetPositionAndRotation(place.point.position,
                Straight(slab.stone.transform.rotation, place.point.rotation));
        }
        outline.enabled = m_Glow > 0f;
        if (!outline.enabled)
            return;
        m_Block.SetColor(s_Color, outlineColor * (m_Glow * (0.85f + 0.15f * Mathf.Sin(Time.time * 4f))));
        outline.SetPropertyBlock(m_Block);
    }

    /// <summary>Takes it out of the spell (the spell lets go of it by itself) and out of the physics.</summary>
    static IEnumerator Take(Slab slab)
    {
        slab.busy = true;
        slab.stone.CanLift = false;
        while (slab.stone.IsCarried)
            yield return null;
        var body = slab.stone.Body;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None; // moved here, every frame
    }

    /// <summary>Skipping the room: every right piece lies in its place at once (the way back stays open).</summary>
    public void SolveNow()
    {
        if (IsSolved)
            return;
        StopAllCoroutines();
        for (int i = 0; i < places.Length; i++)
        {
            var place = places[i];
            Slab slab = null;
            foreach (var s in slabs)
                if (s.belongs == i)
                    slab = s;
            if (slab == null || slab.place == place)
                continue;
            if (slab.place != null)
                slab.place.slab = null;
            if (place.slab != null && place.slab != slab)
            {
                // A wrong piece lies here: back where it lay when the player walked in.
                var other = place.slab;
                other.place = null;
                if (other.hasHome)
                    other.stone.transform.SetPositionAndRotation(transform.TransformPoint(other.home), transform.rotation * other.homeTurn);
            }
            slab.stone.gameObject.SetActive(true);
            Seize(slab);
            slab.stone.Body.detectCollisions = true;
            var stone = slab.stone.transform;
            stone.SetPositionAndRotation(place.point.position, Straight(stone.rotation, place.point.rotation));
            place.slab = slab;
            slab.place = place;
            slab.left = null;
            slab.busy = false;
            slab.settledAt = Time.time;
            place.deck.enabled = true;
        }
        Physics.SyncTransforms();
        int placed = 0;
        foreach (var place in places)
            if (place.slab != null)
                placed++;
        Placed = placed;
        m_Moving = 0;
        IsSolved = true;
        Solved?.Invoke();
    }

    IEnumerator Settle(Slab slab, Place place)
    {
        place.slab = slab;
        slab.place = place;
        slab.left = null;
        slab.stone.Body.detectCollisions = true;
        m_Moving++;
        yield return Take(slab);

        var stone = slab.stone.transform;
        var target = place.point.position;
        var rotation = Straight(stone.rotation, place.point.rotation);
        var fromPosition = stone.position;
        var fromRotation = stone.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / glideSeconds)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            stone.SetPositionAndRotation(Vector3.Lerp(fromPosition, target + Vector3.up * hover, k),
                Quaternion.Slerp(fromRotation, rotation, k));
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / dropSeconds)
        {
            stone.SetPositionAndRotation(target + Vector3.up * (hover * (1f - t * t)), rotation);
            yield return null;
        }
        stone.SetPositionAndRotation(target, rotation);
        Physics.SyncTransforms();

        m_Audio.transform.position = target;
        m_Audio.PlayOneShot(m_Thud, 1f);
        m_Audio.PlayOneShot(m_Clunk, 0.5f);
        if (Wand.Instance != null)
            Wand.Instance.Haptic(0.6f, 0.15f);
        place.deck.enabled = true;
        Placed++;
        m_Moving--;
        slab.busy = false;
        slab.settledAt = Time.time;
        SlabPlaced?.Invoke();
        for (int i = 0; i < places.Length; i++)
            if (places[i].slab == null || places[i].slab.belongs != i)
                yield break; // and not a sign that something is wrong
        IsSolved = true;
        m_Audio.PlayOneShot(m_Solved, 0.8f);
        foreach (var other in slabs)
            if (other.rune != null)
                other.rune.Flare();
        Solved?.Invoke();
    }

    // ---------------------------------------------------------------- a step on a wrong piece

    Vector3 Head => Camera.main != null ? transform.InverseTransformPoint(Camera.main.transform.position) : Vector3.one * -99f;

    /// <summary>Where each piece lies when the player first walks in; one that is being carried then: where it is put down.</summary>
    void RememberHomes()
    {
        if (!m_Entered && Head.z > hallZ && System.Array.Exists(slabs, s => s.hasHome))
            m_Entered = true;
        foreach (var slab in slabs)
        {
            var stone = slab.stone;
            if (slab.homeKept || slab.busy || slab.place != null || !stone.isActiveAndEnabled || !stone.CanLift || stone.IsCarried
                || stone.Body.linearVelocity.sqrMagnitude > 0.0025f || stone.Body.angularVelocity.sqrMagnitude > 0.01f)
                continue;
            slab.home = transform.InverseTransformPoint(stone.transform.position);
            slab.homeTurn = Quaternion.Inverse(transform.rotation) * stone.transform.rotation;
            slab.hasHome = true;
            slab.homeKept = m_Entered;
        }
    }

    bool SteppedOnWrong(out Place trap)
    {
        trap = null;
        var head = Head;
        if (m_Sequence == null)
            m_Sequence = FindAnyObjectByType<IntroSequence>();
        bool walking = m_Sequence == null || m_Sequence.InDungeon; // not while they are falling past it
        if (!IsSolved && m_Moving == 0 && walking)
            for (int i = 0; i < places.Length; i++)
            {
                var at = transform.InverseTransformPoint(places[i].deck.bounds.center);
                if (places[i].slab != null && places[i].slab.belongs != i && Mathf.Abs(head.x - at.x) < stepSize.x
                    && Mathf.Abs(head.z - at.z) < stepSize.y && head.y > 0.3f)
                    trap = places[i];
            }
        m_Stepped = trap != null ? m_Stepped + Time.deltaTime : 0f;
        return m_Stepped >= stepSeconds;
    }

    IEnumerator ThrowBack(Place trap)
    {
        m_Throwing = true;
        m_Stepped = 0f;
        Thrown++;
        var first = trap.slab;
        foreach (var slab in slabs)
            slab.stone.CanLift = false; // the one hanging on the wand falls out of the spell
        var fliers = new System.Collections.Generic.List<Slab>();
        if (first.stone.isActiveAndEnabled)
            fliers.Add(first); // the one that threw them comes first
        foreach (var slab in slabs)
            if (slab != first && slab.hasHome && slab.stone.isActiveAndEnabled)
                fliers.Add(slab);
        // One that never lay down in the hall goes back to its old place in the pile, on top of what lies there now.
        foreach (var slab in fliers)
            for (int up = 0; !slab.homeKept && up < 4; up++)
                if (fliers.Exists(o => o != slab && (o.home - slab.home).magnitude < 0.45f))
                    slab.home += Vector3.up * 0.25f;
        var from = new Vector3[fliers.Count];
        var turned = new Quaternion[fliers.Count];
        for (int i = 0; i < fliers.Count; i++)
        {
            from[i] = transform.InverseTransformPoint(fliers[i].stone.transform.position);
            turned[i] = Quaternion.Inverse(transform.rotation) * fliers[i].stone.transform.rotation;
        }

        m_Audio.transform.position = trap.point.position;
        m_Audio.PlayOneShot(m_Crack, 1f);
        m_Audio.PlayOneShot(m_Thud, 1f);
        Puff(trap.point.position, 6);
        if (Wand.Instance != null)
            Wand.Instance.Haptic(1f, 0.35f);
        bool landed = false;
        StartCoroutine(Fling(FindFooting(fliers, from), () => landed = true));

        float end = followDelay + followStagger * (fliers.Count - 1) + followSeconds;
        var arrived = new bool[fliers.Count];
        for (float t = 0f; t < end || !landed; t += Time.deltaTime)
        {
            for (int i = 0; i < fliers.Count; i++)
            {
                var stone = fliers[i].stone;
                if (stone.IsCarried || arrived[i])
                    continue; // the spell lets go of it within a frame
                if (!fliers[i].busy || stone.Body.detectCollisions)
                    Seize(fliers[i]);
                float k = Mathf.Clamp01((t - followDelay - i * followStagger) / followSeconds);
                // The one that threw them jerks up first and hangs there for a moment.
                float jerk = fliers[i] == first ? 0.3f * Mathf.Clamp01(t / 0.1f) : 0f;
                var start = from[i] + Vector3.up * jerk;
                var tumble = Quaternion.AngleAxis(360f * k, new Vector3(1f, 0.3f * (i % 3 - 1), 0f).normalized);
                stone.transform.SetPositionAndRotation(transform.TransformPoint(Path(start, fliers[i].home, k * (0.55f + 0.45f * k))),
                    transform.rotation * tumble * Quaternion.Slerp(turned[i], fliers[i].homeTurn, k));
                if (k < 1f)
                    continue;
                arrived[i] = true;
                m_Audio.transform.position = stone.transform.position;
                m_Audio.PlayOneShot(m_Thud, 1f);
                Puff(stone.transform.position, 3);
                if (Wand.Instance != null)
                    Wand.Instance.Haptic(0.7f, 0.12f);
            }
            yield return null;
        }

        // The player is off the bridge: it is as empty as at the start.
        foreach (var place in places)
        {
            place.slab = null;
            place.deck.enabled = false;
        }
        foreach (var slab in slabs)
            slab.place = slab.left = null;
        Placed = 0;
        Physics.SyncTransforms();
        foreach (var slab in fliers)
        {
            var body = slab.stone.Body;
            body.detectCollisions = true;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }
        foreach (var slab in slabs)
        {
            if (!slab.stone.isActiveAndEnabled)
                continue; // it has burst
            slab.stone.CanLift = true;
            slab.busy = false;
        }
        m_Throwing = false;
        Hint();
    }

    void Hint()
    {
        if (Thrown + Burst == hintAfter && GameHUD.Instance != null && !string.IsNullOrEmpty(hint))
            GameHUD.Instance.ShowMessage(hint, 0f, GameHUD.MessageStyle.Thought);
    }

    /// <summary>The piece bursts and leaves a hole under the player: <see cref="PitFall"/> does the rest.</summary>
    IEnumerator GiveWay(Place trap)
    {
        m_Throwing = true;
        m_Stepped = 0f;
        Burst++;
        yield return Shatter(trap.slab);
        trap.slab.place = null;
        trap.slab = null;
        trap.deck.enabled = false;
        Placed--;
        m_Throwing = false;
        yield return new WaitForSeconds(0.5f); // falling by now, unless they jumped aside in time
        while (m_Sequence != null && !m_Sequence.InDungeon)
            yield return null;
        Hint();
    }

    /// <summary>It trembles, then flies apart under the player; the shards drop into the pit and are gone.</summary>
    IEnumerator Shatter(Slab slab)
    {
        var stone = slab.stone.transform;
        var at = stone.position;
        var turn = stone.rotation;
        m_Audio.transform.position = at;
        m_Audio.PlayOneShot(m_Crack, 1f);
        Puff(at, 3);
        for (float t = 0f; t < trembleSeconds; t += Time.deltaTime)
        {
            float k = t / trembleSeconds;
            stone.SetPositionAndRotation(at + Random.insideUnitSphere * (0.012f * k) + Vector3.down * (0.03f * k),
                Quaternion.Euler(Random.insideUnitSphere * (1.2f * k)) * turn);
            if (Wand.Instance != null)
                Wand.Instance.Haptic(0.2f + 0.4f * k, 0.05f);
            yield return null;
        }

        var shards = slab.shards.transform;
        shards.SetParent(transform, true);
        shards.SetPositionAndRotation(stone.position, stone.rotation);
        slab.busy = true;
        slab.stone.gameObject.SetActive(false);
        shards.gameObject.SetActive(true);
        foreach (var shard in shards.GetComponentsInChildren<Rigidbody>())
        {
            var away = shard.worldCenterOfMass - at;
            away.y = 0f;
            // The outer ones fly out and up, those in the middle mostly drop.
            float far = Mathf.Clamp01(away.magnitude / 0.5f);
            shard.linearVelocity = away.normalized * (burstSpeed.x * Random.Range(0.5f, 1.2f) * far)
                + Vector3.up * (burstSpeed.y * Random.Range(0.35f, 1f) * far);
            shard.angularVelocity = Random.insideUnitSphere * 9f;
        }
        StartCoroutine(Sink(shards));
        m_Audio.PlayOneShot(m_Burst, 1f);
        m_Audio.PlayOneShot(m_Thud, 1f);
        Puff(at, 8);
        if (Wand.Instance != null)
            Wand.Instance.Haptic(1f, 0.4f);
    }

    /// <summary>Those caught on the piers slip off too, so none vanishes before the player's eyes.</summary>
    static IEnumerator Sink(Transform shards)
    {
        yield return new WaitForSeconds(2f);
        foreach (var shard in shards.GetComponentsInChildren<Rigidbody>())
        {
            shard.detectCollisions = false;
            shard.WakeUp();
        }
        yield return new WaitForSeconds(2f);
        Destroy(shards.gameObject);
    }

    IEnumerator Fling(Vector3 spot, System.Action done)
    {
        if (m_Sequence != null)
            yield return m_Sequence.Fling(transform.TransformPoint(spot), throwHeight, throwSeconds);
        m_Audio.PlayOneShot(m_Thud, 0.7f);
        done();
    }

    /// <summary>Out of the physics; it touches nothing on its way.</summary>
    static void Seize(Slab slab)
    {
        slab.busy = true;
        var body = slab.stone.Body;
        if (!body.isKinematic)
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        body.detectCollisions = false;
    }

    /// <summary>High over the hall, then down; into the passage only through its opening.</summary>
    Vector3 Path(Vector3 from, Vector3 to, float k)
    {
        float door = hallZ + 0.3f;
        if (to.z > door || from.z < door)
        {
            float rise = Mathf.Min(3f, 1.1f * Vector3.Distance(from, to));
            return Vector3.Lerp(from, to, k) + Vector3.up * (rise * 4f * k * (1f - k) * 0.8f);
        }
        const float split = 0.82f;
        var gate = new Vector3(Mathf.Clamp(to.x, -0.2f, 0.2f), 1.35f, door);
        if (k > split)
            return Vector3.Lerp(gate, to, (k - split) / (1f - split));
        k /= split;
        return Vector3.Lerp(from, gate, k) + Vector3.up * (2.2f * 4f * k * (1f - k));
    }

    /// <summary>A spot on the near side where no piece lies or will lie and none flies through the player.</summary>
    Vector3 FindFooting(System.Collections.Generic.List<Slab> fliers, Vector3[] from)
    {
        const float Clear = 1.15f, Tall = 2.5f; // metres from the middle of a piece; a piece higher than this passes overhead
        var best = new Vector3(0f, 0f, landingArea.y);
        float bestCost = float.MaxValue, x = Head.x;
        for (int row = 0; row < 4; row++)
            for (int i = 0; i <= 10; i++)
            {
                var spot = new Vector3(Mathf.Lerp(-landingArea.x, landingArea.x, i / 10f), 0f, Mathf.Lerp(landingArea.y, landingArea.z, row / 3f));
                float cost = Mathf.Abs(spot.x - x) * 0.2f + Mathf.Abs(spot.z - 10.6f) * 0.3f;
                for (int n = 0; n < fliers.Count; n++)
                    for (int s = 0; s <= 20; s++)
                    {
                        var at = Path(from[n], fliers[n].home, s / 20f);
                        float near = new Vector2(at.x - spot.x, at.z - spot.z).magnitude;
                        if (at.y < Tall && near < Clear)
                            cost += (Clear - near) * 10f;
                    }
                if (cost >= bestCost)
                    continue;
                bestCost = cost;
                best = spot;
            }
        return best;
    }

    void Puff(Vector3 at, int count)
    {
        dust.transform.position = at;
        dust.Emit(count);
    }

    /// <summary>Let go of over the pit: it swings back and drops at the near edge.</summary>
    IEnumerator Return(Slab slab)
    {
        slab.landing = FindLanding(slab);
        m_Moving++;
        yield return Take(slab);

        var stone = slab.stone.transform;
        var from = transform.InverseTransformPoint(stone.position);
        var to = slab.landing + Vector3.up * 0.35f;
        var fromRotation = stone.rotation;
        var up = fromRotation * Vector3.up;
        var rotation = Quaternion.FromToRotation(up, up.y < 0f ? Vector3.down : Vector3.up) * fromRotation;
        // High enough to clear the edge and whatever lies there.
        float rise = Mathf.Max(0f, to.y + 0.5f - Mathf.Max(from.y, to.y)) + 0.2f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / returnSeconds)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            var at = Vector3.Lerp(from, to, k);
            at.y = Mathf.Lerp(from.y, to.y, Mathf.Clamp01(k * 1.6f)) + rise * Mathf.Sin(k * Mathf.PI);
            stone.SetPositionAndRotation(transform.TransformPoint(at), Quaternion.Slerp(fromRotation, rotation, k));
            yield return null;
        }
        stone.SetPositionAndRotation(transform.TransformPoint(to), rotation);
        Physics.SyncTransforms();

        // The rest is an ordinary fall, with its ordinary thud.
        var body = slab.stone.Body;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.linearVelocity = Vector3.down * 0.5f;
        slab.stone.CanLift = true;
        slab.busy = false;
        m_Moving--;
    }

    /// <summary>The spot nearest to where it is: on the bare floor if there is one, not on the player.</summary>
    Vector3 FindLanding(Slab slab)
    {
        float x = transform.InverseTransformPoint(slab.stone.Body.position).x;
        var head = Camera.main != null ? transform.InverseTransformPoint(Camera.main.transform.position) : Vector3.one * 99f;
        var best = new Vector3(0f, 0f, landingZ);
        float bestCost = float.MaxValue;
        for (int row = 0; row < 2; row++)
            for (int i = 0; i <= 12; i++)
            {
                var spot = new Vector3(Mathf.Lerp(-landingAside, landingAside, i / 12f), 2.6f, landingZ - row * SlabSize);
                float ground = 0f;
                if (Physics.BoxCast(transform.TransformPoint(spot), new Vector3(0.5f, 0.1f, 0.5f) * SlabSize, Vector3.down,
                        out var hit, transform.rotation, 3f, ~(1 << PlayerLayer), QueryTriggerInteraction.Ignore))
                    ground = Mathf.Max(0f, transform.InverseTransformPoint(hit.point).y);
                float cost = Mathf.Abs(spot.x - x) + ground * 6f + row * 1.5f;
                if (new Vector2(spot.x - head.x, spot.z - head.z).magnitude < 1.1f)
                    cost += 20f;
                foreach (var other in slabs)
                    if (other != slab && other.busy && (other.landing - new Vector3(spot.x, other.landing.y, spot.z)).magnitude < SlabSize)
                        cost += 10f;
                if (cost >= bestCost)
                    continue;
                bestCost = cost;
                best = new Vector3(spot.x, ground + 0.15f, spot.z);
            }
        return best;
    }

    /// <summary>It turns into its place the shortest way: one of its four sides ahead, whichever side is up.</summary>
    static Quaternion Straight(Quaternion slab, Quaternion place)
    {
        var local = Quaternion.Inverse(place) * slab;
        var up = (local * Vector3.up).y < 0f ? Vector3.down : Vector3.up;
        var forward = local * Vector3.forward;
        if (new Vector2(forward.x, forward.z).sqrMagnitude < 0.1f)
            forward = local * Vector3.up; // it stands on its edge
        forward = Mathf.Abs(forward.x) > Mathf.Abs(forward.z)
            ? new Vector3(Mathf.Sign(forward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(forward.z));
        return place * Quaternion.LookRotation(forward, up);
    }
}
