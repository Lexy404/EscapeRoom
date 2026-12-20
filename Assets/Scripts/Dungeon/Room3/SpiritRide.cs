using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

/// <summary>
/// The purified spirit of one of room 3's pillars, and the ride to its three orbs.
///  1. The pillar's bowl is lit (its spirit's ash burns in it): the spirit is born again out of the flame, filled with
///     its own colour, and settles beside the pillar, waiting to be ridden (a thought, then a hint: press A by it).
///  2. A by the spirit: a quick fade and the player stands on its back. It carries him (smoothly, the edges of the
///     view darkened: <see cref="ComfortVignette"/>) up to its three orbs on the shelves; they glow in its colour.
///  3. The orb picker: the three float out in front of him, the hall goes dark, the wand turns to Leviosa. Left
///     stick left / right: the next orb (the right stick still turns the view); A: look into it (it comes up close
///     and its vision clears, <see cref="VisionOrb"/>), A again: back; trigger: take it (it hangs on Leviosa);
///     B: back without one.
///  4. Back down to the pillar and off its back, the orb still on the wand: the player sets it into the iron holder
///     bolted to the pillar himself (released by it). The right one is taken in: the spirit pours itself into it as a
///     stream of fire in its colour and is gone, the orb catches fire and sends its beam on to the door lock
///     (<see cref="OrbSocket"/>); a wrong one cracks and bursts, and the spirit waits to be ridden again (one fewer
///     to choose from: no one gets stuck). Dropped anywhere else, it flies back to its shelf.
/// The player's rig is moved by setting the XR Origin; walking and the wand's buttons are off while riding (turning
/// stays on).
/// </summary>
public class SpiritRide : MonoBehaviour
{
    [SerializeField] private Brazier brazier;
    [SerializeField] private ShadowSpirit spirit;
    [SerializeField] private OrbSocket socket;
    [Tooltip("Its three orbs on the shelves (one is the riddle's answer).")]
    [SerializeField] private ProphecyOrb[] orbs = new ProphecyOrb[3];

    [Header("Places")]
    [Tooltip("Where the spirit waits beside its pillar.")]
    [SerializeField] private Transform perch;
    [Tooltip("Where it hovers in front of its orbs (its forward faces them).")]
    [SerializeField] private Transform hover;
    [Tooltip("Where the player is set down after the ride (on the floor).")]
    [SerializeField] private Transform dismount;

    [Header("The spirit")]
    [SerializeField] private Color fill = new Color(0.3f, 0.08f, 0.5f);
    [SerializeField] private Color rim = new Color(0.62f, 0.2f, 1f);
    [Tooltip("Scaled up so a rider fits on its back.")]
    [SerializeField] private float size = 1.6f;
    [Tooltip("Where the rider's feet are, in the spirit's frame (yaw only), m.")]
    [SerializeField] private Vector3 seat = new Vector3(0f, 0.35f, -0.15f);
    [SerializeField] private float mountReach = 2.6f;
    [SerializeField] private float flySpeed = 2.2f;

    [Header("Look")]
    [SerializeField] private Material vignetteMaterial;

    [Header("Texts (Hebrew)")]
    [SerializeField] private string invite = "מה...? אתה רוצה שאעלה עליך?";
    [SerializeField] private string mountHint = "התקרבו לרוח ולחצו A כדי לעלות עליה";
    [SerializeField, TextArea(3, 6)] private string pickerHint = "ג'ויסטיק שמאלי ימינה / שמאלה – מעבר בין הכדורים\nA – להציץ לחזון (ושוב A – לצאת)\nהדק – לקחת את הכדור בלוויוסה\nB – לחזור בלי כדור";
    [SerializeField, TextArea(2, 4)] private string placeHint = "הכדור מרחף על השרביט: קרבו אותו למעמד הברזל שעל העמוד, והוא יתיישב בו מעצמו.";
    [SerializeField] private string wrongOrb = "הכדור התלהט במעמד והתנפץ... זה לא החזון שהלהבות דיברו עליו.";
    [SerializeField] private string rightOrb = "הרוח הפכה לאש וזרמה אל תוך הכדור... וקרן אור יצאה ממנו!";

    [Header("Sounds")]
    [SerializeField] private AudioClip mountClip;
    [SerializeField] private AudioClip whooshClip;

