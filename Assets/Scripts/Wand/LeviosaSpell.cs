using UnityEngine;

/// <summary>
/// Wingardium Leviosa. While it is active the wand shows a ray: red = this cannot be lifted, yellow = it can.
/// Point at a <see cref="Levitatable"/> (it glimmers, the ray turns yellow) and press the trigger: it rises and follows
/// the wand. Right stick up / down pushes it away / pulls it closer. Press again to let it go. Holding the right grip
/// (the controller hums while it is held: ready to throw), press the trigger: it is thrown, hard, where the wand points
/// (a little help onto a throw target near that line, see <see cref="ThrowTargets"/>).
/// Choosing another spell also lets it go.
/// </summary>
public class LeviosaSpell : Spell
{
    [Header("Aiming")]
    [SerializeField] private float maxDistance = 8f;
    [Tooltip("How far off (degrees) the wand may point and still pick an object.")]
    [SerializeField] private float aimAngle = 4f;
    [Tooltip("Ray while nothing can be lifted.")]
    [SerializeField] private Color cannotLiftColor = new Color(0.9f, 0.05f, 0.03f);
    [Tooltip("Ray on an object that can be lifted, and while carrying it.")]
    [SerializeField] private Color canLiftColor = new Color(1f, 0.72f, 0.08f);
    [SerializeField] private float rayLength = 10f;

    [Header("Carrying")]
    [SerializeField] private float minHold = 0.8f;
    [SerializeField] private float maxHold = 6f;
    [Tooltip("Right stick: metres per second.")]
    [SerializeField] private float pushSpeed = 2.2f;
    [SerializeField] private float maxSpeed = 4.5f;
    [Tooltip("Stuck farther than this from where the wand wants it: the spell breaks.")]
    [SerializeField] private float breakDistance = 2f;
    [Tooltip("Shown while the player carries something and has never used the stick yet. Empty = nothing.")]
    [TextArea]
    [SerializeField] private string stickHint = "הטו את הג'ויסטיק הימני למעלה כדי להרחיק את החפץ, ולמטה כדי לקרב אותו.";
    [SerializeField] private float stickHintDelay = 1f;
    [Header("Throwing")]
    [SerializeField] private float throwSpeed = 13f;
    [Tooltip("The hum while the grip is held with something on the wand (0..1).")]
    [SerializeField] private float readyHum = 0.6f;
    [Tooltip("A throw target this close (degrees) to the wand's line is hit straight on.")]
    [SerializeField] private float throwAssist = 12f;

    /// <summary>Points a throw homes onto when aimed near them (the queen's head while she fights).</summary>
    public static readonly System.Collections.Generic.List<Transform> ThrowTargets = new System.Collections.Generic.List<Transform>();
    bool m_GripWas;
    float m_NextHum;
    [SerializeField] private Material glowMaterial;
    [SerializeField] private Color glow = new Color(0.10f, 0.085f, 0.04f);

    const int RayPoints = 16;

    Levitatable m_Target, m_Carried;
    float m_Hold, m_Stuck, m_LiftTime, m_StickUsed;
    bool m_HintShown;       // during this carry
    Vector3 m_UpAxis;   // the object's own axis that is kept upright while it is carried
    AudioClip m_LiftClip, m_ReleaseClip, m_DeniedClip;
    AudioSource m_Hum;
    LineRenderer m_Ray;
    MeshRenderer m_Dot;
    Material m_DotMaterial;
    Collider m_Player;

    /// <summary>The object hanging on the wand, or null.</summary>
    public Levitatable Carried => m_Carried;
    public Levitatable Target => m_Target;

    void Start()
    {
        m_LiftClip = SpellSounds.Lift();
        m_ReleaseClip = SpellSounds.Release();
        m_DeniedClip = SpellSounds.Denied();
    }

    public override void Cast()
    {
        if (m_Carried != null && Wand.GripHeld)
        {
            Throw();
            return;
        }
        if (m_Carried != null)
            Release();
        else if (m_Target != null)
            Lift(m_Target);
        else
        {
            Wand.PlaySound(m_DeniedClip, 0.5f);
            Wand.Sparkle(Color, 6);
        }
    }

    public override void OnDeselected()
    {
        Release();
        Aim(null);
        HideRay();
    }

    void OnDisable()
    {
        Release();
        Aim(null);
        HideRay();
    }

