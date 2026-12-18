using UnityEngine;

/// <summary>
/// Incendio: the trigger sends a ball of fire where the wand points; what it hits burns if it is <see cref="Burnable"/>,
/// an <see cref="IIncendioTarget"/> (room 3) is told, anything else only throws sparks. It bends a little towards something that burns, so aiming need not be exact,
/// and follows something that flies (<see cref="IIncendioHoming"/>) once aimed near it.
/// The wand's light is the only one our shaders know (<see cref="WandLighting"/>): the flying fire, its burst and whatever
/// burns borrow it, unless Lumos shines. Runs after TipGlow, which sets the light of the tip.
/// </summary>
[DefaultExecutionOrder(50)]
public class IncendioSpell : Spell
{
    [SerializeField] private float speed = 11f;
    [SerializeField] private float maxDistance = 16f;
    [SerializeField] private float ballRadius = 0.07f;
    [Tooltip("How far off (degrees) the wand may point and still hit something that burns.")]
    [SerializeField] private float aimAngle = 7f;
    [Tooltip("Something that flies (IIncendioHoming) is followed in flight when the wand points this close to it (degrees).")]
    [SerializeField] private float homingAngle = 16f;
    [Tooltip("How fast the ball turns after a flying target (degrees a second).")]
    [SerializeField] private float homingTurn = 150f;
    [SerializeField] private float cooldown = 0.45f;
    [SerializeField] private Color coreColor = new Color(1f, 0.82f, 0.45f);
    [SerializeField] private Color flameColor = new Color(1f, 0.36f, 0.06f);
    [SerializeField] private float lightRange = 5f;
    [SerializeField] private float lightIntensity = 1.6f;
    [SerializeField] private Material glowMaterial;

    const int PlayerLayer = 2;

    Transform m_Ball;
    MeshRenderer m_Core, m_Halo;
    ParticleSystem m_Trail;
    AudioSource m_Audio;
    AudioClip m_CastClip, m_HitClip;
    Vector3 m_Direction;
    IIncendioHoming m_Homing;
    float m_Flown, m_Ready, m_Flash, m_Emit;
    bool m_Flying;
    LumosSpell m_Lumos;

    /// <summary>The ball of fire is in the air.</summary>
    public bool IsFlying => m_Flying;

    void Start()
    {
        m_CastClip = SpellSounds.FireCast();
        m_HitClip = SpellSounds.FireHit();
    }

    public override void Cast()
    {
        if (Time.time < m_Ready || m_Flying)
            return;
        if (m_Ball == null)
            Build();
        m_Ready = Time.time + cooldown;
        var tip = Wand.Tip;
        m_Direction = Aim(tip.position, tip.forward);
        m_Homing = Seek(tip.position, tip.forward);
        if (m_Homing != null)
            m_Direction = (m_Homing.HomingPoint - tip.position).normalized;
        m_Ball.position = tip.position;
        // Point blank (a spirit swooping at us): the ball would start inside it and fly through.
        if (m_Homing != null && Vector3.Distance(tip.position, m_Homing.HomingPoint) < m_Homing.HomingRadius + 0.35f)
        {
            m_Flying = true;
            Wand.PlaySound(m_CastClip, 0.9f);
            Wand.Haptic(0.6f, 0.12f);
            HitHoming();
            return;
        }
        m_Flown = 0f;
        m_Flash = 0f;
        m_Flying = true;
        m_Ball.gameObject.SetActive(true);
        Wand.PlaySound(m_CastClip, 0.9f);
        Wand.Sparkle(flameColor, 24);
        Wand.Haptic(0.6f, 0.12f);
    }

    Vector3 Aim(Vector3 from, Vector3 forward)
    {
        var best = forward;
        float bestAngle = aimAngle;
        foreach (var thing in Burnable.All)
        {
            var to = thing.Nearest(new Ray(from, forward)) - from;
            float angle = Vector3.Angle(forward, to);
            if (angle >= bestAngle || to.magnitude > maxDistance)
                continue;
            bestAngle = angle;
            best = to.normalized;
        }
        return best;
    }

    /// <summary>The flying thing the wand points nearest to, within <see cref="homingAngle"/> (or none).</summary>
    IIncendioHoming Seek(Vector3 from, Vector3 forward)
    {
        IIncendioHoming best = null;
        float bestAngle = homingAngle;
        foreach (var thing in IncendioHoming.All)
        {
            if (!thing.Homeable)
                continue;
            var to = thing.HomingPoint - from;
            // Close up the target fills more of the view: widen the cone by its size.
            float angle = Vector3.Angle(forward, to) - Mathf.Rad2Deg * Mathf.Atan2(thing.HomingRadius, Mathf.Max(0.1f, to.magnitude));
            if (angle >= bestAngle || to.magnitude > maxDistance)
                continue;
            bestAngle = angle;
            best = thing;
        }
        return best;
    }

