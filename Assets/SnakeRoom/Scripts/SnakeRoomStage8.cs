using System.Collections;
using UnityEngine;

/// <summary>
/// Stage 8 (added to the room by itself when the game starts; no Unity menu to run, nothing is saved in the scene).
/// Everything here is done in memory while the game runs, so "Play" starts a clean copy every time and removing this file brings stage 7 back.
///
///  1. WATER: dark and almost invisible until Lumos has been cast (in this attempt). After Lumos it is as before (reflections are not touched).
///  2. TORCHES (stage 8b): the flames of every torch (the two statue torches and the two exit torches) become a glowing violet / neon pink, so they read as magic and not as fire. Size and strength of the light stay
///     (a little compensation, so the blue light is as bright to the eye as the orange one was). The bowl stays orange, the green flames stay green.
///  3. LAYOUT: the fire bowl moves to the back of the room, in front of the statue; the pedestal moves to the front right. With the shield's alcove on the
///     left wall the three are far from each other: start -> bowl (across the room, between the pillars) -> shield (left wall) -> pedestal (front right).
///  4. SPELL RANGE (only the room's own three puzzle spells, the shared spell system is not touched): the bowl, the green flames and the shield must be near.
///  5. THE SHIELD stays close to the wand (at most a few metres in front of it): the player walks with it to the pedestal. While it hangs on the wand it is a real cover.
///  6. HINTS: the guide sparks are small and only appear after 30 seconds without progress.
///  7. TIME LEFT: the bowl's flame gets smaller in its last half, a ring of 12 embers over the bowl goes out one by one, and in the last 10 seconds the wand buzzes softly.
///  8. A short low swell is heard just before the snake's beams are armed (set in Basilisk, see "Arm Warning Sound").
/// </summary>
public class SnakeRoomStage8 : MonoBehaviour
{
    [Header("1. Water")]
    [Tooltip("On = the puddle is dark and almost invisible until Lumos has been cast (in this attempt).")]
    public bool darkWaterBeforeLumos = true;
    [Tooltip("How much of the water (and of its reflection) shows before Lumos (0 = nothing, 1 = as always).")]
    [Range(0f, 0.3f)] public float waterBeforeLumos = 0.04f;
    public float waterFadeSeconds = 0.9f;

    [Header("2. Torches (violet / neon pink, stage 8b)")]
    [Tooltip("On = the torches burn with a magic violet-pink flame (the fire bowl stays orange).")]
    public bool blueTorches = true;
    [Tooltip("Colour of the tiny light at the flame itself. The room's walls are not tinted any more (stage 8c).")]
    public Color torchLightColour2 = new Color(1.0f, 0.22f, 0.78f);

    [Header("3. Layout (room coordinates: X to the right, Z towards the statue; the start is at X 0, Z -6.5)")]
    public bool moveProps = true;
    [Tooltip("New place of the fire bowl (it was at 3, -5). In front of the statue, far from the start and from the shield.")]
    public Vector2 bowlSpot = new Vector2(-1.6f, 3.4f);
    [Tooltip("New place of the pedestal. Stage 10: front right (3.2, -4.3), far from the shield (about 10.5 m), so the walk with the shield is a real walk. It is clear of the pillars (2.3 m), the tail's route (3 m), the line from the start to the snake, and the beam line from the pedestal to the snake passes 2.5 m from the fire bowl, so the bowl never hides the beam.")]
    public Vector2 pedestalSpot = new Vector2(3.2f, -4.3f);
    [Tooltip("The pedestal's landing spot is turned a little so that the shield faces the snake's final place from there (only if it is a small turn).")]
    public bool faceFinalSpot = true;

    [Header("4. Spell range (metres from the wand tip)")]
    public bool limitSpellRange = true;
    public float incendioRange = 6f;
    public float aguamentiRange = 5f;
    public float leviosaShieldRange = 5.5f;

    [Header("5. The shield on the wand")]
    public bool limitShieldCarry = true;
    [Tooltip("The shield hangs at least / at most this far in front of the wand (metres). At most about 3: the player has to walk with it to the pedestal.")]
    public Vector2 shieldHoldRange = new Vector2(1.3f, 3.2f);
    public string shieldLiftedLine = "המגן באוויר! הוא נשאר קרוב אליכם. לכו איתו אל המעמד הכחול הזוהר";

    [Header("6. Hints")]
    [Tooltip("The guide sparks only show after this many seconds without progress in the current task (the clock starts again with every new task).")]
    public float hintAfterSeconds = 30f;
    [Tooltip("Size of the guide sparks (the old size was 1).")]
    [Range(0.2f, 1f)] public float hintSize = 0.55f;
    [Tooltip("The sparks never show more than this much of the way (metres).")]
    public float hintStreamLength = 5f;

    [Header("7. The time the fire has left")]
    public bool fireTimer = true;
    [Tooltip("In the last 10 seconds the wand buzzes softly now and then.")]
    public bool fireTimerBuzz = true;
    [Tooltip("A short line on the screen when 10 seconds are left. Off by default: the HUD stays clean.")]
    public bool fireTimerLine = false;
    public string fireTimerLineText = "האש עומדת לכבות";

