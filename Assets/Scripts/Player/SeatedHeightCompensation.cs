using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Lets the game be played sitting down. The rig tracks in Floor mode, so the eyes are as high in the game as the real
/// head is above the real floor: a seated player (~1.15 m) feels like a child next to a table. When the measured head
/// height is that of someone sitting, the camera is raised so the eyes end up at <see cref="standingEyeHeight"/>.
/// A player who stands up later is measured again, so nobody ends up two metres tall.
/// Put it on the XR Origin.
/// </summary>
[RequireComponent(typeof(XROrigin))]
public class SeatedHeightCompensation : MonoBehaviour
{
    [Tooltip("Eye height the player should have in the game, in metres.")]
    [SerializeField] private float standingEyeHeight = 1.62f;
    [Tooltip("A measured head height below this counts as sitting.")]
    [SerializeField] private float seatedBelow = 1.35f;
    [Tooltip("Seconds of head height samples averaged for one measurement.")]
    [SerializeField] private float measureSeconds = 1f;
    [Tooltip("When the eyes stay this much above the wanted height (the player stood up), measure again.")]
    [SerializeField] private float stoodUpMargin = 0.3f;
    [SerializeField] private float stoodUpSeconds = 2.5f;

    XROrigin m_Origin;
    float m_Lift;
    float m_Sum;
    int m_Samples;
    float m_Measured;
    bool m_Measuring = true;
    float m_TooTall;
    bool m_HasMeasurement;

    /// <summary>How much the camera is raised now, in metres (0 for a standing player).</summary>
    public float Lift => m_Lift;

    void Awake() => m_Origin = GetComponent<XROrigin>();

    /// <summary>Measures the player's head height again and sets the lift from it.</summary>
    public void Recalibrate()
    {
        m_Measuring = true;
        m_Sum = 0f;
        m_Samples = 0;
        m_Measured = 0f;
    }

    void LateUpdate()
    {
        if (m_Origin.RequestedTrackingOriginMode == XROrigin.TrackingOriginMode.Device)
            return;
        var cam = m_Origin.Camera;
        var offset = m_Origin.CameraFloorOffsetObject;
        if (cam == null || offset == null)
            return;

        // The head's height above the real floor, as the headset tracks it.
        float head = cam.transform.localPosition.y;

        if (m_Measuring)
        {
            if (head > 0.3f) // 0 until tracking starts
            {
                m_Sum += head;
                m_Samples++;
                m_Measured += Time.unscaledDeltaTime;
                if (m_Measured >= measureSeconds)
                {
                    float h = m_Sum / m_Samples;
                    m_Lift = h < seatedBelow ? standingEyeHeight - h : 0f;
                    m_Measuring = false;
                    m_HasMeasurement = true;
                    m_TooTall = 0f;
                    Debug.Log($"[SeatedHeightCompensation] Head at {h:F2} m, camera raised by {m_Lift:F2} m.");
                }
            }
        }
        else if (m_Lift > 0f)
        {
            m_TooTall = head + m_Lift > standingEyeHeight + stoodUpMargin ? m_TooTall + Time.unscaledDeltaTime : 0f;
            if (m_TooTall > stoodUpSeconds)
                Recalibrate();
        }

        // Nothing to do until a headset has been measured (in the editor without one the rig keeps its own offset).
        // XROrigin puts the offset object back to 0 in Floor mode (e.g. after a recenter): keep it where we want it.
        if (!m_HasMeasurement)
            return;
        var p = offset.transform.localPosition;
        if (!Mathf.Approximately(p.y, m_Lift))
            offset.transform.localPosition = new Vector3(p.x, m_Lift, p.z);
    }
}
