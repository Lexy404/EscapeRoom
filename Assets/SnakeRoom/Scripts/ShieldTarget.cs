using System.Collections;
using UnityEngine;

/// <summary>
/// The silver shield. When the flames are out, Wingardium Leviosa makes it fly to the pedestal facing the basilisk,
/// where it starts to glow.
/// </summary>
public class ShieldTarget : SpellTarget
{
    public GreenFlames flames;
    [Tooltip("Where the shield lands (its position and rotation).")]
    public Transform placePoint;
    [Tooltip("A glow that is switched on when the shield is in place.")]
    public GameObject glow;
    public float flySeconds = 2f;
    [Tooltip("Seconds between reminders (while the shield stands but is not yet in aiming mode).")]
    public float hintEverySeconds = 12f;
    [Tooltip("How long a reminder / instruction stays on screen (seconds). They go away by themselves.")]
    public float messageSeconds = 6f;
    [Tooltip("The shield lands turned this many degrees away from the right direction, so the player has to aim it.")]
    public float startYawOffset = 40f;
    [Tooltip("Size of the blue glow, as a fraction of the size it has in the scene (smaller = it hides less of the shield).")]
    public float glowSizeFactor = 0.35f;

    Vector3 m_HomePosition;
    Quaternion m_HomeRotation;
    bool m_Flying;
    Vector3 m_GlowScale = Vector3.one;
    float m_NextHint, m_MessageShownAt = -100f;

    public bool IsPlaced { get; private set; }

    /// <summary>The shield stands on the pedestal and a second Leviosa switched on aiming (the player is safe meanwhile).</summary>
    public bool IsAiming { get; private set; }

    void Awake()
    {
        m_HomePosition = transform.position;
        m_HomeRotation = transform.rotation;
        if (glow != null)
        {
            m_GlowScale = glow.transform.localScale * glowSizeFactor;
            glow.transform.localScale = m_GlowScale;
        }
    }

    void Update()
    {
        // A gentle reminder, in case the player does not know what to do next.
        if (IsPlaced && !IsAiming && Time.time >= m_NextHint)
        {
            m_NextHint = Time.time + hintEverySeconds;
            // Only when nothing else is on screen, so reminders never pile up.
            if (GameHUD.Instance == null || !GameHUD.Instance.IsShowingMessage)
                Say("המגן במקום! הטילו שוב Leviosa על המגן ואז כוונו את המבט אל עיני הנחש");
        }
    }

    void Say(string text)
    {
        m_MessageShownAt = Time.time;
        SnakeRoomUtil.Say(text, messageSeconds);       // a timed message: it disappears by itself
    }

    /// <summary>Closes our own message if it is still on screen (not someone else's).</summary>
    public void HideMessage()
    {
        if (GameHUD.Instance != null && GameHUD.Instance.IsShowingMessage && Time.time - m_MessageShownAt < messageSeconds + 1f)
            GameHUD.Instance.DismissMessage();
        m_MessageShownAt = -100f;
    }

    public override void OnSpell(string spellId)
    {
        if (spellId != "leviosa" || m_Flying)
            return;
        if (IsPlaced)
        {
            if (!IsAiming)
            {
                IsAiming = true;
                HideMessage();                  // the reminder goes away; no more reminders after this
                Say("הזיזו את המבט וכוונו אל עיני הנחש. הקרן תיצבע בזהב כשתפגעו, והחזיקו. אתם מוגנים בזמן הכיוון.");
            }
            return;
        }
        if (flames != null && !flames.Extinguished)
            return;                       // still burning: nothing happens
        StartCoroutine(Fly());
    }

    // The shield lands crooked (the right direction is placePoint's rotation).
    Quaternion LandingRotation => Quaternion.AngleAxis(startYawOffset, Vector3.up) * placePoint.rotation;

    IEnumerator Fly()
    {
        m_Flying = true;
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        for (float t = 0f; t < flySeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / flySeconds);
            transform.position = Vector3.Lerp(startPosition, placePoint.position, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.6f;
            transform.rotation = Quaternion.Slerp(startRotation, LandingRotation, k);
            yield return null;
        }
        transform.SetPositionAndRotation(placePoint.position, LandingRotation);
        m_Flying = false;
        IsPlaced = true;
        glow.SetActive(true);
        m_NextHint = Time.time + 3f;        // first reminder soon after landing
    }

    /// <summary>Called by the snake while aiming: tilts the shield so it seems to bounce the light towards where the player aims,
    /// and makes the glow bigger the closer the snake is to turning to stone (progress 0..1).</summary>
    public void AimVisual(Vector3 toEye, Vector3 outDirection, float progress)
    {
        if (!IsPlaced || m_Flying)
            return;
        if (outDirection.sqrMagnitude > 0.0001f)
        {
            Quaternion target = Quaternion.FromToRotation(toEye, outDirection) * placePoint.rotation;     // turns by the full angle: what you see is how far off the light is
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
        }
        if (glow != null)
            glow.transform.localScale = m_GlowScale * (1f + 0.5f * Mathf.Clamp01(progress));
    }

    public void ResetState()
    {
        StopAllCoroutines();
        m_Flying = false;
        IsPlaced = false;
        IsAiming = false;
        transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
        if (glow != null)
            glow.transform.localScale = m_GlowScale;
        if (glow != null)
            glow.SetActive(false);
        m_MessageShownAt = -100f;
    }
}
