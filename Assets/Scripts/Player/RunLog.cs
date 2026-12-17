using System.Globalization;
using UnityEngine;

/// <summary>
/// A journal of a play-through for measuring performance on the headset: once a second it writes to the device log
/// where the player is and looks (degrees: to the right of the dungeon's forward, up) and how long the slowest frame took. The Quest's own frame rate lines (VrApi) stand next to it.
/// Off unless the app is started with the extra "runlog":
/// adb shell am start -n com.DefaultCompany.VRTemplate/com.unity3d.player.UnityPlayerGameActivity --ez runlog true
/// </summary>
public class RunLog : MonoBehaviour
{
    float m_Since;
    float m_Worst;
    int m_Frames;
    int m_Slow;
    DungeonSpace m_Dungeon;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
        using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
        {
            if (!intent.Call<bool>("getBooleanExtra", "runlog", false))
                return;
        }
        var go = new GameObject("RunLog");
        DontDestroyOnLoad(go);
        go.AddComponent<RunLog>();
#endif
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        m_Since += dt;
        m_Frames++;
        m_Worst = Mathf.Max(m_Worst, dt);
        // Longer than one and a half frames at 72 Hz: the player saw a frame twice.
        if (dt > 0.0208f)
            m_Slow++;
        if (m_Since < 1f)
            return;

        var cam = Camera.main;
        if (m_Dungeon == null)
            m_Dungeon = FindAnyObjectByType<DungeonSpace>();
        bool below = m_Dungeon != null && m_Dungeon.isActiveAndEnabled;
        var p = cam != null ? cam.transform.position : Vector3.zero;
        var look = cam != null ? cam.transform.forward : Vector3.forward;
        if (below)
        {
            p = m_Dungeon.transform.InverseTransformPoint(p);
            look = m_Dungeon.transform.InverseTransformDirection(look);
        }
        var spell = Wand.Instance != null ? Wand.Instance.ActiveSpell : null;
        Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "RUNLOG {0}",
            string.Format(CultureInfo.InvariantCulture, "{0} x={1:F1} y={2:F1} z={3:F1} frames={4} slow={5} worst={6:F1}ms look={7:F0},{8:F0} spell={9}{10}{11}",
                below ? "dungeon" : "forest", p.x, p.y, p.z, m_Frames, m_Slow, m_Worst * 1000f,
                Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) * Mathf.Rad2Deg,
                spell != null ? spell.Id : "none", WandLighting.IsOn ? " lit" : "", Burnable.Burning != null ? " fire" : ""));
        m_Since = 0f;
        m_Worst = 0f;
        m_Frames = 0;
        m_Slow = 0;
    }
}