    void Update()
    {
        if (!m_Flying)
            return;
        float step = speed * Time.deltaTime;
        if (m_Homing != null && m_Homing.Homeable)
        {
            var to = m_Homing.HomingPoint - m_Ball.position;
            float dist = to.magnitude;
            // Flown into it (or about to): a hit, even if the collider slipped past between frames.
            if (dist < m_Homing.HomingRadius + ballRadius + step * 0.5f)
            {
                m_Ball.position = m_Homing.HomingPoint - to.normalized * Mathf.Min(dist, m_Homing.HomingRadius);
                HitHoming();
                return;
            }
            // It turns harder the nearer it gets, so a fast swoop cannot dodge it at close range.
            float turn = homingTurn * Mathf.Lerp(4f, 1f, Mathf.Clamp01(dist / 5f));
            m_Direction = Vector3.RotateTowards(m_Direction, to / dist, turn * Mathf.Deg2Rad * Time.deltaTime, 0f);
        }
        if (Physics.SphereCast(m_Ball.position, ballRadius, m_Direction, out var hit, step, ~(1 << PlayerLayer), QueryTriggerInteraction.Ignore))
        {
            m_Ball.position += m_Direction * hit.distance;
            Burst(hit);
            return;
        }
        m_Ball.position += m_Direction * step;
        m_Flown += step;
        for (m_Emit += Time.deltaTime * 90f; m_Emit >= 1f; m_Emit -= 1f)
            Trail(m_Ball.position - m_Direction * (step * Random.value), Random.insideUnitSphere * 0.25f + Vector3.up * 0.2f, 0.10f);
        if (m_Flown > maxDistance)
            End();
    }

    void Burst(RaycastHit hit)
    {
        m_Audio.transform.position = hit.point;
        m_Audio.PlayOneShot(m_HitClip, 1f);
        for (int i = 0; i < 26; i++)
            Trail(hit.point + hit.normal * 0.05f, (Random.onUnitSphere + hit.normal) * Random.Range(0.4f, 1.6f), 0.14f);
        Wand.Haptic(0.3f, 0.1f);
        m_Flash = 1f;
        var thing = hit.collider.GetComponentInParent<Burnable>();
        if (thing != null)
            thing.Ignite(hit.point);
        else
            hit.collider.GetComponentInParent<IIncendioTarget>()?.OnIncendio(hit.point, m_Direction); // room 3: braziers, webs
        End();
    }

    void HitHoming()
    {
        var point = m_Ball.position;
        m_Audio.transform.position = point;
        m_Audio.PlayOneShot(m_HitClip, 1f);
        for (int i = 0; i < 26; i++)
            Trail(point, Random.onUnitSphere * Random.Range(0.4f, 1.6f), 0.14f);
        Wand.Haptic(0.3f, 0.1f);
        m_Flash = 1f;
        (m_Homing as IIncendioTarget)?.OnIncendio(point, m_Direction);
        End();
    }

    void End()
    {
        m_Flying = false;
        m_Core.enabled = m_Halo.enabled = false;
    }

    void Trail(Vector3 at, Vector3 velocity, float size)
    {
        m_Trail.Emit(new ParticleSystem.EmitParams
        {
            position = at,
            velocity = velocity,
            startColor = Color.Lerp(flameColor, coreColor, Random.value * 0.6f) * 0.55f,
            startSize = size * Random.Range(0.5f, 1.2f),
            startLifetime = Random.Range(0.2f, 0.5f)
        }, 1);
    }

    void LateUpdate()
    {
        if (m_Ball != null)
        {
            m_Flash = Mathf.MoveTowards(m_Flash, 0f, Time.deltaTime / 0.5f);
            var cam = Camera.main;
            if (m_Flying && cam != null)
            {
                m_Core.enabled = m_Halo.enabled = true;
                m_Ball.rotation = Quaternion.LookRotation(m_Ball.position - cam.transform.position, cam.transform.up);
                float wobble = 1f + 0.25f * (Mathf.PerlinNoise(Time.time * 18f, 0.7f) - 0.5f);
                m_Core.transform.localScale = Vector3.one * (0.17f * wobble);
                m_Halo.transform.localScale = Vector3.one * (0.6f * wobble);
            }
        }
        ShareLight();
    }

    void ShareLight()
    {
        if (m_Lumos == null && Wand != null)
            m_Lumos = Wand.FindSpell<LumosSpell>();
        if (m_Lumos != null && (m_Lumos.IsLit || m_Lumos.IsShining))
            return;
        var burning = Burnable.Burning;
        if (m_Flying)
            WandLighting.Set(m_Ball.position, lightRange, flameColor, lightIntensity, reveals: false);
        else if (burning != null && burning.LightIntensity > 0.02f)
            WandLighting.Set(burning.LightPosition, burning.LightRange, burning.LightColor, burning.LightIntensity + m_Flash * 0.8f, reveals: false);
        else if (m_Flash > 0f)
            WandLighting.Set(m_Ball.position, lightRange, flameColor, lightIntensity * m_Flash, reveals: false);
        else
            return;
        WandLighting.SetBeam(Vector3.forward, 0f);
    }

    void Build()
    {
        m_Ball = new GameObject("IncendioBall").transform;
        var texture = Wand.GlowTexture();
        m_Halo = Wand.CreateQuad("Halo", m_Ball, new Material(glowMaterial) { mainTexture = texture, color = flameColor * 0.8f });
        m_Core = Wand.CreateQuad("Core", m_Ball, new Material(glowMaterial) { mainTexture = texture, color = coreColor * 1.4f });
        m_Core.enabled = m_Halo.enabled = false;
        m_Trail = Wand.CreateSparks("IncendioTrail", glowMaterial, 110);
        var main = m_Trail.main;
        main.gravityModifier = -0.05f;
        var sound = new GameObject("IncendioSound");
        m_Audio = sound.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 0.9f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 2f;
        m_Audio.maxDistance = 22f;
    }

    void OnDestroy()
    {
        if (m_Ball == null)
            return;
        Destroy(m_Ball.gameObject);
        Destroy(m_Trail.gameObject);
        Destroy(m_Audio.gameObject);
    }
}
