using System.Reflection;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lets the player use the wand with bare hands (Meta Quest hand tracking) as well as with controllers.
///
/// Why it is needed: the player's wand and robe hands (<see cref="PlayerHands"/>) are parented to the XR rig's
/// Left/Right Controller objects, and the wand's buttons are bound to &lt;XRController&gt; only. When the headset
/// switches to hand tracking, XRI's XRInputModalityManager switches the controller objects OFF, so the wand would
/// vanish and nothing could be cast.
///
/// What this does, only while the hands are tracked and the controllers are off:
///  - moves the wand rig and the left hand rig onto anchors that follow the Meta hand-tracking AIM pose
///    (&lt;MetaAimHand&gt; from the XR Hands package: the same "pointing" pose the Quest system UI uses), and keeps the
///    (inactive) controller transforms on the same pose, so anything that reads them (the spell book's touch) works;
///  - RIGHT index pinch  = cast the active spell (the trigger);
///  - LEFT index pinch, short = switch to the next learned spell (instead of B + stick);
///  - LEFT index pinch, held = aim a teleport arc; let go to jump there - only if <see cref="allowTeleport"/> is on
///    (off in room 3: the room is wand-only, the player walks);
///  - MIDDLE-finger pinch (either hand) = "continue" on a HUD message (A / X);
///  - while Leviosa carries something, moving the right hand forward / back pushes it away / pulls it closer
///    (the right stick otherwise).
/// When the controllers come back, everything returns to them. Nothing in the existing code is changed: this
/// component only calls public/internal API, and reads Leviosa's carry distance by reflection (feature turns off
/// if that field is ever renamed).
/// </summary>
[DefaultExecutionOrder(-50)]
public class HandTrackingWandBridge : MonoBehaviour
{
    [Header("Hand pose (in the hand-tracking aim pose: +Z points where the hand points)")]
    [Tooltip("Shifts the wand + robe hand relative to the aim pose (m). The aim pose starts between thumb and index finger.")]
    [SerializeField] private Vector3 rightOffset = new Vector3(0f, -0.01f, -0.03f);
    [SerializeField] private Vector3 rightEuler = Vector3.zero;
    [SerializeField] private Vector3 leftOffset = new Vector3(0f, -0.01f, -0.03f);
    [SerializeField] private Vector3 leftEuler = Vector3.zero;

    [Header("Gestures")]
    [Tooltip("Hand teleport (a held left pinch). Off: room 3 is wand-only, and any left pinch just switches the spell.")]
    [SerializeField] private bool allowTeleport = false;
    [Tooltip("A left pinch held this long (s) starts aiming a teleport; shorter = next spell.")]
    [SerializeField] private float holdForTeleport = 0.45f;
    [Tooltip("Leviosa: metres the carried object moves per metre the right hand moves forward / back.")]
    [SerializeField] private float leviosaDepthGain = 4f;

    [Header("Teleport")]
    [SerializeField] private Material arcMaterial;
    [SerializeField] private Color arcColor = new Color(0.45f, 0.8f, 1f);
    [SerializeField] private Color arcBlocked = new Color(0.9f, 0.15f, 0.1f);
    [SerializeField] private float arcSpeed = 7f;
    [SerializeField] private float maxSlope = 30f;
    [Tooltip("A landing spot this much higher (m) than the floor under the player is furniture (a shelf board, a table): refused.")]
    [SerializeField] private float maxStepUp = 0.3f;

    [Header("Texts (Hebrew)")]
    [Tooltip("Shown once, the first time the hands take over. Empty (the default): no instruction message at all.")]
    [SerializeField] private string handsHelp = "";

    static HandTrackingWandBridge s_Active;

    InputAction m_RightPos, m_RightRot, m_RightTracked, m_RightPinch, m_RightMiddle;
    InputAction m_LeftPos, m_LeftRot, m_LeftTracked, m_LeftPinch, m_LeftMiddle;

    Wand m_Wand;
    PlayerHands m_Hands;
    Transform m_RightController, m_LeftController;
    Transform m_RightAnchor, m_LeftAnchor;
    Transform m_RightRig, m_LeftRig;
    bool m_HandMode, m_Helped;
    float m_LeftPinchStart = -1f;
    bool m_Aiming;
    LineRenderer m_Arc;
    Transform m_Marker;
    Vector3 m_Target;
    bool m_TargetValid;
    float m_LastHandDepth = float.NaN;

