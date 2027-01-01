using UnityEngine;

/// <summary>
/// The spider tunnel's own faint light (RoomLighting's line light): while the player is inside the tunnel it lies
/// along the piece of the tunnel's path nearest to him, so the light follows him through the bends and the loop.
/// The lair has a light of its own, RoomLighting's "next room" light: warm, from the cracks of its far wall (room 4's
/// light behind it), plus the baked glow of the fungi along its sides. It counts beyond the lair's entrance and takes
/// over smoothly over a few metres there, wherever the player stands, so it never switches on with a jump.
/// Outside the tunnel all of it is off and other rooms keep theirs.
/// </summary>
public class TunnelLight : MonoBehaviour
{
    [Tooltip("The tunnel's path, in this object's space: pairs of points, each pair one straight piece.")]
    [SerializeField] private Vector3[] pieces;
    [Tooltip("Inside this box (this object's space) the tunnel's light is on.")]
    [SerializeField] private Bounds area = new Bounds(new Vector3(0f, 5f, 95f), new Vector3(32f, 16f, 44f));
    [Tooltip("Behind this z (this object's space) is room 3 (its north door): no tunnel light there.")]
    [SerializeField] private float startZ = 73.3f;
    [SerializeField] private float range = 8f;
    [SerializeField] private Color color = new Color(0.62f, 0.7f, 0.64f);
    [SerializeField] private float intensity = 2.2f;

    [Header("The lair (the path's last piece)")]
    [SerializeField] private float lairIntensity = 3f;
    [SerializeField] private float lairRange = 12f;
    [Tooltip("The lair's light runs from its middle (A) to just before the crack (B). A = B: the lair is lit like the tunnel, by its path's last piece.")]
    [SerializeField] private Vector3 lairLightA, lairLightB;
    [SerializeField] private Color lairColor = new Color(1f, 0.66f, 0.38f);
    [Tooltip("Where the lair's light begins (a point in the entrance, this object's space)...")]
    [SerializeField] private Vector3 entrancePoint;
    [Tooltip("...facing into the lair...")]
    [SerializeField] private Vector3 entranceNormal = Vector3.forward;
    [Tooltip("...and how many metres further in it has fully taken over.")]
    [SerializeField] private float entranceBlend = 5f;
    [Tooltip("The light of the fungi and moss along the lair's sides, baked (rgb = square root of the light).")]
    [SerializeField] private Texture3D nestGlow;
    [Tooltip("The box it fills (this object's space).")]
    [SerializeField] private Bounds glowBox;
    [SerializeField] private float glowIntensity = 1f;

    [Header("The hall past the queen's wall (its torches)")]
    [Tooltip("A line of warm light along the hall (this object's space); within reach of it, it takes the tunnel's light's place.")]
    [SerializeField] private Vector3 hallA, hallB;
    [SerializeField] private Color hallColor = new Color(1f, 0.68f, 0.36f);
    [SerializeField] private float hallIntensity = 2.5f;
    [SerializeField] private float hallRange = 7f;
    [SerializeField] private float hallReach = 5f;

    [Header("The mood by room 4's doors")]
    [Tooltip("From here (this object's space) along the axis the cave turns damp and dark: fog and ambient blend over blend metres up to this point.")]
    [SerializeField] private Vector3 moodFrom;
    [SerializeField] private Vector3 moodAxis;
    [SerializeField] private float moodBlend = 4f;
    [SerializeField] private Color moodFog = new Color(0.031f, 0.067f, 0.075f);
    [SerializeField] private Color moodAmbient = new Color(0.05f, 0.09f, 0.1f);
    [Tooltip("The hall's line light breathes with the doors' seams (GateBreath).")]
    [SerializeField] private bool hallBreathes = true;

    bool m_On;
    bool m_HasBase;
    Color m_BaseFog, m_BaseAmbient, m_LastAmbient;

    /// <summary>Where the damp dark begins and which way it deepens (this object's space).</summary>
    public void SetMood(Vector3 from, Vector3 axis, float blend, Color fog, Color ambient)
    {
        moodFrom = from;
        moodAxis = axis.normalized;
        moodBlend = blend;
        moodFog = fog;
        moodAmbient = ambient;
    }

    void ApplyMood(Vector3 head)
    {
        if (moodAxis == Vector3.zero)
            return;
        float t = Mathf.Clamp01(Vector3.Dot(head - moodFrom, moodAxis) / Mathf.Max(moodBlend, 0.01f) + 1f);
        t = t * t * (3f - 2f * t);
        if (t <= 0f)
        {
            RestoreMood();
            return;
        }
        if (!m_HasBase)
        {
            m_BaseFog = RenderSettings.fogColor;
            m_BaseAmbient = RenderSettings.ambientLight;
            m_LastAmbient = m_BaseAmbient;
            m_HasBase = true;
        }
        RenderSettings.fogColor = Color.Lerp(m_BaseFog, moodFog, t);
        var amb = Color.Lerp(m_BaseAmbient, moodAmbient, t);
        if (Mathf.Abs(amb.r - m_LastAmbient.r) + Mathf.Abs(amb.g - m_LastAmbient.g) + Mathf.Abs(amb.b - m_LastAmbient.b) > 0.002f)
        {
            DarkForest.SetAmbient(amb);
            m_LastAmbient = amb;
        }
    }

