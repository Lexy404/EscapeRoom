using UnityEngine;

/// <summary>
/// A spell the wand can cast. Add a subclass as a child of the <see cref="Wand"/>; the order of the children is
/// the order in the spell menu. A locked spell shows as "?" in the menu until <see cref="Wand.UnlockSpell"/>.
/// To learn a spell as the reward for a room: <c>Wand.Instance.UnlockSpell("id")</c>.
/// </summary>
public abstract class Spell : MonoBehaviour
{
    [SerializeField] private string id = "spell";
    [Tooltip("Name shown in the menu (Hebrew).")]
    [SerializeField] private string displayName = "לחש";
    [Tooltip("Short name for the spell menu. Empty = the full name.")]
    [SerializeField] private string menuName = "";
    [Tooltip("The incantation (Latin).")]
    [SerializeField] private string incantation = "Spell";
    [SerializeField] private Color color = Color.white;
    [SerializeField] private bool unlocked;

    public string Id => id;
    public string DisplayName => Loc.T(displayName);
    public string MenuName => Loc.T(string.IsNullOrEmpty(menuName) ? displayName : menuName);
    public string Incantation => incantation;
    public Color Color => color;
    public bool Unlocked
    {
        get => unlocked;
        internal set => unlocked = value;
    }

    /// <summary>The wand that owns this spell (set before Cast is ever called).</summary>
    public Wand Wand { get; internal set; }

    /// <summary>The trigger was pressed while this spell was the active one.</summary>
    public abstract void Cast();

    public virtual void OnSelected() { }
    public virtual void OnDeselected() { }
}
