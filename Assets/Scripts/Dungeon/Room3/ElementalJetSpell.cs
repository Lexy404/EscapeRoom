using System.Collections;
using UnityEngine;

/// <summary>
/// Shared base of Incendio and Aguamenti: while the spell is chosen a faint aiming ray shows where it will land;
/// the trigger shoots a short jet from the wand tip along a sphere-cast (the player, layer 2, is ignored) and tells
/// what it hits. The jet is a LineRenderer with the EscapeRoom/Glow shader plus sparks; no Unity lights.
/// </summary>
public abstract class ElementalJetSpell : Spell
{
    [Header("Jet")]
    [SerializeField] protected float range = 7f;
    [Tooltip("Radius of the sphere-cast: how forgiving the aim is (m).")]
    [SerializeField] protected float aimRadius = 0.12f;
    [SerializeField] protected float cooldown = 0.6f;
    [SerializeField] protected float jetSeconds = 0.4f;
    [SerializeField] protected Color jetColor = Color.white;
    [SerializeField] protected Material jetMaterial;
    [Tooltip("A short flash of the wand's light where the jet lands (does not reveal hidden ink).")]
    [SerializeField] protected float flashIntensity = 1.2f;
    [SerializeField] protected float flashRange = 3.5f;

    const int JetPoints = 12;

    LineRenderer m_Jet, m_Aim;
    ParticleSystem m_Impact;
    float m_LastCast = -10f;
    bool m_Flashing;
    Coroutine m_Fx;

    /// <summary>What the jet hit (hit.collider is never null here).</summary>
    protected abstract void OnHit(RaycastHit hit, Vector3 direction);
    protected abstract AudioClip CastSound();

    public override void Cast()
    {
        var tip = Wand != null ? Wand.Tip : null;
        if (tip == null || Time.time - m_LastCast < cooldown)
            return;
        m_LastCast = Time.time;
        var origin = tip.position;
        var direction = tip.forward;
        bool hit = Physics.SphereCast(origin, aimRadius, direction, out var info, range, ~(1 << 2), QueryTriggerInteraction.Ignore);
        var end = hit ? origin + direction * info.distance : origin + direction * range;

        Wand.PlaySound(CastSound(), 0.9f);
        Wand.Sparkle(jetColor, 25);
        Wand.Haptic(0.5f, 0.12f);
        if (m_Fx != null)
            StopCoroutine(m_Fx);
        m_Fx = StartCoroutine(JetFx(tip, end, hit));
        if (hit)
            OnHit(info, direction);
    }

    public override void OnDeselected() => StopEffects();

    void OnDisable() => StopEffects();

    void StopEffects()
    {
        if (m_Fx != null)
            StopCoroutine(m_Fx);
        m_Fx = null;
        if (m_Jet != null)
            m_Jet.enabled = false;
        if (m_Aim != null)
            m_Aim.enabled = false;
        if (m_Flashing)
        {
            m_Flashing = false;
            WandLighting.Off();
        }
    }

    void LateUpdate()
    {
        if (Wand == null || Wand.Tip == null)
            return;
        bool show = Wand.ActiveSpell == this && Wand.InputEnabled && !Wand.MenuOpen;
        if (!show)
        {
            if (m_Aim != null)
                m_Aim.enabled = false;
            return;
        }
        if (m_Aim == null)
            m_Aim = CreateLine("AimRay", 2, 0.003f, 0.006f);
        var tip = Wand.Tip;
        var end = Physics.SphereCast(tip.position, aimRadius, tip.forward, out var hit, range, ~(1 << 2), QueryTriggerInteraction.Ignore)
            ? tip.position + tip.forward * hit.distance
            : tip.position + tip.forward * range;
        m_Aim.SetPosition(0, tip.position);
        m_Aim.SetPosition(1, end);
        var c = jetColor * 0.35f;
        m_Aim.startColor = c;
        c.a = 0f;
        m_Aim.endColor = c;
        m_Aim.enabled = true;
    }

    IEnumerator JetFx(Transform tip, Vector3 end, bool hit)
    {
        if (m_Jet == null)
            m_Jet = CreateLine("Jet", JetPoints, 0.05f, 0.12f);
        if (hit)
        {
            if (m_Impact == null)
                m_Impact = Wand.CreateSparks(name + "Impact", jetMaterial, 120);
            m_Impact.transform.position = end;
            m_Impact.transform.rotation = Quaternion.LookRotation(tip.position - end);
            m_Impact.Emit(new ParticleSystem.EmitParams { startColor = jetColor, applyShapeToPosition = true }, 40);
        }
        m_Jet.enabled = true;
        m_Flashing = flashIntensity > 0f;
        float total = jetSeconds + 0.25f;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            float k = t / jetSeconds;
            var start = tip.position;
            var way = end - start;
            float reach = Mathf.Clamp01(k * 2.5f);
            var side = Vector3.Cross(way.normalized, Vector3.up);
            for (int i = 0; i < JetPoints; i++)
            {
                float u = i / (JetPoints - 1f) * reach;
                var p = start + way * u + side * Mathf.Sin(u * 18f - t * 40f) * 0.03f * u + Vector3.up * Mathf.Sin(u * 11f + t * 30f) * 0.02f * u;
                m_Jet.SetPosition(i, p);
            }
            float fade = Mathf.Clamp01((total - t) / 0.25f);
            var color = jetColor * fade;
            m_Jet.startColor = color;
            m_Jet.endColor = color * 0.6f;
            if (m_Flashing)
                WandLighting.Set(end - way.normalized * 0.3f, flashRange, jetColor, flashIntensity * fade, reveals: false);
            yield return null;
        }
        m_Jet.enabled = false;
        if (m_Flashing)
        {
            m_Flashing = false;
            // Do not put out Lumos if the player switched to it meanwhile (it sets the light every frame anyway).
            WandLighting.Off();
        }
        m_Fx = null;
    }

    LineRenderer CreateLine(string lineName, int points, float startWidth, float endWidth)
    {
        var go = new GameObject(lineName);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = points;
        line.startWidth = startWidth;
        line.endWidth = endWidth;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        var material = jetMaterial != null ? jetMaterial : new Material(Shader.Find("EscapeRoom/Glow"));
        line.sharedMaterial = material;
        line.enabled = false;
        return line;
    }
}
