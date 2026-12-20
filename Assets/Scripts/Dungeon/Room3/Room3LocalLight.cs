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

    /// <summary>Set up a light made at run time (a dark spirit's own glow): its colour, strength and reach.</summary>
    public void Configure(Color c, float strength, float reach)
    {
        color = c;
        intensity = strength;
        range = reach;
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

    /// <summary>At most this many lights reach the shaders: every pixel of the room loops over them, and the hall's walls
    /// fill the view. The ones that matter most where the eye is are chosen.</summary>
    public const int MaxUploaded = 6;

    static readonly List<Room3LocalLight> s_Chosen = new List<Room3LocalLight>();
    static readonly List<Room3LocalLight> s_Was = new List<Room3LocalLight>();
    static readonly List<float> s_Score = new List<float>();

    /// <summary>How much a light matters to what the eye sees: its strength, its reach, how near it is to the eye.</summary>
    static float Score(Room3LocalLight l, float k, Vector3 eye)
    {
        float beyond = Mathf.Max(0f, Vector3.Distance(eye, l.transform.position) - l.range);
        float s = l.intensity * k * l.range / (1f + beyond * beyond * 0.15f);
        return s_Was.Contains(l) ? s * 1.35f : s; // no flicker at the edge of the choice
    }

    static void Upload()
    {
        s_UploadedFrame = Time.frameCount;
        var cam = Camera.main;
        var eye = cam != null ? cam.transform.position : Vector3.zero;
        s_Chosen.Clear();
        s_Score.Clear();
        foreach (var l in s_All)
        {
            if (l == null)
                continue;
            float k = l.Current();
            if (k <= 0.001f)
                continue; // only the lights that shine
            float score = Score(l, k, eye);
            int at = 0;
            while (at < s_Score.Count && s_Score[at] >= score)
                at++;
            if (at >= MaxUploaded)
                continue;
            s_Chosen.Insert(at, l);
            s_Score.Insert(at, score);
            if (s_Chosen.Count > MaxUploaded)
            {
                s_Chosen.RemoveAt(MaxUploaded);
                s_Score.RemoveAt(MaxUploaded);
            }
        }
        int n = s_Chosen.Count;
        for (int i = 0; i < n; i++)
        {
            var l = s_Chosen[i];
            var p = l.transform.position;
            s_Pos[i] = new Vector4(p.x, p.y, p.z, l.range);
            s_Col[i] = (Vector4)(l.color.linear * (l.intensity * l.Current()));
        }
        for (int i = n; i < MaxLights; i++)
        {
            s_Pos[i] = Vector4.zero;
            s_Col[i] = Vector4.zero;
        }
        s_Was.Clear();
        s_Was.AddRange(s_Chosen);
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