    void RestoreMood()
    {
        if (!m_HasBase)
            return;
        RenderSettings.fogColor = m_BaseFog;
        DarkForest.SetAmbient(m_BaseAmbient);
        m_HasBase = false;
    }

    /// <summary>The hall's own line light (this object's space).</summary>
    public void SetHallLight(Vector3 a, Vector3 b, Color tint, float intensityValue, float rangeValue, float reach)
    {
        hallA = a;
        hallB = b;
        hallColor = tint;
        hallIntensity = intensityValue;
        hallRange = rangeValue;
        hallReach = reach;
    }

    public void Setup(Vector3[] path, Bounds box, float start)
    {
        pieces = path;
        area = box;
        startZ = start;
    }

    /// <summary>The lair's own light line (this object's space), colour, strength and reach; where it begins.</summary>
    public void SetLairLight(Vector3 a, Vector3 b, Color tint, float lairIntensityValue, float lairRangeValue,
        Vector3 entrance, Vector3 entranceFacing, float blend)
    {
        lairLightA = a;
        lairLightB = b;
        lairColor = tint;
        lairIntensity = lairIntensityValue;
        lairRange = lairRangeValue;
        entrancePoint = entrance;
        entranceNormal = entranceFacing.normalized;
        entranceBlend = blend;
    }

    /// <summary>The baked glow of the lair's fungi and the box it fills (this object's space).</summary>
    public void SetNestGlow(Texture3D baked, Bounds box, float strength)
    {
        nestGlow = baked;
        glowBox = box;
        glowIntensity = strength;
    }

    bool OwnLairLight => lairLightA != lairLightB;

    void Update()
    {
        var cam = Camera.main;
        if (cam == null || pieces == null || pieces.Length < 2)
            return;
        var head = transform.InverseTransformPoint(cam.transform.position);
        bool inside = head.z > startZ && area.Contains(head);
        if (!inside)
        {
            if (m_On)
                Off();
            m_On = false;
            RestoreMood();
            return;
        }
        if (!m_On)
            RoomLighting.NextOff(); // no torches or glow of another room
        ApplyAt(head);
        ApplyMood(head);
        m_On = true;
    }

    /// <summary>Sets the lights for a head at this point (this object's space); also for the editor's renders.</summary>
    public void ApplyAt(Vector3 head)
    {
        int best = 0;
        float bestD = float.MaxValue;
        for (int i = 0; i + 1 < pieces.Length; i += 2)
        {
            float d = DistanceToPiece(head, pieces[i], pieces[i + 1]);
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }
        bool lair = best + 2 >= pieces.Length;
        if (OwnLairLight)
        {
            // in the lair the tunnel's light stays on the piece before it: it lights the way back
            if (lair && best >= 2)
                best -= 2;
            RoomLighting.Set(transform.TransformPoint(pieces[best]), transform.TransformPoint(pieces[best + 1]), range, color, intensity);
            if (hallA != hallB && DistanceToPiece(head, hallA, hallB) < hallReach)
                RoomLighting.SetExtra(transform.TransformPoint(hallA), transform.TransformPoint(hallB), hallRange, hallColor,
                    hallIntensity * (hallBreathes && Application.isPlaying ? GateBreath.Now() : 1f));
            else
                RoomLighting.ExtraOff();
            var plane = new Plane(transform.TransformDirection(entranceNormal), transform.TransformPoint(entrancePoint));
            RoomLighting.SetNext(transform.TransformPoint(lairLightA), transform.TransformPoint(lairLightB), lairRange, lairColor, lairIntensity,
                plane, entranceBlend);
            if (nestGlow != null)
                RoomLighting.SetNextGlow(nestGlow,
                    Matrix4x4.TRS(transform.TransformPoint(glowBox.min), transform.rotation, glowBox.size).inverse, glowIntensity);
            return;
        }
        RoomLighting.Set(transform.TransformPoint(pieces[best]), transform.TransformPoint(pieces[best + 1]), lair ? lairRange : range, color,
            lair ? lairIntensity : intensity);
    }

    void Off()
    {
        RoomLighting.Off();
        RoomLighting.NextOff();
        RoomLighting.ExtraOff();
    }

    void OnDisable()
    {
        if (m_On)
            Off();
        m_On = false;
        RestoreMood();
    }

    static float DistanceToPiece(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
        return Vector3.Distance(p, a + ab * t);
    }
}
