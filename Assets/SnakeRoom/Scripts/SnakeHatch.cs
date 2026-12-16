using UnityEngine;

/// <summary>Where a hole is: in a wall, in the ceiling (the snake hangs down) or in the floor (the snake rises up).</summary>
public enum HatchKind
{
    Wall,
    Ceiling,
    Floor,
}

/// <summary>
/// A hidden opening of the snake's lair (stage 4e). While it is closed, a stone cover sits on the wall / ceiling / floor and the
/// surface looks whole. Before the snake appears the cover shudders and slides away (grinding stone sound), which shows a dark
/// recess; when the snake has gone back in completely, the cover slides back and closes (a dull thud).
/// Nothing is cut at runtime: the cover is an ordinary object that moves, the dark recess sits behind it all the time.
///
/// To replace the temporary shapes by real art later: put your own cover model under "Cover" (or replace the Cover object and
/// drag the new one into the Cover field) and your own dark opening under "Recess". Nothing else has to change:
/// the snake only talks to this script (Open, Close, Openness).
/// </summary>
public class SnakeHatch : MonoBehaviour
{
    [Tooltip("Wall, Ceiling or Floor. The snake leans and sweeps differently from each.")]
    public HatchKind kind = HatchKind.Wall;
    [Tooltip("The moving cover (temporary stone slab). Its position when the scene starts is 'closed'.")]
    public Transform cover;
    [Tooltip("The dark opening that is uncovered (temporary black patch). Optional; it is also where the sound comes from.")]
    public Transform recess;
    [Tooltip("How far the cover moves when open, in the hatch object's own axes (metres).")]
    public Vector3 slide = new Vector3(0f, 2.7f, 0f);
    [Tooltip("Seconds the cover takes to slide open.")]
    public float openSeconds = 0.9f;
    [Tooltip("Seconds the cover takes to slide shut.")]
    public float closeSeconds = 0.8f;
    [Tooltip("Seconds the cover shudders before it starts to move (a warning, from all around the room).")]
    public float shudderSeconds = 0.3f;
    [Tooltip("How far (metres) the cover shakes while it shudders.")]
    public float shudderAmount = 0.03f;
    [Tooltip("Volume of the stone sounds.")]
    [Range(0f, 1.5f)] public float soundVolume = 0.9f;

    [Header("Stage 4f - invisible while closed")]
    [Tooltip("While the hatch is closed the cover and the dark patch are switched OFF completely: the wall / ceiling / floor is exactly the plain surface (no bump, frame, gap, colour or shadow). They are switched on when the hatch starts to open, and off again when it has closed. Keep this on also with real models.")]
    public bool hideWhenClosed = true;
    [Tooltip("Makes the temporary cover and dark patch very thin when the game starts, so that they hardly show when they switch on. Turn off when you use your own models.")]
    public bool flattenTemporaryShapes = true;

    float m_Open, m_Target, m_Shudder, m_RattleLeft;
    Renderer[] m_Renderers;
    bool m_Visible = true;
    Vector3 m_ClosedPosition;
    bool m_Ready;

    /// <summary>0 = closed, 1 = fully open.</summary>
    public float Openness { get { return m_Open; } }

    public bool IsOpen { get { return m_Open >= 0.999f; } }

    /// <summary>Closed (or closing) and no longer visible as open: nothing is uncovered.</summary>
    public bool IsClosed { get { return m_Open <= 0.001f && m_Target <= 0f; } }

    /// <summary>The hatch is open or on its way to open.</summary>
    public bool IsWanted { get { return m_Target > 0.5f; } }

    /// <summary>The middle of the opening in the world (also where the sounds come from).</summary>
    public Vector3 Center { get { return recess != null ? recess.position : transform.position; } }

    void Awake()
    {
        Prepare();
    }

    void Prepare()
    {
        if (m_Ready)
            return;
        m_Ready = true;
        if (flattenTemporaryShapes)
            Flatten();
        if (cover != null)
            m_ClosedPosition = cover.localPosition;
        var list = new System.Collections.Generic.List<Renderer>();
        if (cover != null)
            list.AddRange(cover.GetComponentsInChildren<Renderer>(true));
        if (recess != null)
            list.AddRange(recess.GetComponentsInChildren<Renderer>(true));
        m_Renderers = list.ToArray();
        if (hideWhenClosed)
            SetVisible(false);
    }

    void SetVisible(bool visible)
    {
        if (m_Renderers == null || m_Visible == visible)
            return;
        m_Visible = visible;
        foreach (var r in m_Renderers)
            if (r != null)
                r.enabled = visible;
    }

