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

    Vector3 m_HomePosition;
    Quaternion m_HomeRotation;
    bool m_Flying;

    public bool IsPlaced { get; private set; }

    void Awake()
    {
        m_HomePosition = transform.position;
        m_HomeRotation = transform.rotation;
    }

    public override void OnSpell(string spellId)
    {
        if (spellId != "leviosa" || m_Flying || IsPlaced)
            return;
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
    }

    public void ResetState()
    {
        StopAllCoroutines();
        m_Flying = false;
        IsPlaced = false;
        transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
        glow.SetActive(false);
    }
}
