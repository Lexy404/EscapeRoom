using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Switches off the rooms the player has left behind, as far as each room allows, and brings them back when he walks
/// back (the way back is never closed). On Dungeon_Zone; every rule names a room and the box (dungeon space) the head
/// must be in for the room to be awake. It goes to sleep once the head is <see cref="margin"/> metres outside the box,
/// so walking along an edge does not flicker.
///  - Deactivate: the whole room is switched off (drawing, scripts, sound, particles, physics). Only for rooms whose
///    scripts can take it (rooms 1, 2 and the spider tunnel).
///  - Hide: nothing is drawn, sounds and particles pause; scripts keep running (room 3: it also holds things the
///    player needs everywhere, such as the bare-hands wand).
/// A room that something else has switched off (room 2 before room 1's wall opens) is left alone: only what this
/// component put to sleep is woken again.
/// </summary>
[DefaultExecutionOrder(900)] // before RoomSight (1000), after whatever moves the player
public class RoomCulling : MonoBehaviour
{
    public enum Mode { Deactivate, Hide }

    [System.Serializable]
    public class Rule
    {
        public GameObject room;
        public Mode mode = Mode.Deactivate;
        [Tooltip("Dungeon space: while the head is inside, the room is awake.")]
        public Bounds awake = new Bounds(Vector3.zero, Vector3.one * 1000f);
        [System.NonSerialized] public bool asleep;
        [System.NonSerialized] public List<Renderer> hidden;
        [System.NonSerialized] public List<AudioSource> paused;
        [System.NonSerialized] public List<ParticleSystem> stopped;
    }

    [SerializeField] private Rule[] rules;
    [SerializeField] private float margin = 1.5f;

    public void Setup(Rule[] newRules) => rules = newRules;

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || rules == null)
            return;
        var head = transform.InverseTransformPoint(cam.transform.position);
        foreach (var r in rules)
        {
            if (r.room == null)
                continue;
            if (!r.asleep)
            {
                var outer = r.awake;
                outer.Expand(margin * 2f);
                if (!outer.Contains(head))
                    Sleep(r);
            }
            else if (r.awake.Contains(head))
                Wake(r);
        }
    }

    /// <summary>Wakes every room (before a replay or a skip moves the player, or when this is switched off).</summary>
    public void WakeAll()
    {
        if (rules == null)
            return;
        foreach (var r in rules)
            if (r.asleep)
                Wake(r);
    }

    void OnDisable() => WakeAll();

    void Sleep(Rule r)
    {
        if (r.mode == Mode.Deactivate)
        {
            if (!r.room.activeSelf)
                return; // switched off by someone else: not ours to wake later
            r.room.SetActive(false);
            r.asleep = true;
            return;
        }
        r.hidden = new List<Renderer>();
        foreach (var x in r.room.GetComponentsInChildren<Renderer>(true))
            if (x.enabled)
            {
                x.enabled = false;
                r.hidden.Add(x);
            }
        r.paused = new List<AudioSource>();
        foreach (var a in r.room.GetComponentsInChildren<AudioSource>(true))
            if (a.isPlaying)
            {
                a.Pause();
                r.paused.Add(a);
            }
        r.stopped = new List<ParticleSystem>();
        foreach (var p in r.room.GetComponentsInChildren<ParticleSystem>(true))
            if (p.isPlaying)
            {
                p.Pause(false);
                r.stopped.Add(p);
            }
        r.asleep = true;
    }

    void Wake(Rule r)
    {
        r.asleep = false;
        if (r.mode == Mode.Deactivate)
        {
            r.room.SetActive(true);
            return;
        }
        foreach (var x in r.hidden)
            if (x != null)
                x.enabled = true;
        foreach (var a in r.paused)
            if (a != null)
                a.UnPause();
        foreach (var p in r.stopped)
            if (p != null)
                p.Play(false);
        r.hidden = null;
        r.paused = null;
        r.stopped = null;
    }
}
