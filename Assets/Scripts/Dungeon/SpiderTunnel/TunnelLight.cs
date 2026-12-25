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

    bool m_On;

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
            return;
        }
        if (!m_On)
            RoomLighting.NextOff(); // no torches or glow of another room
        ApplyAt(head);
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
    }

    void OnDisable()
    {
        if (m_On)
            Off();
        m_On = false;
    }

    static float DistanceToPiece(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
        return Vector3.Distance(p, a + ab * t);
    }
}