    // The temporary stone slab and black patch (built by the upgrade menu) are made thin: the thin axis of the slab is the surface's normal.
    void Flatten()
    {
        if (cover == null || recess == null || recess.parent != transform.parent)
            return;
        Vector3 cs = cover.localScale, rs = recess.localScale;
        int axis = cs.x < cs.y ? (cs.x < cs.z ? 0 : 2) : (cs.y < cs.z ? 1 : 2);
        float sign = Mathf.Sign(cover.localPosition[axis]);
        if (cs[axis] > 0.25f || rs[axis] > 0.25f || sign == 0f)
            return;                                   // not the temporary shapes: leave them as they are
        const float thinRecess = 0.006f, thinCover = 0.012f;
        rs[axis] = thinRecess;
        recess.localScale = rs;
        Vector3 rp = recess.localPosition;
        rp[axis] = transform.localPosition[axis] + sign * thinRecess * 0.5f;
        recess.localPosition = rp;
        cs[axis] = thinCover;
        cover.localScale = cs;
        Vector3 cp = cover.localPosition;
        cp[axis] = sign * (thinRecess + 0.001f + thinCover * 0.5f);
        cover.localPosition = cp;
    }

    /// <summary>The cover shudders, then slides open. Does nothing if it is already opening or open.</summary>
    public void Open()
    {
        Prepare();
        if (m_Target > 0.5f)
            return;
        SetVisible(true);
        m_Target = 1f;
        m_RattleLeft = 0f;
        if (m_Open < 0.02f)
            m_Shudder = Mathf.Max(0f, shudderSeconds);
        SnakeRoomSound.PlayGrind(Center, soundVolume, Random.Range(0.9f, 1.1f));
    }

    /// <summary>The cover slides shut (a thud at the end). Does nothing if it is already closing or closed.</summary>
    public void Close()
    {
        Prepare();
        if (m_Target < 0.5f)
            return;
        m_Target = 0f;
        m_Shudder = 0f;
        if (m_Open > 0.02f)
            SnakeRoomSound.PlayGrind(Center, soundVolume * 0.8f, Random.Range(0.8f, 0.95f));
    }

    /// <summary>Shut at once, with no sound (a room reset happens while the screen is dark).</summary>
    public void SnapClosed()
    {
        Prepare();
        m_Open = 0f;
        m_Target = 0f;
        m_Shudder = 0f;
        m_RattleLeft = 0f;
        if (cover != null)
            cover.localPosition = m_ClosedPosition;
        if (hideWhenClosed)
            SetVisible(false);
    }

    /// <summary>A closed cover grinds quietly, but does not open: a trick, the snake comes from elsewhere. (Stage 4f: sound only, nothing is seen, so it does not give the place away.)</summary>
    public void Rattle(float seconds = 0.6f)
    {
        Prepare();
        if (m_Target > 0.5f || m_Open > 0.02f || m_RattleLeft > 0f)
            return;
        m_RattleLeft = Mathf.Max(0.1f, seconds);
        SnakeRoomSound.PlayGrind(Center, soundVolume * 0.45f, Random.Range(1.05f, 1.25f));
    }

    void Update()
    {
        if (cover == null)
            return;
        Prepare();
        float dt = Time.deltaTime;
        Vector3 shake = Vector3.zero;

        if (m_Target > 0.5f)
        {
            if (m_Shudder > 0f)
            {
                m_Shudder -= dt;
                shake = RandomShake(1f);
            }
            else if (m_Open < 1f)
            {
                m_Open = Mathf.Min(1f, m_Open + dt / Mathf.Max(0.1f, openSeconds));
                shake = RandomShake(0.35f * (1f - m_Open));       // a little trembling while it moves
            }
        }
        else if (m_Open > 0f)
        {
            m_Open = Mathf.Max(0f, m_Open - dt / Mathf.Max(0.1f, closeSeconds));
            if (m_Open <= 0f)
            {
                SnakeRoomSound.PlayThud(Center, soundVolume, Random.Range(0.9f, 1.1f));
                if (hideWhenClosed && m_Target < 0.5f)
                {
                    cover.localPosition = m_ClosedPosition;
                    SetVisible(false);                  // closed: nothing of it is left to see
                    return;
                }
            }
        }
        else if (m_RattleLeft > 0f)
        {
            m_RattleLeft -= dt;
            shake = RandomShake(0.8f);
        }

        // opening: fast start, soft end; closing: slow start, the cover drops into place
        float eased = m_Target > 0.5f ? 1f - (1f - m_Open) * (1f - m_Open) : m_Open * m_Open * (3f - 2f * m_Open);
        cover.localPosition = m_ClosedPosition + slide * eased + shake;
    }

    Vector3 RandomShake(float strength)
    {
        float a = shudderAmount * strength;
        return new Vector3(Random.Range(-a, a), Random.Range(-a, a), Random.Range(-a, a));
    }
}
