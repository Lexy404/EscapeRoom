using UnityEngine;

/// <summary>Small helpers shared by the Room 4 scripts.</summary>
public static class SnakeRoomUtil
{
    /// <summary>The top object of the player (the XR Origin). Anything under it counts as "the player".</summary>
    public static Transform PlayerRoot
    {
        get
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.root : null;
        }
    }

    /// <summary>
    /// Shows a timed message in the HUD (it disappears by itself). The HUD lays Hebrew out right-to-left, which also flips
    /// English words ("Leviosa" would read "asoiveL"). So each English word is written backwards here, and the HUD flips it
    /// back to the right order. Local to this room: the shared HUD is not touched.
    /// </summary>
    public static void Say(string text, float seconds)
    {
        if (GameHUD.Instance != null)
            GameHUD.Instance.ShowMessage(FixEnglishInHebrew(text), seconds);
    }

    public static string FixEnglishInHebrew(string text)
    {
        return System.Text.RegularExpressions.Regex.Replace(text, "[A-Za-z0-9]+", m =>
        {
            var chars = m.Value.ToCharArray();
            System.Array.Reverse(chars);
            return new string(chars);
        });
    }

    /// <summary>Where the player's head is.</summary>
    public static Vector3 PlayerHead()
    {
        var cam = Camera.main;
        return cam != null ? cam.transform.position : Vector3.zero;
    }

    /// <summary>Is Lumos switched on right now?</summary>
    public static bool LumosOn()
    {
        var wand = Wand.Instance;
        if (wand == null)
            return false;
        var lumos = wand.FindSpell<LumosSpell>();
        return lumos != null && lumos.IsLit;
    }

    // One shared list of hits for all the room's rays (no new array every frame; 64 is more than a ray can meet in this room).
    static readonly RaycastHit[] s_RayHits = new RaycastHit[64];

    /// <summary>
    /// The first thing a ray hits, ignoring the player's own colliders and the tail (beams and spells go through the tail).
    /// Stage 4c: no memory is allocated, and everything under "ignoreUnder" (e.g. the shield) can be skipped too.
    /// </summary>
    public static bool FirstHit(Vector3 origin, Vector3 direction, float maxDistance, out RaycastHit best, Transform ignoreUnder = null)
    {
        best = default;
        bool found = false;
        var root = PlayerRoot;
        int count = Physics.RaycastNonAlloc(origin, direction, s_RayHits, maxDistance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = s_RayHits[i];
            if (root != null && hit.transform.root == root)
                continue;
            if (TailPass.IsTailCollider(hit.collider))
                continue;                       // the tail is solid for the player, but beams and spells go through it
            if (ignoreUnder != null && hit.transform.IsChildOf(ignoreUnder))
                continue;
            if (!found || hit.distance < best.distance)
            {
                best = hit;
                found = true;
            }
        }
        return found;
    }

    // ---------------------------------------------------------------- stage 4c helpers

    /// <summary>True in the room's own test scene (named SnakeRoom). In the team's main scene it is false.</summary>
    public static bool IsTestScene
    {
        get { return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.ToLowerInvariant() == "snakeroom"; }
    }

    static AudioClip s_SelectClip, s_DeniedClip;

    /// <summary>The wand's "select" sound, made once (the shared SpellSounds makes a new clip on every call).</summary>
    public static AudioClip SelectClip()
    {
        if (s_SelectClip == null)
            s_SelectClip = SpellSounds.Select();
        return s_SelectClip;
    }

    /// <summary>A soft "nothing happens" knock + a tiny buzz in the wand hand (a spell that was cast in the wrong order).</summary>
    public static void Denied()
    {
        var wand = Wand.Instance;
        if (wand == null)
            return;
        if (s_DeniedClip == null)
            s_DeniedClip = SpellSounds.Denied();
        wand.PlaySound(s_DeniedClip, 0.5f);
        wand.Haptic(0.2f, 0.05f);
    }

    /// <summary>A short buzz in the wand hand (used as a silent warning). Does nothing without a wand.</summary>
    public static void Buzz(float amplitude, float seconds)
    {
        var wand = Wand.Instance;
        if (wand != null)
            wand.Haptic(amplitude, seconds);
    }

    /// <summary>Where the player aims: the wand tip with a headset, the view in the editor (no headset).</summary>
    public static bool GetAim(out Vector3 origin, out Vector3 direction)
    {
        Transform aim = null;
        var wand = Wand.Instance;
        // With a headset: aim with the wand. Without one (editor testing): aim with the view, because the wand
        // then sits somewhere low and to the side and does not point where you look.
        bool headset = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid;
        if (headset && wand != null && wand.Tip != null && wand.Tip.gameObject.activeInHierarchy)
            aim = wand.Tip;
        else if (Camera.main != null)
            aim = Camera.main.transform;
        origin = aim != null ? aim.position : Vector3.zero;
        direction = aim != null ? aim.forward : Vector3.forward;
        return aim != null;
    }

    public static void Cast(string spellId)
    {
        if (!GetAim(out var aimOrigin, out var aimDirection))
            return;

        // The puzzle spells only count once the snake is awake.
        var room = SnakeRoomController.Current;
        if (room != null && !room.PuzzleOpen)
            return;

        // The spell's flash gives the player away for a few seconds, even in the dark.
        if (room != null && room.basilisk != null)
            room.basilisk.RevealPlayer();

        // stage 8: the room's own spells only reach so far (the shared spell system is not touched): the player has to come close to the things
        if (RangeLimitOn && !RangeOk(aimOrigin, aimDirection, spellId))
            return;

        Debug.Log("[SnakeRoom] cast " + spellId);
        // stage 7: a Leviosa while the shield hangs on the wand is always meant for it (it lets it go)
        if (spellId == "leviosa")
        {
            foreach (var candidate in SpellTarget.All)
                if (candidate is ShieldTarget hanging && hanging.IsCarried)
                {
                    hanging.OnSpell(spellId);
                    return;
                }
        }
        var target = FindTarget(aimOrigin, aimDirection, spellId);
        if (target != null)
            target.OnSpell(spellId);
    }

    // ---------------------------------------------------------------- stage 8: spell range

    /// <summary>Stage 8: the room's spells (Incendio, Aguamenti, Leviosa on the shield) only work within these distances (metres, from the wand tip). Set by SnakeRoomStage8.</summary>
    public static bool RangeLimitOn;
    public static float RangeFire = 6f, RangeFlames = 5f, RangeShield = 5.5f;
    public static string TooFarMessage = "אתם רחוקים מדי. התקרבו אל המטרה והטילו שוב";
    static float s_NextTooFarMessage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRange() { RangeLimitOn = false; s_NextTooFarMessage = 0f; }

    // The spell would hit "target": is it close enough? (A shield that stands on the pedestal and a Leviosa that lets a carried shield go are not limited.)
    static bool RangeOk(Vector3 origin, Vector3 direction, string spellId)
    {
        var target = FindTarget(origin, direction, spellId);
        if (target == null)
            return true;                                    // it hits nothing: the old behaviour (a spark and nothing else)
        float limit;
        Vector3 point;
        if (target is FireBowl bowl)
        {
            if (spellId != "incendio") return true;
            limit = RangeFire;
            point = bowl.AimPoint;
        }
        else if (target is GreenFlames)
        {
            if (spellId != "aguamenti") return true;
            limit = RangeFlames;
            point = target.AimCenter;
        }
        else if (target is ShieldTarget shield)
        {
            if (spellId != "leviosa" || shield.IsPlaced || shield.IsCarried) return true;
            limit = RangeShield;
            point = target.AimCenter;
        }
        else
            return true;
        if (Vector3.Distance(origin, point) <= limit)
            return true;
        Denied();                                           // the soft knock and a tiny buzz: it did not reach
        if (Time.time >= s_NextTooFarMessage && !string.IsNullOrEmpty(TooFarMessage) && GameHUD.Instance != null && !GameHUD.Instance.IsShowingMessage)
        {
            s_NextTooFarMessage = Time.time + 8f;
            Say(TooFarMessage, 2.5f);
        }
        return false;
    }

    const float MaxSpellDistance = 30f;
    const float AimForgivenessDegrees = 15f;
    const float ShieldAimForgivenessDegrees = 38f;   // stage 6f: the shield that already stands on the pedestal (second Leviosa): a much wider cone, so the player need not look right at it
    const float FireBowlForgivenessDegrees = 18f;   // the fire bowl: aim at the flame, up to this far off is still a hit   // a spell may be cast this far off the target and still hit it (not the shield aiming)

    /// <summary>
    /// What the spell hits: first an exact ray; if that misses every target, the target closest to the aim line
    /// (within AimForgivenessDegrees) that can be seen from the wand (not behind a wall or pillar).
    /// </summary>
    static SpellTarget FindTarget(Vector3 origin, Vector3 direction, string spellId = null)
    {
        if (FirstHit(origin, direction, MaxSpellDistance, out var hit))
        {
            var exact = hit.collider.GetComponentInParent<SpellTarget>();
            if (exact != null)
                return exact;
        }

        SpellTarget best = null;
        float bestAngle = 180f;
        foreach (var candidate in SpellTarget.All)
        {
            if (!candidate.Targetable)
                continue;
            Vector3 center = candidate.AimCenter;
            float limit = AimForgivenessDegrees;
            if (candidate is FireBowl bowl)
            {
                center = bowl.AimPoint;
                limit = FireBowlForgivenessDegrees;
            }
            else if (spellId == "leviosa" && candidate is ShieldTarget standing && standing.IsPlaced)
            {
                limit = ShieldAimForgivenessDegrees;
            }
            Vector3 toTarget = center - origin;
            float distance = toTarget.magnitude;
            if (distance > MaxSpellDistance || distance < 0.01f)
                continue;
            float angle = Vector3.Angle(direction, toTarget);
            if (angle >= bestAngle || angle >= limit || !CanSee(origin, toTarget / distance, distance, candidate))
                continue;
            best = candidate;
            bestAngle = angle;
        }
        return best;
    }

    // Nothing else stands between the wand and the target.
    static bool CanSee(Vector3 origin, Vector3 direction, float distance, SpellTarget target)
    {
        if (!FirstHit(origin, direction, distance + 0.5f, out var hit))
            return true;
        return hit.collider.GetComponentInParent<SpellTarget>() == target || hit.distance >= distance - 0.6f;
    }
}
