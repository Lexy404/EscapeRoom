using UnityEngine;

/// <summary>
/// The light a room has of its own, so the player needs no Lumos to find their way: it shines from a line between two
/// points and breathes slowly. Burning torches may add warm, flickering pools of light on the walls. It counts only beyond the room's entrance; the room
/// before it keeps its own light (<see cref="RoomLighting.SetNext"/>).
/// </summary>
[ExecuteAlways]
public class RoomGlow : MonoBehaviour
{
    [Header("The line it shines from (local)")]
    [SerializeField] private Vector3 from;
    [SerializeField] private Vector3 to;
    [SerializeField] private float range = 6f;
    [SerializeField] private Color color = new Color(0.45f, 0.85f, 0.8f);
    [SerializeField] private float intensity = 0.4f;
    [Tooltip("How much it swells and fades, and how long one breath takes (s).")]
    [SerializeField, Range(0f, 0.5f)] private float breath = 0.12f;
    [SerializeField] private float breathSeconds = 7f;

    [Header("Entrance")]
    [Tooltip("Local z where this light begins...")]
    [SerializeField] private float entranceZ;
    [Tooltip("...and how many metres further in it has fully taken over.")]
    [SerializeField] private float blend = 1.2f;

    [Header("Torches: symmetrical about the middle (local)")]
    [SerializeField] private Vector3 middle;
    [Tooltip("One on a side wall and one on an end wall, from the middle; mirrored along x and z they are all of them.")]
    [SerializeField] private Vector3 sideTorch;
    [SerializeField] private Vector3 endTorch;
    [Tooltip("How far each lights the wall (m, 0 = no torches).")]
    [SerializeField] private float torchRange;
    [SerializeField] private Color torchColor = new Color(1f, 0.62f, 0.28f);
    [SerializeField] private float torchIntensity = 1f;
    [SerializeField, Range(0f, 1f)] private float fireVolume = 0.25f;

    [Header("Fungi and glowing moss: their light, baked")]
    [SerializeField] private Texture3D bakedGlow;
    [Tooltip("The box it fills (local).")]
    [SerializeField] private Bounds glowBox;
    [SerializeField] private float glowIntensity = 1f;

    void Awake()
    {
        if (!Application.isPlaying || torchRange <= 0f || fireVolume <= 0f)
            return;
        var fire = DungeonSounds.Fire(5f, 61);
        for (int i = 0; i < 8; i++)
        {
            var at = i < 4 ? sideTorch : endTorch;
            var go = new GameObject("FireSound");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = middle + new Vector3(i % 2 == 0 ? at.x : -at.x, at.y, i % 4 < 2 ? at.z : -at.z);
            var source = go.AddComponent<AudioSource>();
            source.clip = fire;
            source.loop = true;
            source.volume = fireVolume;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 0.6f;
            source.maxDistance = 5f;
            source.playOnAwake = true; // also each time the room wakes up again
            source.pitch = 0.9f + i * 0.03f; // not all in step
        }
    }

    void OnEnable() => Push();

    void Update() => Push();

    void OnDisable() => RoomLighting.NextOff();

    void Push()
    {
        float wave = Application.isPlaying ? Mathf.Sin(Time.time * 2f * Mathf.PI / Mathf.Max(0.1f, breathSeconds)) : 0f;
        RoomLighting.SetNext(transform.TransformPoint(from), transform.TransformPoint(to), range, color,
            intensity * (1f + breath * wave), new Plane(transform.forward, transform.TransformPoint(0f, 0f, entranceZ)), blend);
        if (bakedGlow != null)
        {
            float slow = Application.isPlaying ? 1f + 0.08f * Mathf.Sin(Time.time * 0.9f) : 1f;
            RoomLighting.SetNextGlow(bakedGlow, Matrix4x4.TRS(transform.TransformPoint(glowBox.min), transform.rotation, glowBox.size).inverse,
                glowIntensity * slow);
        }
        if (torchRange <= 0f)
            return;
        float flicker = Application.isPlaying
            ? 1f + 0.22f * (Mathf.PerlinNoise(Time.time * 2.4f, 0.4f) - 0.5f) + 0.12f * (Mathf.PerlinNoise(Time.time * 8f, 3.1f) - 0.5f) : 1f;
        RoomLighting.SetNextTorches(Matrix4x4.TRS(transform.TransformPoint(middle), transform.rotation, Vector3.one),
            sideTorch, endTorch, torchRange, torchColor, torchIntensity * flicker);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = color;
        Gizmos.DrawLine(from, to);
        Gizmos.color = torchColor;
        if (torchRange > 0f)
            for (int i = 0; i < 8; i++)
            {
                var at = i < 4 ? sideTorch : endTorch;
                Gizmos.DrawWireSphere(middle + new Vector3(i % 2 == 0 ? at.x : -at.x, at.y, i % 4 < 2 ? at.z : -at.z), 0.12f);
            }
    }
}
