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

    Vector3 m_HomePosition;
    Quaternion m_HomeRotation;
    bool m_Flying;
    Vector3 m_GlowScale = Vector3.one;
    float m_NextHint;

    public bool IsPlaced { get; private set; }

    /// <summary>The shield stands on the pedestal and a second Leviosa switched on aiming (the player is safe meanwhile).</summary>
    public bool IsAiming { get; private set; }

    void Awake()
    {
        m_HomePosition = transform.position;
        m_HomeRotation = transform.rotation;
        if (glow != null)
            m_GlowScale = glow.transform.localScale;
    }

    void Update()
    {
        // A gentle reminder, in case the player does not know what to do next.
        if (IsPlaced && !IsAiming && Time.time >= m_NextHint)
        {
            m_NextHint = Time.time + hintEverySeconds;
            Say("המגן במקום! הטילו שוב Leviosa על המגן ואז כוונו את המבט אל עיני הנחש");
        }
    }

    static void Say(string text)
    {
        if (GameHUD.Instance != null)
            GameHUD.Instance.ShowMessage(text);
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
                Say("כוונו את המבט אל עיני הנחש. הקרן המוחזרת תיצבע בזהב כשתפגעו, והחזיקו. אתם מוגנים בזמן הכיוון.");
            }
            return;
        }
        if (flames != null && !flames.Extinguished)
            return;                       // still burning: nothing happens
        StartCoroutine(Fly());
    }

    IEnumerator Fly()
    {
        m_Flying = true;
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        for (float t = 0f; t < flySeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / flySeconds);
            transform.position = Vector3.Lerp(startPosition, placePoint.position, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.6f;
            transform.rotation = Quaternion.Slerp(startRotation, placePoint.rotation, k);
            yield return null;
        }
        transform.SetPositionAndRotation(placePoint.position, placePoint.rotation);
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
        Vector3 normal = toEye + outDirection;
        if (normal.sqrMagnitude > 0.0001f)
        {
            Quaternion target = Quaternion.FromToRotation(toEye, normal.normalized) * placePoint.rotation;
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
        }
        if (glow != null)
            glow.transform.localScale = m_GlowScale * (1f + 0.8f * Mathf.Clamp01(progress));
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
        glow.SetActive(false);
    }
}
