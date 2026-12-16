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
    [Tooltip("How long a reminder / instruction stays on screen (seconds). They go away by themselves.")]
    public float messageSeconds = 6f;
    [Tooltip("Stage 6f: the first instruction (at the bottom of the view) right after the shield lands stays this long (seconds). Only after it has gone does the big task appear in the middle of the view.")]
    public float landingMessageSeconds = 2.7f;
    [Tooltip("Stage 6f: the first reminder comes this long after the shield landed.")]
    public float firstReminderAfterSeconds = 25f;
    [Tooltip("The shield lands turned this many degrees away from the right direction, so the player has to aim it.")]
    public float startYawOffset = 40f;
    [Tooltip("No longer used (the glow is now a thin ring on the shield's rim, not a ball).")]
    public float glowSizeFactor = 0.35f;
    [Tooltip("Brightness of the thin glow ring on the shield's rim.")]
    [Range(0f, 2f)] public float rimBrightness = 0.8f;
    [Tooltip("The rim turns to this colour as the snake gets closer to turning to stone.")]
    public Color rimLockColor = new Color(1f, 0.85f, 0.3f);

    [Header("Stage 7 - the player lifts the shield")]
    [Tooltip("On = the first Leviosa LIFTS the shield and it follows the wand (like aiming it); the player carries it to the pedestal. Off = the old behaviour (it flies there by itself).")]
    public bool carryWithWand = true;
    [Tooltip("Closer than this (metres) to the pedestal spot, the shield is drawn in and lands by itself.")]
    public float captureRadius = 1.25f;
    [Tooltip("How far in front of the wand the shield hangs (metres): at least / at most.")]
    public Vector2 holdRange = new Vector2(1.6f, 8f);
    [Tooltip("How fast the shield follows the wand (seconds; smaller = more eager).")]
    public float followSmooth = 0.22f;
    [Tooltip("When the wand points near the pedestal, the shield's distance slides to the pedestal's distance (metres from the pedestal spot to the aim line).")]
    public float assistRadius = 2.4f;
    [Tooltip("Seconds the shield takes to fly in once it is near the pedestal.")]
    public float captureFlySeconds = 0.9f;
    [Tooltip("The line shown when the shield is lifted.")]
    public string liftedMessage = "המגן באוויר! הובילו אותו בשרביט אל המעמד המואר";
    [Tooltip("The line shown when the player let it go before reaching the pedestal.")]
    public string droppedMessage = "המגן חזר למקומו. הטילו לביוסה כדי להרים אותו שוב";

    bool m_Carried;
    float m_Hold = 3f;
    Vector3 m_CarryVelocity;

    /// <summary>Stage 7: the shield hangs on the wand right now (before it reaches the pedestal).</summary>
    public bool IsCarried => m_Carried;

    Vector3 m_HomePosition;
    Quaternion m_HomeRotation;
    bool m_Flying;
    Material m_GlowMat;
    Color m_GlowBase = new Color(0.3f, 0.4f, 0.55f);
    float m_RimProgress;
    float m_NextHint, m_MessageShownAt = -100f;
    string m_LastText;
    bool m_Interrupted;
    float m_LastSeconds = 6f;
    bool m_LandingPending;
    float m_LandingEndAt, m_PlacedAt = -100f;

    public bool IsPlaced { get; private set; }

    /// <summary>Stage 6f: the first instruction after landing was shown and has gone away (the task in the middle of the view waits for this, so the two never appear together).</summary>
    public bool LandingHintDone
    {
        get { return IsPlaced && ((!m_LandingPending && Time.time >= m_LandingEndAt) || Time.time - m_PlacedAt > 15f); }
    }

    /// <summary>The shield stands on the pedestal and a second Leviosa switched on aiming (the player is safe meanwhile).</summary>
    public bool IsAiming { get; private set; }

    void Awake()
    {
        m_HomePosition = transform.position;
        m_HomeRotation = transform.rotation;
        SetUpRim();
    }

    // The old glow was a big squashed ball around the shield. Now the same object shows a thin ring on both faces,
    // right at the shield's edge, so the shield itself (and its reflection) stays visible.
    void SetUpRim()
    {
        if (glow == null)
            return;
        var filter = glow.GetComponent<MeshFilter>();
        var rend = glow.GetComponent<Renderer>();
        if (filter == null || rend == null)
            return;
        filter.sharedMesh = BuildRimMesh();
        glow.transform.localPosition = Vector3.zero;
        glow.transform.localRotation = Quaternion.identity;
        glow.transform.localScale = Vector3.one;
        m_GlowMat = rend.material;               // own copy
        if (m_GlowMat.HasProperty("_Color"))
            m_GlowBase = m_GlowMat.GetColor("_Color");
        ApplyRim(0f);
    }

    // Drawn in the shield's own (squashed) space: the cylinder has radius 0.5 and its faces are at y = +1 and y = -1.
    static Mesh BuildRimMesh()
    {
        const int N = 48;
        const float outer = 0.5f, inner = 0.43f, y = 1.25f;
        var vertices = new Vector3[N * 4];
        var triangles = new System.Collections.Generic.List<int>();
        for (int k = 0; k < N; k++)
        {
            float a = k * Mathf.PI * 2f / N;
            float cx = Mathf.Cos(a), sz = Mathf.Sin(a);
            vertices[k] = new Vector3(cx * outer, y, sz * outer);
            vertices[N + k] = new Vector3(cx * inner, y, sz * inner);
            vertices[2 * N + k] = new Vector3(cx * outer, -y, sz * outer);
            vertices[3 * N + k] = new Vector3(cx * inner, -y, sz * inner);
        }
        for (int face = 0; face < 2; face++)
        {
            int o = face * 2 * N, i = o + N;
            for (int k = 0; k < N; k++)
            {
                int n = (k + 1) % N;
                // both windings, so it shows whatever the material's culling is
                triangles.AddRange(new[] { o + k, i + k, o + n, o + n, i + k, i + n });
                triangles.AddRange(new[] { o + k, o + n, i + k, o + n, i + n, i + k });
            }
        }
        var mesh = new Mesh { name = "ShieldRim" };
        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    void ApplyRim(float progress)
    {
        if (m_GlowMat == null)
            return;
        Color c = Color.Lerp(m_GlowBase, rimLockColor, Mathf.Clamp01(progress)) * rimBrightness;
        c *= 0.85f + 0.15f * Mathf.Sin(Time.time * 3f);        // a gentle pulse
        c.a = 1f;
        m_GlowMat.SetColor("_Color", c);
    }

    /// <summary>Switches the rim glow off for good (until a reset): called when the snake has turned to stone.</summary>
    public void HideGlow()
    {
        m_RimProgress = 0f;
        if (glow != null)
            glow.SetActive(false);
    }

    void Update()
    {
        if (m_Carried)
            CarryUpdate();
        if (glow != null && glow.activeSelf)
            ApplyRim(m_RimProgress);
        // A gentle reminder, in case the player does not know what to do next.
        if (IsPlaced && !IsAiming && Time.time >= m_NextHint)
        {
            m_NextHint = Time.time + hintEverySeconds;
            // Only when nothing else is on screen, so reminders never pile up.
            if (GameHUD.Instance == null || !GameHUD.Instance.IsShowingMessage)
                Say("המגן במקום! הטילו שוב Leviosa על המגן ואז כוונו את המבט אל עיני הנחש", messageSeconds);
        }
    }

    // Stage 4d: while the tail is warning the player, the warning has priority: an instruction waits (it is shown again afterwards).
    static bool TailWarningActive
    {
        get
        {
            var room = SnakeRoomController.Current;
            return room != null && room.tailPass != null && room.tailPass.WarningActive;
        }
    }

    void Say(string text, float seconds = -1f)
    {
        if (seconds <= 0f)
            seconds = messageSeconds;
        m_LastText = text;
        m_LastSeconds = seconds;
        if (TailWarningActive)
        {
            m_Interrupted = true;                      // shown when the player is free of the tail
            return;
        }
        m_Interrupted = false;
        m_MessageShownAt = Time.time;
        if (m_LandingPending)
        {
            m_LandingPending = false;
            m_LandingEndAt = Time.time + seconds + 0.15f;
        }
        SnakeRoomUtil.Say(text, seconds);              // a timed message: it disappears by itself
    }

    /// <summary>Closes our own message if it is still on screen (not someone else's). Also forgets an instruction that was waiting.</summary>
    public void HideMessage()
    {
        if (GameHUD.Instance != null && GameHUD.Instance.IsShowingMessage && Time.time - m_MessageShownAt < messageSeconds + 1f)
            GameHUD.Instance.DismissMessage();
        m_MessageShownAt = -100f;
        m_Interrupted = false;
    }

    /// <summary>
    /// Stage 4d (called by the tail's warning): if our instruction is on screen, take it down so the warning can be shown, and
    /// remember to show it again. False = a message of someone else is on screen (it is left alone).
    /// </summary>
    public bool InterruptInstruction()
    {
        if (GameHUD.Instance == null || !GameHUD.Instance.IsShowingMessage || Time.time - m_MessageShownAt >= messageSeconds + 1f)
            return false;
        GameHUD.Instance.DismissMessage();
        m_MessageShownAt = -100f;
        m_Interrupted = true;
        return true;
    }

    /// <summary>Stage 4d: shows the instruction again if the tail's warning took it away (and it still applies).</summary>
    public void ResumeInstruction()
    {
        if (!m_Interrupted || !IsPlaced || string.IsNullOrEmpty(m_LastText))
            return;
        if (GameHUD.Instance != null && GameHUD.Instance.IsShowingMessage)
            return;                                    // something else is on screen: the regular reminder will come later
        Say(m_LastText, m_LastSeconds);
    }

    public override void OnSpell(string spellId)
    {
        if (spellId != "leviosa" || m_Flying)
            return;
        if (m_Carried)
        {
            ReleaseCarried();               // a second Leviosa while it hangs on the wand lets it go (it floats back to its place)
            return;
        }
        if (IsPlaced)
        {
            if (!IsAiming)
            {
                IsAiming = true;
                HideMessage();                  // the reminder goes away; no more reminders after this
                Say("הזיזו את המבט וכוונו אל עיני הנחש. הקרן תיצבע בזהב כשתפגעו, והחזיקו. אתם מוגנים בזמן הכיוון.", messageSeconds);
            }
            return;
        }
        if (flames != null && !flames.Extinguished)
        {
            SnakeRoomUtil.Denied();       // still burning: nothing happens (a soft knock tells the player it did not work)
            return;
        }
        if (carryWithWand && placePoint != null && SnakeRoomUtil.GetAim(out _, out _))
            StartCarry();
        else
            StartCoroutine(Fly(flySeconds));
    }

    // ---------------------------------------------------------------- stage 7: carrying it with the wand

    void StartCarry()
    {
        SnakeRoomUtil.GetAim(out var origin, out _);
        m_Carried = true;
        m_CarryVelocity = Vector3.zero;
        m_Hold = Mathf.Clamp(Vector3.Distance(origin, transform.position), holdRange.x, holdRange.y);
        var wand = Wand.Instance;
        if (wand != null)
            wand.Haptic(0.4f, 0.12f);
        Say(liftedMessage, 4f);
    }

    void CarryUpdate()
    {
        if (!SnakeRoomUtil.GetAim(out var origin, out var dir) || placePoint == null)
            return;
        float dt = Time.deltaTime;
        // Aim help: when the wand points near the pedestal, the shield's distance slides to the pedestal's distance, so it is easy to put it there.
        Vector3 toSpot = placePoint.position - origin;
        float along = Vector3.Dot(toSpot, dir);
        if (along > 0.5f && (toSpot - dir * along).magnitude < assistRadius)
            m_Hold = Mathf.MoveTowards(m_Hold, Mathf.Clamp(along, holdRange.x, holdRange.y), 3.5f * dt);
        Vector3 target = origin + dir * m_Hold + Vector3.up * (Mathf.Sin(Time.time * 2.1f) * 0.03f);
        // stay inside the room, above the floor
        var room = SnakeRoomController.Current;
        if (room != null)
        {
            Transform rt = room.transform;
            Vector3 local = rt.InverseTransformPoint(target);
            local.x = Mathf.Clamp(local.x, -7.2f, 7.2f);
            local.z = Mathf.Clamp(local.z, -7.2f, 7.2f);
            local.y = Mathf.Clamp(local.y, 0.7f, 4.5f);
            target = rt.TransformPoint(local);
        }
        transform.position = Vector3.SmoothDamp(transform.position, target, ref m_CarryVelocity, Mathf.Max(0.05f, followSmooth), 8f, dt);
        // the face of the shield turns towards the player (it is a flat disc: its axis is the face direction)
        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 toPlayer = cam.transform.position - transform.position;
            if (toPlayer.sqrMagnitude > 0.01f)
            {
                Quaternion want = Quaternion.FromToRotation(Vector3.up, toPlayer.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-6f * dt));
            }
        }
        if (Vector3.Distance(transform.position, placePoint.position) < captureRadius)
        {
            m_Carried = false;
            var wand = Wand.Instance;
            if (wand != null)
                wand.Haptic(0.5f, 0.15f);
            StartCoroutine(Fly(captureFlySeconds));
        }
    }

    void ReleaseCarried()
    {
        m_Carried = false;
        StartCoroutine(FlyHome());
    }

    IEnumerator FlyHome()
    {
        m_Flying = true;
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        const float seconds = 1.3f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            transform.position = Vector3.Lerp(startPosition, m_HomePosition, k);
            transform.rotation = Quaternion.Slerp(startRotation, m_HomeRotation, k);
            yield return null;
        }
        transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
        m_Flying = false;
        Say(droppedMessage, 3.5f);
    }

    // The shield lands crooked (the right direction is placePoint's rotation).
    Quaternion LandingRotation => Quaternion.AngleAxis(startYawOffset, Vector3.up) * placePoint.rotation;

    IEnumerator Fly(float flyTime)
    {
        m_Flying = true;
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        flyTime = Mathf.Max(0.2f, flyTime);
        for (float t = 0f; t < flyTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / flyTime);
            transform.position = Vector3.Lerp(startPosition, placePoint.position, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * (m_Carried ? 0f : 0.25f);
            transform.rotation = Quaternion.Slerp(startRotation, LandingRotation, k);
            yield return null;
        }
        transform.SetPositionAndRotation(placePoint.position, LandingRotation);
        m_Flying = false;
        IsPlaced = true;
        if (glow != null)
            glow.SetActive(true);          // (a replaced model may have no glow object)
        m_PlacedAt = Time.time;
        m_NextHint = Time.time + Mathf.Max(8f, firstReminderAfterSeconds);   // stage 6f: reminders come much later (the first instruction is shown at once below)
        m_LandingPending = true;
        m_LandingEndAt = 0f;
        Say("המגן במקום! הטילו שוב Leviosa על המגן ואז כוונו את המבט אל עיני הנחש", landingMessageSeconds);   // stage 6f: short, at the bottom, BEFORE the big task
    }

    /// <summary>Called by the snake while aiming: tilts the shield so it seems to bounce the light towards where the player aims,
    /// and makes the glow bigger the closer the snake is to turning to stone (progress 0..1).</summary>
    public void AimVisual(Vector3 toEye, Vector3 outDirection, float progress)
    {
        if (!IsPlaced || m_Flying)
            return;
        if (outDirection.sqrMagnitude > 0.0001f)
        {
            Quaternion target = Quaternion.FromToRotation(toEye, outDirection) * placePoint.rotation;     // turns by the full angle: what you see is how far off the light is
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
        }
        m_RimProgress = progress;
    }

    public void ResetState()
    {
        StopAllCoroutines();
        m_Carried = false;
        m_Flying = false;
        IsPlaced = false;
        IsAiming = false;
        transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
        m_RimProgress = 0f;
        if (glow != null)
            glow.SetActive(false);
        m_MessageShownAt = -100f;
        m_Interrupted = false;
        m_LandingPending = false;
        m_LandingEndAt = 0f;
        m_PlacedAt = -100f;
    }
}
