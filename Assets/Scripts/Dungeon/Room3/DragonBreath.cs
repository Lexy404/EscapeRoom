using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The dragon spirit's green fire (<see cref="ShadowSpirit"/> calls <see cref="Spit"/>): gouts of green flame fly
/// straight at where the player was, so a step aside is enough. One that reaches the player burns them
/// (<see cref="PlayerHealth"/>); wherever it lands, on the player's feet or on the bare floor, the fire keeps
/// burning there for a few seconds and hurts whoever stands in it. All drawn with two world-space particle systems,
/// plus one green room light that follows the newest fire.
/// </summary>
public class DragonBreath : MonoBehaviour
{
    [SerializeField] private Material glowMaterial;
    [SerializeField] private Material groundMaterial;
    [SerializeField] private Room3LocalLight fireLight;

    [Header("Flight")]
    [SerializeField] private float speed = 10f;
    [Tooltip("The gout hits the player when it passes this close to their body (m).")]
    [SerializeField] private float hitRadius = 0.5f;
    [SerializeField] private float maxSeconds = 4f;

    [Header("Burn")]
    [SerializeField] private float hitDamage = 25f;
    [Tooltip("Standing in the fire on the floor, per second.")]
    [SerializeField] private float burnPerSecond = 16f;
    [SerializeField] private float floorSeconds = 3f;
    [SerializeField] private float floorRadius = 1.1f;

    [Header("Sounds")]
    [SerializeField] private AudioClip spitClip;
    [SerializeField] private AudioClip impactClip;

    [Header("Colours")]
    [SerializeField] private Color core = new Color(0.75f, 1f, 0.55f);
    [SerializeField] private Color flame = new Color(0.12f, 0.95f, 0.3f);
    [SerializeField] private Color deep = new Color(0.02f, 0.45f, 0.12f);

    class Ball
    {
        public Vector3 pos, vel;
        public float age;
        public AudioSource audio;
    }

    class Patch
    {
        public Vector3 pos;
        public float age, emit;
        public Transform glow;
        public Material glowMat;
        public AudioSource audio;
    }

    readonly List<Ball> m_Balls = new List<Ball>();
    readonly List<Patch> m_Patches = new List<Patch>();
    readonly Stack<Patch> m_FreePatches = new Stack<Patch>();
    readonly Stack<AudioSource> m_FreeAudio = new Stack<AudioSource>();
    ParticleSystem m_Fire, m_Embers;
    Transform m_Room;
    Bounds m_Fly;
    float m_FloorY;
    static readonly int s_Color = Shader.PropertyToID("_Color");

    /// <summary>The hall: the room and the box (local) the fire may fly in; the floor is the room's y = 0.</summary>
    public void Setup(Transform room, Bounds fly)
    {
        m_Room = room;
        m_Fly = fly;
        m_Fly.Expand(new Vector3(1f, 2f, 1f));
        m_FloorY = 0f;
    }

    void Awake()
    {
        m_Fire = MakeParticles("GreenFire", 420);
        m_Embers = MakeParticles("GreenEmbers", 160);
    }

