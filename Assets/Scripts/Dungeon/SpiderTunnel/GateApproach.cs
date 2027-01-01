using UnityEngine;

/// <summary>
/// Room 4's great doors open by themselves when the player comes near them: once the head is within reach of the
/// doors (on the hall's side), the SerpentDoor swings its leaves slowly towards the player, and the emerald glow in
/// the seam and on the floor goes out as the leaves part.
/// </summary>
public class GateApproach : MonoBehaviour
{
    [SerializeField] private SerpentDoor door;
    [SerializeField] private GateBreath glow;
    [Tooltip("The black sheet behind the shut leaves: gone as soon as they move, so that the way on is free to see.")]
    [SerializeField] private Renderer seamSheet;
    [Tooltip("The doors open when the head is this close to them (metres, along the floor).")]
    [SerializeField] private float reach = 9f;
    [Tooltip("The seam's glow is gone this long after the doors begin to open.")]
    [SerializeField] private float glowOut = 5f;

    bool m_Started;
    float m_Since;

    void Update()
    {
        if (door == null)
            return;
        if (!m_Started)
        {
            var cam = Camera.main;
            if (cam == null)
                return;
            var to = cam.transform.position - transform.position;
            // in front of the doors (the hall lies along -forward), and near enough
            if (Vector3.Dot(to, transform.forward) > 0.5f)
                return;
            to.y = 0f;
            if (to.magnitude > reach)
                return;
            m_Started = true;
            door.Open();
            if (seamSheet != null)
                seamSheet.enabled = false;
        }
        if (glow != null && glow.fade > 0f)
        {
            m_Since += Time.deltaTime;
            glow.fade = Mathf.Clamp01(1f - m_Since / glowOut);
        }
        else if (glow == null || m_Since > glowOut)
            enabled = false;
    }
}