    [Header("8. The snake")]
    [Tooltip("The beams fade in over this many seconds after the head appears (fair warning; the low swell is heard at the same time). It was 0.7.")]
    public float beamArmSeconds = 1.0f;
    [Tooltip("The tail's wave: same speed as the body's wave (2.1), it was 2.2.")]
    public float tailWaveSpeed = 2.1f;

    [Header("9. More action (stage 8b)")]
    [Tooltip("0 = as in stage 8. 1 = the snake pauses much less, lunges and scans more, and the scanning beams sweep faster. 0.6 is a gentle step up. Safe: the first 40 s calm start, the 1 s warning before the beams and all the shelter rules stay.")]
    [Range(0f, 1f)] public float activity = 0.6f;

    [Header("10. The snake and the bowl's fire (stage 8b)")]
    [Tooltip("How eager the snake is about the burning bowl (0 = like stage 8, 1 = stretches faster, darts forward, bobs its head, hisses now and then).")]
    [Range(0f, 1f)] public float fireExcitement = 1f;
    public float fireApproachSpeed = 2.4f;
    public float fireApproachMax = 6.5f;

    [Header("11. The ice symbol in the Glacius book (stage 8b)")]
    [Tooltip("On = the orange snowflake in the book is turned blue (red and blue swapped in a copy of its picture, at run time; nothing is saved).")]
    public bool blueBookSymbol = true;

