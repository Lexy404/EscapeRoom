using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Web on the player (spider spit, a bite). The first hit slows walking (x0.5) until a few seconds pass without
/// another; a hit while slowed holds them fast for two seconds (no walking, no teleport): then
/// <see cref="Frozen"/> is true and the spiders close in (SpiderSwarm decides whether they are caught).
/// Web sticks over the eyes: a layer on the first hit (it splats on, then hangs there), a second, thicker one while
/// held; it tears away when the web wears off. The edges of the view darken a little too.
/// </summary>
public class PlayerWebbed : MonoBehaviour
{
    [SerializeField] private float slowFactor = 0.5f;
    [Tooltip("The slow wears off after this long without a hit (s).")]
    [SerializeField] private float slowSeconds = 6f;
    [SerializeField] private float freezeSeconds = 2f;
    [SerializeField] private Material vignetteMaterial;
    [Tooltip("Web over the eyes (EscapeRoom/ScreenWeb): a quad just in front of the camera.")]
    [SerializeField] private Material screenWebMaterial;
    [SerializeField] private float screenWebDistance = 0.3f;

    // the two layers of web over the eyes: how thick each should be, how thick it is, and its splat (1 = just hit)
    readonly Transform[] m_Layers = new Transform[2];
    readonly Material[] m_LayerMats = new Material[2];
    readonly float[] m_LayerWant = new float[2], m_LayerNow = new float[2], m_LayerSplat = new float[2];
    static readonly int s_Color = Shader.PropertyToID("_Color");

    readonly List<ContinuousMoveProvider> m_Moves = new List<ContinuousMoveProvider>();
    readonly List<float> m_Speeds = new List<float>();
    readonly List<LocomotionProvider> m_Stopped = new List<LocomotionProvider>();
    float m_SlowUntil, m_Vignette;
    bool m_SlowOn;
    Coroutine m_Freeze;

    public bool Slowed => m_SlowOn;
    public bool Frozen { get; private set; }

    /// <summary>Set by SpiderSwarm while spiders are all round the held player: they stay held until it is cleared.</summary>
    public bool Caught { get; set; }

    /// <summary>Webbed once more. 1 = slowed, 2 = held fast, 0 = did not count (already held).</summary>
    public int Hit()
    {
        if (Frozen)
            return 0;
        if (Wand.Instance != null)
            Wand.Instance.Haptic(0.7f, 0.2f);
        if (m_SlowOn)
        {
            m_Freeze = StartCoroutine(Freeze());
            Splat(1);
            return 2;
        }
        Splat(0);
        m_SlowUntil = Time.time + slowSeconds;
        SetSlow(true);
        return 1;
    }

    /// <summary>All web gone at once (fainted, or the fight is over).</summary>
    public void Clear()
    {
        if (m_Freeze != null)
            StopCoroutine(m_Freeze);
        m_Freeze = null;
        LetWalk();
        Frozen = false;
        Caught = false;
        SetSlow(false);
        m_Vignette = 0f;
        for (int i = 0; i < 2; i++)
        {
            m_LayerNow[i] = m_LayerSplat[i] = 0f;
            if (m_Layers[i] != null)
                m_Layers[i].gameObject.SetActive(false);
        }
        if (vignetteMaterial != null)
            ComfortVignette.Tunnel = 0f;
    }

    IEnumerator Freeze()
    {
        Frozen = true;
        StopWalking();
        yield return new WaitForSeconds(freezeSeconds);
        while (Caught)
            yield return null;
        LetWalk();
        Frozen = false;
        SetSlow(false);
        m_Freeze = null;
    }

    void Update()
    {
        if (m_SlowOn && !Frozen && Time.time > m_SlowUntil)
            SetSlow(false);
        UpdateScreenWeb();
        float want = Frozen ? 0.5f : m_SlowOn ? 0.18f + 0.05f * Mathf.Sin(Time.time * 3f) : 0f;
        if (Mathf.Abs(want - m_Vignette) < 0.001f)
            return;
        m_Vignette = Mathf.MoveTowards(m_Vignette, want, Time.deltaTime * 2.5f);
        if (vignetteMaterial != null)
        {
            ComfortVignette.Ensure(vignetteMaterial);
            ComfortVignette.Tunnel = m_Vignette;
        }
    }

    // ---------------------------------------------------------------- web over the eyes