    void Lift(Levitatable item)
    {
        if (m_Player == null)
            m_Player = Wand.GetComponentInParent<CharacterController>();
        Aim(null);
        m_Carried = item;
        m_Hold = Mathf.Clamp(Vector3.Distance(Wand.Tip.position, item.Bounds.center), minHold, maxHold);
        m_Stuck = 0f;
        m_LiftTime = Time.time;
        m_HintShown = false;
        m_UpAxis = item.Flat
            ? ((item.Body.rotation * Vector3.up).y < 0f ? Vector3.down : Vector3.up)
            : Quaternion.Inverse(item.Body.rotation) * NearestAxis(item.Body.rotation);
        item.SetGlowColor(glow);
        item.Highlight = 1f;
        item.SetCarried(true, m_Player);
        Wand.SetCarrying(true);
        Wand.PlaySound(m_LiftClip, 0.8f);
        Wand.Sparkle(Color, 20);
        Wand.Haptic(0.4f, 0.12f);
        StartHum(item.transform);
    }

    /// <summary>Lifts this object at once, without aiming (a script hands it to the wand: the ride's orb picker).</summary>
    public void Grab(Levitatable item)
    {
        if (item == null || item == m_Carried)
            return;
        Release();
        Lift(item);
    }

    void Throw()
    {
        var item = m_Carried;
        if (item == null)
            return;
        var from = item.Bounds.center;
        var dir = Wand.Tip.forward;
        var velocity = dir * throwSpeed;
        // aimed near a target: straight at it, lifted against the fall
        float best = throwAssist;
        foreach (var t in ThrowTargets)
        {
            if (t == null || !t.gameObject.activeInHierarchy)
                continue;
            var to = t.position - from;
            float angle = Vector3.Angle(dir, to);
            if (angle < best && to.magnitude < 20f)
            {
                best = angle;
                float time = to.magnitude / throwSpeed;
                velocity = to / time + Vector3.up * (0.5f * -Physics.gravity.y * time);
            }
        }
        Release();
        item.Throw(velocity);
        Wand.Sparkle(Color, 30);
        Wand.Haptic(0.7f, 0.15f);
    }

    public void Release()
    {
        if (m_Carried == null)
            return;
        var item = m_Carried;
        m_Carried = null;
        HideStickHint();
        item.Highlight = 0f;
        item.SetCarried(false, null);
        if (m_Hum != null)
            m_Hum.Stop();
        Wand.SetCarrying(false);
        Wand.PlaySound(m_ReleaseClip, 0.6f);
        Wand.Haptic(0.2f, 0.06f); // (this also cuts the hum short)
        m_GripWas = false;
    }

    void Update()
    {
        if (Wand == null || Wand.Tip == null)
            return;
        // The object may have been destroyed or switched off by a puzzle while it was carried.
        if (!ReferenceEquals(m_Carried, null) && (m_Carried == null || !m_Carried.isActiveAndEnabled || !m_Carried.CanLift))
            Drop();
        if (m_Carried != null)
        {
            // the grip under the middle finger: the controller hums until the throw, so it is felt that it is ready
            bool grip = Wand.GripHeld;
            if (grip && (!m_GripWas || Time.time >= m_NextHum))
            {
                // each impulse outlasts the gap to the next one: an even hum even when frames drop; a knock as it starts
                bool sent = Wand.Haptic(m_GripWas ? readyHum : 1f, 0.35f);
                m_NextHum = Time.time + (m_GripWas ? 0.2f : 0.12f);
                if (!m_GripWas)
                    Debug.Log("[Leviosa] ready to throw, vibration sent: " + sent);
            }
            m_GripWas = grip;
            if (!Wand.MenuOpen)
            {
                var stick = Wand.Stick;
                if (Mathf.Abs(stick.y) > 0.35f && Mathf.Abs(stick.y) > Mathf.Abs(stick.x))
                {
                    m_Hold = Mathf.Clamp(m_Hold + stick.y * pushSpeed * Time.deltaTime, minHold, maxHold);
                    m_StickUsed += Time.deltaTime;
                    if (StickLearned)
                        HideStickHint();
                }
            }
            ShowStickHint();
            return;
        }
        Aim(Wand.ActiveSpell == this ? FindTarget() : null);
    }

    bool StickLearned => m_StickUsed > 0.4f;