    enum State { Idle, Emerge, Waiting, Riding, Picking, Done }

    static SpiritRide s_Riding;

    State m_State = State.Idle;
    InputAction m_A, m_B, m_Trigger, m_Stick;
    XROrigin m_Origin;
    CharacterController m_Body;
    readonly List<Behaviour> m_Frozen = new List<Behaviour>();
    bool m_OnBack, m_Hinted;
    AudioSource m_Audio;

    // the picker
    readonly List<ProphecyOrb> m_Choice = new List<ProphecyOrb>();
    readonly List<Vector3> m_Slots = new List<Vector3>();
    int m_Selected;
    bool m_Viewing, m_StickHeld;
    float m_PickerTime, m_ViewBlend;
    Vector3 m_ViewForward;
    ProphecyOrb m_Taken;
    bool m_PickDone, m_Cancelled;

    public bool IsDone => m_State == State.Done;

    void Awake()
    {
        m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 0.5f;
    }

    void OnEnable()
    {
        m_A = Button("RideA", "<XRController>{RightHand}/{PrimaryButton}", "<Keyboard>/e");
        m_B = Button("RideB", "<XRController>{RightHand}/{SecondaryButton}", "<Keyboard>/q");
        m_Trigger = Button("RideTrigger", "<XRController>{RightHand}/{TriggerButton}", "<Keyboard>/r");
        m_Stick = new InputAction("RideStick", InputActionType.Value, expectedControlType: "Vector2");
        // The left stick only: the right one turns the view (and pushes a lifted orb).
        m_Stick.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        m_Stick.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        m_Stick.Enable();
        if (brazier != null)
            brazier.LitChanged += OnLit;
        if (socket != null)
        {
            socket.Admits = Admits;
            socket.NeedsKindle = true; // its beam waits for the spirit's fire
            socket.Refused += OnRefused;
            socket.Accepted += OnAccepted;
        }
    }

    void OnDisable()
    {
        foreach (var a in new[] { m_A, m_B, m_Trigger, m_Stick })
        {
            a?.Disable();
            a?.Dispose();
        }
        m_A = m_B = m_Trigger = m_Stick = null;
        if (brazier != null)
            brazier.LitChanged -= OnLit;
        if (socket != null)
        {
            if (socket.Admits == (System.Func<ProphecyOrb, bool>)Admits)
                socket.Admits = null;
            socket.Refused -= OnRefused;
            socket.Accepted -= OnAccepted;
        }
        if (s_Riding == this)
            s_Riding = null;
    }

    static InputAction Button(string name, string xr, string key)
    {
        var a = new InputAction(name, InputActionType.Button);
        a.AddBinding(xr);
        a.AddBinding(key);
        a.Enable();
        return a;
    }

    void OnLit(Brazier b)
    {
        if (b.IsLit && m_State == State.Idle && spirit != null)
            StartCoroutine(Emerge());
    }

    // ---------------------------------------------------------------- 1. out of the fire

