using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base class for anything a spell can hit (fire bowl, flames, shield).
/// Put a subclass on an object that has a collider. When a spell hits it, OnSpell is called with the spell's id
/// ("incendio", "aguamenti", "leviosa", ...).
/// </summary>
public abstract class SpellTarget : MonoBehaviour
{
    /// <summary>All targets that are switched on (used for forgiving aim).</summary>
    public static readonly List<SpellTarget> All = new List<SpellTarget>();

    protected virtual void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    protected virtual void OnDisable() { All.Remove(this); }

    // With "Enter Play Mode without domain reload" the static list would keep old (destroyed) objects between plays.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    /// <summary>The middle of the target's collider (where aiming counts), or its position if it has none.</summary>
    public Vector3 AimCenter
    {
        get
        {
            var c = GetComponentInChildren<Collider>();
            return c != null && c.enabled ? c.bounds.center : transform.position;
        }
    }

    /// <summary>False = forgiving aim skips this target (e.g. flames that are already out).</summary>
    public virtual bool Targetable => true;

    public abstract void OnSpell(string spellId);
}
