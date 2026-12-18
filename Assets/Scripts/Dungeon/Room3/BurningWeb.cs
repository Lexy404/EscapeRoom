using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Something Incendio burns away, e.g. the thick cobwebs on room 3's entrance. Embers glow across it, it thins out
/// and shrivels, and the collider that blocked the way goes off. Aguamenti while it burns puts the fire out
/// (the thing stays). Uses material instances (not property blocks) so nothing else overwrites the glow.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class BurningWeb : MonoBehaviour, IIncendioTarget, IAguamentiTarget
{
    [Tooltip("Blocks the way until it has burned.")]
    [SerializeField] private Collider blocker;
    [SerializeField] private Renderer[] burnRenderers;
    [SerializeField] private ParticleSystem[] burnFx;
    [SerializeField] private float burnSeconds = 2.2f;
    [SerializeField] private Color emberColor = new Color(1.4f, 0.5f, 0.1f);
    [Tooltip("Optional: a recorded crackle; empty = generated.")]
    [SerializeField] private AudioClip burnSound;
    [SerializeField] private UnityEvent onBurned;

    static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");

    AudioSource m_Audio;
    Material[] m_Materials;
    Color[] m_BaseColors, m_BaseSelf;
    Vector3[] m_BaseScales;
    Coroutine m_Routine;

    public bool IsBurning { get; private set; }
    public bool IsBurned { get; private set; }
    public event System.Action Burned;

    void Awake()
    {
        m_Audio = GetComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 1f;
        m_Audio.maxDistance = 14f;
        int n = burnRenderers != null ? burnRenderers.Length : 0;
        m_Materials = new Material[n];
        m_BaseColors = new Color[n];
        m_BaseSelf = new Color[n];
        m_BaseScales = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            if (burnRenderers[i] == null)
                continue;
            m_Materials[i] = burnRenderers[i].material;
            m_BaseColors[i] = m_Materials[i].HasProperty(s_BaseColor) ? m_Materials[i].GetColor(s_BaseColor) : Color.white;
            m_BaseSelf[i] = m_Materials[i].HasProperty(s_SelfLight) ? m_Materials[i].GetColor(s_SelfLight) : Color.black;
            m_BaseScales[i] = burnRenderers[i].transform.localScale;
        }
        SetFx(false);
    }

    void OnDestroy()
    {
        if (m_Materials == null)
            return;
        foreach (var m in m_Materials)
            if (m != null)
                Destroy(m);
    }

    public void OnIncendio(Vector3 point, Vector3 direction)
    {
        if (IsBurned || IsBurning)
            return;
        m_Routine = StartCoroutine(Burn());
    }

    public void OnAguamenti(Vector3 point, Vector3 direction)
    {
        if (!IsBurning)
            return;
        if (m_Routine != null)
            StopCoroutine(m_Routine);
        m_Routine = null;
        IsBurning = false;
        Apply(0f, 0f);
        SetFx(false);
        if (blocker != null)
            blocker.enabled = true;
        m_Audio.Stop();
    }

    /// <summary>Burns it at once (for testing and skipping).</summary>
    public void BurnNow() => OnIncendio(transform.position, transform.forward);

    IEnumerator Burn()
    {
        IsBurning = true;
        SetFx(true);
        m_Audio.clip = burnSound != null ? burnSound : ProphecySounds.FireCrackle();
        m_Audio.Play();
        for (float t = 0f; t < burnSeconds; t += Time.deltaTime)
        {
            float k = t / burnSeconds;
            float glow = Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.3f)) * (0.8f + 0.2f * Mathf.Sin(t * 23f));
            Apply(k, glow);
            if (k > 0.4f && blocker != null && blocker.enabled)
                blocker.enabled = false;
            yield return null;
        }
        Apply(1f, 0f);
        foreach (var r in burnRenderers)
            if (r != null)
                r.enabled = false;
        if (blocker != null)
            blocker.enabled = false;
        foreach (var fx in burnFx)
            if (fx != null)
                fx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        IsBurning = false;
        IsBurned = true;
        m_Routine = null;
        onBurned?.Invoke();
        Burned?.Invoke();
    }

    void Apply(float burnt, float glow)
    {
        for (int i = 0; i < m_Materials.Length; i++)
        {
            var m = m_Materials[i];
            if (m == null)
                continue;
            var c = m_BaseColors[i];
            c.a *= 1f - Mathf.Pow(burnt, 1.5f);
            c.r *= 1f - 0.8f * burnt;
            c.g *= 1f - 0.85f * burnt;
            c.b *= 1f - 0.9f * burnt;
            if (m.HasProperty(s_BaseColor))
                m.SetColor(s_BaseColor, c);
            if (m.HasProperty(s_SelfLight))
                m.SetColor(s_SelfLight, m_BaseSelf[i] + emberColor * glow);
            var s = m_BaseScales[i];
            burnRenderers[i].transform.localScale = new Vector3(s.x * (1f - 0.15f * burnt), s.y * (1f - 0.6f * burnt), s.z);
        }
    }

    void SetFx(bool on)
    {
        if (burnFx == null)
            return;
        foreach (var fx in burnFx)
        {
            if (fx == null)
                continue;
            if (on)
                fx.Play(true);
            else
                fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
