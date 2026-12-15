using UnityEngine;

/// <summary>
/// Writing in invisible ink (drawn by the EscapeRoom/RevealInk shader, which shows it only in the Lumos beam).
/// Once the player has held the beam on it long enough to read it, it counts as read: <see cref="Read"/> fires and
/// the HUD shows what it says (the writing itself is a magic scrawl; the HUD gives the words).
/// The beam is tested at a few points spread along the writing's height (local Y), so a tall column of symbols
/// can be read by sweeping the beam over it.
/// </summary>
public class HiddenInscription : MonoBehaviour
{
    [Tooltip("Height (m) of the writing along local Y; the beam is tested at points spread over it.")]
    [SerializeField] private float height = 1.3f;
    [SerializeField] private int samplePoints = 4;
    [Tooltip("Beam strength (0..1) that counts as 'lit'.")]
    [Range(0f, 1f)]
    [SerializeField] private float threshold = 0.45f;
    [Tooltip("Seconds of beam on the writing before it counts as read.")]
    [SerializeField] private float secondsToRead = 1.2f;
    [Tooltip("Only read from up to this far away (m).")]
    [SerializeField] private float maxDistance = 6f;

    [Header("HUD")]
    [TextArea(2, 5)]
    [SerializeField] private string readMessage =
        "יש כאן כתובת שמופיעה רק באור השרביט: «רק מי שרואה בחושך יעבור הלאה».\nומתחתיה ארבעה סמלים, זה מתחת לזה.";

    float m_Lit;

    public bool IsRead { get; private set; }

    /// <summary>Raised once, when the player has read the writing.</summary>
    public event System.Action Read;

    void Update()
    {
        if (IsRead || !WandLighting.IsOn)
            return;
        if ((WandLighting.Position - transform.position).sqrMagnitude > maxDistance * maxDistance)
            return;
        float best = 0f;
        int n = Mathf.Max(1, samplePoints);
        for (int i = 0; i < n; i++)
        {
            float k = n == 1 ? 0.5f : (float)i / (n - 1);
            var p = transform.TransformPoint(new Vector3(0f, (k - 0.5f) * height / Mathf.Max(transform.lossyScale.y, 1e-4f), 0f));
            float light = WandLighting.BeamIllumination(p);
            if (light > best && !LightBarrier.Hides(p))
                best = light;
        }
        m_Lit = best >= threshold ? m_Lit + Time.deltaTime : Mathf.Max(0f, m_Lit - Time.deltaTime * 0.5f);
        if (m_Lit >= secondsToRead)
            MarkRead();
    }

    public void MarkRead()
    {
        if (IsRead)
            return;
        IsRead = true;
        if (GameHUD.Instance != null && !string.IsNullOrEmpty(readMessage))
            GameHUD.Instance.ShowMessage(readMessage, 0f, GameHUD.MessageStyle.Thought);
        Read?.Invoke();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.5f, 1f, 0.7f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        float h = height / Mathf.Max(transform.lossyScale.y, 1e-4f);
        Gizmos.DrawLine(new Vector3(0f, -h * 0.5f, 0f), new Vector3(0f, h * 0.5f, 0f));
    }
}
