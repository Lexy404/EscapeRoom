using UnityEngine;

/// <summary>
/// The three puzzle spells of Room 4, as real wand spells (they appear in the wand's spell menu).
/// Casting one only does the wand effect (sparks, buzz, sound). What the spell DOES to the room is decided by
/// SnakeRoomSpellInput, which listens to the wand and hands the spell's id to whatever the wand points at
/// (fire bowl, green flames, shield). Local to this room: no shared script is changed.
/// </summary>
public abstract class SnakeRoomPuzzleSpell : Spell
{
    public override void Cast()
    {
        if (Wand == null)
            return;
        Wand.Sparkle(Color, 24);
        Wand.Haptic(0.35f, 0.08f);
        Wand.PlaySound(SnakeRoomUtil.SelectClip(), 0.7f);
    }
}

/// <summary>Incendio: lights the fire bowl (id "incendio").</summary>
public class SnakeRoomIncendio : SnakeRoomPuzzleSpell { }

/// <summary>Aguamenti: puts out the green flames (id "aguamenti").</summary>
public class SnakeRoomAguamenti : SnakeRoomPuzzleSpell { }

/// <summary>Wingardium Leviosa: lifts the silver shield onto its pedestal (id "leviosa").</summary>
public class SnakeRoomLeviosa : SnakeRoomPuzzleSpell { }