    /// <summary>Told at the moment it is useful, once per carry, until the player has really used the stick.</summary>
    void ShowStickHint()
    {
        var hud = GameHUD.Instance;
        if (m_HintShown || StickLearned || string.IsNullOrEmpty(stickHint) || Time.time - m_LiftTime < stickHintDelay
            || hud == null || hud.IsShowingMessage)
            return;
        m_HintShown = true;
        hud.ShowMessage(stickHint, 12f);
    }

    void HideStickHint()
    {
        if (m_HintShown && GameHUD.Instance != null)
            GameHUD.Instance.DismissMessage(stickHint);
    }

    void Drop()
    {
        if (m_Carried != null)
        {
            Release();
            return;
        }
        m_Carried = null;
        Wand.SetCarrying(false);
    }

    void Aim(Levitatable item)
    {
        if (item == m_Target)
            return;
        if (m_Target != null)
            m_Target.Highlight = 0f;
        m_Target = item;
        if (item == null)
            return;
        item.SetGlowColor(glow);
        item.Highlight = 0.45f;
        Wand.Haptic(0.08f, 0.02f);
    }

    Levitatable FindTarget()
    {
        var origin = Wand.Tip.position;
        var direction = Wand.Tip.forward;
        Levitatable best = null;
        float bestAngle = aimAngle;
        foreach (var item in Levitatable.All)
        {
            if (!item.CanLift)
                continue;
            var bounds = item.Bounds;
            float along = Vector3.Dot(bounds.center - origin, direction);
            if (along <= 0f || along > maxDistance)
                continue;
            // The point of the object nearest to the ray: big things are easy to hit anywhere.
            var nearest = bounds.ClosestPoint(origin + direction * along);
            float angle = bounds.IntersectRay(new Ray(origin, direction))
                ? Vector3.Angle(direction, bounds.center - origin) * 0.1f
                : Vector3.Angle(direction, nearest - origin);
            if (angle < bestAngle && InSight(origin, bounds.center, item))
            {
                bestAngle = angle;
                best = item;
            }
        }
        return best;
    }

    static bool InSight(Vector3 from, Vector3 to, Levitatable item)
    {
        var way = to - from;
        // Layer 2 (Ignore Raycast) is the player.
        return !Physics.Raycast(from, way.normalized, out var hit, way.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore)
            || hit.rigidbody == item.Body;
    }

    void FixedUpdate()
    {
        if (m_Carried == null || Wand.Tip == null)
            return;
        var body = m_Carried.Body;
        var tip = Wand.Tip;
        float bob = Mathf.Sin(Time.time * 2.1f) * 0.015f;
        var wanted = tip.position + tip.forward * m_Hold + Vector3.up * bob;
        var offset = wanted - m_Carried.Bounds.center;

        // It rises slowly at first, then follows; heavy things lag behind.
        float ease = Mathf.Clamp01((Time.time - m_LiftTime) / 0.6f);
        float follow = Mathf.Lerp(10f, 4f, m_Carried.Heaviness) * ease;
        var velocity = Vector3.ClampMagnitude(offset * follow, maxSpeed * Mathf.Lerp(1f, 0.6f, m_Carried.Heaviness));
        float response = Mathf.Lerp(14f, 6f, m_Carried.Heaviness);
        body.linearVelocity = Vector3.Lerp(body.linearVelocity, velocity, 1f - Mathf.Exp(-response * Time.fixedDeltaTime));

        var spin = Vector3.zero;
        if (m_Carried.KeepLevel)
        {
            // Keep the side that was up when it was lifted on top; the heading stays as it is.
            var up = body.rotation * m_UpAxis;
            spin = Vector3.Cross(up, Vector3.up) * 6f;
            // Once level it stays level, so pushing it against a wall does not tip it over.
            if (up.y > 0.999f)
                body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }
        body.angularVelocity = Vector3.Lerp(body.angularVelocity, spin, 1f - Mathf.Exp(-6f * Time.fixedDeltaTime));

        m_Stuck = offset.magnitude > breakDistance && ease >= 1f ? m_Stuck + Time.fixedDeltaTime : 0f;
        if (m_Stuck > 1f)
            Release();
    }

    static Vector3 NearestAxis(Quaternion rotation)
    {
        var best = Vector3.up;
        float bestDot = 0f;
        foreach (var axis in new[] { Vector3.up, Vector3.right, Vector3.forward })
        {
            var world = rotation * axis;
            if (Mathf.Abs(world.y) > Mathf.Abs(bestDot))
            {
                bestDot = world.y;
                best = world * Mathf.Sign(world.y);
            }
        }
        return best;
    }

