using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's visible body: two hands in robe sleeves instead of the controller models, the right hand
/// holding the wand. The hands are a rigged model ("First Person hands rigged" by DavidFischer, CC-BY-4.0, see
/// Assets/Art/Hands) posed once into a static grip (fingers don't move) and baked into plain meshes, so they cost
/// no skinning at runtime.
/// Everything follows the controllers' aim pose; tune the offsets in the inspector while looking at it in VR.
/// </summary>
public class PlayerHands : MonoBehaviour
{
    [Header("Rig")]
    [SerializeField] private Transform rightController;
    [SerializeField] private Transform leftController;
    [Tooltip("Controller models etc. to hide (the hands replace them).")]
    [SerializeField] private GameObject[] hideObjects;

    [Header("Models")]
    [Tooltip("Rigged hand models: a single hand (XR Hands sample: R_IndexProximal ...) or a pair of arms (Blender basic rig: f_index.01.R ...). Right and left may be the same model.")]
    [SerializeField] private GameObject rightHandModel;
    [SerializeField] private GameObject leftHandModel;
    [Tooltip("Hand size: from the wrist joint to the tip of the middle finger, along its bones (m). The models are scaled to it.")]
    [SerializeField] private float handLength = 0.18f;

    [Header("Materials")]
    [SerializeField] private Material skinMaterial;
    [Tooltip("The fingernails; none = no nails.")]
    [SerializeField] private Material nailMaterial;
    [SerializeField] private Material robeMaterial;
    [SerializeField] private Material robeLiningMaterial;
    [SerializeField] private Material wandMaterial;

    [Header("Pose in the controller's space (aim pose: +Z points where the controller points)")]
    [Tooltip("Where the middle of the wand's handle sits.")]
    [SerializeField] private Vector3 gripPoint = new Vector3(0f, -0.025f, -0.06f);
    [Tooltip("Rotation of the wand relative to the controller (0 = pointing exactly where the controller points).")]
    [SerializeField] private Vector3 wandEuler = new Vector3(8f, 0f, 0f);
    [Tooltip("Turn of the right hand around the wand (degrees): 0 = back of the hand facing right, -90 = facing up (palm down, index finger on top of the wand).")]
    [SerializeField] private float wandRoll = -90f;

    [Header("Right hand: index finger laid along the wand")]
    [Tooltip("How the index finger bends beyond the model's rest pose (degrees): knuckle, middle joint, tip joint; negative straightens. The wand is laid under its fingertip.")]
    [SerializeField] private Vector3 indexBend = new Vector3(34f, -8f, -2f);
    [Tooltip("Where the index fingertip's pad rests on the wand: distance from the wand's end (m). The handle behind it lies against the palm.")]
    [SerializeField] private float indexPadAlong = 0.08f;
    [Tooltip("Where on the index fingertip's pad the wand lies (degrees round the finger): 0 = right under it, positive = towards the thumb, leaving the middle finger room to pass beside the wand.")]
    [SerializeField] private float indexPadSide = 35f;
    [Tooltip("How the wand turns under the index finger (degrees): positive moves its end towards the middle of the palm.")]
    [SerializeField] private float wandYaw = 8f;
    [Tooltip("Where the thumb's tip presses on the wand's side: how far behind the index fingertip's pad (m).")]
    [SerializeField] private float thumbTipBack = 0.02f;
    [Tooltip("...and how high on the wand's side (degrees: 0 = level with its axis, 90 = on top).")]
    [SerializeField] private float thumbTipAngle = 30f;
    [Tooltip("Final fit of the wand in the finished hand (the fingers don't follow): how far it moves, in its own axes (m; -X = towards the thumb, +Y = towards the index finger) ...")]
    [SerializeField] private Vector3 wandShift = new Vector3(-0.00225f, 0.003f, 0f);
    [Tooltip("... and how it tilts about the middle of the grip (degrees).")]
    [SerializeField] private Vector3 wandTilt = new Vector3(-2f, 0f, 0f);
    [SerializeField] private Vector3 leftHandPosition = new Vector3(-0.001f, -0.016f, -0.049f);
    [Tooltip("The left hand upright: knuckles one above the other, thumb on top, palm facing in, pointing forward.")]
    [SerializeField] private Vector3 leftHandEuler = new Vector3(-17f, -1.7f, 83.8f);
    [Tooltip("The open left hand: how its four fingers bend (degrees) at the knuckle, middle joint and tip joint; 0 = straight on from the bone before.")]
    [SerializeField] private Vector3 leftFingerBend = new Vector3(12f, 25f, 15f);
    [Tooltip("How much of the model's fan the open left hand's fingers keep (0 = all turned to run along the middle finger, 1 = spread as modelled). A finger never turns into the one next to it.")]
    [SerializeField] private float leftFingerSpread = 0.35f;
    [Tooltip("Where the left thumb points, in the left controller's space (+Z = where the controller points, +Y = its top): a little above +Z, so it lies level while the controller is held tilted down a little.")]
    [SerializeField] private Vector3 leftThumbAim = new Vector3(0.16f, 0.17f, 1f);
    [Tooltip("How far the left thumb's base swings out in front of the palm (degrees), so the thumb stands off it rather than lying along its edge.")]
    [SerializeField] private float leftThumbSwing = 27f;
    [Tooltip("The left thumb's phalanges' lengths (proximal, distal), as shares of the model's.")]
    [SerializeField] private Vector2 leftThumbLength = new Vector2(1f, 1f);
    [Tooltip("How much flesh comes off the outside of the left thumb's base, between the wrist and its first knuckle (m); the model's bulges there.")]
    [SerializeField] private float leftThumbBaseSlim = 0.0055f;

    [Header("Sleeves")]
    [Tooltip("Where the shoulders are, from the head: down, sideways (each side) and back (m). The sleeves run from the cuff towards them, so the arms always reach to the body.")]
    [SerializeField] private float shoulderDrop = 0.22f;
    [SerializeField] private float shoulderWidth = 0.17f;
    [SerializeField] private float shoulderBack = 0.06f;
    [Tooltip("Where the sleeve ends, short of the shoulder (m), so it never comes up to the eyes.")]
    [SerializeField] private float shoulderGap = 0.08f;
    [Tooltip("How much the sleeve widens from the cuff to the shoulder.")]
    [SerializeField] private float sleeveWiden = 1.3f;
    [Tooltip("Arm lengths (m): shoulder to elbow, elbow to wrist. The elbow is solved from them every frame.")]
    [SerializeField] private float upperArmLength = 0.28f;
    [SerializeField] private float forearmLength = 0.26f;
    [Tooltip("Which way the elbows point: outwards, down and back (weights).")]
    [SerializeField] private Vector3 elbowHint = new Vector3(0.6f, -1f, -0.3f);
    [Tooltip("Radius of the sleeve's bend at the elbow (m).")]
    [SerializeField] private float elbowBend = 0.06f;
    [Tooltip("How far the wrist may bend (degrees) to point the forearm at the elbow.")]
    [SerializeField] private float maxWristBend = 35f;
    [SerializeField] private float cuffRadius = 0.044f;
    [Tooltip("How far the cuff reaches from the wrist joint towards the hand (m), so the model's cut-off wrist stays inside.")]
    [SerializeField] private float cuffForward = 0.018f;
    [Tooltip("How the forearm bends away from the hand at the wrist (Euler, in the hand's space; zero = a straight wrist).")]
    [SerializeField] private Vector3 rightWristBend = new Vector3(-10f, -25f, 0f);
    [SerializeField] private Vector3 leftWristBend = new Vector3(-10f, 25f, 0f);

    public Transform WandTip { get; private set; }
    public Transform RightController => rightController;
    public Transform LeftController => leftController;

    const float WandLength = 0.34f;
    const float HandleMiddle = 0.04f;
    const float HandleRadius = 0.0106f; // the handle's thickest part (its rings), so no finger sinks into it

    Transform m_RightRig, m_LeftRig;

    /// <summary>A sleeve whose shape follows the arm every frame.</summary>
    class Sleeve
    {
        public Transform cuff;
        public Quaternion restRotation; // the cuff's local rotation with a straight wrist (wristBend)
        public float side; // +1 right, -1 left
        public Mesh outer, inside;
        public readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
    }

    readonly List<Sleeve> m_Sleeves = new List<Sleeve>();
    Transform m_Head;

    void Awake()
    {
        Build();
    }

    void LateUpdate()
    {
        UpdateSleeves();
    }

