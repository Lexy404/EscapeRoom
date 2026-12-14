using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Connects spells to the room.
///  - Real wand: every spell the wand casts (except Lumos, which the room reads directly) is passed on by its id.
///    So when your teammates add spells with the ids "incendio", "aguamenti", "leviosa", they just work.
///  - Editor test keys: 1 = Incendio, 2 = Aguamenti, 3 = Leviosa (aimed with the camera).
/// </summary>
public class SnakeRoomSpellInput : MonoBehaviour
{
    bool m_Hooked;

    void Update()
    {
        if (!m_Hooked && Wand.Instance != null)
        {
            Wand.Instance.SpellCast += OnWandSpell;
            m_Hooked = true;
        }

        var kb = Keyboard.current;
        if (kb == null)
            return;
        if (kb.digit1Key.wasPressedThisFrame) SnakeRoomUtil.Cast("incendio");
        if (kb.digit2Key.wasPressedThisFrame) SnakeRoomUtil.Cast("aguamenti");
        if (kb.digit3Key.wasPressedThisFrame) SnakeRoomUtil.Cast("leviosa");
    }

    void OnWandSpell(Spell spell)
    {
        if (spell.Id != "lumos")
            SnakeRoomUtil.Cast(spell.Id);
    }

    void OnDestroy()
    {
        if (m_Hooked && Wand.Instance != null)
            Wand.Instance.SpellCast -= OnWandSpell;
    }
}
