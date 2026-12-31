using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// A spell book on a lectern: the reward of a room. Touch it with either hand or the wand (or hold the wand pointed at it from up close) and it
/// rises, opens, leafs through its pages and the spell's name writes itself in gold; then the player knows the
/// spell. Reusable: drop the prefab into a room, set the spell's id and the texts. If vines cover it, set
/// <see cref="snare"/>: pointing works only once they have let go; a touch always does, and they let go of it.
/// </summary>
public class SpellBook : MonoBehaviour
{
    [Tooltip("Id of the Spell component under PlayerWand (e.g. \"leviosa\").")]
    [SerializeField] private string spellId = "leviosa";
    [Tooltip("Shown after the spell is learned: how to use it. Empty = nothing.")]
    [TextArea]
    [SerializeField] private string hint = "";
    [Tooltip("Optional: vines that have to let go first.")]
    [SerializeField] private DevilsSnare snare;

    [Header("Using it")]
    [Tooltip("A hand or any part of the wand closer than this to the book = touching (m).")]
    [SerializeField] private float touchDistance = 0.1f;
    [SerializeField] private float pointDistance = 0.9f;
    [Tooltip("Pointing instead of touching: how exactly (degrees) and how long.")]
    [SerializeField] private float pointAngle = 8f;
    [SerializeField] private float pointSeconds = 1f;

    [Header("Movement")]
    [SerializeField] private Transform book;
    [Tooltip("Where the open book hovers.")]
    [SerializeField] private Transform hoverPoint;
    [SerializeField] private Transform body;
    [SerializeField] private Transform frontCover;
    [SerializeField] private Transform spine;
    [SerializeField] private MeshFilter leaves;
    [SerializeField] private float pageWidth = 0.3f;
    [SerializeField] private float pageHeight = 0.4f;
    [SerializeField] private int leafCount = 6;

    [Header("Look")]
    [SerializeField] private Renderer[] coverRenderers;
    [SerializeField] private Renderer[] pageRenderers;
    [SerializeField] private Color coverGlow = new Color(0.10f, 0.07f, 0.015f);
    [SerializeField] private Color pageGlow = new Color(0.10f, 0.075f, 0.04f);
    [Tooltip("Golden shine behind the open book.")]
    [SerializeField] private Renderer halo;
    [SerializeField] private ParticleSystem sparks;

    [Header("Texts: written letter by letter / fading in")]
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text[] texts;
    [SerializeField] private Renderer gesture;

    static readonly int s_SelfLight = Shader.PropertyToID("_SelfLight");
    static readonly int s_Color = Shader.PropertyToID("_Color");

    const int LeafSegments = 8;

    AudioSource m_Audio;
    AudioClip m_RiseClip, m_CoverClip, m_WritingClip;
    readonly AudioClip[] m_PageClips = new AudioClip[3];
    MaterialPropertyBlock m_Block;
    Mesh m_LeafMesh;
    Vector3[] m_LeafVertices, m_LeafNormals;
    float m_Pointing, m_Glow, m_PageGlow, m_Halo;
    Color m_HaloColor, m_GestureColor;
    bool m_Started, m_Free;
    PlayerHands m_Hands;

    /// <summary>It has been touched: opening, or already read.</summary>
    public bool IsOpen => m_Started;
    /// <summary>The player has learned the spell from this book.</summary>
    public bool IsLearned { get; private set; }
    public event System.Action Learned;

    /// <summary>It cannot be used yet, e.g. it is walled in (<see cref="HiddenBook"/>): touching and pointing do nothing.</summary>
    public bool Locked { get; set; }
    /// <summary>How much its cover glimmers while it is locked (0..1).</summary>
    public float LockedGlow { get; set; }
    /// <summary>It calls from afar until it is opened (e.g. fallen in the dark cave): its cover glimmers and its halo
    /// breathes, this strongly (0..1).</summary>
    public float Beckon { get; set; }

    /// <summary>Where the book rises to when it opens (its -Z side faces the reader). Movable before Open().</summary>
    public Transform HoverPoint => hoverPoint;
    /// <summary>A hand or the wand is on it.</summary>
    public bool IsTouchedNow => IsTouched(Wand.Instance != null ? Wand.Instance.Tip : null);

