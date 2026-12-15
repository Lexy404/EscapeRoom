using System.Collections;
using UnityEngine;

/// <summary>
/// The conductor of Room 4 ("The Basilisk's Lair").
///   Entry  : dark room, a tail slides by now and then.
///   Lumos  : after the wand light has been on for a moment, the basilisk wakes up.
///   (Basilisk, FireBowl, GreenFlames and ShieldTarget handle their own parts.)
///   Win    : the basilisk turns to stone -> the gate opens and the Glacius book appears.
///   Death  : the player turns to stone -> screen goes grey -> the room starts over (finished puzzle steps stay done).
/// </summary>
public class SnakeRoomController : MonoBehaviour
{
    [Header("Parts")]
    public Basilisk basilisk;
    public FireBowl fireBowl;
    public GreenFlames flames;
    public ShieldTarget shield;
    public TailPass tailPass;
    public Transform startPoint;
    public Transform gate;
    public Transform book;
    [Tooltip("Material of the grey screen that covers the view when the player turns to stone.")]
    public Material overlayMaterial;

    [Header("Settings")]
    public bool teleportOnStart = true;
    public float wakeDelay = 2f;          // seconds of Lumos before the snake wakes
    public float tailEverySeconds = 25f;
    [Tooltip("Stage 4b: while the snake is awake the tail passes again every so often (random seconds, min and max).")]
    public Vector2 tailAwakeRange = new Vector2(18f, 28f);

    [Header("Room air (only while the player is inside this room; the forest's settings come back on leaving)")]
    public bool darkAir = true;
    public Color fogColor = new Color(0.005f, 0.005f, 0.008f);
    public float fogDensity = 0.05f;
    public Color ambientColor = new Color(0.03f, 0.03f, 0.04f);
    [Tooltip("The room's inside, relative to this object (the builder's room is 16 x 7 x 16 m).")]
    public Vector3 roomHalfSize = new Vector3(8.2f, 4f, 8.2f);
    public float roomCenterHeight = 3.5f;

    public bool IsDead { get; private set; }

    /// <summary>The room that is currently in the scene (spells ask it whether the puzzle is open).</summary>
    public static SnakeRoomController Current { get; private set; }

    /// <summary>Spells on the puzzle only work after the snake woke up (so the room can't be solved in the dark).</summary>
    public bool PuzzleOpen => basilisk != null && basilisk.IsAwake && !IsDead && !m_Won;

    float m_LumosTimer, m_TailTimer, m_NextTail = 2.5f, m_Alpha;
    bool m_Won;
    Vector3 m_GateClosed;
    Transform m_Overlay;
    Material m_OverlayMaterial;
    Coroutine m_GateRoutine;

    bool m_AirApplied, m_SavedFog;
    Color m_SavedFogColor, m_SavedAmbient;
    float m_SavedFogDensity;
    FogMode m_SavedFogMode;
    UnityEngine.Rendering.AmbientMode m_SavedAmbientMode;
    UnityEngine.Rendering.SphericalHarmonicsL2 m_SavedProbe;

    void OnEnable()
    {
        Current = this;
    }

    void OnDisable()
    {
        if (Current == this)
            Current = null;
        RestoreAir();
    }

    void Start()
    {
        m_GateClosed = gate.position;
        ResetRoom(teleportOnStart, false);
    }

    void Update()
    {
        if (IsDead || m_Won)
            return;

        if (!basilisk.IsAwake)
        {
            m_LumosTimer = SnakeRoomUtil.LumosOn() ? m_LumosTimer + Time.deltaTime : 0f;
            if (m_LumosTimer >= wakeDelay)
                basilisk.Wake();
        }

        // The tail slides through the room now and then, also while the snake is awake (it is an obstacle, stage 4b).
        // Not in the ending (the shield stands) and never through the player: it stops by itself if someone is in the way.
        if (!shield.IsPlaced)
        {
            m_TailTimer += Time.deltaTime;
            if (m_TailTimer >= m_NextTail)
            {
                m_TailTimer = 0f;
                float next = basilisk.IsAwake
                    ? Random.Range(Mathf.Min(tailAwakeRange.x, tailAwakeRange.y), Mathf.Max(tailAwakeRange.x, tailAwakeRange.y))
                    : tailEverySeconds;
                m_NextTail = tailPass.Play() ? next : 3f;
            }
        }

        // Picking up the book: just walk close to it.
        if (book.gameObject.activeSelf && Camera.main != null
            && Vector3.Distance(Camera.main.transform.position, book.position) < 1.6f)
            CollectBook();
    }

