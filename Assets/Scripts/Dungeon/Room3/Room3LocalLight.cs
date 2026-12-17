using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A local point light of room 3: a brazier's fire, the warm glow over Voldemort's notes, soft light at the shelves.
/// It drives two things together:
///  - the shader light the room's own surfaces read (EscapeRoom/Room3Stone, globals _R3Pool*): this is what shows on
///    Quest, whose URP config has additional lights off and whose dungeon shaders read no Unity lights;
///  - a real Unity Point <see cref="Light"/> on the same object (only seen where additional lights are on, e.g. PC).
/// <see cref="Level"/> fades towards <see cref="Target"/> (a brazier sets 1 when lit, 0 when put out).
/// </summary>
[ExecuteAlways]
public class Room3LocalLight : MonoBehaviour
{
    public const int MaxLights = 12;

    [SerializeField] private Color color = new Color(1f, 0.55f, 0.22f);
    [SerializeField] private float intensity = 2.2f;
    [SerializeField] private float range = 4.5f;
    [Tooltip("Fire: a lively flicker. 0 = steady.")]
    [SerializeField, Range(0f, 1f)] private float flicker = 0f;
    [Tooltip("Starts on (the notes' glow, the shelves). Braziers start off.")]
    [SerializeField] private bool startOn = true;
    [SerializeField] private float fadeInSeconds = 0.35f;
    [SerializeField] private float fadeOutSeconds = 0.6f;
    [Tooltip("The Unity point light (optional). Its intensity follows this one.")]
    [SerializeField] private Light unityLight;

    static readonly List<Room3LocalLight> s_All = new List<Room3LocalLight>();
    static readonly Vector4[] s_Pos = new Vector4[MaxLights];
    static readonly Vector4[] s_Col = new Vector4[MaxLights];
    static readonly int s_LightId = Shader.PropertyToID("_R3Pool");
    static readonly int s_ColorId = Shader.PropertyToID("_R3PoolColor");
    static readonly int s_CountId = Shader.PropertyToID("_R3PoolCount");
    static int s_UploadedFrame = -1;

    float m_Seed;

    public float Target { get; set; }
    public float Level { get; private set; }
    public float Range => range;
    public Color Color => color;
    public float Intensity => intensity;

    void OnEnable()
    {
        m_Seed = Random.value * 100f;
        Target = startOn ? 1f : 0f;
        Level = Application.isPlaying ? (startOn ? 1f : 0f) : Target;
        if (!s_All.Contains(this))
            s_All.Add(this);
    }

    void OnDisable()
    {
        s_All.Remove(this);
        Upload();
    }

    /// <summary>On / off with the fade (a brazier calls this).</summary>
    public void SetOn(bool on) => Target = on ? 1f : 0f;

    void Update()
    {
        float speed = Target > Level ? 1f / Mathf.Max(0.01f, fadeInSeconds) : 1f / Mathf.Max(0.01f, fadeOutSeconds);
        Level = Application.isPlaying ? Mathf.MoveTowards(Level, Target, Time.deltaTime * speed) : Target;
        if (unityLight != null)
        {
            unityLight.color = color;
            unityLight.range = range;
            unityLight.intensity = intensity * Current();
            unityLight.enabled = Level > 0.001f;
        }
    }

    void LateUpdate()
    {
        if (s_UploadedFrame != Time.frameCount)
            Upload();
    }

    float Current()
    {
        if (flicker <= 0f)
            return Level;
        float t = Time.time * 7f + m_Seed;
        float n = Mathf.PerlinNoise(t, m_Seed) * 0.65f + Mathf.PerlinNoise(t * 2.7f, m_Seed + 3f) * 0.35f;
        return Level * (1f - flicker * 0.5f + flicker * n);
    }

    static void Upload()
    {
        s_UploadedFrame = Time.frameCount;
        int n = 0;
        foreach (var l in s_All)
        {
            if (l == null || n >= MaxLights)
                continue;
            float k = l.Current();
            var p = l.transform.position;
            s_Pos[n] = new Vector4(p.x, p.y, p.z, k > 0.001f ? l.range : 0f);
            s_Col[n] = (Vector4)(l.color.linear * (l.intensity * k));
            n++;
        }
        for (int i = n; i < MaxLights; i++)
        {
            s_Pos[i] = Vector4.zero;
            s_Col[i] = Vector4.zero;
        }
        Shader.SetGlobalVectorArray(s_LightId, s_Pos);
        Shader.SetGlobalVectorArray(s_ColorId, s_Col);
        Shader.SetGlobalFloat(s_CountId, n);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = color;
        Gizmos.DrawWireSphere(transform.position, range);
    }
}