    ParticleSystem MakeParticles(string name, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true; // emission is off: only what Emit sends
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.startSpeed = 0f;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.25f)));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = glowMaterial;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    /// <summary>A gout of green fire from <paramref name="from"/> straight at <paramref name="at"/> (world).</summary>
    public void Spit(Vector3 from, Vector3 at)
    {
        var dir = at - from;
        if (dir.sqrMagnitude < 0.01f)
            dir = Vector3.down;
        var b = new Ball { pos = from, vel = dir.normalized * speed, audio = Audio(from) };
        if (spitClip != null)
            b.audio.PlayOneShot(spitClip, 1f);
        m_Balls.Add(b);
        // A flash of flame at the mouth.
        for (int i = 0; i < 22; i++)
            Puff(m_Fire, from + Random.insideUnitSphere * 0.25f, dir.normalized * Random.Range(1f, 4f) + Random.insideUnitSphere * 1.2f,
                Random.Range(0.25f, 0.55f), Random.Range(0.25f, 0.5f), Color.Lerp(flame, core, Random.value));
    }

    /// <summary>All fire out at once (the fight starts over).</summary>
    public void Clear()
    {
        StopAllCoroutines();
        foreach (var b in m_Balls)
            Release(b.audio);
        m_Balls.Clear();
        foreach (var p in m_Patches)
            Free(p);
        m_Patches.Clear();
        m_Fire.Clear();
        m_Embers.Clear();
        if (fireLight != null)
            fireLight.Target = 0f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var cam = Camera.main;
        var head = cam != null ? cam.transform.position : new Vector3(0f, -999f, 0f);
        var feet = m_Room != null ? m_Room.TransformPoint(new Vector3(0f, m_FloorY, 0f)).y : head.y - 1.6f;

        for (int i = m_Balls.Count - 1; i >= 0; i--)
        {
            var b = m_Balls[i];
            b.age += dt;
            var was = b.pos;
            b.pos += b.vel * dt;
            if (b.audio != null)
                b.audio.transform.position = b.pos;
            // The core and its trail.
            Puff(m_Fire, b.pos, Random.insideUnitSphere * 0.3f, Random.Range(0.55f, 0.75f), 0.09f, core);
            for (int k = 0; k < 2; k++)
                Puff(m_Fire, Vector3.Lerp(was, b.pos, Random.value) + Random.insideUnitSphere * 0.15f, -b.vel * 0.08f + Random.insideUnitSphere * 0.6f,
                    Random.Range(0.3f, 0.6f), Random.Range(0.25f, 0.55f), Color.Lerp(deep, flame, Random.value));
            if (Random.value < 0.5f)
                Puff(m_Embers, b.pos, Random.insideUnitSphere * 1.5f, Random.Range(0.05f, 0.1f), Random.Range(0.5f, 1f), core);
            if (fireLight != null && m_Patches.Count == 0)
            {
                fireLight.transform.position = b.pos;
                fireLight.Target = 1f;
            }

            bool hit = HitsPlayer(was, b.pos, head, feet);
            bool landed = b.pos.y <= feet + 0.05f;
            bool lost = b.age > maxSeconds || (m_Room != null && !m_Fly.Contains(m_Room.InverseTransformPoint(b.pos)));
            if (!hit && !landed && !lost)
                continue;
            if (hit && PlayerHealth.Instance != null)
                PlayerHealth.Instance.Hurt(hitDamage, PlayerHealth.Blow.Fire);
            // It burns on where it came down: under the player if it hit them, else where it reached the floor.
            var ground = hit ? new Vector3(head.x, feet, head.z) : landed ? Vector3.Lerp(was, b.pos, Mathf.InverseLerp(was.y, b.pos.y, feet)) : b.pos;
            ground.y = feet + 0.02f;
            Burst(hit ? b.pos : ground);
            StartPatch(ground);
            if (b.audio != null && impactClip != null)
                b.audio.PlayOneShot(impactClip, 1f);
            ReleaseLater(b.audio, 3f);
            m_Balls.RemoveAt(i);
        }

        for (int i = m_Patches.Count - 1; i >= 0; i--)
        {
            var p = m_Patches[i];
            p.age += dt;
            float life = Mathf.Clamp01(1f - (p.age - floorSeconds) / 0.8f); // burns, then dies down
            float rate = 38f * life;
            for (p.emit += dt * rate; p.emit >= 1f; p.emit -= 1f)
            {
                var r = Random.insideUnitCircle * floorRadius;
                var at = p.pos + new Vector3(r.x, 0.05f, r.y);
                float near = 1f - r.magnitude / floorRadius;
                Puff(m_Fire, at, new Vector3(0f, Random.Range(0.8f, 2.2f) * (0.5f + near), 0f) + Random.insideUnitSphere * 0.25f,
                    Random.Range(0.25f, 0.55f) * (0.6f + near), Random.Range(0.4f, 0.85f), Color.Lerp(deep, flame, Random.value * (0.5f + near)));
                if (Random.value < 0.12f)
                    Puff(m_Embers, at, new Vector3(0f, Random.Range(1.5f, 3f), 0f) + Random.insideUnitSphere * 0.5f, Random.Range(0.04f, 0.08f), Random.Range(0.8f, 1.5f), core);
            }
            if (p.glowMat != null)
                p.glowMat.SetColor(s_Color, flame * (0.55f * life * (0.85f + 0.15f * Mathf.Sin(p.age * 17f))));
            if (p.audio != null)
                p.audio.volume = 0.8f * life;
            // Standing in it.
            var d = new Vector2(head.x - p.pos.x, head.z - p.pos.z);
            if (life > 0.3f && d.magnitude < floorRadius + 0.1f && head.y - p.pos.y < 2.4f && PlayerHealth.Instance != null)
                PlayerHealth.Instance.Hurt(burnPerSecond * dt, PlayerHealth.Blow.Burning);
            if (fireLight != null && i == m_Patches.Count - 1)
            {
                fireLight.transform.position = p.pos + Vector3.up * 0.8f;
                fireLight.Target = life;
            }
            if (life <= 0f)
            {
                Free(p);
                m_Patches.RemoveAt(i);
            }
        }
        if (fireLight != null && m_Balls.Count == 0 && m_Patches.Count == 0)
            fireLight.Target = 0f;
    }

    bool HitsPlayer(Vector3 a, Vector3 b, Vector3 head, float feet)
    {
        // The body: a line from the head down to the knees.
        var top = head + Vector3.down * 0.1f;
        var bottom = new Vector3(head.x, Mathf.Min(head.y - 0.3f, feet + 0.5f), head.z);
        for (int s = 0; s <= 4; s++)
        {
            var p = Vector3.Lerp(a, b, s / 4f);
            var on = ClosestOnSegment(bottom, top, p);
            if ((p - on).sqrMagnitude < hitRadius * hitRadius)
                return true;
        }
        return false;
    }

    static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
        return a + ab * t;
    }

    void Burst(Vector3 at)
    {
        for (int i = 0; i < 45; i++)
            Puff(m_Fire, at + Random.insideUnitSphere * 0.3f, Vector3.Scale(Random.onUnitSphere, new Vector3(3.5f, 2.5f, 3.5f)) + Vector3.up * 1.2f,
                Random.Range(0.3f, 0.7f), Random.Range(0.3f, 0.7f), Color.Lerp(flame, core, Random.value * 0.7f));
        for (int i = 0; i < 25; i++)
            Puff(m_Embers, at, Random.onUnitSphere * Random.Range(2f, 5f) + Vector3.up * 2f, Random.Range(0.04f, 0.09f), Random.Range(0.6f, 1.3f), core);
    }

    void StartPatch(Vector3 at)
    {
        var p = m_FreePatches.Count > 0 ? m_FreePatches.Pop() : NewPatch();
        p.pos = at;
        p.age = 0f;
        p.emit = 0f;
        p.glow.gameObject.SetActive(true);
        p.glow.position = at + Vector3.up * 0.03f;
        p.glow.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
        p.audio = Audio(at);
        p.audio.clip = ProphecySounds.FireLoop();
        p.audio.loop = true;
        p.audio.volume = 0.8f;
        p.audio.Play();
        m_Patches.Add(p);
    }

    Patch NewPatch()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(go.GetComponent<Collider>());
        go.name = "FloorFire";
        go.transform.SetParent(transform, true);
        go.transform.localScale = Vector3.one * floorRadius * 2.6f;
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        var m = new Material(groundMaterial != null ? groundMaterial : glowMaterial);
        r.sharedMaterial = m;
        return new Patch { glow = go.transform, glowMat = m };
    }

    void Free(Patch p)
    {
        p.glow.gameObject.SetActive(false);
        if (p.audio != null)
        {
            p.audio.Stop();
            p.audio.loop = false;
            p.audio.clip = null;
            Release(p.audio);
            p.audio = null;
        }
        m_FreePatches.Push(p);
    }

    AudioSource Audio(Vector3 at)
    {
        AudioSource a;
        if (m_FreeAudio.Count > 0)
            a = m_FreeAudio.Pop();
        else
        {
            var go = new GameObject("FireVoice");
            go.transform.SetParent(transform, true);
            a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 2f;
            a.maxDistance = 30f;
            a.dopplerLevel = 0f;
        }
        a.transform.position = at;
        a.gameObject.SetActive(true);
        a.volume = 1f;
        return a;
    }

    void Release(AudioSource a)
    {
        if (a == null)
            return;
        a.Stop();
        m_FreeAudio.Push(a);
    }

    void ReleaseLater(AudioSource a, float seconds) => StartCoroutine(ReleaseAfter(a, seconds));

    System.Collections.IEnumerator ReleaseAfter(AudioSource a, float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (a != null && !m_FreeAudio.Contains(a))
            Release(a);
    }

    static void Puff(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color color)
    {
        ps.Emit(new ParticleSystem.EmitParams
        {
            position = at,
            velocity = velocity,
            startSize = size,
            startLifetime = life,
            startColor = color,
            rotation = Random.Range(0f, 360f),
            applyShapeToPosition = false
        }, 1);
    }
}
