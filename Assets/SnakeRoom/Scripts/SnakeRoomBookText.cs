using TMPro;
using UnityEngine;

/// <summary>
/// Stage 6d: the left page of the Glacius book. The text and the removal of the signature are done here, while the game runs, so they hold
/// whatever the saved scene or prefab says (in 6c the text written by the upgrade tool did not show: the old "useful against what crawls out of the
/// water" and the signature were still on the page). The title GLACIUS, the Hebrew explanation on the right page, the golden snowflake and the
/// team's book animation are not touched. The signature object is only switched off (not deleted).
/// </summary>
public class SnakeRoomBookText : MonoBehaviour
{
    [Tooltip("The Glacius book (the object that holds the team's book prefab).")]
    public Transform book;
    public string leftPageText = "גם המים הסוערים ביותר נכנעים לכוחו של הקרח.";
    public bool hideSignature = true;
    [Tooltip("How often (seconds) the text is checked. The team's book may write its own texts when it opens, so it is re-applied.")]
    public float checkEvery = 0.5f;

    TMP_Text m_Margin;
    GameObject m_Signature;
    float m_Next;
    bool m_Logged;

    void Start() { Apply(true); }

    void Update()
    {
        if (Time.unscaledTime < m_Next) return;
        m_Next = Time.unscaledTime + Mathf.Max(0.1f, checkEvery);
        Apply(false);
    }

    void Apply(bool first)
    {
        if (book == null) return;
        if (m_Margin == null || m_Signature == null)
        {
            foreach (var t in book.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "MarginNote" && m_Margin == null) m_Margin = t.GetComponent<TMP_Text>();
                else if (t.name == "Signature" && m_Signature == null) m_Signature = t.gameObject;
            }
        }
        if (m_Margin != null && m_Margin.text != leftPageText)
        {
            m_Margin.text = leftPageText;
            if (!m_Logged) { m_Logged = true; Debug.Log("[SnakeRoom 6d] Glacius book: left-page text set."); }
        }
        if (hideSignature && m_Signature != null && m_Signature.activeSelf)
            m_Signature.SetActive(false);
        if (first && (m_Margin == null))
            Debug.LogWarning("[SnakeRoom 6d] Glacius book: no object called MarginNote was found under the book (the left-page text was not changed).");
    }
}