    // ---------------------------------------------------------------- room air (fog + ambient), local to this room

    void LateUpdate()
    {
        var cam = Camera.main;
        bool inside = false;
        if (darkAir && cam != null)
        {
            Vector3 p = transform.InverseTransformPoint(cam.transform.position) - Vector3.up * roomCenterHeight;
            inside = Mathf.Abs(p.x) < roomHalfSize.x && Mathf.Abs(p.y) < roomHalfSize.y && Mathf.Abs(p.z) < roomHalfSize.z;
        }
        if (inside)
            ApplyAir();
        else
            RestoreAir();
    }

    void ApplyAir()
    {
        if (!m_AirApplied)
        {
            // remember the forest's settings, to give them back when the player leaves
            m_SavedFog = RenderSettings.fog;
            m_SavedFogMode = RenderSettings.fogMode;
            m_SavedFogColor = RenderSettings.fogColor;
            m_SavedFogDensity = RenderSettings.fogDensity;
            m_SavedAmbientMode = RenderSettings.ambientMode;
            m_SavedAmbient = RenderSettings.ambientLight;
            m_SavedProbe = RenderSettings.ambientProbe;
            m_AirApplied = true;
        }
        else if (RenderSettings.fogColor == fogColor && RenderSettings.fogDensity == fogDensity)
        {
            return;     // already ours (someone else may overwrite it, then we set it again)
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = ambientColor;
        var probe = new UnityEngine.Rendering.SphericalHarmonicsL2();
        probe.AddAmbientLight(ambientColor);
        RenderSettings.ambientProbe = probe;
    }

    void RestoreAir()
    {
        if (!m_AirApplied)
            return;
        m_AirApplied = false;
        RenderSettings.fog = m_SavedFog;
        RenderSettings.fogMode = m_SavedFogMode;
        RenderSettings.fogColor = m_SavedFogColor;
        RenderSettings.fogDensity = m_SavedFogDensity;
        RenderSettings.ambientMode = m_SavedAmbientMode;
        RenderSettings.ambientLight = m_SavedAmbient;
        RenderSettings.ambientProbe = m_SavedProbe;
    }

    // ---------------------------------------------------------------- called by the other parts

    /// <summary>0 = normal view, 1 = completely grey. Used while the beam is on the player.</summary>
    public void SetStoneAmount(float amount)
    {
        m_Alpha = Mathf.Clamp01(amount);
        EnsureOverlay();
        if (m_Overlay == null)
            return;
        m_Overlay.gameObject.SetActive(m_Alpha > 0.01f);
        // Dark stone-grey, never fully opaque: a bright grey wall in front of the eyes is blinding in the headset.
        m_OverlayMaterial.color = new Color(0.1f, 0.1f, 0.11f, m_Alpha * 0.9f);
    }

    /// <summary>The player stood in the beam too long.</summary>
    public void PlayerPetrified()
    {
        if (!IsDead)
            StartCoroutine(DeathRoutine());
    }

    /// <summary>The basilisk turned to stone: the room is solved.</summary>
    public void OnBasiliskStone()
    {
        m_GateRoutine = StartCoroutine(OpenGate());
        book.gameObject.SetActive(true);
        shield.HideMessage();             // the aiming instruction goes away now that the snake is stone
    }

    // ---------------------------------------------------------------- routines

    IEnumerator DeathRoutine()
    {
        IsDead = true;
        // About 0.9 seconds in all: darken 0.25 s, hold 0.25 s (the reset happens here, unseen), clear 0.4 s.
        float from = m_Alpha;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            SetStoneAmount(Mathf.Lerp(from, 1f, t / 0.25f));
            yield return null;
        }
        SetStoneAmount(1f);
        yield return new WaitForSeconds(0.25f);
        ResetRoom(true, true);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            SetStoneAmount(1f - t / 0.4f);
            yield return null;
        }
        SetStoneAmount(0f);
        IsDead = false;
    }

    IEnumerator OpenGate()
    {
        Vector3 from = gate.position;
        Vector3 to = m_GateClosed + Vector3.up * 3.2f;
        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            gate.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / 3f));
            yield return null;
        }
        gate.position = to;
    }

    void CollectBook()
    {
        m_Won = true;
        book.gameObject.SetActive(false);
        if (Wand.Instance != null)
            Wand.Instance.UnlockSpell("glacius");     // does nothing until the team adds a spell with this id
        if (GameHUD.Instance != null)
            GameHUD.Instance.ShowMessage("קיבלתם את ספר הלחש גלאסיוס!");
        Debug.Log("[SnakeRoom] Book collected - room solved.");
    }

    // ---------------------------------------------------------------- reset

    /// <summary>
    /// Back to the start. keepProgress (after the player was petrified): puzzle steps that are done for good stay done
    /// (the green flames stay out, a shield that already stands on the pedestal stays there). Temporary things start
    /// over: the fire goes out, Lumos goes out, the snake falls asleep again (Lumos wakes it, as at the start).
    /// The order of the puzzle is still enforced by the parts themselves: Aguamenti needs the fire lit in this attempt,
    /// Leviosa needs the green flames out.
    /// </summary>
    void ResetRoom(bool teleport, bool keepProgress)
    {
        if (m_GateRoutine != null)
            StopCoroutine(m_GateRoutine);
        m_Won = false;
        m_LumosTimer = 0f;
        m_TailTimer = 0f;
        m_NextTail = 2.5f;
        gate.position = m_GateClosed;
        book.gameObject.SetActive(false);
        tailPass.Stop();
        fireBowl.ResetState();
        if (!(keepProgress && flames.Extinguished))
            flames.ResetState();
        if (!(keepProgress && shield.IsPlaced))
            shield.ResetState();       // also stops a shield that was still flying: it goes home and can be sent again
        basilisk.ResetState();
        // Back to the very start: the wand light goes out too, so the snake sleeps until Lumos is cast again.
        var lumos = Wand.Instance != null ? Wand.Instance.FindSpell<LumosSpell>() : null;
        if (lumos != null)
            lumos.SetLit(false, false);
        if (teleport)
            TeleportToStart();
    }

    void TeleportToStart()
    {
        var cam = Camera.main;
        if (cam == null || startPoint == null)
            return;
        Transform root = cam.transform.root;
        var controller = root.GetComponentInChildren<CharacterController>();
        bool wasOn = controller != null && controller.enabled;
        if (wasOn)
            controller.enabled = false;           // a CharacterController must be off while we move the player

        float turn = startPoint.eulerAngles.y - cam.transform.eulerAngles.y;
        root.RotateAround(cam.transform.position, Vector3.up, turn);
        Vector3 shift = startPoint.position - cam.transform.position;
        shift.y = 0f;
        root.position += shift;
        root.position = new Vector3(root.position.x, startPoint.position.y, root.position.z);

        if (wasOn)
            controller.enabled = true;
    }

    // A grey square right in front of the camera.
    void EnsureOverlay()
    {
        if (m_Overlay != null || Camera.main == null || overlayMaterial == null)
            return;
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(quad.GetComponent<Collider>());
        quad.name = "StoneOverlay";
        m_Overlay = quad.transform;
        m_Overlay.SetParent(Camera.main.transform, false);
        m_Overlay.localPosition = new Vector3(0f, 0f, 0.3f);
        m_Overlay.localScale = new Vector3(2f, 2f, 1f);
        m_OverlayMaterial = new Material(overlayMaterial);
        m_OverlayMaterial.renderQueue = 4000;      // drawn last, on top of everything
        var renderer = quad.GetComponent<Renderer>();
        renderer.material = m_OverlayMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quad.SetActive(false);
    }
}