    /// <summary>Bends each sleeve from its cuff towards the shoulder on its side.</summary>
    public void UpdateSleeves()
    {
        if (m_Head == null)
        {
            var cam = Camera.main;
            if (cam == null)
                return;
            m_Head = cam.transform;
        }
        Vector3 flatForward = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up);
        flatForward = flatForward.sqrMagnitude > 1e-4f ? flatForward.normalized : Vector3.forward;
        Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward);
        foreach (var sleeve in m_Sleeves)
        {
            if (sleeve.cuff == null)
                continue;
            Vector3 shoulder = m_Head.position + Vector3.down * shoulderDrop + flatRight * (shoulderWidth * sleeve.side)
                               - flatForward * shoulderBack;
            Vector3 wrist = sleeve.cuff.position;
            Vector3 hint = flatRight * (elbowHint.x * sleeve.side) + Vector3.up * elbowHint.y + flatForward * elbowHint.z;
            Vector3 elbow = SolveElbow(shoulder, wrist, upperArmLength, forearmLength, hint);

            // The wrist bends (within limits) so the forearm leaves the cuff towards the elbow. The forearm is
            // straight, so the elbow ends up where it points: the cuff always sits square on the wrist.
            sleeve.cuff.localRotation = sleeve.restRotation;
            Vector3 natural = -sleeve.cuff.forward;
            Vector3 towardsElbow = (elbow - wrist).normalized;
            Vector3 forearm = Vector3.RotateTowards(natural, towardsElbow, maxWristBend * Mathf.Deg2Rad, 0f);
            sleeve.cuff.rotation = Quaternion.FromToRotation(natural, forearm) * sleeve.cuff.rotation;
            elbow = wrist + forearm * forearmLength;

            // A straight forearm, a soft bend at the elbow (as cloth does), the upper arm on towards the shoulder.
            Vector3 elbowLocal = sleeve.cuff.InverseTransformPoint(elbow);
            Vector3 upperArm = sleeve.cuff.InverseTransformPoint(shoulder) - elbowLocal;
            Vector3 end = elbowLocal + upperArm * Mathf.Max(0f, upperArm.magnitude - shoulderGap) / Mathf.Max(upperArm.magnitude, 1e-4f);
            WandMeshes.ArmSleeve(sleeve.outer, elbowLocal, end, elbowBend, cuffRadius, sleeveWiden, false, sleeve.vertices, sleeve.normals);
            WandMeshes.ArmSleeve(sleeve.inside, elbowLocal, end, elbowBend, cuffRadius - 0.003f, sleeveWiden, true, sleeve.vertices, sleeve.normals);
        }
    }

    /// <summary>Two-bone IK: where the elbow is for an arm from shoulder to wrist, bending towards hint.</summary>
    static Vector3 SolveElbow(Vector3 shoulder, Vector3 wrist, float upper, float lower, Vector3 hint)
    {
        Vector3 toWrist = wrist - shoulder;
        float d = toWrist.magnitude;
        if (d < 1e-4f)
            return shoulder + hint.normalized * upper;
        Vector3 u = toWrist / d;
        Vector3 v = Vector3.ProjectOnPlane(hint, u);
        v = v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.Cross(u, Vector3.right).normalized;
        d = Mathf.Min(d, (upper + lower) * 0.999f);
        float along = (upper * upper - lower * lower + d * d) / (2f * d);
        float across = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        return shoulder + u * along + v * across;
    }

    [ContextMenu("Rebuild")]
    public void Build()
    {
        m_Sleeves.Clear();
        if (m_RightRig != null)
            DestroyImmediateSafe(m_RightRig.gameObject);
        if (m_LeftRig != null)
            DestroyImmediateSafe(m_LeftRig.gameObject);

        // The starter rig's gaze-triggered button hints (CalloutGazeController) would pop up labels around the
        // hands, and warn if their callouts are hidden, so they go off first. The poke pointer's little visual
        // isn't needed either (poking still works).
        foreach (var controller in new[] { rightController, leftController })
        {
            if (controller == null)
                continue;
            foreach (var behaviour in controller.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour != null && behaviour.GetType().Name == "CalloutGazeController")
                    behaviour.enabled = false;
            foreach (var t in controller.GetComponentsInChildren<Transform>(true))
                if (t.name == "Poke Point")
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                        r.enabled = false;
        }
        if (hideObjects != null)
            foreach (var go in hideObjects)
                if (go != null)
                    go.SetActive(false);

        if (rightController != null)
        {
            m_RightRig = new GameObject("RightHandRig").transform;
            m_RightRig.SetParent(rightController, false);

            // The wand, its handle centred on the grip point.
            var wandRotation = Quaternion.Euler(wandEuler);
            var wand = CreateMeshObject("Wand", m_RightRig, WandMeshes.Wand(WandLength), wandMaterial);
            wand.localRotation = wandRotation;
            wand.localPosition = gripPoint - wandRotation * new Vector3(0f, 0f, HandleMiddle);
            WandTip = new GameObject("WandTip").transform;
            WandTip.SetParent(wand, false);
            WandTip.localPosition = new Vector3(0f, 0f, WandLength + 0.004f);

            // The index finger lies along the top of the wand, the wand's end rests in the palm, the thumb presses
            // on its side and the other fingers curl under it. BuildHand finds where the wand lies in the hand
            // model's space (grip.a = its end, grip.b = under the index fingertip).
            var grip = Grip.Pointer;
            var hand = BuildHand(rightHandModel, false, m_RightRig, "RightHand", ref grip, out var wrist);
            if (hand != null)
            {
                Vector3 alongHand = (grip.b - grip.a).normalized;
                Vector3 backOfHand = Vector3.ProjectOnPlane(Vector3.up, alongHand).normalized;

                Vector3 wandDirection = wandRotation * Vector3.forward;
                Vector3 backOfHandWanted = Quaternion.AngleAxis(-wandRoll, wandDirection) * (wandRotation * Vector3.right);
                hand.localRotation = Quaternion.LookRotation(wandDirection, backOfHandWanted)
                                     * Quaternion.Inverse(Quaternion.LookRotation(alongHand, backOfHand));
                hand.localPosition = wand.localPosition - hand.localRotation * grip.a;
                AddSleeve(hand, wrist, rightWristBend, 1f);

                // The fingers are posed against capsules, the skin is a little off them: the wand moves from the middle
                // finger to the thumb, so it touches neither from the inside nor leaves a gap.
                var tilt = Quaternion.Euler(wandTilt);
                var pivot = new Vector3(0f, 0f, 0.05f);
                wand.localPosition += wandRotation * (wandShift + pivot - tilt * pivot);
                wand.localRotation = wandRotation * tilt;
                PressOnWand(hand.Find("Mesh"), wand);
            }
        }

        if (leftController != null)
        {
            m_LeftRig = new GameObject("LeftHandRig").transform;
            m_LeftRig.SetParent(leftController, false);
            // The left hand is open and relaxed: fingers straight on from the palm and a little bent further out, the
            // thumb short and level beside them.
            var leftRotation = Quaternion.Euler(leftHandEuler);
            var open = Grip.Open(leftFingerBend, leftFingerSpread, Quaternion.Inverse(leftRotation) * leftThumbAim.normalized,
                leftThumbLength, leftThumbSwing, leftThumbBaseSlim);
            var hand = BuildHand(leftHandModel, true, m_LeftRig, "LeftHand", ref open, out var wrist);
            if (hand != null)
            {
                hand.localRotation = leftRotation;
                hand.localPosition = leftHandPosition;
                AddSleeve(hand, wrist, leftWristBend, -1f);
            }
        }
        UpdateSleeves();
    }

    /// <summary>The thumb's pad gives where it presses on the wand: skin inside the wand moves out onto its surface.</summary>
    static void PressOnWand(Transform hand, Transform wand)
    {
        var mesh = hand.GetComponent<MeshFilter>().sharedMesh;
        var vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = wand.InverseTransformPoint(hand.TransformPoint(vertices[i]));
            if (p.z < 0f || p.z > WandLength)
                continue;
            var across = new Vector2(p.x, p.y);
            float surface = WandMeshes.Radius(p.z, WandLength) + 0.0001f;
            if (across.magnitude >= surface || across.magnitude < 1e-5f)
                continue;
            across *= surface / across.magnitude;
            vertices[i] = hand.InverseTransformPoint(wand.TransformPoint(new Vector3(across.x, across.y, p.z)));
        }
        mesh.vertices = vertices;
    }

    // ---------------------------------------------------------------- hands

    /// <summary>A cylinder in hand model space that the fingers close around, or an empty fist.</summary>
    struct Grip
    {
        public Vector3 a, b;
        public float radius;
        public bool thumbOnTop; // the thumb presses on the handle (wand) rather than resting on the index finger
        public bool fist; // no handle: the fingers roll up until their tips press into the palm
        // The index finger lies along the wand and the thumb presses on its side; the wand is fitted to the hand
        // (a = its end, in the palm; b = its axis under the index fingertip's pad).
        public bool pointer;
        // No handle, an open hand: the fingers bent to fingerBend and drawn together to fingerSpread of their fan, the
        // thumb (its phalanges at thumbLength of the model's) pointing along thumbAim (hand model space).
        public bool open;
        public Vector3 fingerBend, thumbAim;
        public float fingerSpread;
        public Vector2 thumbLength;
        public float thumbSwing; // how far its metacarpal swings out in front of the palm (degrees)
        public float thumbBaseSlim; // how much comes off the outside of its base (m)
        public static Grip Fist => new Grip { fist = true };
        public static Grip Open(Vector3 fingerBend, float fingerSpread, Vector3 thumbAim, Vector2 thumbLength, float thumbSwing,
            float thumbBaseSlim) =>
            new Grip { open = true, fingerBend = fingerBend, fingerSpread = fingerSpread, thumbAim = thumbAim, thumbLength = thumbLength,
                thumbSwing = thumbSwing, thumbBaseSlim = thumbBaseSlim };
        public static Grip Pointer => new Grip { pointer = true, thumbOnTop = true, radius = HandleRadius };
    }

    /// <summary>How far each joint may bend (degrees): fingers proximal, intermediate, distal; for the thumb
    /// a swings it across the palm (metacarpal), b and c curl it (proximal, distal).</summary>
    struct Curl
    {
        public float a, b, c;
        public Curl(float a, float b, float c) { this.a = a; this.b = b; this.c = c; }
    }

    /// <summary>A phalanx as a capsule (hand model space).</summary>
    struct Capsule
    {
        public Vector3 a, b;
        public float radius;
        public Capsule(Vector3 a, Vector3 b, float radius) { this.a = a; this.b = b; this.radius = radius; }
    }

    static readonly string[] FingerOrder = { "Index", "Middle", "Ring", "Little", "Thumb" };
    // The open hand draws its fingers together towards the middle one, so that one is posed first; each other finger
    // keeps clear of the one next to it on the middle finger's side.
    static readonly string[] OpenOrder = { "Middle", "Index", "Ring", "Little", "Thumb" };
    static readonly Dictionary<string, string> InnerNeighbour = new Dictionary<string, string>
    {
        { "Index", "Middle" }, { "Ring", "Middle" }, { "Little", "Ring" },
    };

    // Upper limits; each joint stops earlier as soon as its finger touches the handle.
    static readonly Dictionary<string, Curl> CurlLimits = new Dictionary<string, Curl>
    {
        { "Index", new Curl(80f, 100f, 70f) },
        { "Middle", new Curl(85f, 100f, 70f) },
        { "Ring", new Curl(88f, 100f, 70f) },
        { "Little", new Curl(90f, 100f, 70f) },
        { "Thumb", new Curl(0f, 70f, 50f) }, // the fist's thumb folds over the index finger without swinging under it
    };

    // The pointer grip: the fingers under the wand hang loosely, bent most at the knuckle (the middle one curls
    // under the wand and stops on it).
    static readonly Dictionary<string, Curl> PointerCurl = new Dictionary<string, Curl>
    {
        { "Middle", new Curl(70f, 60f, 30f) },
        { "Ring", new Curl(75f, 45f, 25f) },
        { "Little", new Curl(80f, 45f, 25f) },
        { "Thumb", new Curl(40f, 40f, 25f) }, // how the thumb's knuckle and tip joint share its bend
    };

    // Half-thickness of the phalanges (proximal, intermediate, distal; the thumb's metacarpal, proximal, distal),
    // measured on the model's mesh when a hand is built (MeasureRadii).
    static readonly float[] FingerRadius = { 0.0095f, 0.0085f, 0.0075f };
    static readonly float[] ThumbRadius = { 0.012f, 0.0095f, 0.008f };
    // How much of the forearm stays on a hand, behind the wrist joint (m): enough to fill the cuff, short enough to
    // stay inside the sleeve when the wrist bends.
    const float ForearmStub = 0.03f;
    const int CloseSteps = 60;
    public static string PoseLog = ""; // TEMP debug


    /// <summary>
    /// Instantiates a hand model, closes the fingers of one of its hands around the grip and bakes that hand, with a
    /// stub of the forearm, into a static mesh. The model may be a single hand or a pair of arms. It is posed in a
    /// space of the hand's own: the wrist joint at (0, 0, -0.08), fingers along +Z, the palm facing -Y, the thumb
    /// towards -X on a right hand (+X on a left one), scaled to handLength. Returns the hand's root (in that space)
    /// and the wrist position in it.
    /// </summary>
    Transform BuildHand(GameObject model, bool left, Transform parent, string name, ref Grip grip, out Vector3 wrist)
    {
        wrist = new Vector3(0f, 0f, -0.08f);
        if (model == null)
            return null;
        var instance = Instantiate(model);
        instance.name = name + "_Posing";
        var smr = instance.GetComponentInChildren<SkinnedMeshRenderer>();

        // Bones by joint name ("IndexProximal", "ThumbTip", "Wrist", ...).
        var bones = new Dictionary<string, Transform>();
        var jointOf = new Dictionary<Transform, string>();
        bool rigAxes = false; // a Blender rig: every finger bone, the thumb's too, bends about its own X axis
        foreach (var bone in instance.GetComponentsInChildren<Transform>())
        {
            string joint = JointName(bone.name, left);
            if (joint == null)
                continue;
            bones[joint] = bone;
            jointOf[bone] = joint;
            rigAxes |= bone.name.Contains(".");
        }
        foreach (var needed in new[] { "Wrist", "IndexProximal", "MiddleProximal", "MiddleIntermediate", "MiddleDistal", "MiddleTip", "LittleProximal" })
            if (smr == null || !bones.ContainsKey(needed))
            {
                DestroyImmediateSafe(instance);
                return null;
            }

        // The hand's own space: a root at the origin, the model under it turned, moved and scaled into place.
        Vector3 wristAt = bones["Wrist"].position, knuckle = bones["MiddleProximal"].position;
        Vector3 forward = (knuckle - wristAt).normalized;
        Vector3 littleSide = Vector3.ProjectOnPlane(bones["LittleProximal"].position - bones["IndexProximal"].position, forward).normalized;
        Vector3 back = Vector3.Cross(forward, left ? -littleSide : littleSide);
        float length = (knuckle - wristAt).magnitude
                       + (bones["MiddleIntermediate"].position - knuckle).magnitude
                       + (bones["MiddleDistal"].position - bones["MiddleIntermediate"].position).magnitude
                       + (bones["MiddleTip"].position - bones["MiddleDistal"].position).magnitude;
        float scale = handLength / Mathf.Max(length, 1e-4f);
        Quaternion toSpace = Quaternion.Inverse(Quaternion.LookRotation(forward, back));
        Vector3 origin = wristAt + forward * (-wrist.z / scale);
        var space = new GameObject(name + "_Posing").transform;
        instance.transform.SetParent(space, true);
        instance.transform.localPosition = scale * (toSpace * (instance.transform.position - origin));
        instance.transform.localRotation = toSpace * instance.transform.rotation;
        instance.transform.localScale *= scale;
        wrist = space.InverseTransformPoint(bones["Wrist"].position);

        // Fingers that miss the handle (or make a fist) stop on the palm: its skin as the open hand has it (the palm
        // itself doesn't move).
        var skin = new List<Vector3>();
        var palmSkin = new List<Vector3>(); // the skin that moves with the palm (and the ball of the thumb), not a finger
        var open = new Mesh();
        smr.BakeMesh(open, true);
        var openVertices = open.vertices;
        var openNormals = open.normals;
        var weights = smr.sharedMesh.boneWeights;
        var positions = new Vector3[openVertices.Length];
        for (int i = 0; i < openVertices.Length; i++)
        {
            var p = space.InverseTransformPoint(smr.transform.TransformPoint(openVertices[i]));
            positions[i] = p;
            if ((p - wrist).magnitude > 0.3f)
                continue; // the other arm of a pair
            skin.Add(p);
            // Skin partly on the palm's bones counts too: the web of the thumb, the edge of the ball of the thumb.
            if (i < weights.Length && PalmWeight(smr.bones, weights[i], jointOf) >= 0.15f)
                palmSkin.Add(p);
        }
        DestroyImmediateSafe(open);
        MeasureRadii(space, positions, weights, smr.bones, jointOf, bones);

        Vector3 thumbSide = bones.TryGetValue("ThumbMetacarpal", out var thumbBone)
            ? Vector3.right * Mathf.Sign(space.InverseTransformPoint(thumbBone.position).x - wrist.x)
            : (left ? Vector3.right : Vector3.left);
        // Where each bit of skin is on the open hand, for the skin's map (Skin.shader): across (towards the thumb), along,
        // and how much it faces up out of the back of the hand.
        var places = new Vector4[positions.Length];
        for (int i = 0; i < places.Length; i++)
            places[i] = new Vector4(positions[i].x * thumbSide.x, positions[i].z,
                space.InverseTransformDirection(smr.transform.TransformDirection(openNormals[i])).normalized.y, 0f);

        // The thumb closes last and also stops on the index finger, so it rests on it instead of sinking in.
        var obstacles = new List<Capsule>();
        var previous = new List<Capsule>(); // the finger closed just before (a finger turning sideways stops on it)
        var posedFingers = new Dictionary<string, List<Capsule>>(); // each finger as posed, for its neighbours
        Vector3 middleDirection = Vector3.forward;
        if (bones.TryGetValue("MiddleIntermediate", out var middleIntermediate))
            middleDirection = Vector3.ProjectOnPlane(space.InverseTransformPoint(middleIntermediate.position)
                                                     - space.InverseTransformPoint(bones["MiddleProximal"].position), Vector3.up);
        foreach (var finger in grip.open ? OpenOrder : FingerOrder)
        {
            var pair = new KeyValuePair<string, Curl>(finger,
                grip.pointer && PointerCurl.ContainsKey(finger) ? PointerCurl[finger] : CurlLimits[finger]);
            bool thumb = pair.Key == "Thumb";
            var chain = new Transform[4];
            string[] joints = thumb
                ? new[] { "Metacarpal", "Proximal", "Distal", "Tip" }
                : new[] { "Proximal", "Intermediate", "Distal", "Tip" };
            bool complete = true;
            for (int i = 0; i < 4; i++)
                complete &= bones.TryGetValue(pair.Key + joints[i], out chain[i]);
            if (!complete)
                continue;

            float[] limits = { pair.Value.a, pair.Value.b, pair.Value.c };
            float[] radii = thumb ? ThumbRadius : FingerRadius;
            var axes = thumb
                ? ThumbAxes(space, chain, wrist, rigAxes)
                : new[] { Vector3.right, Vector3.right, Vector3.right };
            var rest = new Quaternion[3];
            for (int i = 0; i < 3; i++)
                rest[i] = chain[i].localRotation;

            float[] angles;
            if (grip.pointer && pair.Key == "Index")
            {
                // The index finger is posed as set, and the wand is laid under its fingertip.
                angles = new[] { indexBend.x, indexBend.y, indexBend.z };
                Apply(chain, rest, axes, angles);
                FitWand(space, chain, palmSkin, thumbSide, ref grip);
            }
            else if (grip.pointer && thumb)
                angles = PressThumb(space, chain, rest, axes, limits, wrist, grip, obstacles);
            else if (grip.pointer)
                angles = HangFinger(space, chain, rest, axes, limits, radii, grip, skin);
            else if (grip.open && thumb)
                angles = AimThumb(space, chain, rest, axes, grip, obstacles, thumbSide);
            else if (grip.open && bones.TryGetValue(pair.Key + "Metacarpal", out var metacarpal))
            {
                // Drawn together: the finger turns sideways at the knuckle (about the palm's normal) towards the
                // middle finger's direction, keeping fingerSpread of its angle to it, but less if it would press
                // into its neighbour.
                Vector3 direction = Vector3.ProjectOnPlane(space.InverseTransformPoint(chain[1].position)
                                                           - space.InverseTransformPoint(chain[0].position), Vector3.up);
                float turn = (1f - grip.fingerSpread) * Vector3.SignedAngle(direction, middleDirection, Vector3.up);
                Vector3 spreadAxis = Quaternion.Inverse(chain[0].rotation) * (space.rotation * Vector3.up);
                Quaternion modelled = rest[0];
                posedFingers.TryGetValue(InnerNeighbour.TryGetValue(pair.Key, out var inner) ? inner : "", out var neighbour);
                while (true)
                {
                    rest[0] = modelled * Quaternion.AngleAxis(turn, spreadAxis);
                    angles = BendFinger(chain, rest, axes, metacarpal, grip.fingerBend);
                    if (neighbour == null || Mathf.Abs(turn) < 0.5f || NeighbourGap(space, chain, neighbour) >= 0f)
                        break;
                    turn -= Mathf.Sign(turn);
                }
                PoseLog += "[" + pair.Key + " turn " + turn.ToString("F1") + "]";
            }
            else
                angles = CloseFinger(space, chain, rest, axes, limits, radii, thumb, grip, obstacles, skin);
            float spread = 0f;
            if (!grip.fist && !grip.pointer && !grip.open && !thumb && pair.Key != "Index")
            {
                // Fingers past the index turn at the knuckle towards the handle (bent fingers converge like that),
                // as far as a knuckle turns sideways, until the handle runs under the fingertip's pad or the finger
                // presses on the one before it. Their length never changes.
                Vector3 spreadAxis = Quaternion.Inverse(chain[0].rotation) * (space.rotation * Vector3.up);
                Quaternion straight = rest[0];
                float bestOff = Mathf.Abs(Offside(space, chain, grip));
                float neighbourGap = NeighbourGap(space, chain, previous);
                // Which way is towards the handle (a mirrored model turns the other way round, so try it).
                float off0 = Offside(space, chain, grip);
                rest[0] = straight * Quaternion.AngleAxis(5f, spreadAxis);
                Apply(chain, rest, axes, angles);
                float side = Mathf.Sign(off0) * Mathf.Sign(off0 - Offside(space, chain, grip));
                for (float turn = 1f; turn <= MaxSpread; turn += 1f)
                {
                    rest[0] = straight * Quaternion.AngleAxis(side * turn, spreadAxis);
                    var turned = CloseFinger(space, chain, rest, axes, limits, radii, false, grip, null, skin);
                    float off = Mathf.Abs(Offside(space, chain, grip));
                    float n = NeighbourGap(space, chain, previous);
                    PoseLog += "[" + pair.Key + " t" + (side * turn) + " off" + (off * 1000f).ToString("F1") + " g" + (HandleGap(space, chain, grip) * 1000f).ToString("F1") + " n" + (n * 1000f).ToString("F1") + " n0 " + (neighbourGap * 1000f).ToString("F1") + " a" + turned[0].ToString("F0") + "/" + turned[1].ToString("F0") + "/" + turned[2].ToString("F0") + "]\n";
                    if (n < Mathf.Min(neighbourGap, 0f) - 0.0005f)
                        break;
                    if (off < bestOff - 0.0002f)
                    {
                        bestOff = off;
                        spread = side * turn;
                        angles = turned;
                    }
                }
                rest[0] = straight * Quaternion.AngleAxis(spread, spreadAxis);
                Apply(chain, rest, axes, angles);
            }

            previous.Clear();
            for (int k = 0; k < 3; k++)
                previous.Add(new Capsule(space.InverseTransformPoint(chain[k].position),
                    space.InverseTransformPoint(chain[k + 1].position), radii[k]));
            if (pair.Key == "Index")
                obstacles.AddRange(previous);
            posedFingers[pair.Key] = new List<Capsule>(previous);
            PoseLog += pair.Key + "=" + angles[0].ToString("F0") + "/" + angles[1].ToString("F0") + "/" + angles[2].ToString("F0") + " s" + spread + " g" + (HandleGap(space, chain, grip) * 1000f).ToString("F1") + " ";
        }

        var posed = new Mesh();
        smr.BakeMesh(posed, true);
        var mesh = CutHand(posed, smr.transform, space, wrist, places, name);
        var nails = Nails(posed, smr.transform, space, bones, mesh);
        if (grip.thumbBaseSlim > 0f && bones.TryGetValue("ThumbProximal", out var thumbKnuckle))
            SlimThumbBase(mesh, space.InverseTransformPoint(thumbKnuckle.position), thumbSide, grip.thumbBaseSlim);
        DestroyImmediateSafe(posed);
        DestroyImmediateSafe(space.gameObject);

        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        CreateMeshObject("Mesh", root, mesh, skinMaterial);
        if (nails != null && nailMaterial != null)
            CreateMeshObject("Nails", root, nails, nailMaterial);
        return root;
    }

    /// <summary>Takes flesh off the outside of the thumb's base, so the hand's edge runs evenly from the wrist to the thumb:
    /// the skin there moves in, most between the wrist and the thumb's first knuckle, fading out towards the wrist, the
    /// free thumb and the palm. The bones stay.</summary>
    static void SlimThumbBase(Mesh mesh, Vector3 knuckle, Vector3 thumbSide, float amount)
    {
        Vector3 outward = (thumbSide * 0.8f + Vector3.down * 0.6f).normalized; // the palm faces -Y
        float edge = Vector3.Dot(knuckle, outward);
        float Inward(Vector3 p)
        {
            float z = p.z - knuckle.z;
            return amount * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.036f, -0.010f, z))
                   * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(-0.004f, 0.018f, z))
                   * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.032f, 0f, Vector3.Dot(p, outward) - edge));
        }
        const float Step = 0.0005f;
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = vertices[i];
            // The normal turns with the skin (the inverse transpose of the move's derivative).
            var slope = new Vector3(Inward(p + Vector3.right * Step) - Inward(p - Vector3.right * Step),
                Inward(p + Vector3.up * Step) - Inward(p - Vector3.up * Step),
                Inward(p + Vector3.forward * Step) - Inward(p - Vector3.forward * Step)) / (2f * Step);
            normals[i] = (normals[i] + slope * (Vector3.Dot(outward, normals[i]) / (1f - Vector3.Dot(outward, slope)))).normalized;
            vertices[i] = p - outward * Inward(p);
        }
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.RecalculateBounds();
    }

    /// <summary>The posed hand's fingernails, in the hand's space. The model marks where they are: the faces of its second
    /// material. Null if it has none. The thumb, whose nail is unlike the model's, gets its shape here too (in hand).</summary>
    static Mesh Nails(Mesh posed, Transform renderer, Transform space, Dictionary<string, Transform> bones, Mesh hand)
    {
        if (posed.subMeshCount < 2)
            return null;
        // Each nail's triangles belong to the finger whose last bone is nearest.
        var fingers = new List<(Vector3 joint, Vector3 tip, List<Vector3> patch)>();
        foreach (var finger in FingerOrder)
            if (bones.TryGetValue(finger + "Distal", out var joint) && bones.TryGetValue(finger + "Tip", out var tip))
                fingers.Add((space.InverseTransformPoint(joint.position), space.InverseTransformPoint(tip.position), new List<Vector3>()));
        if (fingers.Count == 0)
            return null;
        var source = posed.vertices;
        var marked = posed.GetTriangles(1);
        for (int i = 0; i + 2 < marked.Length; i += 3)
        {
            var corners = new Vector3[3];
            for (int k = 0; k < 3; k++)
                corners[k] = space.InverseTransformPoint(renderer.TransformPoint(source[marked[i + k]]));
            Vector3 centre = (corners[0] + corners[1] + corners[2]) / 3f;
            float nearest = 0.03f; // further off: the other hand of a pair
            List<Vector3> patch = null;
            foreach (var finger in fingers)
            {
                float distance = SegmentSegmentDistance(centre, centre, finger.joint, finger.tip);
                if (distance >= nearest)
                    continue;
                nearest = distance;
                patch = finger.patch;
            }
            patch?.AddRange(corners);
        }
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        foreach (var finger in fingers)
        {
            if (bones.TryGetValue("ThumbDistal", out var thumb) && bones.TryGetValue("ThumbProximal", out var knuckle)
                && finger.joint == space.InverseTransformPoint(thumb.position) && finger.patch.Count >= 3)
            {
                Vector3 facing = Vector3.zero, middle = Vector3.zero;
                for (int i = 0; i + 2 < finger.patch.Count; i += 3)
                {
                    facing += Vector3.Cross(finger.patch[i + 1] - finger.patch[i], finger.patch[i + 2] - finger.patch[i]) * 1e6f;
                    middle += finger.patch[i] * 3f / finger.patch.Count;
                }
                var shape = new ThumbShape(space.InverseTransformPoint(knuckle.position), finger.joint, finger.tip, facing);
                shape.Apply(hand, middle);
                shape.AddNail(vertices, normals, uvs, triangles);
                continue;
            }
            NailMeshes.Add(finger.patch, finger.tip - finger.joint, vertices, normals, uvs, triangles);
        }
        var mesh = new Mesh { name = "Nails" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// The joint a bone stands for, as the hand code names them ("Wrist", "IndexProximal", "ThumbTip", ...), or null if
    /// it isn't one of the hand's (or belongs to the other hand). Knows two rigs: Unity's XR Hands models
    /// ("R_IndexProximal") and a Blender basic rig ("hand.R", "palm_index.R", "f_index.01.R", "thumb.03.R_end").
    /// </summary>
    static string JointName(string bone, bool left)
    {
        if (bone.StartsWith(left ? "L_" : "R_"))
            return bone.Substring(2);
        string side = left ? ".L" : ".R";
        bool end = bone.EndsWith(side + "_end");
        if (!end && !bone.EndsWith(side))
            return null;
        string core = bone.Substring(0, bone.LastIndexOf(side, System.StringComparison.Ordinal));
        if (core == "hand")
            return "Wrist";
        if (core.StartsWith("palm_"))
        {
            string finger = FingerName(core.Substring(5));
            return finger != null && !end ? finger + "Metacarpal" : null;
        }
        string[] parts = core.Split('.');
        if (parts.Length != 2 || !int.TryParse(parts[1], out int n) || n < 1 || n > 3)
            return null;
        if (parts[0] == "thumb")
            return "Thumb" + (end ? "Tip" : new[] { "Metacarpal", "Proximal", "Distal" }[n - 1]);
        if (parts[0].StartsWith("f_"))
        {
            string finger = FingerName(parts[0].Substring(2));
            return finger == null ? null : finger + (end ? "Tip" : new[] { "Proximal", "Intermediate", "Distal" }[n - 1]);
        }
        return null;
    }

    static string FingerName(string rigName)
    {
        switch (rigName)
        {
            case "index": return "Index";
            case "middle": return "Middle";
            case "ring": return "Ring";
            case "pinky": return "Little";
            default: return null;
        }
    }

    /// <summary>Measures the phalanges' half-thickness (FingerRadius, ThumbRadius) on the open hand: the median distance
    /// of each bone's skin from the bone.</summary>
    static void MeasureRadii(Transform space, Vector3[] positions, BoneWeight[] weights, Transform[] smrBones,
        Dictionary<Transform, string> jointOf, Dictionary<string, Transform> bones)
    {
        string[] fingerJoints = { "Proximal", "Intermediate", "Distal", "Tip" };
        string[] thumbJoints = { "Metacarpal", "Proximal", "Distal", "Tip" };
        void Collect(string from, string to, List<float> into)
        {
            if (!bones.TryGetValue(from, out var a) || !bones.TryGetValue(to, out var b))
                return;
            Vector3 pa = space.InverseTransformPoint(a.position), pb = space.InverseTransformPoint(b.position);
            for (int i = 0; i < positions.Length && i < weights.Length; i++)
                if (jointOf.TryGetValue(smrBones[weights[i].boneIndex0], out var joint) && joint == from)
                    into.Add(SegmentSegmentDistance(positions[i], positions[i], pa, pb));
        }
        float Median(List<float> values)
        {
            values.Sort();
            return values[values.Count / 2];
        }
        for (int k = 0; k < 3; k++)
        {
            var fingers = new List<float>();
            foreach (var finger in new[] { "Index", "Middle", "Ring", "Little" })
                Collect(finger + fingerJoints[k], finger + fingerJoints[k + 1], fingers);
            if (fingers.Count >= 10)
                FingerRadius[k] = Median(fingers);
            var thumb = new List<float>();
            Collect("Thumb" + thumbJoints[k], "Thumb" + thumbJoints[k + 1], thumb);
            if (thumb.Count >= 10)
                ThumbRadius[k] = Median(thumb);
        }
        PoseLog += "radii " + FingerRadius[0].ToString("F4") + "/" + FingerRadius[1].ToString("F4") + "/" + FingerRadius[2].ToString("F4")
                   + " thumb " + ThumbRadius[0].ToString("F4") + "/" + ThumbRadius[1].ToString("F4") + "/" + ThumbRadius[2].ToString("F4") + "\n";
    }

    /// <summary>The posed model, baked, in the hand's space and cut down to the hand and ForearmStub of the forearm
    /// (a pair of arms loses the other one). Its UVs are the vertices' places on the open hand.</summary>
    static Mesh CutHand(Mesh baked, Transform renderer, Transform space, Vector3 wrist, Vector4[] places, string name)
    {
        var source = baked.vertices;
        var sourceNormals = baked.normals;
        var map = new int[source.Length];
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector4>();
        for (int i = 0; i < source.Length; i++)
        {
            map[i] = -1;
            Vector3 p = space.InverseTransformPoint(renderer.TransformPoint(source[i]));
            if (p.z < wrist.z - ForearmStub || (p - wrist).magnitude > 0.3f)
                continue;
            map[i] = vertices.Count;
            vertices.Add(p);
            normals.Add(i < sourceNormals.Length
                ? space.InverseTransformDirection(renderer.TransformDirection(sourceNormals[i])).normalized
                : Vector3.up);
            uvs.Add(places[i]);
        }
        var triangles = new List<int>();
        for (int sub = 0; sub < baked.subMeshCount; sub++)
        {
            var t = baked.GetTriangles(sub);
            for (int i = 0; i + 2 < t.Length; i += 3)
                if (map[t[i]] >= 0 && map[t[i + 1]] >= 0 && map[t[i + 2]] >= 0)
                {
                    triangles.Add(map[t[i]]);
                    triangles.Add(map[t[i + 1]]);
                    triangles.Add(map[t[i + 2]]);
                }
        }
        var mesh = new Mesh { name = name };
        if (vertices.Count > 65000)
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// The thumb's bending axes in its bones' own space, taken from the model's rest pose: the metacarpal swings
    /// under the palm (opposition); each of the other joints bends on in the plane the thumb already curves in
    /// at that joint, so it never bends sideways. Mirrored models get mirrored axes by themselves. A rig whose bones
    /// bend about their own X axis (rigAxes) gives the knuckle's and tip joint's axes itself: a thumb that is
    /// straight at rest has no curve to take them from.
    /// </summary>
    static Vector3[] ThumbAxes(Transform space, Transform[] chain, Vector3 wrist, bool rigAxes)
    {
        Vector3 met = space.InverseTransformPoint(chain[0].position);
        Vector3 pro = space.InverseTransformPoint(chain[1].position);
        Vector3 dis = space.InverseTransformPoint(chain[2].position);
        Vector3 tip = space.InverseTransformPoint(chain[3].position);
        Vector3 thumbSide = Vector3.right * Mathf.Sign(met.x - wrist.x);
        Vector3[] axes =
        {
            Vector3.Cross(thumbSide, Vector3.down),               // palm faces -Y
            Vector3.Cross(pro - met, dis - pro).normalized,       // bend at the knuckle (proximal bone)
            Vector3.Cross(dis - pro, tip - dis).normalized,       // bend at the tip joint (distal bone)
        };
        for (int i = 0; i < 3; i++)
            axes[i] = Quaternion.Inverse(chain[i].rotation) * (space.rotation * axes[i]);
        if (rigAxes)
            axes[1] = axes[2] = Vector3.right;
        return axes;
    }

    /// <summary>
    /// The pointer grip's wand: lays it under the index fingertip's pad (the finger already posed) and tilts it about
    /// there, its end rising towards the palm, until the handle rests against the palm or the ball of the thumb.
    /// Sets grip.a (the wand's end) and grip.b (its axis under the pad), in hand model space.
    /// </summary>
    void FitWand(Transform space, Transform[] index, List<Vector3> palmSkin, Vector3 thumbSide, ref Grip grip)
    {
        Vector3 dip = space.InverseTransformPoint(index[2].position);
        Vector3 tip = space.InverseTransformPoint(index[3].position);
        Vector3 along = (tip - dip).normalized;
        Vector3 bendAxis = space.InverseTransformDirection(index[2].rotation * Vector3.right);
        Vector3 palmar = Vector3.Cross(bendAxis, along).normalized; // the side a finger curls towards
        Vector3 sideways = Vector3.ProjectOnPlane(thumbSide, along).normalized;
        float side = indexPadSide * Mathf.Deg2Rad;
        palmar = (palmar * Mathf.Cos(side) + sideways * Mathf.Sin(side)).normalized;
        Vector3 pad = Vector3.Lerp(dip, tip, 0.5f);
        var phalanges = new Capsule[3];
        for (int k = 0; k < 3; k++)
            phalanges[k] = new Capsule(space.InverseTransformPoint(index[k].position),
                space.InverseTransformPoint(index[k + 1].position), FingerRadius[k]);

        Quaternion yaw = Quaternion.AngleAxis(-wandYaw, Vector3.up);
        Grip fitted = grip;
        float fittedPitch = 0f;
        for (float pitch = -20f; pitch <= 60f; pitch += 0.5f)
        {
            Vector3 d = yaw * (Quaternion.AngleAxis(pitch, Vector3.right) * Vector3.forward);
            // Under the pad, just low enough that no part of the finger cuts into it: a finger lying at an angle
            // to the wand touches it with its tip rather than the middle of its pad.
            var line = grip;
            for (float depth = FingerRadius[2]; depth < 0.05f; depth += 0.0005f)
            {
                line.b = pad + palmar * depth;
                line.a = line.b - d * indexPadAlong;
                float gap = float.MaxValue;
                foreach (var c in phalanges)
                    gap = Mathf.Min(gap, WandGap(c.a, c.b, c.radius, line));
                if (gap >= 0f)
                    break;
            }
            if (pitch > -20f && WandInPalm(line.a, d, indexPadAlong, palmSkin))
                break;
            fitted = line;
            fittedPitch = pitch;
        }
        grip.a = fitted.a;
        grip.b = fitted.b;
        PoseLog += "wand pitch " + fittedPitch + " end " + grip.a.ToString("F4") + " pad " + grip.b.ToString("F4") + "\n";
    }

    const float PalmClearance = 0.002f;

    /// <summary>How much of a vertex moves with the palm (wrist, palm and metacarpal bones) rather than a finger.</summary>
    static float PalmWeight(Transform[] bones, BoneWeight w, Dictionary<Transform, string> jointOf)
    {
        float sum = 0f;
        int[] index = { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
        float[] weight = { w.weight0, w.weight1, w.weight2, w.weight3 };
        for (int i = 0; i < 4; i++)
            if (jointOf.TryGetValue(bones[index[i]], out var joint)
                && (joint == "Wrist" || joint == "Palm" || joint.EndsWith("Metacarpal")))
                sum += weight[i];
        return sum;
    }

    /// <summary>Whether the wand's handle (from its end along direction, as far as length) cuts into the palm.</summary>
    static bool WandInPalm(Vector3 end, Vector3 direction, float length, List<Vector3> palmSkin)
    {
        foreach (var v in palmSkin)
        {
            float s = Vector3.Dot(v - end, direction);
            if (s < 0f || s > length)
                continue;
            // A little room: the ball of the thumb still moves when the thumb is posed.
            if ((v - end - direction * s).magnitude < WandMeshes.Radius(s, WandLength) + PalmClearance)
                return true;
        }
        return false;
    }

    /// <summary>Gap between a phalanx (p-q, of the given radius) and the wand's surface as it really is, thinner past
    /// the handle (m; negative where they overlap). The wand runs from grip.a towards grip.b.</summary>
    static float WandGap(Vector3 p, Vector3 q, float radius, Grip grip)
    {
        Vector3 direction = (grip.b - grip.a).normalized;
        float gap = float.MaxValue;
        for (int i = 0; i <= 6; i++)
        {
            Vector3 x = Vector3.Lerp(p, q, i / 6f);
            float s = Vector3.Dot(x - grip.a, direction);
            if (s < 0f || s > WandLength)
                continue;
            gap = Mathf.Min(gap, (x - grip.a - direction * s).magnitude - WandMeshes.Radius(s, WandLength) - radius);
        }
        return gap;
    }

    /// <summary>
    /// The pointer grip's thumb: its tip presses on the wand's side (thumbTipBack behind the index fingertip's pad,
    /// thumbTipAngle up the side; further back if the thumb can't reach). The knuckle and tip joint bend together
    /// just enough for the reach, the thumb swings from its base onto the spot, then turns about the line to it
    /// until its pad faces the wand without cutting into the wand or the index finger.
    /// </summary>
    float[] PressThumb(Transform space, Transform[] chain, Quaternion[] rest, Vector3[] axes, float[] limits,
        Vector3 wrist, Grip grip, List<Capsule> obstacles)
    {
        var angles = new float[3];
        Vector3 basePoint = space.InverseTransformPoint(chain[0].position);
        float Reach(float curl)
        {
            angles[0] = 0f;
            angles[1] = curl * limits[1];
            angles[2] = curl * limits[2];
            Apply(chain, rest, axes, angles);
            return (space.InverseTransformPoint(chain[3].position) - basePoint).magnitude;
        }
        const float MinCurl = -0.5f, MaxCurl = 1.6f; // a little straighter than the rest pose .. well bent
        float longest = Reach(MinCurl), shortest = Reach(MaxCurl);

        Vector3 direction = (grip.b - grip.a).normalized;
        float wandLength = (grip.b - grip.a).magnitude;
        Vector3 thumbSide = Vector3.right * Mathf.Sign(basePoint.x - wrist.x);
        Vector3 side = Vector3.ProjectOnPlane(thumbSide, direction).normalized;
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, direction).normalized;
        float angle = thumbTipAngle * Mathf.Deg2Rad;
        Vector3 radial = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
        Vector3 onAxis = grip.b, target = grip.b;
        float distance = 0f, at = 0f;
        for (at = wandLength - thumbTipBack; at > 0.02f; at -= 0.002f)
        {
            onAxis = grip.a + direction * at;
            target = onAxis + radial * (WandMeshes.Radius(at, WandLength) + ThumbRadius[2]);
            distance = (target - basePoint).magnitude;
            if (distance <= longest)
                break;
        }
        distance = Mathf.Clamp(distance, shortest, longest);
        float lo = MinCurl, hi = MaxCurl;
        for (int i = 0; i < 30; i++)
        {
            float mid = 0.5f * (lo + hi);
            if (Reach(mid) > distance)
                lo = mid;
            else
                hi = mid;
        }
        float curl = 0.5f * (lo + hi);
        Reach(curl);

        Vector3 baseWorld = chain[0].position;
        Vector3 toTarget = space.TransformPoint(target) - baseWorld;
        chain[0].rotation = Quaternion.FromToRotation(chain[3].position - baseWorld, toTarget) * chain[0].rotation;
        Quaternion swung = chain[0].rotation;
        Vector3 padWanted = space.TransformDirection(onAxis - target).normalized;
        float bestScore = float.MaxValue, bestTwist = 0f;
        for (float twist = -90f; twist <= 90f; twist += 2f)
        {
            chain[0].rotation = Quaternion.AngleAxis(twist, toTarget) * swung;
            Vector3 padNormal = Vector3.Cross(chain[2].rotation * axes[2], chain[3].position - chain[2].position).normalized;
            float score = Vector3.Angle(padNormal, padWanted);
            for (int k = 1; k < 3; k++)
            {
                Vector3 p = space.InverseTransformPoint(chain[k].position);
                Vector3 q = space.InverseTransformPoint(chain[k + 1].position);
                float sink = -WandGap(p, q, ThumbRadius[k], grip) - (k == 2 ? 0.002f : 0f);
                foreach (var o in obstacles)
                    sink = Mathf.Max(sink, o.radius + ThumbRadius[k] - SegmentSegmentDistance(p, q, o.a, o.b));
                if (sink > 0f)
                    score += 100f + sink * 10000f;
            }
            if (score < bestScore)
            {
                bestScore = score;
                bestTwist = twist;
            }
        }
        chain[0].rotation = Quaternion.AngleAxis(bestTwist, toTarget) * swung;
        PoseLog += "thumb at " + at.ToString("F3") + " curl " + curl.ToString("F2") + " twist " + bestTwist
                   + " score " + bestScore.ToString("F1") + " reach " + shortest.ToString("F3") + ".." + longest.ToString("F3")
                   + " want " + (target - basePoint).magnitude.ToString("F3") + "\n";
        return new[] { bestTwist, angles[1], angles[2] };
    }

    /// <summary>Bends a finger to the given angles (degrees) at its knuckle, middle and tip joints, each measured from
    /// the bone before it (the knuckle's from the metacarpal); 0 = straight on.</summary>
    static float[] BendFinger(Transform[] chain, Quaternion[] rest, Vector3[] axes, Transform metacarpal, Vector3 bend)
    {
        var angles = new float[3];
        Apply(chain, rest, axes, angles);
        float[] wanted = { bend.x, bend.y, bend.z };
        for (int i = 0; i < 3; i++)
        {
            Vector3 before = i == 0 ? chain[0].position - metacarpal.position : chain[i].position - chain[i - 1].position;
            Vector3 bone = chain[i + 1].position - chain[i].position;
            Vector3 axis = chain[i].rotation * axes[i];
            float now = Vector3.SignedAngle(Vector3.ProjectOnPlane(before, axis), Vector3.ProjectOnPlane(bone, axis), axis);
            angles[i] += wanted[i] - now;
            Apply(chain, rest, axes, angles);
        }
        return angles;
    }

    // The open hand's thumb: how much its knuckle and tip joint bend (degrees), so it isn't stiffly straight.
    const float OpenThumbBend = 10f;

    /// <summary>
    /// The open hand's thumb: its phalanges' lengths set to grip.thumbLength (proximal, distal; along the bones, no
    /// thinner), nearly straight, pointing along grip.thumbAim; the metacarpal takes half of the turn and swings
    /// grip.thumbSwing out in front of the palm, the knuckle takes the rest. If it would
    /// touch the index finger it turns out, away from it, until it doesn't.
    /// </summary>
    static float[] AimThumb(Transform space, Transform[] chain, Quaternion[] rest, Vector3[] axes, Grip grip,
        List<Capsule> obstacles, Vector3 thumbSide)
    {
        // Each phalanx is scaled along its length (the axis its next joint lies on); the distal one, a child of the
        // proximal, inherits its scale, so it is scaled by its own share over that.
        Vector3 LengthScale(Transform bone, Transform next, float by)
        {
            Vector3 along = next.localPosition, scale = Vector3.one;
            if (Mathf.Abs(along.x) >= Mathf.Abs(along.y) && Mathf.Abs(along.x) >= Mathf.Abs(along.z))
                scale.x = by;
            else if (Mathf.Abs(along.y) >= Mathf.Abs(along.z))
                scale.y = by;
            else
                scale.z = by;
            return Vector3.Scale(bone.localScale, scale);
        }
        float proximal = Mathf.Max(grip.thumbLength.x, 0.05f);
        chain[1].localScale = LengthScale(chain[1], chain[2], proximal);
        chain[2].localScale = LengthScale(chain[2], chain[3], Mathf.Max(grip.thumbLength.y, 0.05f) / proximal);

        var angles = new[] { 0f, OpenThumbBend, OpenThumbBend };
        float outward = 0f;
        for (; outward <= 40f; outward += 2f)
        {
            Apply(chain, rest, axes, angles);
            Vector3 aim = space.TransformDirection(
                Vector3.RotateTowards(grip.thumbAim.normalized, thumbSide, outward * Mathf.Deg2Rad, 0f));
            Vector3 direction = chain[3].position - chain[0].position;
            chain[0].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(direction, aim), 0.5f)
                                * chain[0].rotation;
            chain[0].rotation = Quaternion.AngleAxis(grip.thumbSwing, space.right) * chain[0].rotation; // the palm faces -Y
            direction = chain[3].position - chain[1].position;
            chain[1].rotation = Quaternion.FromToRotation(direction, aim) * chain[1].rotation;
            float gap = float.MaxValue;
            for (int k = 1; k < 3; k++)
                foreach (var o in obstacles)
                    gap = Mathf.Min(gap, SegmentSegmentDistance(space.InverseTransformPoint(chain[k].position),
                        space.InverseTransformPoint(chain[k + 1].position), o.a, o.b) - o.radius - ThumbRadius[k]);
            if (gap >= 0f)
                break;
        }
        PoseLog += "open thumb outward " + outward + "\n";
        for (int k = 0; k < 4; k++)
            PoseLog += "TJ " + space.InverseTransformPoint(chain[k].position).ToString("F4") + "\n";
        angles[0] = outward;
        return angles;
    }

    static void Apply(Transform[] chain, Quaternion[] rest, Vector3[] axes, float[] angles)
    {
        for (int i = 0; i < 3; i++)
            chain[i].localRotation = rest[i] * Quaternion.AngleAxis(angles[i], axes[i]);
    }

    /// <summary>Bends a finger from its rest pose until it holds the grip (or makes a fist); returns its angles and
    /// leaves it posed.</summary>
    static float[] CloseFinger(Transform space, Transform[] chain, Quaternion[] rest, Vector3[] axes, float[] limits,
        float[] radii, bool thumb, Grip grip, List<Capsule> obstacles, List<Vector3> skin)
    {
        var angles = new float[3];
        Apply(chain, rest, axes, angles);
        if (grip.fist && !thumb)
        {
            // A fist rolls up: the knuckle and middle joints fold the finger under the palm until it reaches
            // the palm's skin, then the tip joint curls until the fingertip presses into it.
            float knuckleZ = space.InverseTransformPoint(chain[0].position).z;
            for (int phase = 0; phase < 2; phase++)
            {
                int first = phase == 0 ? 0 : 2, last = phase == 0 ? 1 : 2;
                for (int step = 1; step <= CloseSteps; step++)
                {
                    var before = (float[])angles.Clone();
                    for (int i = first; i <= last; i++)
                        angles[i] = limits[i] * step / CloseSteps;
                    Apply(chain, rest, axes, angles);
                    if (TouchesPalm(space, chain, skin, knuckleZ))
                    {
                        angles = before;
                        Apply(chain, rest, axes, angles);
                        break;
                    }
                }
            }
            return angles;
        }

        // Close the finger like a real hand: all joints bend together; once a phalanx touches the handle it
        // and every joint before it stop, the rest keep closing around it.
        int frozen = -1; // joints up to this one have stopped
        for (int step = 0; step < CloseSteps && frozen < 2; step++)
        {
            var before = (float[])angles.Clone();
            for (int i = frozen + 1; i < 3; i++)
                angles[i] = Mathf.Min(limits[i], angles[i] + limits[i] / CloseSteps);
            Apply(chain, rest, axes, angles);
            // The thumb's metacarpal sits inside the ball of the thumb, next to the handle from the start, so
            // only its free phalanges count.
            int hit = FirstTouch(space, chain, radii, Mathf.Max(frozen + 1, thumb ? 1 : 0), grip,
                thumb ? obstacles : null, !thumb || grip.thumbOnTop);
            // A finger that passes the handle by closes on the palm instead.
            if (hit < 0 && !thumb && TouchesPalm(space, chain, skin, space.InverseTransformPoint(chain[0].position).z))
                hit = 2;
            if (hit < 0)
                continue;
            for (int i = frozen + 1; i <= hit; i++)
                angles[i] = before[i];
            frozen = hit;
            Apply(chain, rest, axes, angles);
        }
        return angles;
    }

    /// <summary>
    /// The pointer grip's fingers under the wand: the knuckle bends as far as it can, dropping the finger past the
    /// wand's side; whenever the finger would run into the wand, the middle and tip joints curl it a little more and
    /// the knuckle tries again. Once the knuckle is done, the middle and tip joints curl on, under the wand, until the
    /// finger meets the wand (as thick as it really is there) or the palm.
    /// </summary>
    static float[] HangFinger(Transform space, Transform[] chain, Quaternion[] rest, Vector3[] axes, float[] limits,
        float[] radii, Grip grip, List<Vector3> skin)
    {
        var angles = new float[3];
        Apply(chain, rest, axes, angles);
        float knuckleZ = space.InverseTransformPoint(chain[0].position).z;
        bool Blocked()
        {
            if (TouchesPalm(space, chain, skin, knuckleZ))
                return true;
            for (int k = 0; k < 3; k++)
                if (WandGap(space.InverseTransformPoint(chain[k].position),
                        space.InverseTransformPoint(chain[k + 1].position), radii[k], grip) < 0f)
                    return true;
            return false;
        }
        bool Try(int first, int last)
        {
            var before = (float[])angles.Clone();
            bool moved = false;
            for (int i = first; i <= last; i++)
            {
                float next = Mathf.Min(limits[i], angles[i] + limits[i] / CloseSteps);
                moved |= next > angles[i];
                angles[i] = next;
            }
            if (!moved)
                return false;
            Apply(chain, rest, axes, angles);
            if (!Blocked())
                return true;
            angles = before;
            Apply(chain, rest, axes, angles);
            return false;
        }
        for (int guard = 0; guard < 4 * CloseSteps; guard++)
            if (!Try(0, 0) && !Try(1, 2))
                break;
        return angles;
    }

    // How far a finger may turn sideways at its knuckle (degrees).
    const float MaxSpread = 20f;

    /// <summary>Gap between a finger's skin and the handle's surface (m).</summary>
    static float HandleGap(Transform space, Transform[] chain, Grip grip)
    {
        float gap = float.MaxValue;
        for (int k = 0; k < 3; k++)
            gap = Mathf.Min(gap, SegmentDistance(space.InverseTransformPoint(chain[k].position),
                space.InverseTransformPoint(chain[k + 1].position), grip.a, grip.b) - grip.radius - FingerRadius[k]);
        return gap;
    }

    /// <summary>Gap between a finger's skin and the finger closed before it (m; negative where they overlap).</summary>
    static float NeighbourGap(Transform space, Transform[] chain, List<Capsule> neighbour)
    {
        float gap = float.MaxValue;
        for (int k = 0; k < 3; k++)
            foreach (var o in neighbour)
                gap = Mathf.Min(gap, SegmentSegmentDistance(space.InverseTransformPoint(chain[k].position),
                    space.InverseTransformPoint(chain[k + 1].position), o.a, o.b) - o.radius - FingerRadius[k]);
        return gap;
    }

    /// <summary>How far a fingertip's pad is off the handle, across the palm (m): zero when the handle runs right
    /// under it.</summary>
    static float Offside(Transform space, Transform[] chain, Grip grip)
    {
        Vector3 pad = space.InverseTransformPoint(Vector3.Lerp(chain[2].position, chain[3].position, 0.5f));
        Vector3 axis = (grip.b - grip.a).normalized;
        return Vector3.Dot(pad - grip.a, Vector3.Cross(axis, Vector3.up).normalized);
    }

    /// <summary>The first phalanx from <paramref name="from"/> on that reaches into the grip's cylinder or one of
    /// the obstacles, or -1.</summary>
    static int FirstTouch(Transform space, Transform[] chain, float[] radii, int from, Grip grip, List<Capsule> obstacles,
        bool useGrip = true)
    {
        for (int k = Mathf.Max(0, from); k < 3; k++)
        {
            Vector3 p = space.InverseTransformPoint(chain[k].position);
            Vector3 q = space.InverseTransformPoint(chain[k + 1].position);
            if (useGrip && SegmentDistance(p, q, grip.a, grip.b) < grip.radius + radii[k])
                return k;
            if (obstacles != null)
                foreach (var o in obstacles)
                    if (SegmentSegmentDistance(p, q, o.a, o.b) < o.radius + radii[k])
                        return k;
        }
        return -1;
    }

    /// <summary>Whether a finger's two outer phalanges, tucked under the palm behind its knuckle, reach the palm's
    /// skin (the palm faces -Y; its surface at a point is the lowest skin there).</summary>
    static bool TouchesPalm(Transform space, Transform[] chain, List<Vector3> skin, float knuckleZ)
    {
        const float Reach = 0.005f; // how close (across the palm) skin counts as being over the phalanx
        for (int k = 1; k < 3; k++)
        {
            Vector3 a = space.InverseTransformPoint(chain[k].position);
            Vector3 b = space.InverseTransformPoint(chain[k + 1].position);
            for (int s = 0; s <= 3; s++)
            {
                Vector3 p = Vector3.Lerp(a, b, s / 3f);
                if (p.z > knuckleZ - 0.006f)
                    continue;
                float palm = float.MaxValue;
                foreach (var v in skin)
                    if (v.z < knuckleZ - 0.008f && Mathf.Abs(v.x - p.x) < Reach && Mathf.Abs(v.z - p.z) < Reach)
                        palm = Mathf.Min(palm, v.y);
                if (palm < float.MaxValue && p.y + FingerRadius[k] > palm)
                    return true;
            }
        }
        return false;
    }

    /// <summary>Shortest distance between segments p1-q1 and p2-q2 (Ericson, Real-Time Collision Detection 5.1.9).</summary>
    static float SegmentSegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float s, t;
        if (a < 1e-10f && e < 1e-10f)
            return r.magnitude;
        if (a < 1e-10f)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e < 1e-10f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                s = denom > 1e-10f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
            }
        }
        return (p1 + d1 * s - (p2 + d2 * t)).magnitude;
    }

    /// <summary>Shortest distance between the segment p-q and the line through a and b (the handle runs on
    /// beyond the hand, so it is taken as endless).</summary>
    static float SegmentDistance(Vector3 p, Vector3 q, Vector3 a, Vector3 b)
    {
        Vector3 axis = (b - a).normalized;
        // Both the start offset and the segment's direction, with their components along the line removed.
        Vector3 w = Vector3.ProjectOnPlane(p - a, axis);
        Vector3 d = Vector3.ProjectOnPlane(q - p, axis);
        float t = d.sqrMagnitude > 1e-10f ? Mathf.Clamp01(-Vector3.Dot(w, d) / d.sqrMagnitude) : 0f;
        return (w + d * t).magnitude;
    }

    // ---------------------------------------------------------------- sleeves

    Sleeve AddSleeve(Transform hand, Vector3 wrist, Vector3 wristBend, float side)
    {
        var sleeve = new GameObject("Sleeve").transform;
        sleeve.SetParent(hand, false);
        // The cuff is centred on the wrist joint and the sleeve runs back along the forearm (the hand's -Z, the
        // sleeve mesh's -Z), so the hand always comes straight out of the middle of the cuff.
        sleeve.localPosition = wrist + new Vector3(0f, 0f, cuffForward);
        sleeve.localRotation = Quaternion.Euler(wristBend);
        var result = new Sleeve
        {
            cuff = sleeve,
            restRotation = sleeve.localRotation,
            side = side,
            outer = new Mesh { name = "Sleeve" },
            inside = new Mesh { name = "SleeveInside" },
        };
        // The shape is filled in every frame (UpdateSleeves) from the cuff to the shoulder.
        CreateMeshObject("Outer", sleeve, result.outer, robeMaterial);
        // Inside: black, so looking into the far end shows the dark inside of the robe; the red lining only shows
        // around the cuff.
        CreateMeshObject("Inside", sleeve, result.inside, robeMaterial);
        CreateMeshObject("Lining", sleeve, WandMeshes.Sleeve(0.04f, cuffRadius - 0.005f, true),
            robeLiningMaterial != null ? robeLiningMaterial : robeMaterial);
        m_Sleeves.Add(result);
        return result;
    }

    // ---------------------------------------------------------------- helpers

    static Transform CreateMeshObject(string name, Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }

    static void DestroyImmediateSafe(Object o)
    {
        if (Application.isPlaying)
            Destroy(o);
        else
            DestroyImmediate(o);
    }
}