    void LateUpdate()
    {
        if (Wand != null && Wand.Tip != null)
            DrawRay();
    }

    // ---------------------------------------------------------------- effects

    /// <summary>
    /// The ray shown while the spell is active: red and straight = nothing here can be lifted; yellow, bending to the
    /// object = press the trigger. While carrying, the yellow ray holds the object.
    /// </summary>
    void DrawRay()
    {
        bool show = Wand.ActiveSpell == this && Wand.InputEnabled && (m_Carried != null || !Wand.MenuOpen);
        if (!show)
        {
            HideRay();
            return;
        }
        if (m_Ray == null)
            BuildRay();
        var tip = Wand.Tip;
        var item = m_Carried != null ? m_Carried : m_Target;
        bool can = item != null;
        Vector3 end;
        if (m_Carried != null)
            end = m_Carried.Bounds.center;
        else if (can)
            end = AimPoint(item, tip.position, tip.forward);
        else
            end = Physics.Raycast(tip.position, tip.forward, out var hit, rayLength, ~(1 << 2), QueryTriggerInteraction.Ignore)
                ? hit.point : tip.position + tip.forward * rayLength;

        var middle = tip.position + tip.forward * (Vector3.Distance(tip.position, end) * 0.55f);
        for (int i = 0; i < RayPoints; i++)
        {
            float u = i / (RayPoints - 1f);
            var p = Vector3.Lerp(Vector3.Lerp(tip.position, middle, u), Vector3.Lerp(middle, end, u), u);
            if (m_Carried != null)
                p += tip.up * (Mathf.Sin(u * 14f - Time.time * 7f) * 0.006f * Mathf.Sin(u * Mathf.PI));
            m_Ray.SetPosition(i, p);
        }
        var color = can ? canLiftColor : cannotLiftColor;
        m_Ray.startColor = color;
        m_Ray.endColor = color;
        m_Ray.enabled = true;

        // A dot where the ray ends (not while carrying: that end is inside the object).
        m_Dot.enabled = m_Carried == null;
        var cam = Camera.main;
        if (m_Dot.enabled && cam != null)
        {
            var toEye = cam.transform.position - end;
            m_Dot.transform.SetPositionAndRotation(end + toEye.normalized * 0.02f, Quaternion.LookRotation(-toEye));
            m_Dot.transform.localScale = Vector3.one * (0.03f + 0.018f * toEye.magnitude);
            m_DotMaterial.color = color;
        }
    }

    void HideRay()
    {
        if (m_Ray == null)
            return;
        m_Ray.enabled = false;
        m_Dot.enabled = false;
    }

    /// <summary>Where the ray meets the object; if it only passes close by, the nearest point of the object.</summary>
    static Vector3 AimPoint(Levitatable item, Vector3 origin, Vector3 direction)
    {
        var bounds = item.Bounds;
        if (bounds.IntersectRay(new Ray(origin, direction), out float distance))
            return origin + direction * distance;
        return bounds.ClosestPoint(origin + direction * Vector3.Dot(bounds.center - origin, direction));
    }

    void BuildRay()
    {
        var go = new GameObject("LeviosaRay");
        go.transform.SetParent(transform, false);
        m_Ray = go.AddComponent<LineRenderer>();
        m_Ray.useWorldSpace = true;
        m_Ray.positionCount = RayPoints;
        m_Ray.sharedMaterial = glowMaterial;
        m_Ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Ray.startWidth = 0.004f;
        m_Ray.endWidth = 0.008f;
        m_DotMaterial = new Material(glowMaterial) { mainTexture = Wand.GlowTexture() };
        m_Dot = Wand.CreateQuad("LeviosaDot", transform, m_DotMaterial);
    }

    void StartHum(Transform at)
    {
        if (m_Hum == null)
        {
            var go = new GameObject("LeviosaHum");
            go.transform.SetParent(transform, false);
            m_Hum = go.AddComponent<AudioSource>();
            m_Hum.clip = SpellSounds.LevitateLoop();
            m_Hum.loop = true;
            m_Hum.playOnAwake = false;
            m_Hum.spatialBlend = 0.8f;
            m_Hum.volume = 0.22f;
        }
        m_Hum.transform.position = at.position;
        m_Hum.Play();
    }
}
