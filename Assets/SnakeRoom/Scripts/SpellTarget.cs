using UnityEngine;

/// <summary>
/// Base class for anything a spell can hit (fire bowl, flames, shield).
/// Put a subclass on an object that has a collider. When a spell hits it, OnSpell is called with the spell's id
/// ("incendio", "aguamenti", "leviosa", ...).
/// </summary>
public abstract class SpellTarget : MonoBehaviour
{
    public abstract void OnSpell(string spellId);
}