    static readonly FieldInfo s_Hold = typeof(LeviosaSpell).GetField("m_Hold", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo s_Carried = typeof(LeviosaSpell).GetField("m_Carried", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo s_MinHold = typeof(LeviosaSpell).GetField("minHold", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo s_MaxHold = typeof(LeviosaSpell).GetField("maxHold", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>True while the hands drive the wand.</summary>
    public bool HandMode => m_HandMode;
    public Transform RightAnchor => m_RightAnchor;
    public Transform LeftAnchor => m_LeftAnchor;
    public bool TeleportAiming => m_Aiming;
    public bool TeleportTargetValid => m_TargetValid;
    public event System.Action<bool> HandModeChanged;

    static InputAction Bind(string name, string path, InputActionType type = InputActionType.Value)
    {
        var a = new InputAction(name, type, path);
        a.Enable();
        return a;
    }

    void OnEnable()
    {
        if (s_Active != null && s_Active != this)
        {
            // One bridge per player is enough (several rooms may carry one).
            enabled = false;
            return;
        }
        s_Active = this;
        m_RightPos = Bind("HandR Pos", "<MetaAimHand>{RightHand}/devicePosition");
        m_RightRot = Bind("HandR Rot", "<MetaAimHand>{RightHand}/deviceRotation");
        m_RightTracked = Bind("HandR Tracked", "<MetaAimHand>{RightHand}/isTracked", InputActionType.PassThrough);
        m_RightPinch = Bind("HandR Pinch", "<MetaAimHand>{RightHand}/indexPressed", InputActionType.Button);
        m_RightMiddle = Bind("HandR Middle", "<MetaAimHand>{RightHand}/middlePressed", InputActionType.Button);
        m_LeftPos = Bind("HandL Pos", "<MetaAimHand>{LeftHand}/devicePosition");
        m_LeftRot = Bind("HandL Rot", "<MetaAimHand>{LeftHand}/deviceRotation");
        m_LeftTracked = Bind("HandL Tracked", "<MetaAimHand>{LeftHand}/isTracked", InputActionType.PassThrough);
        m_LeftPinch = Bind("HandL Pinch", "<MetaAimHand>{LeftHand}/indexPressed", InputActionType.Button);
        m_LeftMiddle = Bind("HandL Middle", "<MetaAimHand>{LeftHand}/middlePressed", InputActionType.Button);
        Application.onBeforeRender += OnBeforeRender;
    }

    void OnDisable()
    {
        Application.onBeforeRender -= OnBeforeRender;
        if (s_Active == this)
        {
            SetHandMode(false);
            s_Active = null;
        }
        foreach (var a in new[] { m_RightPos, m_RightRot, m_RightTracked, m_RightPinch, m_RightMiddle,
                     m_LeftPos, m_LeftRot, m_LeftTracked, m_LeftPinch, m_LeftMiddle })
        {
            a?.Disable();
            a?.Dispose();
        }
        m_RightPos = m_RightRot = m_RightTracked = m_RightPinch = m_RightMiddle = null;
        m_LeftPos = m_LeftRot = m_LeftTracked = m_LeftPinch = m_LeftMiddle = null;
        StopAiming(false);
    }

    void OnDestroy()
    {
        if (m_RightAnchor != null)
            Destroy(m_RightAnchor.gameObject);
        if (m_LeftAnchor != null)
            Destroy(m_LeftAnchor.gameObject);
        if (m_Arc != null)
            Destroy(m_Arc.gameObject);
    }

    bool Bound()
    {
        if (m_Wand != null && m_Hands != null && m_RightAnchor != null)
            return true;
        m_Wand = Wand.Instance;
        if (m_Wand == null)
            return false;
        m_Hands = m_Wand.GetComponent<PlayerHands>();
        if (m_Hands == null)
            m_Hands = FindAnyObjectByType<PlayerHands>();
        if (m_Hands == null)
            return false;
        m_RightController = m_Hands.RightController;
        m_LeftController = m_Hands.LeftController;
        // The anchors live where the controllers live (Camera Offset), so the tracking-space poses fit as they are.
        Transform space = m_RightController != null ? m_RightController.parent : null;
        if (space == null)
        {
            var origin = m_Wand.GetComponentInParent<XROrigin>();
            space = origin != null && origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : m_Wand.transform.parent;
        }
        m_RightAnchor = new GameObject("Right Hand Aim (hand tracking)").transform;
        m_RightAnchor.SetParent(space, false);
        m_LeftAnchor = new GameObject("Left Hand Aim (hand tracking)").transform;
        m_LeftAnchor.SetParent(space, false);
        return true;
    }

    bool RightTracked => Pressed(m_RightTracked);
    bool LeftTracked => Pressed(m_LeftTracked);

    // Reads the bound control itself (the device's current state), not the action's last reported value: an action
    // can miss a change (e.g. across a focus loss or device reset) and would then report "not tracked" for good.
    static bool Pressed(InputAction action)
    {
        if (action == null)
            return false;
        foreach (var control in action.controls)
            if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.isPressed)
                return true;
        return false;
    }

    void Update()
    {
        if (!Bound())
            return;
        bool controllersOff = m_RightController == null || !m_RightController.gameObject.activeInHierarchy;
        SetHandMode(controllersOff && RightTracked);
        if (!m_HandMode)
            return;

        UpdateAnchors();

        // Continue / dismiss a HUD message (A / X).
        if ((m_RightMiddle.WasPressedThisFrame() || m_LeftMiddle.WasPressedThisFrame()) && GameHUD.Instance != null)
            GameHUD.Instance.DismissMessage();

        bool canUse = m_Wand.InputEnabled && !m_Wand.MenuOpen;

        // Right pinch: cast.
        if (m_RightPinch.WasPressedThisFrame() && canUse)
            Cast();

        // Left pinch: short = next spell, held = teleport.
        if (LeftTracked && m_LeftPinch.WasPressedThisFrame())
            m_LeftPinchStart = Time.time;
        if (m_LeftPinchStart >= 0f)
        {
            if (m_LeftPinch.IsPressed() && LeftTracked)
            {
                if (allowTeleport && !m_Aiming && Time.time - m_LeftPinchStart >= holdForTeleport && canUse)
                    m_Aiming = true;
                if (m_Aiming)
                    AimTeleport();
            }
            else
            {
                if (m_Aiming)
                    StopAiming(true);
                else if (canUse)
                    NextSpell();
                m_LeftPinchStart = -1f;
            }
        }

        LeviosaDepth();
    }

    void OnBeforeRender()
    {
        if (m_HandMode)
            UpdateAnchors();
    }

    void UpdateAnchors()
    {
        if (RightTracked)
            Pose(m_RightAnchor, m_RightController, m_RightPos, m_RightRot, rightOffset, rightEuler);
        if (LeftTracked)
            Pose(m_LeftAnchor, m_LeftController, m_LeftPos, m_LeftRot, leftOffset, leftEuler);
    }

    static void Pose(Transform anchor, Transform controller, InputAction pos, InputAction rot, Vector3 offset, Vector3 euler)
    {
        var r = rot.ReadValue<Quaternion>();
        if (r.x == 0f && r.y == 0f && r.z == 0f && r.w == 0f)
            r = Quaternion.identity;
        r = r * Quaternion.Euler(euler);
        anchor.localPosition = pos.ReadValue<Vector3>() + r * offset;
        anchor.localRotation = r;
        // Keep the switched-off controller on the hand too: scripts that read the controller's pose (the spell book's
        // "touch it with your hand") keep working. Its own TrackedPoseDriver takes over again when it comes back on.
        if (controller != null && !controller.gameObject.activeInHierarchy)
            controller.SetPositionAndRotation(anchor.position, anchor.rotation);
    }

    void SetHandMode(bool on)
    {
        if (on == m_HandMode)
            return;
        m_HandMode = on;
        if (on)
        {
            UpdateAnchors();
            m_RightRig = Move(m_RightController, "RightHandRig", m_RightAnchor);
            m_LeftRig = Move(m_LeftController, "LeftHandRig", m_LeftAnchor);
            if (!m_Helped && GameHUD.Instance != null && !string.IsNullOrEmpty(handsHelp))
            {
                m_Helped = true;
                GameHUD.Instance.ShowMessage(handsHelp, 9f, GameHUD.MessageStyle.Thought);
            }
        }
        else
        {
            StopAiming(false);
            if (m_RightRig != null && m_RightController != null)
                m_RightRig.SetParent(m_RightController, false);
            if (m_LeftRig != null && m_LeftController != null)
                m_LeftRig.SetParent(m_LeftController, false);
            m_RightRig = m_LeftRig = null;
            m_LeftPinchStart = -1f;
            m_LastHandDepth = float.NaN;
        }
        HandModeChanged?.Invoke(on);
    }

    static Transform Move(Transform controller, string rigName, Transform anchor)
    {
        if (controller == null || anchor == null)
            return null;
        var rig = controller.Find(rigName);
        if (rig != null)
            rig.SetParent(anchor, false); // keeps its local pose: the hand sits on the aim pose as it sat on the controller's
        return rig;
    }

    // ---------------------------------------------------------------- gestures

    void Cast()
    {
        var spell = m_Wand.ActiveSpell;
        if (spell == null || m_Wand.Tip == null)
        {
            m_Wand.PlaySound(SpellSounds.Denied(), 0.6f);
            return;
        }
        spell.Cast();
    }

    /// <summary>The next learned spell in menu order (Lumos, Leviosa, Incendio, Aguamenti ...).</summary>
    public void NextSpell()
    {
        var spells = m_Wand.GetComponentsInChildren<Spell>(true);
        if (spells.Length == 0)
            return;
        int current = System.Array.IndexOf(spells, m_Wand.ActiveSpell);
        for (int step = 1; step <= spells.Length; step++)
        {
            int i = ((current < 0 ? -1 : current) + step + spells.Length) % spells.Length;
            if (i == current || !spells[i].Unlocked)
                continue;
            m_Wand.SetActive(i);
            m_Wand.PlaySound(SpellSounds.Select(), 0.7f);
            m_Wand.Sparkle(spells[i].Color, 12);
            if (GameHUD.Instance != null)
                GameHUD.Instance.ShowUrgent(spells[i].DisplayName, 1.4f, GameHUD.MessageStyle.Thought);
            return;
        }
        m_Wand.PlaySound(SpellSounds.Denied(), 0.5f);
    }

    void LeviosaDepth()
    {
        var leviosa = m_Wand.ActiveSpell as LeviosaSpell;
        var cam = Camera.main;
        bool carrying = leviosa != null && s_Carried != null && s_Carried.GetValue(leviosa) is Object o && o != null;
        if (!carrying || cam == null || s_Hold == null)
        {
            m_LastHandDepth = float.NaN;
            return;
        }
        var head = cam.transform;
        float depth = Vector3.Dot(m_RightAnchor.position - head.position, Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized);
        if (!float.IsNaN(m_LastHandDepth))
        {
            float delta = depth - m_LastHandDepth;
            if (Mathf.Abs(delta) > 0.0005f)
            {
                float min = s_MinHold != null ? (float)s_MinHold.GetValue(leviosa) : 0.8f;
                float max = s_MaxHold != null ? (float)s_MaxHold.GetValue(leviosa) : 6f;
                float hold = (float)s_Hold.GetValue(leviosa);
                s_Hold.SetValue(leviosa, Mathf.Clamp(hold + delta * leviosaDepthGain, min, max));
            }
        }
        m_LastHandDepth = depth;
    }

    // ---------------------------------------------------------------- teleport

    void AimTeleport()
    {
        if (m_Arc == null)
            CreateArc();
        var origin = m_LeftAnchor.position;
        var velocity = m_LeftAnchor.forward * arcSpeed;
        const int maxPoints = 40;
        const float step = 0.05f;
        m_TargetValid = false;
        m_Arc.positionCount = 1;
        m_Arc.SetPosition(0, origin);
        var p = origin;
        for (int i = 1; i < maxPoints; i++)
        {
            var next = p + velocity * step;
            velocity += Physics.gravity * step;
            var way = next - p;
            if (Physics.Raycast(p, way.normalized, out var hit, way.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                m_Arc.positionCount = i + 1;
                m_Arc.SetPosition(i, hit.point);
                var origin3 = m_Wand != null ? m_Wand.GetComponentInParent<XROrigin>() : null;
                float floorY = origin3 != null ? origin3.transform.position.y : hit.point.y;
                m_TargetValid = Vector3.Angle(hit.normal, Vector3.up) <= maxSlope && hit.collider.GetComponentInParent<Levitatable>() == null
                    && hit.point.y - floorY <= maxStepUp;
                m_Target = hit.point;
                break;
            }
            m_Arc.positionCount = i + 1;
            m_Arc.SetPosition(i, next);
            p = next;
        }
        var c = m_TargetValid ? arcColor : arcBlocked;
        m_Arc.startColor = c * 0.4f;
        m_Arc.endColor = c;
        m_Arc.enabled = true;
        m_Marker.gameObject.SetActive(m_TargetValid);
        if (m_TargetValid)
            m_Marker.position = m_Target + Vector3.up * 0.02f;
    }

    void StopAiming(bool jump)
    {
        if (jump && m_TargetValid)
            Teleport(m_Target);
        m_Aiming = false;
        m_TargetValid = false;
        if (m_Arc != null)
            m_Arc.enabled = false;
        if (m_Marker != null)
            m_Marker.gameObject.SetActive(false);
    }

    /// <summary>Moves the player so that their head stands over the point (feet on it).</summary>
    public void Teleport(Vector3 floorPoint)
    {
        var origin = m_Wand != null ? m_Wand.GetComponentInParent<XROrigin>() : FindAnyObjectByType<XROrigin>();
        var cam = Camera.main;
        if (origin == null || cam == null)
            return;
        var rig = origin.transform;
        var cc = rig.GetComponent<CharacterController>();
        bool ccOn = cc != null && cc.enabled;
        if (ccOn)
            cc.enabled = false;
        var head = cam.transform.position;
        var delta = new Vector3(floorPoint.x - head.x, floorPoint.y - rig.position.y, floorPoint.z - head.z);
        rig.position += delta;
        if (ccOn)
            cc.enabled = true;
        // Whatever Leviosa carries jumps along, so it neither lags behind nor breaks the spell. It goes to where the
        // wand now points at its carry distance, but never through a wall: the line from the wand tip is checked and
        // the carry distance shortened if something is in the way.
        var leviosa = m_Wand != null ? m_Wand.ActiveSpell as LeviosaSpell : null;
        if (leviosa != null && s_Carried != null && s_Carried.GetValue(leviosa) is Levitatable carried && carried != null)
        {
            var tip = m_Wand.Tip;
            float hold = s_Hold != null ? (float)s_Hold.GetValue(leviosa) : Vector3.Distance(tip.position, carried.Bounds.center);
            float radius = Mathf.Max(0.05f, carried.Bounds.extents.magnitude * 0.6f);
            float reach = hold;
            var hits = Physics.SphereCastAll(tip.position, radius, tip.forward, hold, ~(1 << 2), QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.rigidbody == carried.Body || hit.distance <= 0f)
                    continue;
                reach = Mathf.Min(reach, hit.distance - 0.02f);
            }
            float min = s_MinHold != null ? (float)s_MinHold.GetValue(leviosa) : 0.8f;
            reach = Mathf.Max(min, reach);
            if (s_Hold != null && reach < hold)
                s_Hold.SetValue(leviosa, reach);
            var offset = carried.transform.position - carried.Bounds.center;
            var place = tip.position + tip.forward * reach + offset;
            carried.Body.position = place;
            carried.transform.position = place;
            carried.Body.linearVelocity = Vector3.zero;
        }
        // The jump tick plays from the wand's tip: only while the wand is shown (it is hidden with no hands/controllers).
        if (m_Wand.isActiveAndEnabled && m_Wand.Tip != null && m_Wand.Tip.gameObject.activeInHierarchy)
            m_Wand.PlaySound(SpellSounds.Tick(), 0.5f);
    }

    void CreateArc()
    {
        var go = new GameObject("Hand Teleport Arc");
        m_Arc = go.AddComponent<LineRenderer>();
        m_Arc.useWorldSpace = true;
        m_Arc.widthMultiplier = 0.02f;
        m_Arc.numCapVertices = 2;
        m_Arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Arc.receiveShadows = false;
        m_Arc.sharedMaterial = arcMaterial != null ? arcMaterial : new Material(Shader.Find("EscapeRoom/Glow"));
        var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        marker.name = "Target";
        Destroy(marker.GetComponent<Collider>());
        marker.transform.SetParent(go.transform, false);
        marker.transform.localScale = new Vector3(0.35f, 0.005f, 0.35f);
        var r = marker.GetComponent<MeshRenderer>();
        r.sharedMaterial = m_Arc.sharedMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Marker = marker.transform;
        m_Marker.gameObject.SetActive(false);
    }
}