    void Splat(int layer)
    {
        if (screenWebMaterial == null || !EnsureLayers())
            return;
        m_LayerSplat[layer] = 1f;
        m_LayerNow[layer] = Mathf.Max(m_LayerNow[layer], 0.05f);
        // each splat lands a little differently
        m_Layers[layer].localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
    }

    bool EnsureLayers()
    {
        var cam = Camera.main;
        if (cam == null)
            return false;
        for (int i = 0; i < 2; i++)
        {
            if (m_Layers[i] != null && m_Layers[i].parent == cam.transform)
                continue;
            if (m_Layers[i] != null)
                Destroy(m_Layers[i].gameObject);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "ScreenWeb_" + i;
            q.layer = ComfortVignette.Layer; // a mirror camera leaves it out
            q.transform.SetParent(cam.transform, false);
            q.transform.localPosition = new Vector3(0f, 0f, screenWebDistance + i * 0.01f);
            var r = q.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            m_LayerMats[i] = new Material(screenWebMaterial);
            m_LayerMats[i].renderQueue = screenWebMaterial.renderQueue + i;
            r.sharedMaterial = m_LayerMats[i];
            m_Layers[i] = q.transform;
            m_LayerNow[i] = 0f;
            q.SetActive(false);
        }
        return true;
    }

    void UpdateScreenWeb()
    {
        if (m_Layers[0] == null)
            return;
        m_LayerWant[0] = m_SlowOn || Frozen ? 0.7f : 0f;
        m_LayerWant[1] = Frozen ? 0.95f : 0f;
        // the slow is about to wear off: the web thins out
        if (m_SlowOn && !Frozen)
            m_LayerWant[0] *= Mathf.Clamp01((m_SlowUntil - Time.time) / 1.5f) * 0.6f + 0.4f;
        float size = 2f * screenWebDistance * 3f; // far wider than the view: its soft border never shows
        for (int i = 0; i < 2; i++)
        {
            var layer = m_Layers[i];
            if (layer == null)
                continue;
            float want = m_LayerWant[i];
            bool tearing = want < m_LayerNow[i] && m_LayerSplat[i] <= 0f;
            m_LayerNow[i] = Mathf.MoveTowards(m_LayerNow[i], want, Time.deltaTime * (tearing ? 1.6f : 6f));
            m_LayerSplat[i] = Mathf.Max(0f, m_LayerSplat[i] - Time.deltaTime * 4f);
            bool on = m_LayerNow[i] > 0.01f || m_LayerSplat[i] > 0f;
            if (layer.gameObject.activeSelf != on)
                layer.gameObject.SetActive(on);
            if (!on)
                continue;
            // splat: lands small and opaque and spreads out in a blink; tearing away: it stretches and thins
            float splat = m_LayerSplat[i];
            float grow = Mathf.Lerp(1f, 0.55f, splat * splat) * (tearing ? Mathf.Lerp(1.25f, 1f, m_LayerNow[i] / 0.7f) : 1f);
            layer.localScale = new Vector3(size * grow, size * grow, 1f);
            var c = screenWebMaterial.GetColor(s_Color);
            c.a = Mathf.Clamp01(Mathf.Max(m_LayerNow[i], splat));
            m_LayerMats[i].SetColor(s_Color, c);
        }
    }

    void SetSlow(bool on)
    {
        if (on == m_SlowOn)
            return;
        m_SlowOn = on;
        if (on)
        {
            m_Moves.Clear();
            m_Speeds.Clear();
            foreach (var move in FindObjectsByType<ContinuousMoveProvider>())
            {
                m_Moves.Add(move);
                m_Speeds.Add(move.moveSpeed);
                move.moveSpeed *= slowFactor;
            }
            return;
        }
        for (int i = 0; i < m_Moves.Count; i++)
            if (m_Moves[i] != null)
                m_Moves[i].moveSpeed = m_Speeds[i];
        m_Moves.Clear();
        m_Speeds.Clear();
    }

    void StopWalking()
    {
        foreach (var provider in FindObjectsByType<LocomotionProvider>())
        {
            if (!provider.enabled || !(provider is ContinuousMoveProvider || provider is TeleportationProvider))
                continue;
            provider.enabled = false;
            m_Stopped.Add(provider);
        }
    }

    void LetWalk()
    {
        foreach (var provider in m_Stopped)
            if (provider != null)
                provider.enabled = true;
        m_Stopped.Clear();
    }

    void OnDisable() => Clear();
}