    SnakeRoomController m_Room;
    SnakeReflections m_Reflections;
    SnakeRoomMagicGuide m_Guide;
    bool m_Ready, m_Revealed, m_ReflectionsKnown, m_Hooked, m_GuideTuned;
    float m_Water;
    float m_BaseOpacity = 0.5f, m_BaseBrightness = 1f;
    float m_NextBuzz;
    bool m_LineShown;
    float m_NextGuideSearch;
    readonly System.Collections.Generic.HashSet<Component> m_BookDone = new System.Collections.Generic.HashSet<Component>();
    bool m_BookScanned, m_BookWasOpen;
    float m_NextBookScan;

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room == null)
        {
            enabled = false;
            return;
        }
        m_Water = 0f;
        UpdateWater();                 // stage 8b: the water is dark from the very first frame (it used to wait for the 1.2 s setup, and showed for a moment)
        StartCoroutine(Setup());
    }

    void OnEnable() { Hook(); }

    void OnDisable()
    {
        if (m_Room != null && m_Hooked)
            m_Room.RoomReset -= OnReset;
        m_Hooked = false;
        SnakeRoomUtil.RangeLimitOn = false;
    }

    void Hook()
    {
        if (m_Hooked || m_Room == null)
            return;
        m_Room.RoomReset += OnReset;
        m_Hooked = true;
    }

    void OnReset(bool teleported)
    {
        m_Revealed = false;            // after a petrify the room is dark again: Lumos is off and the water too
        m_LineShown = false;
    }

    // Waits a moment, so the earlier stages (6e, 6g) have finished placing their things, then applies everything once.
    IEnumerator Setup()
    {
        yield return new WaitForSeconds(1.2f);
        Hook();
        if (moveProps)
            ApplyLayout();
        if (blueTorches)
            MakeTorchesBlue();
        ApplySettings();
        ApplyActivity();
        if (fireTimer && GetComponent<SnakeRoomFireTimer>() == null)
        {
            var timer = gameObject.AddComponent<SnakeRoomFireTimer>();
            timer.room = m_Room;
        }
        m_Ready = true;
    }

    // ---------------------------------------------------------------- helpers

    Transform Find(string objectName)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == objectName)
                return t;
        return null;
    }

    // ---------------------------------------------------------------- 3. layout

    // Moves "thing" (and nothing else) so that it stands at (x, z) in room coordinates. Returns the world movement, or zero if it was not moved.
    Vector3 MoveTo(Transform thing, Vector2 spot, string label, params Vector2[] expectedOldPlaces)
    {
        Vector3 local = transform.InverseTransformPoint(thing.position);
        if (Mathf.Abs(local.x - spot.x) < 0.25f && Mathf.Abs(local.z - spot.y) < 0.25f)
            return Vector3.zero;                                   // already there
        bool known = false;
        foreach (var old in expectedOldPlaces)
            if (Mathf.Abs(local.x - old.x) < 1.2f && Mathf.Abs(local.z - old.y) < 1.2f)
                known = true;
        if (!known)
        {
            Debug.Log("[SnakeRoom 8] " + label + " is not at a known old place (it is at " + local.x.ToString("0.0") + ", " + local.z.ToString("0.0") + "), so it is left alone.");
            return Vector3.zero;
        }
        Vector3 delta = transform.TransformVector(new Vector3(spot.x - local.x, 0f, spot.y - local.z));
        thing.position += delta;
        Debug.Log("[SnakeRoom 8] " + label + " moved from (" + local.x.ToString("0.0") + ", " + local.z.ToString("0.0") + ") to (" + spot.x.ToString("0.0") + ", " + spot.y.ToString("0.0") + ").");
        return delta;
    }

    void ApplyLayout()
    {
        var bowl = m_Room.fireBowl;
        if (bowl != null)
            MoveTo(bowl.transform, bowlSpot, "The fire bowl", new Vector2(3f, -5f));

        Transform pedestal = Find("ShieldPedestal");
        if (pedestal != null)
        {
            Vector3 delta = MoveTo(pedestal, pedestalSpot, "The pedestal", new Vector2(0f, 0.5f), new Vector2(-2.6f, 0.5f));
            if (delta != Vector3.zero)
            {
                // the glow and the light of the "go to the pedestal" hint are separate objects (they sit under the room's decoration)
                foreach (string n in new[] { "PedestalGlow", "PedestalGuide" })
                {
                    Transform t = Find(n);
                    if (t != null && !t.IsChildOf(pedestal))
                        t.position += delta;
                }
            }
        }
        Physics.SyncTransforms();      // the snake's cover checks (ray casts) must see everything in its new place at once

        // the shield's landing spot looks at the snake's final place from the new pedestal
        var shield = m_Room.shield;
        var basilisk = m_Room.basilisk;
        if (faceFinalSpot && shield != null && shield.placePoint != null && basilisk != null && basilisk.finalShowPoint != null)
        {
            Transform pp = shield.placePoint;
            Vector3 to = basilisk.finalShowPoint.position - pp.position;
            if (to.sqrMagnitude > 1f)
            {
                Quaternion turn = Quaternion.FromToRotation(pp.rotation * Vector3.up, to.normalized);
                if (Quaternion.Angle(Quaternion.identity, turn) < 35f)
                    pp.rotation = turn * pp.rotation;
            }
        }
    }

    // ---------------------------------------------------------------- 2. blue torches

    static float Luminance(Color linear) { return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b; }

    // The same brightness pattern, in a magic violet / pink: dark = deep violet, middle = neon pink, brightest = pale pink-white. (Brighter than 1 stays brighter than 1.)
    static Color BlueFrom(Color c)
    {
        float l = Mathf.Clamp01(c.r * 0.3f + c.g * 0.59f + c.b * 0.11f);
        Color deep = new Color(0.40f, 0.05f, 0.90f);       // deep violet
        Color mid = new Color(0.95f, 0.18f, 0.85f);        // neon pink
        Color ice = new Color(1f, 0.80f, 0.97f);           // pale pink-white
        Color rgb = l < 0.55f ? Color.Lerp(deep, mid, l / 0.55f) : Color.Lerp(mid, ice, (l - 0.55f) / 0.45f);
        float peak = Mathf.Max(1f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
        return new Color(rgb.r * peak, rgb.g * peak, rgb.b * peak, c.a);
    }

    // A material's own tint: the same, a little towards white (the tint is multiplied with the particle colours, so it must not darken them twice).
    static Color TintBlue(Color c)
    {
        Color b = Color.Lerp(BlueFrom(c), Color.white, 0.4f);
        b.a = c.a;
        return b;
    }

    static Gradient RemapGradient(Gradient g)
    {
        if (g == null)
            return null;
        var keys = g.colorKeys;
        for (int i = 0; i < keys.Length; i++)
            keys[i].color = BlueFrom(keys[i].color);
        var result = new Gradient();
        result.SetKeys(keys, g.alphaKeys);
        return result;
    }

    static ParticleSystem.MinMaxGradient RemapColour(ParticleSystem.MinMaxGradient value)
    {
        switch (value.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(BlueFrom(value.color));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(BlueFrom(value.colorMin), BlueFrom(value.colorMax));
            case ParticleSystemGradientMode.Gradient:
                return new ParticleSystem.MinMaxGradient(RemapGradient(value.gradient));
            case ParticleSystemGradientMode.TwoGradients:
                return new ParticleSystem.MinMaxGradient(RemapGradient(value.gradientMin), RemapGradient(value.gradientMax));
            case ParticleSystemGradientMode.RandomColor:
            {
                var random = new ParticleSystem.MinMaxGradient(RemapGradient(value.gradient));
                random.mode = ParticleSystemGradientMode.RandomColor;
                return random;
            }
            default:
                return value;
        }
    }

    // The top-most object (below the room) whose name has "Torch" in it: that is the torch the flame belongs to. Null = not a torch.
    Transform TorchRoot(Transform t)
    {
        Transform best = null;
        for (Transform p = t; p != null && p != transform; p = p.parent)
            if (p.name.IndexOf("Torch", System.StringComparison.OrdinalIgnoreCase) >= 0)
                best = p;
        return best;
    }

    void MakeTorchesBlue()
    {
        int flames = 0, systems = 0;
        var done = new System.Collections.Generic.HashSet<ParticleSystem>();
        var fxList = new System.Collections.Generic.List<SnakeRoomFlameFx>();
        // 1. the room's own list of the two statue torches   2. the flame that each torch light follows   3. any flame below an object named "Torch"
        var torchSet = GetComponentInChildren<SnakeRoomTorches>(true);
        if (torchSet != null && torchSet.torches != null)
            foreach (var fx in torchSet.torches)
                if (fx != null && !fxList.Contains(fx))
                    fxList.Add(fx);
        foreach (var src in GetComponentsInChildren<SnakeRoomFireSource>(true))
            if (TorchRoot(src.transform) != null && src.follow != null && !fxList.Contains(src.follow))
                fxList.Add(src.follow);
        foreach (var fx in GetComponentsInChildren<SnakeRoomFlameFx>(true))
            if (TorchRoot(fx.transform) != null && !fxList.Contains(fx))
                fxList.Add(fx);
        var bowlFx = m_Room.fireBowl != null ? m_Room.fireBowl.GetComponentsInChildren<SnakeRoomFlameFx>(true) : new SnakeRoomFlameFx[0];
        foreach (var fx in fxList)
        {
            if (System.Array.IndexOf(bowlFx, fx) >= 0)
                continue;                              // the fire bowl stays orange fire
            flames++;
            var all = new System.Collections.Generic.List<ParticleSystem>();
            if (fx.systems != null)
                all.AddRange(fx.systems);
            all.AddRange(fx.GetComponentsInChildren<ParticleSystem>(true));
            foreach (var ps in all)
            {
                if (ps == null || !done.Add(ps))
                    continue;
                var main = ps.main;
                main.startColor = RemapColour(main.startColor);
                var over = ps.colorOverLifetime;
                if (over.enabled)
                    over.color = RemapColour(over.color);
                var bySpeed = ps.colorBySpeed;
                if (bySpeed.enabled)
                    bySpeed.color = RemapColour(bySpeed.color);
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                if (pr != null)
                {
                    var m = pr.material;                       // own copy: the bowl's material (the same file) stays orange
                    if (m != null && m.HasProperty("_Color"))
                        m.SetColor("_Color", TintBlue(m.GetColor("_Color")));
                }
                // particles already flying keep their old colour: restart the system so the new colour shows at once
                if (ps.isPlaying)
                {
                    ps.Clear(true);
                    ps.Play(true);
                }
                systems++;
            }
            // flat glows made with the same flame shader
            foreach (var r in fx.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.sharedMaterial == null || r.sharedMaterial.shader == null)
                    continue;
                if (r.sharedMaterial.shader.name != "SnakeRoom/Flame")
                    continue;
                var m = r.material;
                if (m.HasProperty("_Color"))
                    m.SetColor("_Color", TintBlue(m.GetColor("_Color")));
            }
            // The torch's own small light sits right at the flame: a gentle violet-pink glow there (the room's walls and statue are NOT tinted).
            if (fx.flameLight != null)
            {
                fx.flameLight.color = torchLightColour2;
                fx.flameLight.range = Mathf.Min(fx.flameLight.range, 2.5f);
            }
        }
        Debug.Log("[SnakeRoom 8] Torch flames turned violet-pink: " + flames + " flames, " + systems + " particle systems. (Room light colour is not changed.)");
    }

    // ---------------------------------------------------------------- settings

    void ApplySettings()
    {
        // 4. range
        SnakeRoomUtil.RangeLimitOn = limitSpellRange;
        SnakeRoomUtil.RangeFire = incendioRange;
        SnakeRoomUtil.RangeFlames = aguamentiRange;
        SnakeRoomUtil.RangeShield = leviosaShieldRange;

        // 5. the shield stays near the wand
        var shield = m_Room.shield;
        if (shield != null && limitShieldCarry)
        {
            shield.holdRange = new Vector2(Mathf.Min(shieldHoldRange.x, shieldHoldRange.y), Mathf.Max(shieldHoldRange.x, shieldHoldRange.y));
            if (!string.IsNullOrEmpty(shieldLiftedLine))
                shield.liftedMessage = shieldLiftedLine;
        }

        // 8. the snake and the tail
        var basilisk = m_Room.basilisk;
        if (basilisk != null)
        {
            basilisk.beamArmSeconds = Mathf.Max(basilisk.beamArmSeconds, beamArmSeconds);
            basilisk.fireExcitement = fireExcitement;
            basilisk.fireApproachSpeed = Mathf.Max(basilisk.fireApproachSpeed, fireApproachSpeed);
            basilisk.fireApproachMax = Mathf.Max(basilisk.fireApproachMax, fireApproachMax);
        }
        if (m_Room.tailPass != null && tailWaveSpeed > 0f)
            m_Room.tailPass.waveSpeed = tailWaveSpeed;
    }

    // ---------------------------------------------------------------- every frame

    void Update()
    {
        if (m_Room == null)
            return;
        UpdateWater();                 // before m_Ready on purpose: no water flash at the start
        if (!m_Ready)
            return;
        TuneGuide();
        UpdateFireWarnings();
        UpdateBookSymbol();
    }

    // ---------------------------------------------------------------- 9. more action

    float m_BaseCaptured;
    Vector2 m_BaseWait, m_BaseSweep;
    float m_BaseLong, m_BaseQuick, m_BaseLunge, m_BaseScan, m_BasePeek;

    void ApplyActivity()
    {
        var b = m_Room.basilisk;
        if (b == null)
            return;
        if (m_BaseCaptured < 0.5f)             // the values as they were (so changing the slider in Play does not pile up)
        {
            m_BaseCaptured = 1f;
            m_BaseWait = b.waitRange; m_BaseSweep = b.sweepPeriodRange;
            m_BaseLong = b.waitLongChance; m_BaseQuick = b.waitQuickChance;
            m_BaseLunge = b.lungeWeight; m_BaseScan = b.scanWeight; m_BasePeek = b.peekWeight;
        }
        float a = Mathf.Clamp01(activity);
        b.waitRange = new Vector2(Mathf.Max(0.35f, Mathf.Lerp(m_BaseWait.x, 0.45f, a)), Mathf.Max(0.8f, Mathf.Lerp(m_BaseWait.y, 1.4f, a)));
        b.waitLongChance = Mathf.Lerp(m_BaseLong, 0.08f, a);
        b.waitQuickChance = Mathf.Lerp(m_BaseQuick, 0.4f, a);
        b.lungeWeight = m_BaseLunge * (1f + 0.6f * a);
        b.scanWeight = m_BaseScan * (1f + 0.25f * a);
        b.peekWeight = m_BasePeek * (1f - 0.4f * a);
        b.sweepPeriodRange = new Vector2(Mathf.Max(5f, m_BaseSweep.x * (1f - 0.25f * a)), Mathf.Max(6f, m_BaseSweep.y * (1f - 0.25f * a)));
        Debug.Log("[SnakeRoom 8] Activity " + a.ToString("0.00") + ": waits " + b.waitRange.x.ToString("0.0") + "-" + b.waitRange.y.ToString("0.0") + " s, sweep " + b.sweepPeriodRange.x.ToString("0.0") + "-" + b.sweepPeriodRange.y.ToString("0.0") + " s.");
    }

    // ---------------------------------------------------------------- 11. the ice symbol in the book

    // Orange (hue 10-55 degrees, clearly coloured) = the symbol. The page (pale tan) and dark ink are not.
    static bool IsOrange(Color c)
    {
        float h, sat, v;
        Color.RGBToHSV(c, out h, out sat, out v);
        return sat > 0.45f && v > 0.35f && h > 0.03f && h < 0.16f;
    }

    static Color SwapRB(Color c) { return new Color(c.b, c.g, c.r, c.a); }

    // A copy of "src" with red and blue swapped (orange becomes blue). Works on unreadable textures too (drawn through a render texture).
    static Texture2D SwapCopy(Texture src, out bool orange)
    {
        orange = false;
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        var px = tex.GetPixels32();
        // swap only the clearly orange pixels (the pale tan page is left as it is); if there are hardly any, there is no symbol in this picture
        int swapped = 0;
        for (int i = 0; i < px.Length; i++)
        {
            if (px[i].a < 40 || !IsOrangePixel(px[i]))
                continue;
            byte t = px[i].r; px[i].r = px[i].b; px[i].b = t;
            swapped++;
        }
        if (swapped < 150)
        {
            Destroy(tex);
            return null;
        }
        orange = true;
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    static bool IsOrangePixel(Color32 p)
    {
        float h, sat, v;
        Color.RGBToHSV(new Color(p.r / 255f, p.g / 255f, p.b / 255f), out h, out sat, out v);
        return sat > 0.58f && v > 0.5f && h > 0.03f && h < 0.15f;
    }

    void UpdateBookSymbol()
    {
        if (!blueBookSymbol || m_Room.spellBook == null)
            return;
        bool open = m_Room.spellBook.IsOpen;
        // look once at the start, again each time the book opens (the team's book may build its pages when it opens), then every 3 s while it is open
        if (!m_BookScanned || (open && !m_BookWasOpen) || (open && Time.time >= m_NextBookScan))
        {
            m_BookScanned = true;
            m_NextBookScan = Time.time + 3f;
            RecolourBookSymbol(m_Room.spellBook.transform);
        }
        m_BookWasOpen = open;
    }

    void RecolourBookSymbol(Transform book)
    {
        int changed = 0;
        foreach (var c in book.GetComponentsInChildren<Component>(true))
        {
            if (c == null || c is Transform || !m_BookDone.Add(c))
                continue;
            if (c is SpriteRenderer)
            {
                var sr = (SpriteRenderer)c;
                if (sr.sprite != null && sr.sprite.texture != null)
                {
                    bool orange;
                    Texture2D copy = SwapCopyOfSprite(sr.sprite, out orange);
                    if (copy != null)
                    {
                        sr.sprite = Sprite.Create(copy, new Rect(0, 0, copy.width, copy.height), new Vector2(sr.sprite.pivot.x / sr.sprite.rect.width, sr.sprite.pivot.y / sr.sprite.rect.height), sr.sprite.pixelsPerUnit);
                        changed++;
                    }
                }
                if (IsOrange(sr.color)) { sr.color = SwapRB(sr.color); changed++; }
            }
            else if (c is Renderer && !(c is ParticleSystemRenderer))
            {
                var r = (Renderer)c;
                foreach (var m in r.materials)
                {
                    if (m == null) continue;
                    foreach (string prop in new[] { "_BaseColor", "_Color", "_EmissionColor" })
                        if (m.HasProperty(prop) && IsOrange(m.GetColor(prop))) { m.SetColor(prop, SwapRB(m.GetColor(prop))); changed++; }
                    foreach (string tp in new[] { "_BaseMap", "_MainTex" })
                    {
                        if (!m.HasProperty(tp)) continue;
                        Texture t = m.GetTexture(tp);
                        if (t == null || t.width > 2048) continue;
                        bool orange;
                        Texture2D copy = SwapCopy(t, out orange);
                        if (copy != null) { m.SetTexture(tp, copy); changed++; }
                    }
                }
            }
            else
            {
                // the team's UI pictures (Image / RawImage / similar): only through their public properties, so this does not depend on the UI package
                System.Type type = c.GetType();
                string typeName = type.Name;
                if (typeName != "Image" && typeName != "RawImage")
                    continue;
                var colourProp = type.GetProperty("color");
                if (colourProp != null && colourProp.PropertyType == typeof(Color))
                {
                    Color col = (Color)colourProp.GetValue(c, null);
                    if (IsOrange(col)) { colourProp.SetValue(c, SwapRB(col), null); changed++; }
                }
                var spriteProp = type.GetProperty("sprite");
                if (spriteProp != null && spriteProp.PropertyType == typeof(Sprite))
                {
                    var sp = spriteProp.GetValue(c, null) as Sprite;
                    if (sp != null && sp.texture != null)
                    {
                        bool orange;
                        Texture2D copy = SwapCopyOfSprite(sp, out orange);
                        if (copy != null)
                        {
                            spriteProp.SetValue(c, Sprite.Create(copy, new Rect(0, 0, copy.width, copy.height), new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height), sp.pixelsPerUnit), null);
                            changed++;
                        }
                    }
                }
                var textureProp = type.GetProperty("texture");
                if (textureProp != null && typeof(Texture).IsAssignableFrom(textureProp.PropertyType))
                {
                    var t = textureProp.GetValue(c, null) as Texture;
                    if (t != null && t.width <= 2048)
                    {
                        bool orange;
                        Texture2D copy = SwapCopy(t, out orange);
                        if (copy != null) { textureProp.SetValue(c, copy, null); changed++; }
                    }
                }
            }
        }
        if (changed > 0)
            Debug.Log("[SnakeRoom 8] Glacius book: " + changed + " orange parts turned blue.");
        else if (!m_BookLoggedNone)
        {
            m_BookLoggedNone = true;
            var sb = new System.Text.StringBuilder();
            foreach (var c in book.GetComponentsInChildren<Component>(true))
                if (c != null && !(c is Transform))
                    sb.Append(c.gameObject.name).Append(" (").Append(c.GetType().Name).Append("), ");
            Debug.Log("[SnakeRoom 8] Glacius book: no orange picture found yet (it is checked again when the book opens). Parts: " + sb);
        }
    }
    bool m_BookLoggedNone;

    // The part of a sprite's picture that the sprite shows, as its own texture (red and blue swapped if it is orange). Null = not orange, leave it.
    Texture2D SwapCopyOfSprite(Sprite sprite, out bool orange)
    {
        orange = false;
        Texture src = sprite.texture;
        if (src.width > 2048 || src.height > 2048)
            return null;
        Rect rc = sprite.textureRect;
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        int w = Mathf.Max(1, Mathf.RoundToInt(rc.width)), h = Mathf.Max(1, Mathf.RoundToInt(rc.height));
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(rc.x, rc.y, w, h), 0, 0);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        var px = tex.GetPixels32();
        float r = 0, g = 0, b = 0; int n = 0;
        for (int i = 0; i < px.Length; i += 5)
            if (px[i].a > 128) { r += px[i].r; g += px[i].g; b += px[i].b; n++; }
        if (n > 20)
            orange = IsOrange(new Color(r / n / 255f, g / n / 255f, b / n / 255f));
        if (!orange)
        {
            Destroy(tex);
            return null;
        }
        for (int i = 0; i < px.Length; i++)
        {
            byte t = px[i].r; px[i].r = px[i].b; px[i].b = t;
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    // The guide (6f) is added to the room by the 6e script, so it is looked for until it is found.
    void TuneGuide()
    {
        if (m_GuideTuned || Time.time < m_NextGuideSearch)
            return;
        m_NextGuideSearch = Time.time + 0.5f;
        m_Guide = GetComponent<SnakeRoomMagicGuide>();
        if (m_Guide == null)
            return;
        m_Guide.delaySeconds = Mathf.Max(0f, hintAfterSeconds);
        m_Guide.sizeScale = hintSize;
        m_Guide.maxStreamLength = Mathf.Min(m_Guide.maxStreamLength, Mathf.Max(2f, hintStreamLength));
        m_GuideTuned = true;
    }

    void UpdateWater()
    {
        if (!darkWaterBeforeLumos)
            return;
        if (!m_ReflectionsKnown)
        {
            m_Reflections = SnakeReflections.Current;
            if (m_Reflections == null)
                return;
            m_ReflectionsKnown = true;
            m_BaseOpacity = m_Reflections.waterOpacity;
            m_BaseBrightness = m_Reflections.puddleBrightness;
        }
        if (m_Reflections == null)
        {
            m_ReflectionsKnown = false;
            return;
        }
        if (SnakeRoomUtil.LumosOn() && m_Room.PlayerInside)
            m_Revealed = true;
        m_Water = Mathf.MoveTowards(m_Water, m_Revealed ? 1f : 0f, Time.deltaTime / Mathf.Max(0.1f, waterFadeSeconds));
        float k = Mathf.SmoothStep(0f, 1f, m_Water);
        float visible = Mathf.Lerp(waterBeforeLumos, 1f, k);
        m_Reflections.waterOpacity = m_BaseOpacity * visible;
        m_Reflections.puddleBrightness = m_BaseBrightness * k;
    }

    void UpdateFireWarnings()
    {
        var bowl = m_Room.fireBowl;
        if (bowl == null || !bowl.IsLit || !m_Room.PlayerInside || m_Room.IsDead)
        {
            m_LineShown = false;
            return;
        }
        float left = bowl.TimeLeft;
        if (left > 10f)
        {
            m_LineShown = false;
            return;
        }
        if (fireTimerBuzz && Time.time >= m_NextBuzz)
        {
            m_NextBuzz = Time.time + (left > 4f ? 2f : 0.8f);
            SnakeRoomUtil.Buzz(left > 4f ? 0.12f : 0.2f, 0.06f);
        }
        if (fireTimerLine && !m_LineShown && !string.IsNullOrEmpty(fireTimerLineText))
        {
            m_LineShown = true;
            if (GameHUD.Instance != null && !GameHUD.Instance.IsShowingMessage)
                SnakeRoomUtil.Say(fireTimerLineText, 2.2f);
        }
    }

    // ---------------------------------------------------------------- boot: attach this to the room when the game starts

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        new GameObject("SnakeRoom8_Boot").AddComponent<SnakeRoomStage8Boot>();
    }
}

