using System.Collections;
using UnityEngine;

/// <summary>
/// The pit of room 2 takes whoever steps off: over its edge, off the side of the bridge or into an empty place of it.
/// The player drops, it gets dark before the bottom, and they come to on the side they had come from, a few steps from the
/// edge and facing the bridge. The bridge and its pieces stay as they were; a piece on the wand falls out of the spell
/// (<see cref="StoneBridge"/> puts it down at the edge). Only the head is known, so one may lean a little over the edge:
/// the footing (<see cref="footing"/>) reaches that much further than the floor one sees.
/// </summary>
public class PitFall : MonoBehaviour
{
    [Tooltip("What carries the player over and beside the pit: the ledges along both edges and the decks of the bridge.")]
    [SerializeField] private Collider[] footing;
    [Tooltip("The floor one sees; beyond it, but still on the ledge, stones crumble underfoot.")]
    [SerializeField] private Collider floor;
    [Tooltip("Between these z the footing counts (local); the ledges begin before it.")]
    [SerializeField] private Vector2 pit = new Vector2(12f, 18f);
    [Tooltip("Half the width of the bridge (m).")]
    [SerializeField] private float bridgeHalf = 0.66f;
    [Tooltip("Nothing underfoot for this long = a fall, not a wobble (s).")]
    [SerializeField] private float graceSeconds = 0.06f;

    [Header("The fall")]
    [SerializeField] private float fallSeconds = 0.85f;
    [Tooltip("In the dark (s).")]
    [SerializeField] private float darkSeconds = 1.1f;
    [SerializeField] private float wakeSeconds = 1.2f;
    [Tooltip("Where the player comes to: this far along the hall, on the near and on the far side (local z).")]
    [SerializeField] private Vector2 wakeZ = new Vector2(11f, 19f);
    [SerializeField] private float wakeAside = 2.2f;
    [Tooltip("After the first fall. Empty = nothing.")]
    [TextArea(2, 4)]
    [SerializeField] private string firstThought = "משהו תפס אותי ברגע האחרון והחזיר אותי למעלה... צריך להיזהר ליד הקצה!";

    const int PlayerLayer = 2;

    IntroSequence m_Sequence;
    AudioSource m_Audio;
    AudioClip m_Pebbles, m_Slip, m_Thud;
    float m_Loose, m_NextPebbles;
    bool m_FarSide, m_Falling;

    /// <summary>How many times the player has fallen.</summary>
    public int Falls { get; private set; }

    void Awake()
    {
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 0f; // underfoot
        m_Pebbles = DungeonSounds.StoneCrack(31);
        m_Slip = DungeonSounds.Collapse(0.7f, 32);
        m_Thud = DungeonSounds.Thud(false, 33);
    }

    void Update()
    {
        var cam = Camera.main;
        if (m_Falling || cam == null)
            return;
        if (m_Sequence == null)
            m_Sequence = FindAnyObjectByType<IntroSequence>();
        if (m_Sequence == null || !m_Sequence.InDungeon)
        {
            m_Loose = 0f; // thrown through the air by the bridge, for one
            return;
        }
        var head = transform.InverseTransformPoint(cam.transform.position);
        if (head.z <= pit.x || head.z >= pit.y)
        {
            if (head.z > pit.x - 2.5f && head.z < pit.y + 2.5f)
                m_FarSide = head.z > pit.y;
            m_Loose = 0f;
            return;
        }
        if (Stands(cam.transform.position))
        {
            m_Loose = 0f;
            WarnAtEdge(head, cam.transform.position);
            return;
        }
        m_Loose += Time.deltaTime;
        if (m_Loose >= graceSeconds)
            StartCoroutine(Fall(head));
    }

    static Ray Down(Vector3 head) => new Ray(head, Vector3.down);

    bool Stands(Vector3 head)
    {
        foreach (var part in footing)
            if (part.enabled && part.Raycast(Down(head), out _, 4f))
                return true;
        return false;
    }

