using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Stage 17 - everything the room does BY ITSELF when it sits inside the team's main scene (EscapeRoom_Main), so that nothing of the
/// other rooms has to be changed:
///  1. The wand gets the spells Room 4 needs and the team's wand does not have yet (Aguamenti, Glacius; Incendio only if it is missing),
///     added after the existing ones, so the wheel order is Lumos, Leviosa, Incendio, Aguamenti, Glacius.
///  2. When the door of Room 2 (the one with the roots) is open and the player walks into it, the screen fades and the player appears at the
///     start of Room 4 (SnakeRoomController.EnterRoomWithFade). Switch it off with "autoEnterFromRoom2" when the team builds a room between them
///     and calls SnakeRoomController.EnterRoom() itself.
/// It does nothing in the room's own test scene (that scene has no Room 2).
/// </summary>
public class SnakeRoomIntegration : MonoBehaviour
{
    public static bool autoEnterFromRoom2 = true;
    [Tooltip("How close (metres, along the floor) the player must come to the open door of Room 2.")]
    public float doorTrigger = 1.1f;

    SerpentDoor m_Door;
    Component m_Story;
    float m_Next, m_Give = 600f;
    bool m_Entered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        new GameObject("SnakeRoom17_Integration").AddComponent<SnakeRoomIntegration>();
    }

    void Update()
    {
        if (Time.unscaledTime < m_Next)
            return;
        m_Next = Time.unscaledTime + 0.4f;
        var room = SnakeRoomController.Current != null ? SnakeRoomController.Current : FindFirstObjectByType<SnakeRoomController>(FindObjectsInactive.Include);
        if (room == null)
        {
            m_Give -= 0.4f;
            if (m_Give <= 0f) Destroy(gameObject);
            return;
        }
        InstallSpells();
        if (!autoEnterFromRoom2 || m_Entered)
            return;
        if (m_Door == null)
        {
            m_Story = FindFirstObjectByType(System.Type.GetType("Room2Story")) as Component;
            if (m_Story == null)
                return;
            var field = m_Story.GetType().GetField("door", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            m_Door = field != null ? field.GetValue(m_Story) as SerpentDoor : null;
            if (m_Door == null)
                return;
            Debug.Log("[SnakeRoom 17] Room 2's door found: after it opens, walking into it leads to Room 4.");
        }
        var cam = Camera.main;
        if (!m_Door.IsOpen || cam == null)
            return;
        Vector3 d = cam.transform.position - m_Door.transform.position;
        d.y = 0f;
        if (d.magnitude < doorTrigger)
        {
            m_Entered = true;
            Debug.Log("[SnakeRoom 17] Entering Room 4 from Room 2.");
            room.EnterRoomWithFade();
        }
    }

    /// <summary>Adds the spells the room needs to the wand (once). Safe to call many times.</summary>
    public static void InstallSpells()
    {
        var wand = Wand.Instance;
        if (wand == null)
            return;
        Add<SnakeRoomIncendio>(wand, "incendio", "Incendio", "אינסנדיו", "Incendio", new Color(1f, 0.55f, 0.15f));
        Add<SnakeRoomAguamenti>(wand, "aguamenti", "Aguamenti", "אגוומנטי", "Aguamenti", new Color(0.3f, 0.65f, 1f));
        Add<SnakeRoomGlacius>(wand, "glacius", "Glacius", "גלאסיוס", "Glacius", new Color(0.55f, 0.85f, 1f));
    }

    static void Add<T>(Wand wand, string id, string objectName, string displayName, string incantation, Color color) where T : Spell
    {
        if (wand.FindSpell(id) != null)
            return;
        const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var list = typeof(Wand).GetField("m_Spells", f)?.GetValue(wand) as List<Spell>;
        if (list == null)
        {
            Debug.LogWarning("[SnakeRoom 17] The wand's spell list was not found; spell " + id + " not added.");
            return;
        }
        var go = new GameObject(objectName);
        go.transform.SetParent(wand.transform, false);
        var spell = go.AddComponent<T>();
        Set(spell, "id", id);
        Set(spell, "displayName", displayName);
        Set(spell, "incantation", incantation);
        Set(spell, "color", color);
        typeof(Spell).GetProperty("Wand", f)?.GetSetMethod(true)?.Invoke(spell, new object[] { wand });
        list.Add(spell);
        Debug.Log("[SnakeRoom 17] Spell added to the wand at start: " + id);
    }

    static void Set(Spell spell, string field, object value)
    {
        var fi = typeof(Spell).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (fi != null)
            fi.SetValue(spell, value);
        else
            Debug.LogWarning("[SnakeRoom 17] The field '" + field + "' was not found in Spell.");
    }
}