    void Awake()
    {
        m_Block = new MaterialPropertyBlock();
        m_Audio = GetComponent<AudioSource>();
        if (m_Audio == null)
            m_Audio = gameObject.AddComponent<AudioSource>();
        m_Audio.playOnAwake = false;
        m_Audio.spatialBlend = 1f;
        m_Audio.rolloffMode = AudioRolloffMode.Linear;
        m_Audio.minDistance = 1f;
        m_Audio.maxDistance = 14f;
        // Made now, not when the book opens: generating them takes a moment.
        m_RiseClip = DungeonSounds.BookRise();
        m_CoverClip = DungeonSounds.PageTurn(1, 0.6f);
        m_WritingClip = DungeonSounds.GoldWriting();
        for (int i = 0; i < m_PageClips.Length; i++)
            m_PageClips[i] = DungeonSounds.PageTurn(2 + i, 0.38f);

        m_HaloColor = halo != null ? halo.sharedMaterial.GetColor(s_Color) : Color.black;
        m_GestureColor = gesture != null ? gesture.sharedMaterial.GetColor(s_Color) : Color.black;
        BuildLeaves();
        Pose(0f);
        SetTexts(0f, 0f);
        SetGlow();
    }

    void OnDestroy()
    {
        if (m_LeafMesh != null)
            Destroy(m_LeafMesh);
    }

    void Update()
    {
        if (!m_Started && Locked)
            m_Glow = Mathf.MoveTowards(m_Glow, LockedGlow, Time.deltaTime * 1.5f);
        else if (!m_Started)
            WaitForWand();
        SetGlow();
    }

    void WaitForWand()
    {
        var tip = Wand.Instance != null ? Wand.Instance.Tip : null;
        if (IsTouched(tip))
        {
            Open();
            return;
        }
        // Once they have let go, the book stays free until they have really grown back: from up close the narrow beam
        // no longer holds all of them.
        m_Free = snare == null || snare.Coverage < (m_Free ? 0.6f : 0.15f);
        float hintGlow = 0f;
        if (m_Free && tip != null)
        {
            var toBook = book.position - tip.position;
            float distance = toBook.magnitude;
            if (distance < pointDistance)
            {
                hintGlow = 0.35f + 0.15f * Mathf.Sin(Time.time * 2.5f);
                bool pointing = Vector3.Angle(tip.forward, toBook) < pointAngle;
                m_Pointing = Mathf.MoveTowards(m_Pointing, pointing ? 1f : 0f, Time.deltaTime / pointSeconds);
                if (m_Pointing >= 1f)
                {
                    Open();
                    return;
                }
            }
        }
        else
        {
            m_Pointing = 0f;
        }
        if (Beckon > 0f)
        {
            float breath = 0.75f + 0.25f * Mathf.Sin(Time.time * 1.9f);
            hintGlow = Mathf.Max(hintGlow, Beckon * 0.55f * breath);
            m_Halo = Mathf.MoveTowards(m_Halo, Beckon * 0.6f * breath, Time.deltaTime);
        }
        m_Glow = Mathf.MoveTowards(m_Glow, Mathf.Max(hintGlow, m_Pointing), Time.deltaTime * 1.5f);
    }

    /// <summary>Either hand, from the wrist to the fingertips, or the wand along its whole length.</summary>
    bool IsTouched(Transform tip)
    {
        if (m_Hands == null)
            m_Hands = FindAnyObjectByType<PlayerHands>();
        if (m_Hands != null && (TouchedByHand(m_Hands.LeftController) || TouchedByHand(m_Hands.RightController)))
            return true;
        return tip != null && TouchedAlong(tip.position, tip.position - tip.forward * 0.3f);
    }

    // In the controller's space the hand lies along its Z axis, a little under it.
    bool TouchedByHand(Transform controller) => controller != null
        && TouchedAlong(controller.TransformPoint(0f, -0.02f, -0.11f), controller.TransformPoint(0f, -0.02f, 0.07f));

    bool TouchedAlong(Vector3 from, Vector3 to)
    {
        const int steps = 6;
        for (int i = 0; i <= steps; i++)
            if (TouchedBy(Vector3.Lerp(from, to, i / (float)steps)))
                return true;
        return false;
    }

    bool TouchedBy(Vector3 point)
    {
        // Distance to the closed book, a flat box around its middle.
        var p = book.InverseTransformPoint(point);
        var outside = new Vector3(Mathf.Max(0f, Mathf.Abs(p.x) - pageWidth * 0.5f), Mathf.Max(0f, Mathf.Abs(p.y - 0.03f) - 0.03f),
            Mathf.Max(0f, Mathf.Abs(p.z) - pageHeight * 0.5f));
        return outside.magnitude < touchDistance;
    }

    /// <summary>Skipping the room: the spell is known at once, without the book's show.</summary>
    public void LearnNow()
    {
        if (IsLearned)
            return;
        m_Started = true;
        if (snare != null)
            snare.Withdraw();
        IsLearned = true;
        if (Wand.Instance != null)
            Wand.Instance.UnlockSpell(spellId, announce: false);
        Learned?.Invoke();
    }

    /// <summary>Opens the book and teaches the spell.</summary>
    public void Open()
    {
        if (m_Started)
            return;
        m_Started = true;
        if (snare != null)
            snare.Withdraw();
        StartCoroutine(OpenRoutine());
    }

