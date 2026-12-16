using System.Collections;
using UnityEngine;

/// <summary>
/// The broken bridge over the pit: its piers still stand, and the pieces of the ceiling that came down in the passage
/// (<see cref="CeilingCollapse"/>) fit on them. The player carries a piece with Wingardium Leviosa; its outline glimmers
/// over the nearest free place, and close to it the piece slips out of the spell, settles on the piers and stays there.
/// Any piece fits any place, in any order. Every place that is still empty has a barrier that holds the player, so the
/// bridge can be walked as far as it is built. No piece is ever lost: one let go of over the pit lands at its near edge.
/// </summary>
public class StoneBridge : MonoBehaviour
{
    [System.Serializable]
    public class Place
    {
        [Tooltip("Centre of the slab when it lies here; its axes = the slab's.")]
        public Transform point;
        [Tooltip("Keeps the player off while nothing lies here.")]
        public Collider barrier;
        [Tooltip("What the player walks on once a slab lies here: level, however rough the slab is.")]
        public Collider deck;
        [System.NonSerialized] public Slab slab;
    }

    [System.Serializable]
    public class Slab
    {
        public Levitatable stone;
        [Tooltip("The edge of this slab, shown where it would go.")]
        public Mesh outline;
        [System.NonSerialized] public bool busy;      // settling or on its way back
        [System.NonSerialized] public Vector3 landing; // where it is going back to (local)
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
    AudioClip m_Thud, m_Clunk;
    MaterialPropertyBlock m_Block;
    MeshFilter m_OutlineMesh;
    Place m_Shown;
    Slab m_ShownSlab;
    float m_Glow;

    /// <summary>How many slabs lie in their places.</summary>
    public int Placed { get; private set; }
    public bool IsComplete => Placed == places.Length;
    /// <summary>Raised each time a slab has settled.</summary>
    public event System.Action SlabPlaced;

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
        m_Block = new MaterialPropertyBlock();
        m_OutlineMesh = outline.GetComponent<MeshFilter>();
        outline.enabled = false;
        foreach (var place in places)
            place.deck.enabled = false;
    }

    void Update()
    {
        Place wanted = null;
        Slab carried = null;
        float brightness = 0f;
        foreach (var slab in slabs)
        {
            var stone = slab.stone;
            if (slab.busy || !stone.isActiveAndEnabled || !stone.CanLift)
                continue; // the ceiling has not come down yet, or it lies in its place
            var place = NearestFree(stone, out float distance, out float height);
            if (place != null && height > catchHeight.x && height < catchHeight.y)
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

    bool IsLost(Levitatable stone)
    {
        var at = transform.InverseTransformPoint(stone.Body.worldCenterOfMass);
        return at.y < -1f || at.z > pit.x && (at.z < pit.y || !IsComplete);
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

    IEnumerator Settle(Slab slab, Place place)
    {
        place.slab = slab;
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
        place.barrier.enabled = false;
        Placed++;
        SlabPlaced?.Invoke();
    }

    /// <summary>Let go of over the pit: it swings back and drops at the near edge.</summary>
    IEnumerator Return(Slab slab)
    {
        slab.landing = FindLanding(slab);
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
