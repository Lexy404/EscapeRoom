using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One fire light of the room (the bowl, a torch, the green flames, the statue's warm glow...). It does not use a Unity Light:
/// the headset's URP has no additional lights, so a Light component never lit the statue or the walls (that is why the torches
/// "did nothing"). Instead <see cref="SnakeRoomFireLights"/> hands the strongest sources to the room's shaders (SnakeRoom/FireLit and the
/// snake's skin), which light every pixel with them. Switched off objects (an inactive flame) give no light by themselves.
/// </summary>
public class SnakeRoomFireSource : MonoBehaviour
{
    [Tooltip("Colour of the light.")]
    public Color color = new Color(1f, 0.55f, 0.2f);
    [Tooltip("Brightness. About 1 = a gentle glow, 3 = a strong fire close by.")]
    public float intensity = 2f;
    [Tooltip("Metres. The light fades smoothly to nothing at this distance.")]
    public float range = 9f;
    [Tooltip("Optional: the flame this light belongs to. The light grows and shrinks with the flame (0 = out).")]
    public SnakeRoomFlameFx follow;
    [Tooltip("How much the light flickers (0 = steady).")]
    [Range(0f, 0.6f)] public float flicker = 0.22f;
    [Tooltip("Set by other scripts (e.g. the bowl's hint, the emergence flare): multiplies the brightness.")]
    public float extra = 1f;

    internal static readonly List<SnakeRoomFireSource> All = new List<SnakeRoomFireSource>();
    float m_Seed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void OnEnable()
    {
        m_Seed = Random.value * 40f;
        if (!All.Contains(this)) All.Add(this);
    }

    void OnDisable() { All.Remove(this); }

    /// <summary>Current brightness (0 when the flame is out).</summary>
    public float Strength
    {
        get
        {
            float level = follow != null ? Mathf.SmoothStep(0f, 1f, follow.Level) : 1f;
            float f = 1f + flicker * (Mathf.PerlinNoise(Time.time * 6f + m_Seed, m_Seed) * 2f - 1f);
            return Mathf.Max(0f, intensity * level * f * extra);
        }
    }
}

/// <summary>
/// Collects the strongest fire sources every frame and passes them to the shaders as global arrays (_SRFirePos / _SRFireCol, see
/// SnakeRoomFire.hlsl). One of these sits on the room's root. At most 8 lights are used (the nearest and brightest).
/// </summary>
public class SnakeRoomFireLights : MonoBehaviour
{
    const int Max = 8;
    static readonly Vector4[] s_Pos = new Vector4[Max];
    static readonly Vector4[] s_Col = new Vector4[Max];
    static readonly int PosId = Shader.PropertyToID("_SRFirePos");
    static readonly int ColId = Shader.PropertyToID("_SRFireCol");
    static readonly List<Candidate> s_List = new List<Candidate>();

    struct Candidate
    {
        public float score, strength;
        public SnakeRoomFireSource source;
    }

    static int Compare(Candidate a, Candidate b) { return b.score.CompareTo(a.score); }

    void LateUpdate()
    {
        var cam = Camera.main;
        Vector3 eye = cam != null ? cam.transform.position : transform.position;
        s_List.Clear();
        foreach (var src in SnakeRoomFireSource.All)
        {
            if (src == null) continue;
            float strength = src.Strength;
            if (strength <= 0.01f) continue;
            float d2 = (src.transform.position - eye).sqrMagnitude;
            s_List.Add(new Candidate { score = strength / (1f + d2 * 0.02f), strength = strength, source = src });
        }
        s_List.Sort(Compare);
        for (int i = 0; i < Max; i++)
        {
            if (i < s_List.Count)
            {
                var c = s_List[i];
                Vector3 p = c.source.transform.position;
                Color lin = c.source.color.linear;
                s_Pos[i] = new Vector4(p.x, p.y, p.z, Mathf.Max(0.1f, c.source.range));
                s_Col[i] = new Vector4(lin.r * c.strength, lin.g * c.strength, lin.b * c.strength, 1f);
            }
            else
            {
                s_Pos[i] = Vector4.zero;
                s_Col[i] = Vector4.zero;
            }
        }
        Shader.SetGlobalVectorArray(PosId, s_Pos);
        Shader.SetGlobalVectorArray(ColId, s_Col);
    }

    void OnDisable()
    {
        for (int i = 0; i < Max; i++) { s_Pos[i] = Vector4.zero; s_Col[i] = Vector4.zero; }
        Shader.SetGlobalVectorArray(PosId, s_Pos);
        Shader.SetGlobalVectorArray(ColId, s_Col);
    }
}
