using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Listens to the wand (added by itself when the game starts): when Glacius is cast, freezes the water the player aims at. Test key in the editor: 4.
/// It also (1) connects the water to Glacius by itself if the scene's water has no Freezable (no dependence on the menu), and (2) hides the
/// "press X / A to continue" line of the "new spell learned" message.
/// </summary>
public class SnakeRoomGlaciusCaster : MonoBehaviour
{
    bool m_Hooked, m_Wired;
    float m_NextScan, m_HideUntil, m_NextHide;
    SnakeRoomController m_Room;
    System.Type m_TmpType, m_UiTextType;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { new GameObject("SnakeRoom17_Glacius").AddComponent<SnakeRoomGlaciusCaster>(); }

    void Awake()
    {
        m_TmpType = System.Type.GetType("TMPro.TMP_Text, Unity.TextMeshPro");
        m_UiTextType = System.Type.GetType("UnityEngine.UI.Text, UnityEngine.UI");
    }

    void Update()
    {
        if (!m_Hooked && Wand.Instance != null)
        {
            Wand.Instance.SpellCast += OnSpell;
            m_Hooked = true;
        }
        if (m_Room == null && Time.unscaledTime >= m_NextScan)
        {
            m_NextScan = Time.unscaledTime + 1f;
            m_Room = Object.FindFirstObjectByType<SnakeRoomController>(FindObjectsInactive.Include);
            if (m_Room != null) m_Room.SpellLearned += OnLearned;
        }
        if (!m_Wired && Time.unscaledTime > 3f && Time.unscaledTime >= m_NextScan - 0.5f)
            WireWater();
        if (Time.unscaledTime < m_HideUntil && Time.unscaledTime >= m_NextHide)
        {
            m_NextHide = Time.unscaledTime + 0.15f;
            HideContinueLine();
        }
        var kb = Keyboard.current;
        if (kb != null && kb.digit4Key.wasPressedThisFrame)
            Cast();
    }

    void OnLearned() { m_HideUntil = Time.unscaledTime + 12f; }

    // the "press X / A to continue" line (a part of the team's message popup, which is not edited): hidden, the message itself stays
    void HideContinueLine()
    {
        foreach (var type in new[] { m_TmpType, m_UiTextType })
        {
            if (type == null) continue;
            var prop = type.GetProperty("text");
            if (prop == null) continue;
            foreach (var o in Object.FindObjectsByType(type, FindObjectsInactive.Exclude))
            {
                var c = o as Component;
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                string t = prop.GetValue(o) as string;
                if (!string.IsNullOrEmpty(t) && t.Contains("להמשיך") && t.Length < 60)
                    c.gameObject.SetActive(false);
            }
        }
    }

    // find the water that has no Freezable yet (the corridor's channel) and connect it
    void WireWater()
    {
        m_Wired = true;
        Material ice = null;
        foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            if (m != null && m.name == "IceSheet") { ice = m; break; }
        int n = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            // only our own water channel. NOT the room's puddle: it is made and driven at run time by SnakeReflections (its material must stay untouched)
            bool channel = r.transform.parent != null && r.transform.parent.name == "WaterChannel" && r.name == "Water";
            if (!channel) continue;
            var host = channel ? r.transform.parent.gameObject : r.gameObject;
            if (host.GetComponent<SnakeRoomFreezable>() != null) continue;
            var fz = host.AddComponent<SnakeRoomFreezable>();
            fz.water = r;
            fz.iceMaterial = ice;
            var b = host.transform.Find("WaterBarrier");
            if (b != null) fz.barrier = b.GetComponent<Collider>();
            fz.iceTopY = 0f;
            fz.iceThickness = 0.3f;
            n++;
        }
        if (n > 0)
            Debug.Log("[SnakeRoom 17] Water connected to Glacius at start: " + n + " (the menu's own connection was missing).");
        Debug.Log("[SnakeRoom 17] Water that Glacius can freeze: " + SnakeRoomFreezable.All.Count);
    }

    void OnSpell(Spell spell)
    {
        if (spell != null && spell.Id == "glacius")
            Cast();
    }

    void Cast()
    {
        if (!m_Wired) WireWater();
        Debug.Log("[SnakeRoom 17] cast glacius (water objects in the scene: " + SnakeRoomFreezable.All.Count + ")");
        if (!SnakeRoomUtil.GetAim(out var origin, out var dir))
        {
            Debug.Log("[SnakeRoom 17] Glacius: no aim found (no wand or camera).");
            return;
        }
        var f = SnakeRoomFreezable.Find(origin, dir.normalized, out var hit);
        if (f != null)
        {
            f.Freeze(hit);
            return;
        }
        if (SnakeRoomFreezable.All.Count == 0)
            Debug.LogWarning("[SnakeRoom 17] Glacius: no water was found in the scene (an object named WaterChannel). Run the menu SnakeRoom > Build Lobby, Corridor and Glacius (stage 17).");
        else
            Debug.Log("[SnakeRoom 17] Glacius: the aim does not hit water. Come closer than 3.5 m to the water or aim near it.");
    }

    void OnDestroy()
    {
        if (m_Hooked && Wand.Instance != null)
            Wand.Instance.SpellCast -= OnSpell;
        if (m_Room != null)
            m_Room.SpellLearned -= OnLearned;
    }
}