public class SnakeRoomStage8Boot : MonoBehaviour
{
    float m_Next;
    float m_GiveUp = 180f;

    void Update()
    {
        if (Time.unscaledTime < m_Next) return;
        m_Next = Time.unscaledTime + 0.5f;
        m_GiveUp -= 0.5f;
        var room = Object.FindFirstObjectByType<SnakeRoomController>(FindObjectsInactive.Include);
        if (room != null)
        {
            if (room.GetComponent<SnakeRoomStage8>() == null)
                room.gameObject.AddComponent<SnakeRoomStage8>();
            Destroy(gameObject);
        }
        else if (m_GiveUp <= 0f)
        {
            Destroy(gameObject);
        }
    }
}

/// <summary>
/// Stage 8: the time the fire has left, seen on the fire itself: a ring of 12 small embers floats over the flame, one for every 5 seconds. They go out one after
/// the other (the first to go out is the one at the top), and in the last 10 seconds the rest pulse red. One small mesh drawn with the room's additive flame
/// shader (made by maths, no picture files), like the guide sparks. Nothing else in the room is touched; it only shows while the bowl burns.
/// </summary>
public class SnakeRoomFireTimer : MonoBehaviour
{
    public SnakeRoomController room;
    public int dots = 12;
    public float ringRadius = 0.5f;
    public float heightAboveFlame = 0.8f;
    public Color emberColour = new Color(1f, 0.62f, 0.22f, 1f);
    public Color warningColour = new Color(1f, 0.25f, 0.12f, 1f);