    /// <summary>The edge gives a little: a sound and a tremble before it is too late.</summary>
    void WarnAtEdge(Vector3 local, Vector3 head)
    {
        if (Mathf.Abs(local.x) < bridgeHalf + 0.25f || Time.time < m_NextPebbles || floor.Raycast(Down(head), out _, 4f))
            return;
        m_NextPebbles = Time.time + 3f;
        m_Audio.PlayOneShot(m_Pebbles, 0.35f);
        if (Wand.Instance != null)
            Wand.Instance.Haptic(0.35f, 0.2f);
    }

    IEnumerator Fall(Vector3 head)
    {
        m_Falling = true;
        m_Loose = 0f;
        Falls++;
        if (Wand.Instance != null)
        {
            var leviosa = Wand.Instance.FindSpell<LeviosaSpell>();
            if (leviosa != null)
                leviosa.Release();
            Wand.Instance.Haptic(0.8f, 0.3f);
        }
        m_Audio.PlayOneShot(m_Slip, 0.6f);
        bool far = m_FarSide;
        yield return m_Sequence.Plunge(transform.TransformVector(Clear(head)), fallSeconds, darkSeconds, wakeSeconds, () =>
        {
            var spot = FindSpot(head.x, far);
            var bridge = new Vector3(0f, 0f, (pit.x + pit.y) * 0.5f);
            m_Audio.PlayOneShot(m_Thud, 0.5f);
            if (Wand.Instance != null)
                Wand.Instance.Haptic(0.5f, 0.2f);
            return new Pose(transform.TransformPoint(spot), transform.rotation * Quaternion.LookRotation(bridge - spot));
        });
        if (Falls == 1 && GameHUD.Instance != null && !string.IsNullOrEmpty(firstThought))
            GameHUD.Instance.ShowMessage(firstThought, 0f, GameHUD.MessageStyle.Thought);
        m_Falling = false;
    }

    /// <summary>The way out into the open, so that the head does not scrape along the rock or the bridge.</summary>
    Vector3 Clear(Vector3 head)
    {
        var to = head;
        to.z = Mathf.Clamp(head.z, pit.x + 1.3f, pit.y - 1.3f);
        if (Mathf.Abs(head.x) >= bridgeHalf)
            to.x = Mathf.Sign(head.x) * Mathf.Clamp(Mathf.Abs(head.x), bridgeHalf + 0.5f, 3f);
        else
            foreach (var part in footing) // into an empty place: down its middle, between the piers
            {
                var middle = part is BoxCollider box ? transform.InverseTransformPoint(part.transform.TransformPoint(box.center)) : Vector3.one * 99f;
                if (Mathf.Abs(middle.z - head.z) < 0.6f)
                    to.z = middle.z;
            }
        to -= head;
        to.y = 0f;
        return to;
    }

    /// <summary>Bare floor near where the player fell from: no piece lies there.</summary>
    Vector3 FindSpot(float x, bool far)
    {
        float z = far ? wakeZ.y : wakeZ.x, back = far ? 1f : -1f;
        var best = new Vector3(0f, 0f, z);
        float bestCost = float.MaxValue;
        for (int row = 0; row < 3; row++)
            for (int i = 0; i <= 12; i++)
            {
                var spot = new Vector3(Mathf.Lerp(-wakeAside, wakeAside, i / 12f), 0f, z + back * row * 0.5f);
                float cost = Mathf.Abs(spot.x - x) * 0.5f + row * 0.6f;
                // Only the things that can be lifted or stand there: the sphere stays clear of the floor itself.
                if (Physics.CheckCapsule(transform.TransformPoint(spot + Vector3.up * 0.5f), transform.TransformPoint(spot + Vector3.up * 1.6f),
                        0.42f, ~(1 << PlayerLayer), QueryTriggerInteraction.Ignore))
                    cost += 20f;
                if (cost >= bestCost)
                    continue;
                bestCost = cost;
                best = spot;
            }
        return best;
    }
}
