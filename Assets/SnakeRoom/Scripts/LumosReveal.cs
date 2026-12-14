using TMPro;
using UnityEngine;

/// <summary>Text that can only be read while the wand's light shines on it.</summary>
[RequireComponent(typeof(TMP_Text))]
public class LumosReveal : MonoBehaviour
{
    TMP_Text m_Text;

    void Awake()
    {
        m_Text = GetComponent<TMP_Text>();
    }

    void Update()
    {
        float light = Mathf.Clamp01(WandLighting.Illumination(transform.position) * 1.6f);
        Color c = m_Text.color;
        c.a = light * light;
        m_Text.color = c;
    }
}