    IEnumerator OpenRoutine()
    {
        var wand = Wand.Instance;
        if (wand != null)
            wand.Haptic(0.5f, 0.15f);
        m_Audio.PlayOneShot(m_RiseClip, 0.8f);
        if (sparks != null)
            sparks.Play();

        // 1. Rises off the lectern, still closed.
        var fromPosition = book.localPosition;
        var fromRotation = book.localRotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.8f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            book.localPosition = Vector3.Lerp(fromPosition, hoverPoint.localPosition, k)
                + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.05f);
            book.localRotation = Quaternion.Slerp(fromRotation, hoverPoint.localRotation, k);
            m_Glow = Mathf.Max(m_Glow, k);
            m_Halo = k * 0.5f;
            yield return null;
        }
        StartCoroutine(Hover());

        // 2. The cover swings open.
        m_Audio.PlayOneShot(m_CoverClip, 0.7f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
        {
            Pose(Mathf.SmoothStep(0f, 1f, t));
            m_PageGlow = t;
            m_Halo = 0.5f + 0.5f * t;
            yield return null;
        }
        Pose(1f);

        // 3. The pages turn by themselves, faster and then slower.
        const float leafSeconds = 0.75f, leafGap = 0.28f;
        leaves.gameObject.SetActive(true);
        float total = leafSeconds + leafGap * (leafCount - 1);
        int sounded = 0;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            while (sounded < leafCount && t >= sounded * leafGap + leafSeconds * 0.2f)
                m_Audio.PlayOneShot(m_PageClips[sounded++ % m_PageClips.Length], 0.55f);
            BendLeaves(t, leafSeconds, leafGap);
            yield return null;
        }
        leaves.gameObject.SetActive(false);

        // 4. The name writes itself in gold.
        m_Audio.PlayOneShot(m_WritingClip, 0.8f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.9f)
        {
            SetTexts(t, 0f);
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            SetTexts(1f, t);
            yield return null;
        }
        SetTexts(1f, 1f);
        yield return new WaitForSeconds(0.8f);

        IsLearned = true;
        if (wand != null)
            wand.UnlockSpell(spellId);
        if (!string.IsNullOrEmpty(hint) && GameHUD.Instance != null)
            GameHUD.Instance.ShowMessage(hint);
        if (sparks != null)
            sparks.Stop();
        Learned?.Invoke();
    }

    /// <summary>Hovers gently and turns a little towards the reader.</summary>
    IEnumerator Hover()
    {
        float time = 0f, yaw = 0f;
        while (true)
        {
            time += Time.deltaTime;
            var cam = Camera.main;
            if (cam != null)
            {
                // hoverPoint's -Y looks away from the reader; its Z runs up the page.
                var local = hoverPoint.parent.InverseTransformPoint(cam.transform.position) - hoverPoint.localPosition;
                var facing = hoverPoint.localRotation * Vector3.up;
                float wanted = Vector2.SignedAngle(new Vector2(local.x, local.z), new Vector2(facing.x, facing.z));
                yaw = Mathf.Lerp(yaw, Mathf.Clamp(wanted, -35f, 35f), Time.deltaTime * 1.5f);
            }
            book.localPosition = hoverPoint.localPosition + Vector3.up * (Mathf.Sin(time * 1.1f) * 0.008f);
            book.localRotation = Quaternion.Euler(0f, yaw, 0f) * hoverPoint.localRotation;
            yield return null;
        }
    }

    // ---------------------------------------------------------------- pose and look

    /// <summary>0 = closed, 1 = open. A Hebrew book: the spine is on the right and the cover opens to the right.</summary>
    void Pose(float open)
    {
        float angle = 180f * (1f - open);
        frontCover.localRotation = Quaternion.Euler(0f, 0f, angle);
        // The spine lies under the open book and closes up against its side.
        spine.localRotation = Quaternion.Euler(0f, 0f, angle * 0.5f);
        float hinge = frontCover.localPosition.y;
        spine.localPosition = new Vector3(0f, hinge, 0f) + spine.localRotation * Vector3.down * Mathf.Lerp(0.002f, hinge + 0.001f, open);
        body.localPosition = new Vector3(pageWidth * 0.5f * (1f - open), body.localPosition.y, body.localPosition.z);
    }

    void SetTexts(float titleShown, float textShown)
    {
        if (title != null)
        {
            // No maxVisibleCharacters = 0 surprises while inactive: switch the object instead.
            title.gameObject.SetActive(titleShown > 0f);
            title.maxVisibleCharacters = titleShown >= 1f ? int.MaxValue : Mathf.CeilToInt(titleShown * title.text.Length);
        }
        foreach (var text in texts)
        {
            text.gameObject.SetActive(textShown > 0f);
            text.alpha = textShown;
        }
        if (gesture != null)
        {
            gesture.enabled = textShown > 0f;
            m_Block.Clear();
            m_Block.SetColor(s_Color, m_GestureColor * textShown);
            gesture.SetPropertyBlock(m_Block);
        }
    }

    void SetGlow()
    {
        Tint(coverRenderers, s_SelfLight, coverGlow * m_Glow);
        Tint(pageRenderers, s_SelfLight, pageGlow * m_PageGlow);
        if (halo != null)
        {
            halo.enabled = m_Halo > 0.001f;
            m_Block.Clear();
            m_Block.SetColor(s_Color, m_HaloColor * (m_Halo * (0.9f + 0.1f * Mathf.Sin(Time.time * 1.7f))));
            halo.SetPropertyBlock(m_Block);
        }
    }

    void Tint(Renderer[] renderers, int property, Color color)
    {
        m_Block.Clear();
        m_Block.SetColor(property, color);
        foreach (var r in renderers)
            r.SetPropertyBlock(m_Block);
    }

    // ---------------------------------------------------------------- turning pages

    void BuildLeaves()
    {
        int row = LeafSegments + 1;
        m_LeafVertices = new Vector3[leafCount * row * 4];
        m_LeafNormals = new Vector3[m_LeafVertices.Length];
        var uvs = new Vector2[m_LeafVertices.Length];
        var triangles = new int[leafCount * LeafSegments * 12];
        int t = 0;
        for (int l = 0; l < leafCount; l++)
        {
            int o = l * row * 4;
            for (int i = 0; i < row; i++)
                for (int side = 0; side < 2; side++)
                    for (int e = 0; e < 2; e++)
                        uvs[o + side * row * 2 + i * 2 + e] = new Vector2(i / (float)LeafSegments, e);
            for (int i = 0; i < LeafSegments; i++)
            {
                int a = o + i * 2, b = o + row * 2 + i * 2;
                triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = a + 2;
                triangles[t++] = a + 1; triangles[t++] = a + 3; triangles[t++] = a + 2;
                triangles[t++] = b; triangles[t++] = b + 2; triangles[t++] = b + 1;
                triangles[t++] = b + 1; triangles[t++] = b + 2; triangles[t++] = b + 3;
            }
        }
        BendVertices(0f, 1f, 0f);
        m_LeafMesh = new Mesh { name = "BookLeaves" };
        m_LeafMesh.MarkDynamic();
        m_LeafMesh.vertices = m_LeafVertices;
        m_LeafMesh.normals = m_LeafNormals;
        m_LeafMesh.uv = uvs;
        m_LeafMesh.triangles = triangles;
        m_LeafMesh.bounds = new Bounds(new Vector3(0f, pageWidth * 0.5f, 0f), new Vector3(pageWidth * 2.2f, pageWidth * 1.2f, pageHeight * 1.1f));
        leaves.sharedMesh = m_LeafMesh;
        leaves.gameObject.SetActive(false);
    }

    void BendLeaves(float time, float seconds, float gap)
    {
        BendVertices(time, seconds, gap);
        m_LeafMesh.vertices = m_LeafVertices;
        m_LeafMesh.normals = m_LeafNormals;
    }

    /// <summary>Every leaf goes from the left page over to the right one; its free edge lags behind, so it bends.</summary>
    void BendVertices(float time, float seconds, float gap)
    {
        int row = LeafSegments + 1;
        float step = pageWidth * 0.97f / LeafSegments;
        for (int l = 0; l < leafCount; l++)
        {
            float progress = Mathf.Clamp01((time - l * gap) / seconds);
            // Stacked a hair apart, in reversed order on the other side.
            float stack = 0.0015f + 0.0006f * Mathf.Lerp(leafCount - l, l, progress);
            var p = new Vector3(0f, stack, 0f);
            int o = l * row * 4;
            for (int i = 0; i < row; i++)
            {
                float u = i / (float)LeafSegments;
                float angle = Mathf.PI * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 1.45f - u * 0.45f)));
                var dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                if (i > 0)
                    p += dir * step;
                p.y = Mathf.Max(p.y, stack);
                var normal = new Vector3(-dir.y, dir.x, 0f);
                for (int e = 0; e < 2; e++)
                {
                    var v = p + Vector3.forward * ((e - 0.5f) * pageHeight * 0.97f);
                    m_LeafVertices[o + i * 2 + e] = v;
                    m_LeafNormals[o + i * 2 + e] = normal;
                    m_LeafVertices[o + row * 2 + i * 2 + e] = v;
                    m_LeafNormals[o + row * 2 + i * 2 + e] = -normal;
                }
            }
        }
    }
}
