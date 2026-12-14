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
    public static void Cast(string spellId)
    {
        Transform aim = null;
        var wand = Wand.Instance;
        if (wand != null && wand.Tip != null && wand.Tip.gameObject.activeInHierarchy)
            aim = wand.Tip;
        else if (Camera.main != null)
            aim = Camera.main.transform;
        if (aim == null)
            return;

        // The puzzle spells only count once the snake is awake.
        var room = SnakeRoomController.Current;
        if (room != null && !room.PuzzleOpen)
            return;

        Debug.Log("[SnakeRoom] cast " + spellId);
        if (FirstHit(aim.position, aim.forward, 30f, out var hit))
        {
            var target = hit.collider.GetComponentInParent<SpellTarget>();
            if (target != null)
                target.OnSpell(spellId);
        }
    }
}