    Mesh m_Mesh;
    Material m_Mat;
    GameObject m_Go;
    MeshRenderer m_Renderer;
    Vector3[] m_Verts;
    Vector2[] m_Uvs;
    Color[] m_Cols;
    int[] m_Tris;
    float m_Level;
    bool m_Ok;

    void Start()
    {
        if (room == null)
            room = GetComponent<SnakeRoomController>();
        var shader = Shader.Find("SnakeRoom/Flame");
        if (shader == null)
        {
            Debug.Log("[SnakeRoom 8] No SnakeRoom/Flame shader, so the fire timer ring is off.");
            enabled = false;
            return;
        }
        dots = Mathf.Clamp(dots, 4, 24);
        m_Mat = new Material(shader);
        m_Mat.SetFloat("_Round", 1f);
        m_Mat.SetFloat("_Soft", 1.6f);
        m_Mat.SetFloat("_Intensity", 1.5f);
        m_Mat.SetColor("_Color", Color.white);
        m_Mat.renderQueue = 3110;

        m_Verts = new Vector3[dots * 4];
        m_Uvs = new Vector2[dots * 4];
        m_Cols = new Color[dots * 4];
        m_Tris = new int[dots * 6];
        for (int q = 0; q < dots; q++)
        {
            int v = q * 4, t = q * 6;
            m_Tris[t] = v; m_Tris[t + 1] = v + 2; m_Tris[t + 2] = v + 1;
            m_Tris[t + 3] = v; m_Tris[t + 4] = v + 3; m_Tris[t + 5] = v + 2;
            m_Uvs[v] = new Vector2(0, 0); m_Uvs[v + 1] = new Vector2(1, 0); m_Uvs[v + 2] = new Vector2(1, 1); m_Uvs[v + 3] = new Vector2(0, 1);
        }
        m_Mesh = new Mesh { name = "Stage8_FireTimer" };
        m_Mesh.MarkDynamic();
        m_Go = new GameObject("Stage8_FireTimer");
        m_Go.hideFlags = HideFlags.DontSave;
        m_Go.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
        m_Renderer = m_Go.AddComponent<MeshRenderer>();
        m_Renderer.sharedMaterial = m_Mat;
        m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Renderer.receiveShadows = false;
        m_Renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        m_Renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        m_Renderer.allowOcclusionWhenDynamic = false;
        m_Renderer.enabled = false;
        m_Ok = true;
    }

