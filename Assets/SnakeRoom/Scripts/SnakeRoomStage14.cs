using System.Reflection;
using UnityEngine;

/// <summary>
/// Stage 14 (added to the room by itself when the game starts; no menu, nothing saved in the scene):
///  * the snake comes out of the CEILING and FLOOR much more often (a saved scene value is overridden here);
///  * the Leviosa label on the spell wheel is shortened to "לביוסה" (like the partner's wheel);
///  * the Glacius book moves away from the middle of the exit gate (to its side, a little in front of the wall), is raised a little,
///    and gets a soft light so its cover is visible in the headset.
/// Every part has its own switch. Nothing here is saved to the scene.
/// </summary>
public class SnakeRoomStage14 : MonoBehaviour
{
    [Header("Snake openings")]
    public bool moreVerticalOpenings = true;
    [Range(0f, 0.5f)] public float ceilingChance = 0.35f;
    [Range(0f, 0.5f)] public float floorChance = 0.35f;

    [Header("Spell wheel")]
    public bool shortLeviosaName = true;
    public string leviosaLabel = "לביוסה";

    [Header("Glacius book")]
    public bool moveBook = true;
    [Tooltip("Metres in front of the gate wall (into the room).")]
    public float bookFromWall = 1.6f;
    [Tooltip("Metres to the side of the gate's centre (the gate opening is about 3 m wide, so the book never blocks it).")]
    public float bookSideOffset = 2.6f;
    [Tooltip("Metres the book is lifted (it was a little low).")]
    public float bookRaise = 0.3f;
    public bool bookLight = false;
    public Color bookLightColor = new Color(0.75f, 0.9f, 1f);
    public float bookLightIntensity = 2f;
    public float bookLightRange = 3.5f;