    IEnumerator Emerge()
    {
        m_State = State.Emerge;
        var fire = brazier.FirePosition;
        spirit.Purify(fire, fill, rim, size);
        if (spirit.IsLong)
        {
            // The dragon coils up out of the flame: its head climbs a widening spiral and the long body follows it
            // turn by turn out of the fire.
            const float rise = 4.2f;
            float turns = 1.6f;
            var start = Flat(Head() - fire);
            for (float t = 0f; t < rise; t += Time.deltaTime)
            {
                float k = t / rise;
                float angle = k * turns * Mathf.PI * 2f;
                float radius = Mathf.Lerp(0.15f, 1.1f, Mathf.SmoothStep(0f, 1f, k * 1.6f));
                var round = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.up) * start;
                var at = fire + round * radius + Vector3.up * (3.2f * Mathf.SmoothStep(0f, 1f, k));
                var tangent = Quaternion.AngleAxis(90f, Vector3.up) * round;
                // It looks where it flies, along its spiral: it turns to the player only once it has settled by
                // the pillar (staring at him all the way out of the fire looks wrong).
                Pose(at, tangent, Time.deltaTime * 3f);
                yield return null;
            }
        }
        else
        {
            // Up out of the flame, already turned the way it will fly (not at the player)...
            var top = fire + Vector3.up * 1.8f;
            var away = Flat(perch.position - fire);
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 2.2f);
                Pose(Vector3.Lerp(fire, top, k), away, Time.deltaTime);
                yield return null;
            }
        }
        // ...and down beside the pillar, looking where it goes; it turns to the player once it is there (Waiting).
        var from = spirit.transform.position;
        float seconds = Mathf.Max(1.6f, Vector3.Distance(from, perch.position) / 1.6f);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Smoother(t / seconds);
            var at = Vector3.Lerp(from, perch.position, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.6f);
            Pose(at, Flat(perch.position - from), Time.deltaTime);
            yield return null;
        }
        m_State = State.Waiting;
        Thought(invite, 4f);
        m_Hinted = false;
    }

    // ---------------------------------------------------------------- 2. waiting, riding

    void Update()
    {
        if (spirit == null)
            return;
        float dt = Time.deltaTime;
        if (m_State == State.Waiting)
        {
            // It hovers by the pillar, breathing, turned to the player.
            var at = perch.position + Vector3.up * (0.1f * Mathf.Sin(Time.time * 1.4f));
            Pose(at, Flat(Head() - at), dt);
            float near = Vector3.Distance(Flat3(Head()), Flat3(spirit.transform.position));
            if (near < mountReach + 1.5f && !m_Hinted && (GameHUD.Instance == null || !GameHUD.Instance.IsShowingMessage))
            {
                m_Hinted = true;
                Say(mountHint, 7f);
            }
            if (near < mountReach && s_Riding == null && !Holding() && m_A.WasPressedThisFrame())
                StartCoroutine(Ride());
        }
        else if (m_State == State.Picking)
            Picker(dt);
    }

    IEnumerator Ride()
    {
        s_Riding = this;
        m_State = State.Riding;
        ComfortVignette.Ensure(vignetteMaterial);
        Freeze();
        if (mountClip != null)
            m_Audio.PlayOneShot(mountClip, 0.8f);
        yield return Fade(1f, 0.25f);
        SnapRig(Seat());
        m_OnBack = true;
        yield return Fade(0f, 0.35f);
        yield return new WaitForSeconds(0.4f);

        // Up to the orbs.
        if (whooshClip != null)
            m_Audio.PlayOneShot(whooshClip, 0.7f);
        yield return Fly(spirit.transform.position, hover.position, hover.forward, true);

        // They answer its glow.
        foreach (var o in orbs)
            if (o != null && !o.IsBroken)
                StartCoroutine(GlowUp(o));
        yield return new WaitForSeconds(0.9f);
        StartPicker();
    }

    IEnumerator GlowUp(ProphecyOrb orb)
    {
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            float k = t / 1.2f;
            orb.Tint = rim * (1.2f + 2.5f * (1f - k) * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        orb.Tint = rim * 1.2f;
    }

    IEnumerator Fly(Vector3 from, Vector3 to, Vector3 faceAtEnd, bool up)
    {
        // A soft arc: out from the pillar, up (or down) and in; eased at both ends, never turning the player.
        var lift = Vector3.up * Mathf.Max(1.2f, Mathf.Abs(to.y - from.y) * 0.5f);
        var p1 = up ? from + lift : from + (to - from) * 0.15f + Vector3.up * 0.8f;
        var p2 = up ? to - Flat(faceAtEnd) * 2f + Vector3.up * 0.4f : to + lift * 0.6f;
        float length = Vector3.Distance(from, p1) + Vector3.Distance(p1, p2) + Vector3.Distance(p2, to);
        float seconds = Mathf.Max(3f, length / flySpeed);
        var last = from;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float u = Smoother(t / seconds);
            var at = Bezier(from, p1, p2, to, u);
            var dir = at - last;
            float speed = dir.magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
            last = at;
            float end = Mathf.SmoothStep(0f, 1f, (t / seconds - 0.75f) * 4f);
            var face = Vector3.Slerp(Flat(dir.sqrMagnitude > 1e-6f ? dir : spirit.transform.forward), Flat(faceAtEnd), end);
            Pose(at, face, Time.deltaTime);
            ComfortVignette.Tunnel = Mathf.Clamp01(speed / flySpeed) * 0.85f;
            yield return null;
        }
        Pose(to, Flat(faceAtEnd), 1f);
        ComfortVignette.Tunnel = 0f;
    }

    // ---------------------------------------------------------------- 3. the picker

    void StartPicker()
    {
        m_Choice.Clear();
        foreach (var o in orbs)
            if (o != null && !o.IsBroken)
                m_Choice.Add(o);
        var head = Camera.main.transform;
        var fwd = Flat(head.forward);
        // Turned towards the shelf if the player isn't looking that way.
        if (Vector3.Dot(fwd, Flat(hover.forward)) < 0.3f)
            fwd = Flat(hover.forward);
        m_Slots.Clear();
        int n = m_Choice.Count;
        float spread = n >= 3 ? 30f : 18f;
        for (int i = 0; i < n; i++)
        {
            float angle = (i - (n - 1) * 0.5f) * spread;
            m_Slots.Add(head.position + Quaternion.AngleAxis(angle, Vector3.up) * fwd * 0.55f + Vector3.down * 0.12f);
        }
        foreach (var o in m_Choice)
            o.BeginGuide();
        m_Selected = n / 2;
        m_Viewing = false;
        m_ViewBlend = 0f;
        m_PickerTime = 0f;
        m_Taken = null;
        m_PickDone = m_Cancelled = false;
        m_StickHeld = true;
        m_State = State.Picking;
        Urgent(pickerHint);
        // The wand is ready to take one.
        var leviosa = Leviosa();
        if (leviosa != null && leviosa.Unlocked && Wand.Instance.ActiveSpell != leviosa)
        {
            int index = -1;
            for (int i = 0; i < Wand.Instance.Spells.Count; i++)
                if (Wand.Instance.Spells[i] == leviosa)
                    index = i;
            Wand.Instance.SetActive(index);
        }
    }

    static LeviosaSpell Leviosa() => Wand.Instance != null ? Wand.Instance.FindSpell<LeviosaSpell>() : null;

    /// <summary>One of its orbs hangs on the wand (or burns in the claw): not now.</summary>
    bool Holding()
    {
        foreach (var o in orbs)
            if (o != null && !o.IsBroken && (o.IsCarried || o.IsGuided))
                return true;
        return m_Judging;
    }

    void Picker(float dt)
    {
        m_PickerTime += dt;
        float into = Mathf.SmoothStep(0f, 1f, m_PickerTime / 0.9f);
        ComfortVignette.Dim = into * 0.9f;
        var head = Camera.main.transform;

        if (m_PickerTime > 0.6f)
        {
            float x = m_Stick.ReadValue<Vector2>().x;
            if (Mathf.Abs(x) < 0.3f)
                m_StickHeld = false;
            else if (!m_StickHeld && Mathf.Abs(x) > 0.65f)
            {
                m_StickHeld = true;
                int next = Mathf.Clamp(m_Selected + (x > 0f ? 1 : -1), 0, m_Choice.Count - 1);
                if (next != m_Selected)
                {
                    m_Selected = next;
                    m_ViewForward = head.forward;
                    if (Wand.Instance != null)
                        Wand.Instance.Haptic(0.15f, 0.03f);
                }
            }
            if (m_A.WasPressedThisFrame())
            {
                m_Viewing = !m_Viewing;
                m_ViewForward = head.forward;
            }
            if (m_Trigger.WasPressedThisFrame())
            {
                m_Taken = m_Choice[m_Selected];
                m_PickDone = true;
            }
            else if (m_B.WasPressedThisFrame())
            {
                if (m_Viewing)
                    m_Viewing = false;
                else
                {
                    m_Cancelled = true;
                    m_PickDone = true;
                }
            }
        }
        m_ViewBlend = Mathf.MoveTowards(m_ViewBlend, m_Viewing ? 1f : 0f, dt / 0.6f);

        for (int i = 0; i < m_Choice.Count; i++)
        {
            var o = m_Choice[i];
            var vision = o.GetComponent<VisionOrb>();
            bool selected = i == m_Selected;
            float bob = 0.012f * Mathf.Sin(Time.time * 1.6f + i * 2f);
            var slot = m_Slots[i] + Vector3.up * bob;
            float scale = selected ? 1.5f : 1.15f;
            float reveal = 0f;
            if (selected && m_ViewBlend > 0f)
            {
                // Up close, nearly filling the view; the vision clears.
                var close = head.position + Vector3.Slerp(Flat(m_ViewForward), m_ViewForward.normalized, 0.6f).normalized * 0.4f;
                float v = Mathf.SmoothStep(0f, 1f, m_ViewBlend);
                slot = Vector3.Lerp(slot, close, v);
                scale = Mathf.Lerp(scale, 2.6f, v);
                reveal = v;
            }
            else if (m_ViewBlend > 0f)
                scale *= 1f - 0.4f * m_ViewBlend;
            var target = Vector3.Lerp(o.Home, slot, into);
            o.transform.position = Vector3.Lerp(o.transform.position, target, m_PickerTime < 0.9f ? 1f : dt * 10f);
            o.transform.localScale = Vector3.Lerp(o.transform.localScale, Vector3.one * Mathf.Lerp(1f, scale, into), dt * 8f);
            if (vision != null)
                vision.Reveal = Mathf.MoveTowards(vision.Reveal, reveal, dt * 2f);
            o.Tint = rim * (selected ? 1.8f : 0.9f);
        }

        if (m_PickDone)
        {
            DismissUrgent(pickerHint);
            foreach (var o in m_Choice)
            {
                var vision = o.GetComponent<VisionOrb>();
                if (vision != null)
                    vision.Reveal = 0f;
                if (o != m_Taken)
                    StartCoroutine(SendHome(o));
            }
            StartCoroutine(RideBack());
        }
    }

    IEnumerator SendHome(ProphecyOrb orb)
    {
        var from = orb.transform.position;
        var scale = orb.transform.localScale;
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.9f);
            orb.transform.position = Vector3.Lerp(from, orb.Home, k);
            orb.transform.localScale = Vector3.Lerp(scale, Vector3.one, k);
            yield return null;
        }
        orb.transform.localScale = Vector3.one;
        orb.EndGuide();
        orb.PlaceAt(orb.Home);
        orb.Tint = rim * 0.9f;
    }

    // ---------------------------------------------------------------- 4. back to the pillar

    IEnumerator RideBack()
    {
        m_State = State.Riding;
        var taken = m_Taken;
        if (taken != null)
        {
            // It hangs on Leviosa now, as any lifted thing does; the rig's flight carries it along (see MoveRig).
            taken.transform.localScale = Vector3.one;
            taken.EndGuide();
            taken.Levitatable.CanLift = true;
            var leviosa = Leviosa();
            if (leviosa != null)
                leviosa.Grab(taken.Levitatable);
        }
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            ComfortVignette.Dim = Mathf.Lerp(0.9f, 0f, t / 0.6f);
            yield return null;
        }
        ComfortVignette.Dim = 0f;
        var from = spirit.transform.position;
        yield return Fly(from, perch.position, Flat(perch.position - from), false);

        // Off its back.
        yield return Fade(1f, 0.25f);
        m_OnBack = false;
        SnapRig(dismount.position);
        Unfreeze();
        yield return Fade(0f, 0.35f);
        s_Riding = null;
        m_State = State.Waiting;
        m_Hinted = true;
        if (taken != null && taken.IsCarried)
            Say(placeHint, 9f);
    }

    // ---------------------------------------------------------------- 5. into the fire (by the player's own Leviosa)

    bool m_Judging;

    bool Admits(ProphecyOrb orb) => orb != null && orb.IsCorrect && System.Array.IndexOf(orbs, orb) >= 0;

    /// <summary>Not the vision the flames spoke of (or not this pillar's orb at all).</summary>
    void OnRefused(OrbSocket _, ProphecyOrb orb)
    {
        if (System.Array.IndexOf(orbs, orb) < 0)
        {
            orb.SendHome(false); // another spirit's orb: back to its own shelf
            return;
        }
        orb.Levitatable.CanLift = false;
        StartCoroutine(Crack(orb));
    }

    IEnumerator Crack(ProphecyOrb orb)
    {
        m_Judging = true;
        if (GameHUD.Instance != null)
            GameHUD.Instance.DismissMessage(placeHint);
        // The fire takes it... it glows red-hot... and cracks.
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            orb.Tint = Color.Lerp(rim, new Color(1.6f, 0.35f, 0.05f), t / 0.6f) * (1f + t * 2f);
            yield return null;
        }
        orb.Shatter(rim);
        Thought(wrongOrb, 4.5f);
        m_Judging = false;
        if (m_State == State.Waiting)
            m_Hinted = true;
    }

    void OnAccepted(OrbSocket _, ProphecyOrb orb)
    {
        if (m_State == State.Done || System.Array.IndexOf(orbs, orb) < 0)
            return;
        if (GameHUD.Instance != null)
            GameHUD.Instance.DismissMessage(placeHint);
        orb.Lock();
        orb.Tint = rim * 1.6f;
        foreach (var o in orbs)
            if (o != null && o != orb && !o.IsBroken)
                o.Tint = Color.clear;
        StartCoroutine(PourInto(orb));
    }

    /// <summary>
    /// Its work done, the spirit comes to the holder and pours itself into the orb as a stream of fire in its colour;
    /// when the last of it is in, the orb catches fire and its beam goes out.
    /// </summary>
    IEnumerator PourInto(ProphecyOrb orb)
    {
        m_State = State.Done;
        var target = orb.transform.position;
        var glow = spirit.GlowMaterial;

        // 1. Over to the holder: it hangs just out from the orb, a little above it, turned to it.
        var outward = Flat(target - brazier.transform.position);
        var near = target + outward * (spirit.IsLong ? 1.7f : 1.2f) + Vector3.up * (spirit.IsLong ? 0.9f : 0.55f);
        var from = spirit.transform.position;
        const float come = 1.6f;
        for (float t = 0f; t < come; t += Time.deltaTime)
        {
            float k = Smoother(t / come);
            var at = Vector3.Lerp(from, near, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.3f);
            Pose(at, target - at, Time.deltaTime * 1.5f);
            yield return null;
        }

        // 2. It pours itself in: fire streams off its whole body into the orb, and it fades away as it goes.
        var stream = Stream(glow);
        if (whooshClip != null)
            m_Audio.PlayOneShot(whooshClip, 0.8f);
        const float pour = 2.8f;
        float owed = 0f;
        var hot = new Color(1f, 0.62f, 0.25f);
        for (float t = 0f; t < pour; t += Time.deltaTime)
        {
            float k = t / pour;
            spirit.TameFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.95f, k));
            var at = Vector3.Lerp(near, target, 0.4f * Mathf.SmoothStep(0f, 1f, k));
            Pose(at, target - at, Time.deltaTime);
            float rate = 260f * (0.35f + Mathf.Sin(Mathf.Min(k * 1.15f, 1f) * Mathf.PI * 0.5f)) * (1f - 0.7f * k * k);
            for (owed += Time.deltaTime * rate; owed >= 1f; owed -= 1f)
            {
                var p = spirit.BodyPoint();
                float life = Random.Range(0.45f, 0.85f);
                // Straight into the orb, arriving just as it dies; a little swirl about the line.
                var to = target + Random.insideUnitSphere * 0.03f;
                var v = (to - p) / life + Random.insideUnitSphere * 0.25f;
                stream.Emit(new ParticleSystem.EmitParams
                {
                    position = p,
                    velocity = v,
                    startSize = Random.Range(0.13f, 0.28f),
                    startLifetime = life,
                    startColor = Color.Lerp(rim, hot, Random.Range(0f, 0.35f)) * 1.4f,
                    rotation = Random.Range(0f, 360f),
                    applyShapeToPosition = false
                }, 1);
            }
            orb.Tint = rim * Mathf.Lerp(1.6f, 4f, k);
            yield return null;
        }
        spirit.TameFade = 0f;
        spirit.ResetSpirit();

        // 3. The orb catches fire and its beam goes out.
        yield return new WaitForSeconds(0.25f);
        Flame(orb, glow, rim);
        if (socket != null)
            socket.Kindle();
        if (Wand.Instance != null)
            Wand.Instance.Haptic(0.4f, 0.2f);
        Thought(rightOrb, 4.5f);
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            orb.Tint = rim * Mathf.Lerp(7f, 2.6f, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        orb.Tint = rim * 2.6f;
        Destroy(stream.gameObject, 1.5f);
    }

    /// <summary>The fire stream: puffs sent one by one, shrinking as they reach the orb.</summary>
    static ParticleSystem Stream(Material material)
    {
        var go = new GameObject("SpiritStream");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 800;
        main.startSpeed = 0f;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.15f)));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.9f, 0.8f), new GradientAlphaKey(0f, 1f) });
        color.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    /// <summary>A small flame of the spirit's colour that keeps burning in the orb from now on.</summary>
    static void Flame(ProphecyOrb orb, Material material, Color color)
    {
        if (material == null)
            return;
        var go = new GameObject("OrbFlame");
        go.transform.SetParent(orb.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var hot = Color.Lerp(color, new Color(1f, 0.65f, 0.3f), 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(color * 1.3f, hot * 1.3f);
        var emission = ps.emission;
        emission.rateOverTime = 32f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.045f;
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.18f, 0.3f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.1f)));
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
    }

    // ---------------------------------------------------------------- the spirit's pose and the rider

    void Pose(Vector3 at, Vector3 face, float dt)
    {
        var t = spirit.transform;
        t.position = at;
        if (face.sqrMagnitude > 1e-4f)
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(face, Vector3.up), Mathf.Clamp01(dt * 2.5f));
        if (m_OnBack && m_Origin != null)
            MoveRig(Seat());
    }

    /// <summary>
    /// The player's head straight above <paramref name="feet"/> (his own height and facing; he may turn the view
    /// with the right stick or his head at any time). A lifted orb is carried along.
    /// </summary>
    void MoveRig(Vector3 feet)
    {
        var o = m_Origin.transform;
        var cam = m_Origin.Camera != null ? m_Origin.Camera.transform : Camera.main.transform;
        var head = cam.position - o.position;
        head.y = 0f;
        var to = feet - head;
        var delta = to - o.position;
        o.position = to;
        var leviosa = Leviosa();
        var carried = leviosa != null ? leviosa.Carried : null;
        if (carried != null && delta.sqrMagnitude > 0f)
        {
            carried.transform.position += delta;
            carried.Body.position = carried.transform.position;
        }
    }

    Vector3 Seat()
    {
        var t = spirit.transform;
        var yaw = Quaternion.LookRotation(Flat(t.forward), Vector3.up);
        return t.position + yaw * seat;
    }

    void Freeze()
    {
        if (m_Origin == null)
            m_Origin = FindAnyObjectByType<XROrigin>();
        if (m_Origin == null)
            return;
        m_Body = m_Origin.GetComponent<CharacterController>();
        m_Frozen.Clear();
        foreach (var p in m_Origin.GetComponentsInChildren<LocomotionProvider>(true))
            if (p.enabled && !p.GetType().Name.Contains("Turn")) // turning the view stays
            {
                p.enabled = false;
                m_Frozen.Add(p);
            }
        if (m_Body != null && m_Body.enabled)
        {
            m_Body.enabled = false;
            m_Frozen.Add(null); // marks: the body was on
        }
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(false);
    }

    void Unfreeze()
    {
        bool body = false;
        foreach (var b in m_Frozen)
        {
            if (b == null)
                body = true;
            else
                b.enabled = true;
        }
        m_Frozen.Clear();
        if (body && m_Body != null)
            m_Body.enabled = true;
        if (Wand.Instance != null)
            Wand.Instance.SetInputEnabled(true);
        Physics.SyncTransforms();
    }

    /// <summary>The player's feet to <paramref name="feet"/>, his head straight above it (height and facing are his own).</summary>
    void SnapRig(Vector3 feet)
    {
        if (m_Origin == null)
            return;
        MoveRig(feet);
        Physics.SyncTransforms();
    }

    IEnumerator Fade(float to, float seconds)
    {
        float from = ComfortVignette.Dim;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            ComfortVignette.Dim = Mathf.Lerp(from, to, t / seconds);
            yield return null;
        }
        ComfortVignette.Dim = to;
    }

    // ---------------------------------------------------------------- helpers

    static Vector3 Head()
    {
        var cam = Camera.main;
        return cam != null ? cam.transform.position : Vector3.zero;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
    }

    static Vector3 Flat3(Vector3 v) => new Vector3(v.x, 0f, v.z);

    static float Smoother(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    static void Thought(string text, float seconds)
    {
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(text))
            GameHUD.Instance.ShowMessage(text, seconds, GameHUD.MessageStyle.Thought);
    }

    static void Say(string text, float seconds)
    {
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(text))
            GameHUD.Instance.ShowMessage(text, seconds);
    }

    static void Urgent(string text)
    {
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(text))
            GameHUD.Instance.ShowUrgent(text, 600f);
    }

    static void DismissUrgent(string text)
    {
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(text))
            GameHUD.Instance.DismissMessage(text);
    }
}
