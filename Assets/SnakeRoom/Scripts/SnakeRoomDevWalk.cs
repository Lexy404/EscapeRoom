using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Editor only, for testing without a headset: W A S D to walk, hold the right mouse button and move the mouse to look.
/// Does nothing on a real headset.
/// </summary>
public class SnakeRoomDevWalk : MonoBehaviour
{
    public float speed = 2.5f;
    float m_Pitch;

    // No headset connected = no valid XR head device. (XRSettings would need the "VR" module, which this project does not include.)
    // Stage 4c: only in the room's own test scene (named SnakeRoom). In the team's main scene it would fight with their own controls.
    bool Active => Application.isEditor && SnakeRoomUtil.IsTestScene && !UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid;

    void Update()
    {
        var cam = Camera.main;
        var kb = Keyboard.current;
        if (!Active || cam == null || kb == null)
            return;

        float x = 0f, y = 0f;
        if (kb.wKey.isPressed) y += 1f;
        if (kb.sKey.isPressed) y -= 1f;
        if (kb.dKey.isPressed) x += 1f;
        if (kb.aKey.isPressed) x -= 1f;

        Vector3 forward = cam.transform.forward; forward.y = 0f; forward.Normalize();
        Vector3 right = cam.transform.right; right.y = 0f; right.Normalize();
        Vector3 move = (forward * y + right * x) * speed * Time.deltaTime;

        Transform root = cam.transform.root;
        var controller = root.GetComponentInChildren<CharacterController>();
        if (controller != null && controller.enabled)
            controller.Move(move);
        else
            root.position += move;

        var mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue();
            root.Rotate(0f, delta.x * 0.12f, 0f, Space.World);
            m_Pitch = Mathf.Clamp(m_Pitch - delta.y * 0.12f, -80f, 80f);
        }
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (!Active || cam == null)
            return;
        Vector3 e = cam.transform.localEulerAngles;
        cam.transform.localEulerAngles = new Vector3(m_Pitch, e.y, 0f);
    }
}
