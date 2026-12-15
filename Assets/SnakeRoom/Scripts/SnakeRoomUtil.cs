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

    /// <summary>The first thing a ray hits, ignoring the player's own colliders.</summary>
    public static bool FirstHit(Vector3 origin, Vector3 direction, float maxDistance, out RaycastHit best)
    {
        best = default;
        bool found = false;
        var root = PlayerRoot;
        var hits = Physics.RaycastAll(origin, direction, maxDistance, ~0, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (root != null && hit.transform.root == root)
                continue;
            if (TailPass.IsTailCollider(hit.collider))
                continue;                       // the tail is solid for the player, but beams and spells go through it
            if (!found || hit.distance < best.distance)
            {
                best = hit;
                found = true;
            }
        }
        return found;
    }

    /// <summary>
    /// A spell was cast: find what the wand points at, and if it is a SpellTarget, tell it.
    /// The real wand is used when it is active, otherwise the camera (so it also works in the editor).
    /// </summary>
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

        Debug.Log("[SnakeRoom] cast " + spellId);
        var target = FindTarget(aimOrigin, aimDirection);
        if (target != null)
            target.OnSpell(spellId);
    }

    const float MaxSpellDistance = 30f;
    const float AimForgivenessDegrees = 15f;
    const float FireBowlForgivenessDegrees = 18f;   // the fire bowl: aim at the flame, up to this far off is still a hit   // a spell may be cast this far off the target and still hit it (not the shield aiming)

    /// <summary>
    /// What the spell hits: first an exact ray; if that misses every target, the target closest to the aim line
    /// (within AimForgivenessDegrees) that can be seen from the wand (not behind a wall or pillar).
    /// </summary>
    static SpellTarget FindTarget(Vector3 origin, Vector3 direction)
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
