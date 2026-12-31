using UnityEngine;

/// <summary>
/// A gob of web a spider spat: flies in a low arc to where the player's chest was when it left (about a second, so
/// they can step aside), trailing a thread. On the way it opens: the small gob unfolds into a round web, turning
/// slowly, flat towards where it flies. It carries on past the aim point until it hits something. Touching the
/// player = <see cref="SpiderSwarm.Webbed"/>.
/// </summary>
public class SpiderSpit : MonoBehaviour
{
    static readonly Vector3 s_Gravity = new Vector3(0f, -4f, 0f);
    static readonly RaycastHit[] s_Hits = new RaycastHit[8];
    static Mesh s_Quad;

    SpiderSwarm m_Swarm;
    Vector3 m_Velocity;
    float m_Life, m_Flight, m_WebSize, m_Spin, m_SpinSpeed;
    Transform m_Gob, m_Web;
    float m_GobSize;
    TrailRenderer m_Trail;

    public static SpiderSpit Launch(SpiderSwarm swarm, Material gobMaterial, Material webMaterial, Vector3 from, Vector3 target, float size)
    {
        var go = new GameObject("SpiderSpit");
        go.transform.SetParent(swarm.transform, true);
        go.transform.position = from;
        var spit = go.AddComponent<SpiderSpit>();
        spit.m_Swarm = swarm;

        var gob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(gob.GetComponent<Collider>());
        gob.transform.SetParent(go.transform, false);
        spit.m_GobSize = Mathf.Lerp(0.06f, 0.09f, Mathf.InverseLerp(0.5f, 1f, size)) * Mathf.Max(1f, size * 0.7f);
        gob.transform.localScale = Vector3.one * spit.m_GobSize;
        var r = gob.GetComponent<MeshRenderer>();
        r.sharedMaterial = gobMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        spit.m_Gob = gob.transform;

        var web = new GameObject("Web");
        web.transform.SetParent(go.transform, false);
        web.AddComponent<MeshFilter>().sharedMesh = Quad();
        var wr = web.AddComponent<MeshRenderer>();
        wr.sharedMaterial = webMaterial;
        wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        web.transform.localScale = Vector3.zero;
        spit.m_Web = web.transform;
        spit.m_WebSize = Mathf.Lerp(0.55f, 0.85f, Mathf.InverseLerp(0.5f, 1f, size)) * Mathf.Max(1f, size * 0.75f); // the queen's: wider
        spit.m_Spin = Random.Range(0f, 360f);
        spit.m_SpinSpeed = Random.Range(60f, 140f) * (Random.value < 0.5f ? -1f : 1f);

        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = gobMaterial;
        trail.time = 0.35f;
        trail.startWidth = 0.02f;
        trail.endWidth = 0.003f;
        trail.minVertexDistance = 0.05f;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.startColor = new Color(1f, 1f, 1f, 0.8f);
        trail.endColor = new Color(1f, 1f, 1f, 0f);
        spit.m_Trail = trail;

        // about a second in the air: a bit longer from far away, never faster than ~9 m/s
        var delta = target - from;
        float t = Mathf.Clamp(delta.magnitude / 7f, 0.75f, 1.25f);
        spit.m_Flight = t;
        spit.m_Velocity = delta / t - 0.5f * s_Gravity * t;
        return spit;
    }

    /// <summary>A unit quad facing +z, uv 0..1, white vertex colours (EscapeRoom/Glow multiplies by them).</summary>
    static Mesh Quad()
    {
        if (s_Quad != null)
            return s_Quad;
        s_Quad = new Mesh { name = "SpitWebQuad" };
        s_Quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
        s_Quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        s_Quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        s_Quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        s_Quad.RecalculateNormals();
        s_Quad.RecalculateBounds();
        return s_Quad;
    }

    /// <summary>How far the web has opened (0 = a gob, 1 = a full web).</summary>
    float Open => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.8f, m_Life / m_Flight));

    void Update()
    {
        float dt = Time.deltaTime;
        m_Life += dt;
        var pos = transform.position;
        var next = pos + m_Velocity * dt + 0.5f * s_Gravity * dt * dt;
        m_Velocity += s_Gravity * dt;

        // unfolding: the gob shrinks as the web spreads out of it, flat towards where it flies, turning
        float open = Open;
        m_Gob.localScale = Vector3.one * m_GobSize * (1f - open * 0.85f);
        m_Spin += m_SpinSpeed * dt;
        // a little wobble as it opens, like cloth catching the air
        float wobble = Mathf.Sin(m_Life * 17f) * 0.08f * open;
        m_Web.localScale = new Vector3(1f + wobble, 1f - wobble, 1f) * (m_WebSize * Mathf.Max(0.06f, open));
        if (m_Velocity.sqrMagnitude > 1e-4f)
            m_Web.rotation = Quaternion.LookRotation(m_Velocity.normalized) * Quaternion.Euler(0f, 0f, m_Spin);

        // the player: a capsule from the head down to the knees; the open web reaches a bit wider
        if (m_Swarm.PlayerTouches(next, 0.06f + 0.16f * open))
        {
            m_Swarm.Webbed(next, m_Velocity);
            End(next, false);
            return;
        }
        var step = next - pos;
        int n = Physics.RaycastNonAlloc(pos, step.normalized, s_Hits, step.magnitude, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        var hitAt = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            var h = s_Hits[i];
            if (h.distance >= best || h.collider.GetComponentInParent<Spider>() != null || m_Swarm.IsPlayer(h.collider))
                continue;
            best = h.distance;
            hitAt = h.point;
        }
        if (best < float.MaxValue)
        {
            End(hitAt, true);
            return;
        }
        transform.position = next;
        if (m_Life > 3f)
            Destroy(gameObject);
    }

    void End(Vector3 at, bool wall)
    {
        m_Swarm.SpitBurst(at, wall);
        if (m_Trail != null)
        {
            // the thread fades out where it is
            m_Trail.emitting = false;
            Destroy(m_Trail.gameObject, m_Trail.time);
            foreach (Transform child in transform)
                Destroy(child.gameObject);
            Destroy(this);
            return;
        }
        Destroy(gameObject);
    }
}