    void OnDestroy()
    {
        if (m_Go != null) Destroy(m_Go);
        if (m_Mesh != null) Destroy(m_Mesh);
        if (m_Mat != null) Destroy(m_Mat);
    }

    void LateUpdate()
    {
        if (!m_Ok || room == null)
            return;
        var bowl = room.fireBowl;
        var cam = Camera.main;
        bool show = bowl != null && cam != null && bowl.IsLit && room.PlayerInside && !room.IsDead;
        m_Level = Mathf.MoveTowards(m_Level, show ? 1f : 0f, Time.deltaTime / (show ? 0.8f : 0.4f));
        if (m_Level <= 0.01f)
        {
            if (m_Renderer.enabled) m_Renderer.enabled = false;
            return;
        }
        float fraction = bowl.TimeLeft / Mathf.Max(1f, bowl.BurnSeconds);            // 1 = just lit, 0 = out
        float lit = fraction * dots;                                                  // how many embers are still lit (a fraction for the last one)
        bool warning = bowl.TimeLeft <= 10f;
        float t = Time.time;
        Vector3 centre = bowl.AimPoint + Vector3.up * heightAboveFlame;
        Vector3 right = cam.transform.right, up = cam.transform.up;
        float spin = t * 0.25f;
        for (int i = 0; i < dots; i++)
        {
            float alive = Mathf.Clamp01(lit - i);                                      // 1 = lit, 0 = out, between = going out
            float angle = spin + i * (Mathf.PI * 2f / dots);
            Vector3 p = centre + new Vector3(Mathf.Cos(angle) * ringRadius, Mathf.Sin(t * 2f + i) * 0.015f, Mathf.Sin(angle) * ringRadius);
            float pulse = warning ? 0.6f + 0.4f * Mathf.Sin(t * 9f + i * 0.5f) : 0.85f + 0.15f * Mathf.Sin(t * 2.3f + i);
            Color c = Color.Lerp(emberColour, warningColour, warning ? 1f : 0f);
            c.a = Mathf.Clamp01(alive * pulse * m_Level);
            float size = 0.03f + 0.022f * alive;
            int v = i * 4;
            Vector3 r = right * size, u = up * size;
            m_Verts[v] = p - r - u;
            m_Verts[v + 1] = p + r - u;
            m_Verts[v + 2] = p + r + u;
            m_Verts[v + 3] = p - r + u;
            m_Cols[v] = m_Cols[v + 1] = m_Cols[v + 2] = m_Cols[v + 3] = c;
        }
        m_Mesh.Clear();
        m_Mesh.SetVertices(m_Verts, 0, dots * 4);
        m_Mesh.SetUVs(0, m_Uvs, 0, dots * 4);
        m_Mesh.SetColors(m_Cols, 0, dots * 4);
        m_Mesh.SetTriangles(m_Tris, 0, dots * 6, 0, true);
        if (!m_Renderer.enabled) m_Renderer.enabled = true;
    }
}

