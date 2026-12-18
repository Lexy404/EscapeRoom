#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// EDITOR TEST ONLY: simulates Meta Quest hand tracking in Play Mode without a headset, by adding two real
/// "MetaAimHand" input devices (the device the XR Hands package creates on a Quest) and feeding them aim poses and
/// pinches. <see cref="HandTrackingWandBridge"/> reads them through the very same bindings it uses on the headset.
/// The last state of each hand is re-sent on every player update until Play Mode ends (the devices are then removed).
/// </summary>
public static class Room3HandSimulator
{
    const string RightName = "SimRightHand", LeftName = "SimLeftHand";

    // The last pose sent per hand, in the rig's tracking space (so it stays valid after a teleport). Every event carries the whole state: in Play Mode, code run from the
    // editor's update sees the Input System's EDITOR state buffer, so "copy the current state and change one control"
    // would copy a zeroed, untracked hand.
    static Vector3 s_RightPos, s_LeftPos;
    static Quaternion s_RightRot = Quaternion.identity, s_LeftRot = Quaternion.identity;

    static InputDevice Device(bool right)
    {
        var name = right ? RightName : LeftName;
        var dev = InputSystem.GetDevice(name);
        if (dev == null)
        {
            dev = InputSystem.AddDevice("MetaAimHand", name);
            InputSystem.SetDeviceUsage(dev, right ? CommonUsages.RightHand : CommonUsages.LeftHand);
            // Test only: the editor resets devices that "cannot run in background" whenever its window loses focus,
            // which would untrack the simulated hands between test steps. Mark them as background-capable
            // (CanRunInBackground | CanRunInBackgroundHasBeenQueried in InputDevice.m_DeviceFlags).
            var flags = typeof(InputDevice).GetField("m_DeviceFlags",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (flags != null)
            {
                int value = System.Convert.ToInt32(flags.GetValue(dev)) | (1 << 11) | (1 << 12);
                flags.SetValue(dev, System.Enum.ToObject(flags.FieldType, value));
            }
        }
        return dev;
    }

    static Transform Space()
    {
        var hands = Object.FindAnyObjectByType<PlayerHands>();
        return hands != null && hands.RightController != null ? hands.RightController.parent : null;
    }

    /// <summary>Puts a tracked hand at the given offset from the head (world axes) pointing at a world point.</summary>
    public static void Aim(bool right, Vector3 offsetFromHead, Vector3 worldTarget, bool pinch = false, bool middle = false)
    {
        var cam = Camera.main.transform;
        var wp = cam.position + offsetFromHead;
        var dir = worldTarget - wp;
        Send(right, wp, dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity, true, pinch, middle);
    }

    /// <summary>
    /// Like <see cref="Aim"/> for the right hand, but turns the hand so that the WAND TIP (not the hand's aim ray)
    /// points at the target, as a player does by following the wand's ray. Needs the hand to be tracked already.
    /// </summary>
    public static void AimTip(Vector3 offsetFromHead, Vector3 worldTarget, bool pinch = false)
    {
        var space = Space();
        var dev = Device(true);
        var tip = Wand.Instance != null ? Wand.Instance.Tip : null;
        var cam = Camera.main.transform;
        var devPos = cam.position + offsetFromHead;
        if (tip == null || space == null)
        {
            Aim(true, offsetFromHead, worldTarget, pinch);
            return;
        }
        // Where the tip sits relative to the current hand pose (the last one sent).
        var curPos = space.TransformPoint(s_RightPos);
        var curRot = space.rotation * s_RightRot;
        var relRot = Quaternion.Inverse(curRot) * tip.rotation;
        var relPos = Quaternion.Inverse(curRot) * (tip.position - curPos);
        var rot = Quaternion.LookRotation(worldTarget - devPos);
        for (int i = 0; i < 4; i++)
        {
            var tipPos = devPos + rot * relPos;
            rot = Quaternion.LookRotation(worldTarget - tipPos) * Quaternion.Inverse(relRot);
        }
        Send(true, devPos, rot, true, pinch, false);
    }

    public static void Send(bool right, Vector3 worldPos, Quaternion worldRot, bool tracked, bool pinch, bool middle)
    {
        var space = Space();
        var lp = space != null ? space.InverseTransformPoint(worldPos) : worldPos;
        var lr = space != null ? Quaternion.Inverse(space.rotation) * worldRot : worldRot;
        SendLocal(right, lp, lr, tracked, pinch, middle);
    }

    // Held state per hand (index 0 = left, 1 = right), re-sent on every player update so the hands stay tracked
    // however the editor treats focus and update types between test steps.
    struct HandState { public bool active, tracked, pinch, middle; public int pinchPulse, middlePulse, lastPulseFrame; public Vector3 pos; public Quaternion rot; }
    static readonly HandState[] s_State = new HandState[2];
    static bool s_Hooked;

    static void SendLocal(bool right, Vector3 lp, Quaternion lr, bool tracked, bool pinch, bool middle)
    {
        if (right) { s_RightPos = lp; s_RightRot = lr; }
        else { s_LeftPos = lp; s_LeftRot = lr; }
        int i = right ? 1 : 0;
        s_State[i].active = true;
        s_State[i].pos = lp;
        s_State[i].rot = lr;
        s_State[i].tracked = tracked;
        s_State[i].pinch = pinch;
        s_State[i].middle = middle;
        Hook();
        Write(right);
    }

    static void Hook()
    {
        if (s_Hooked)
            return;
        s_Hooked = true;
        InputSystem.onBeforeUpdate += OnBeforeUpdate;
        UnityEditor.EditorApplication.playModeStateChanged += change =>
        {
            if (change != UnityEditor.PlayModeStateChange.ExitingPlayMode)
                return;
            s_State[0] = default(HandState);
            s_State[1] = default(HandState);
            Remove();
        };
    }

    static void OnBeforeUpdate()
    {
        if (!Application.isPlaying || InputState.currentUpdateType != InputUpdateType.Dynamic)
            return;
        for (int i = 0; i < 2; i++)
        {
            if (!s_State[i].active)
                continue;
            Write(i == 1, true);
            // Count player frames, not input updates: a slow editor frame can run several updates, and a tap shorter
            // than a frame would never be seen by the game.
            if (Time.frameCount == s_State[i].lastPulseFrame)
                continue;
            s_State[i].lastPulseFrame = Time.frameCount;
            if (s_State[i].pinchPulse > 0 && --s_State[i].pinchPulse == 0)
                s_State[i].pinch = false;
            if (s_State[i].middlePulse > 0 && --s_State[i].middlePulse == 0)
                s_State[i].middle = false;
        }
    }

    // direct: inside the game's own input update, write straight into its state (InputState.Change notifies the
    // actions at once). A queued event could be picked up by the editor's next update instead, while the editor
    // window is unfocused, and never reach the game.
    static void Write(bool right, bool direct = false)
    {
        var st = s_State[right ? 1 : 0];
        var dev = Device(right);
        using (StateEvent.From(dev, out var ptr))
        {
            ((Vector3Control)dev["devicePosition"]).WriteValueIntoEvent(st.pos, ptr);
            ((QuaternionControl)dev["deviceRotation"]).WriteValueIntoEvent(st.rot, ptr);
            ((ButtonControl)dev["isTracked"]).WriteValueIntoEvent(st.tracked ? 1f : 0f, ptr);
            ((IntegerControl)dev["trackingState"]).WriteValueIntoEvent(3, ptr);
            ((ButtonControl)dev["indexPressed"]).WriteValueIntoEvent(st.pinch ? 1f : 0f, ptr);
            ((AxisControl)dev["pinchStrengthIndex"]).WriteValueIntoEvent(st.pinch ? 1f : 0f, ptr);
            ((ButtonControl)dev["middlePressed"]).WriteValueIntoEvent(st.middle ? 1f : 0f, ptr);
            if (direct)
                InputState.Change(dev, ptr);
            else
                InputSystem.QueueEvent(ptr);
        }
    }

    /// <summary>Holds or releases the index pinch of a hand (keeps its pose).</summary>
    public static void Pinch(bool right, bool down)
    {
        int i = right ? 1 : 0;
        s_State[i].pinch = down;
        s_State[i].pinchPulse = 0;
        Hook();
        Write(right);
    }

    /// <summary>A quick middle-finger pinch ("continue" on a HUD message): held for three player frames.</summary>
    public static void MiddleTap(bool right)
    {
        int i = right ? 1 : 0;
        s_State[i].middle = true;
        s_State[i].middlePulse = 3;
        Hook();
    }

    /// <summary>A quick index pinch: held for three player frames, then released.</summary>
    public static void Tap(bool right)
    {
        int i = right ? 1 : 0;
        s_State[i].pinch = true;
        s_State[i].pinchPulse = 3;
        Hook();
    }

    public static void Remove()
    {
        foreach (var n in new[] { RightName, LeftName })
        {
            var d = InputSystem.GetDevice(n);
            if (d != null)
                InputSystem.RemoveDevice(d);
        }
    }
}
#endif