    SnakeRoomController m_Room;
    bool m_BookDone;
    float m_NextLabel;
    int m_LabelTries;

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room == null)
        {
            enabled = false;
            return;
        }
        if (moreVerticalOpenings && m_Room.basilisk != null)
        {
            m_Room.basilisk.ceilingChance = ceilingChance;
            m_Room.basilisk.floorChance = floorChance;
        }
        if (m_Room.basilisk != null)
        {
            var b = m_Room.basilisk;      // stage 15: the body bends away from the line of sight to the eyes more readily
            b.keepEyesVisible = true;
            b.eyeClearMargin = 0.25f;
            b.eyeClearSegments = 12;
            b.eyeClearMaxShift = 1.6f;
            b.eyeClearSpeed = 4.5f;
        }
        if (moveBook)
            MoveBook();
    }

    float m_LastY = float.NaN, m_NextProbeLog;

    // Stage 16: if the player's rig jumps up or down by more than 4 cm in one frame (the step felt at the exit), say where and what is below.
    void StepProbe()
    {
        var cam = Camera.main;
        if (cam == null)
            return;
        Transform root = cam.transform.root;
        float y = root.position.y;
        if (!float.IsNaN(m_LastY) && Mathf.Abs(y - m_LastY) > 0.04f && Mathf.Abs(y - m_LastY) < 0.6f && Time.unscaledTime >= m_NextProbeLog)
        {
            m_NextProbeLog = Time.unscaledTime + 1f;
            string under = "nothing";
            var hits = Physics.RaycastAll(cam.transform.position, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(root)) continue;            // the player's own body is not the floor
                under = hit.collider.name + " (top at y " + hit.point.y.ToString("0.000") + ")";
                break;
            }
            Vector3 lp = m_Room.transform.InverseTransformPoint(cam.transform.position);
            Debug.Log("[SnakeRoom 16] The player's height changed by " + (y - m_LastY).ToString("0.000") + " m at room position (" + lp.x.ToString("0.00") + ", " + lp.z.ToString("0.00") + "). Under the head: " + under + ".");
        }
        m_LastY = y;
    }

    void Update()
    {
        StepProbe();
        if (shortLeviosaName && m_LabelTries < 30 && Time.unscaledTime >= m_NextLabel)
        {
            m_NextLabel = Time.unscaledTime + 1f;
            m_LabelTries++;
            RenameLeviosa();
        }
    }

    void RenameLeviosa()
    {
        var wand = Wand.Instance;
        if (wand == null)
            return;
        var spell = wand.FindSpell("leviosa");
        if (spell == null)
            return;
        if (spell.MenuName != spell.DisplayName)      // the team's own wand already has a short name for the wheel: nothing to change (and no side effect on their messages)
        {
            m_LabelTries = 30;
            return;
        }
        var t = spell.GetType();
        const BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        for (var c = t; c != null && c != typeof(object); c = c.BaseType)
        {
            var field = c.GetField("displayName", f);
            if (field != null && field.FieldType == typeof(string))
            {
                if ((string)field.GetValue(spell) != leviosaLabel)
                {
                    field.SetValue(spell, leviosaLabel);
                    Debug.Log("[SnakeRoom 14] Leviosa label on the wheel set to \"" + leviosaLabel + "\".");
                }
                m_LabelTries = 30;
                return;
            }
            var prop = c.GetProperty("displayName", f);
            if (prop != null && prop.PropertyType == typeof(string) && prop.CanWrite)
            {
                prop.SetValue(spell, leviosaLabel);
                m_LabelTries = 30;
                return;
            }
        }
    }

    Transform m_Stand;

    void MoveBook()
    {
        if (m_BookDone || m_Room.book == null || m_Room.gate == null)
            return;
        m_BookDone = true;
        var room = m_Room.transform;
        Vector3 centre = room.position + Vector3.up * m_Room.roomCenterHeight;
        // the gate's wall: the room's own axis that points at the gate
        Vector3 local = room.InverseTransformDirection(m_Room.gate.position - centre);
        local.y = 0f;
        Vector3 outLocal = Mathf.Abs(local.x) > Mathf.Abs(local.z) ? new Vector3(Mathf.Sign(local.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(local.z));
        Vector3 inward = -room.TransformDirection(outLocal).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, inward).normalized;
        Vector3 sideLocal = room.InverseTransformDirection(side);

        // the side that has more floor
        Vector3 baseP = m_Room.gate.position + inward * bookFromWall;
        float best = float.MaxValue;
        Vector3 pick = baseP;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 cand = baseP + side * (s * bookSideOffset);
            Vector3 lc = room.InverseTransformPoint(cand);
            float edge = Mathf.Abs(lc.x * Mathf.Abs(sideLocal.x) + lc.z * Mathf.Abs(sideLocal.z));     // distance from the room's middle along the wall
            if (edge < best) { best = edge; pick = cand; }
        }
        pick.y = m_Room.book.position.y + bookRaise;
        Vector3 delta = pick - m_Room.book.position;
        m_Room.book.position = pick;
        if (m_Room.spellBook != null && !m_Room.spellBook.transform.IsChildOf(m_Room.book) && m_Room.spellBook.transform != m_Room.book)
            m_Room.spellBook.transform.position += delta;

        if (bookLight)
        {
            var go = new GameObject("BookGlow");
            go.transform.SetParent(m_Room.book, false);
            go.transform.position = m_Room.book.position + Vector3.up * 0.6f + inward * 0.3f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = bookLightColor;
            l.intensity = bookLightIntensity;
            l.range = bookLightRange;
            l.shadows = LightShadows.None;
        }
        // The OLD stand ("BookStand", a stone column with a collider about 0.9 m high) stayed where the book used to be: the player walked
        // into it and the headset was lifted 0.5 m (the "jump" before the exit corridor). It moves together with the book now.
        m_Stand = null;
        foreach (var t in m_Room.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "BookStand" && !t.IsChildOf(m_Room.book) && t != m_Room.book)
            {
                Vector3 flat = new Vector3(delta.x, 0f, delta.z);
                t.position += flat;
                m_Stand = t;
            }
        }
        BrightenBook();
        Debug.Log("[SnakeRoom 14] The book moved " + delta.magnitude.ToString("0.0") + " m (away from the gate's middle, raised " + bookRaise.ToString("0.00") + " m), with a soft light.");
    }

    // The book and its stand were pitch black: their shader takes light from the wand/lights, and the Quest has no extra lights.
    // So we give every part an always-lit material (SnakeRoom/Baked) that keeps the original picture and colour.
    void BrightenBook()
    {
        var sh = Shader.Find("SnakeRoom/Baked");
        if (sh == null) { Debug.LogWarning("[SnakeRoom 14] Shader SnakeRoom/Baked is missing; the book stays as it was."); return; }
        var roots = new System.Collections.Generic.List<Transform>();
        if (m_Room.book != null) roots.Add(m_Room.book);
        if (m_Room.spellBook != null) roots.Add(m_Room.spellBook.transform);
        if (m_Stand != null) roots.Add(m_Stand);
        int n = 0;
        foreach (var root in roots)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SpriteRenderer) continue;
                var old = r.sharedMaterials;
                var neu = new Material[old.Length];
                for (int i = 0; i < old.Length; i++)
                {
                    var o = old[i];
                    if (o == null || o.shader == sh || (o.shader != null && o.shader.name.Contains("Particles")))
                    { neu[i] = o; continue; }
                    // see-through parts (the dark glow behind the open book, halos, sparkles) must stay as they were: the replacement is opaque
                    if (o.renderQueue >= 2450 || o.GetTag("RenderType", false, "Opaque") != "Opaque" || (o.HasProperty("_Surface") && o.GetFloat("_Surface") > 0.5f))
                    { neu[i] = o; continue; }
                    var m = new Material(sh);
                    m.name = "BookBright";
                    Texture tex = null;
                    if (o.HasProperty("_BaseMap")) tex = o.GetTexture("_BaseMap");
                    if (tex == null && o.HasProperty("_MainTex")) tex = o.GetTexture("_MainTex");
                    Color c = Color.white;
                    if (o.HasProperty("_BaseColor")) c = o.GetColor("_BaseColor");
                    else if (o.HasProperty("_Color")) c = o.GetColor("_Color");
                    if (tex != null) m.SetTexture("_BaseMap", tex);
                    float lum = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
                    if (tex == null && lum < 0.18f) c = new Color(0.42f, 0.27f, 0.15f, 1f);     // dark wood instead of black
                    c.a = 1f;
                    m.SetColor("_BaseColor", c);
                    m.SetFloat("_Ambient", 0.85f);
                    m.SetFloat("_Diffuse", 0.35f);
                    neu[i] = m;
                    n++;
                }
                r.sharedMaterials = neu;
            }
        }
        Debug.Log("[SnakeRoom 14] Book and stand: " + n + " materials replaced with always-lit ones.");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        new GameObject("SnakeRoom14_Boot").AddComponent<SnakeRoomStage14Boot>();
    }
}

public class SnakeRoomStage14Boot : MonoBehaviour
{
    float m_Next;
    float m_GiveUp = 180f;

    void Update()
    {
        if (Time.unscaledTime < m_Next) return;
        m_Next = Time.unscaledTime + 0.5f;
        m_GiveUp -= 0.5f;
        var room = Object.FindFirstObjectByType<SnakeRoomController>(FindObjectsInactive.Include);
        if (room != null)
        {
            if (room.GetComponent<SnakeRoomStage14>() == null)
                room.gameObject.AddComponent<SnakeRoomStage14>();
            Destroy(gameObject);
        }
        else if (m_GiveUp <= 0f)
        {
            Destroy(gameObject);
        }
    }
}