/// <summary>
/// Stage 8: the short low swell before the snake's beams are armed. Made from maths (no audio file): a slow rising low tone with a breath of noise, about 1 second,
/// loud at its end, then silence: the beams are armed.
/// </summary>
public static class SnakeRoomWarningClip
{
    static AudioClip s_Clip;

    public static AudioClip Get()
    {
        if (s_Clip != null)
            return s_Clip;
        const int rate = 22050;
        int count = (int)(rate * 1.0f);
        var data = new float[count];
        var random = new System.Random(23);
        float phase = 0f, low = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float f = Mathf.Lerp(62f, 118f, t * t);
            phase += 2f * Mathf.PI * f / rate;
            // a low tone with a few harmonics (so it is also heard on the small speakers of the headset)
            float tone = Mathf.Sin(phase) + 0.7f * Mathf.Sin(phase * 2f) + 0.45f * Mathf.Sin(phase * 3f);
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            low = low * 0.9f + noise * 0.1f;
            float env = Mathf.Pow(t, 1.6f) * Mathf.Clamp01((1f - t) / 0.06f);       // grows, then stops quickly
            data[i] = (tone * 0.28f + low * 1.2f * (0.3f + 0.7f * t)) * env * 0.8f;
        }
        s_Clip = AudioClip.Create("SnakeWarning", count, 1, rate, false);
        s_Clip.SetData(data, 0);
        return s_Clip;
    }

    public static void PlayAt(Vector3 position, float volume)
    {
        AudioSource.PlayClipAtPoint(Get(), position, Mathf.Clamp01(volume));
    }
}
