using UnityEngine;

/// <summary>
/// Stage 6g (added to the room by itself when the game starts; no Unity menu to run, nothing is saved in the scene):
///  1. THE PEDESTAL NO LONGER HIDES THE SNAKE. The shield's pedestal stood at (0, 0.5), exactly on the line between the player's start
///     (0, -6.5) and the snake's final spot at the back wall (0, 6.8). It is slid sideways to (-2.6, 0.5), together with its decoration, its
///     glow and its light. The shield still flies to the pedestal's place point, so the puzzle is unchanged.
///  2. A VICTORY SOUND while the snake turns to stone: a bright rising "ta-da" with sparkling bells, made from maths (no audio file), played
///     about 0.8 s after the petrification starts. It plays by itself, so it does not depend on SnakeRoomAudio being in the room.
///  3. LESS WAITING between the lines at the bottom of the view and the tasks in the middle (shorter lines, shorter gaps).
///     They are still never on screen together (see SnakeRoomQuests: tasks wait for lines, lines wait for a task that is flying in).
/// </summary>
public class SnakeRoomStage6g : MonoBehaviour
{
    [Header("1. Pedestal")]
    [Tooltip("On = the pedestal is moved at the start of the game. Off = it stays in the middle.")]
    public bool movePedestal = true;
    [Tooltip("New place of the pedestal, in room coordinates (metres). The old place was X 0, Z 0.5. Try X = +2.6 for the other side.")]
    public float pedestalX = -2.6f;
    public float pedestalZ = 0.5f;

    [Header("2. Victory sound")]
    public bool victorySound = true;
    [Range(0f, 1f)] public float victoryVolume = 0.85f;
    [Tooltip("Seconds after the petrification starts.")]
    public float victoryDelay = 0.8f;

    [Header("3. Faster messages (values written into SnakeRoomQuests when the game starts)")]
    public bool fasterMessages = true;
    public float lineSeconds = 4.5f;            // before: 6
    public float pauseAfterLine = 0.12f;        // before: 0.7
    public float pauseAfterTick = 0.9f;         // before: 1.4
    public float snakeLineDelay = 1.4f;         // before: 2.2
    public float greenLineDelay = 1.0f;         // before: 2.0
    public float leviLineDelay = 0.8f;          // before: 1.5

    SnakeRoomController m_Room;
    AudioSource m_Source;
    AudioClip m_Clip;
    bool m_WasEnding;
    float m_PlayAt = -1f;

    void Start()
    {
        m_Room = GetComponent<SnakeRoomController>();
        if (m_Room == null)
        {
            enabled = false;
            return;
        }
        if (movePedestal)
            MovePedestal();
        if (fasterMessages)
            ApplyMessageTimes();
        if (victorySound)
        {
            m_Clip = SnakeRoomVictoryClip.Build();
            var go = new GameObject("SR_VictorySound");
            go.transform.SetParent(transform, false);
            m_Source = go.AddComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.loop = false;
            m_Source.spatialBlend = 0f;           // 2D: heard the same everywhere in the room, also in the headset
            m_Source.clip = m_Clip;
        }
    }

    // ---------------------------------------------------------------- 1. pedestal

    void MovePedestal()
    {
        Transform ped = Find("ShieldPedestal");
        if (ped == null)
        {
            Debug.LogWarning("[SnakeRoom 6g] ShieldPedestal was not found, so nothing was moved.");
            return;
        }
        Vector3 local = transform.InverseTransformPoint(ped.position);
        if (Mathf.Abs(local.x) > 0.4f || Mathf.Abs(local.z - 0.5f) > 0.4f)
        {
            Debug.Log("[SnakeRoom 6g] The pedestal is not at its old place (0, 0.5) (it is at " + local.x.ToString("0.0") + ", " + local.z.ToString("0.0") + "), so it is left alone.");
            return;
        }
        Vector3 deltaWorld = transform.TransformVector(new Vector3(pedestalX - local.x, 0f, pedestalZ - local.z));
        ped.position += deltaWorld;                     // its children (column, crown, serpents, place point) move with it
        int moved = 1;
        // the glow and the light of the "go to the pedestal" hint are separate objects (they sit under the room's decoration)
        foreach (string n in new[] { "PedestalGlow", "PedestalGuide" })
        {
            Transform t = Find(n);
            if (t != null && !t.IsChildOf(ped))
            {
                t.position += deltaWorld;
                moved++;
            }
        }
        Physics.SyncTransforms();
        Debug.Log("[SnakeRoom 6g] The pedestal moved from (0, 0.5) to (" + pedestalX.ToString("0.0") + ", " + pedestalZ.ToString("0.0") + ") (" + moved + " objects).");
    }

    // ---------------------------------------------------------------- 3. messages

    void ApplyMessageTimes()
    {
        var quests = GetComponentInChildren<SnakeRoomQuests>(true);
        if (quests == null)
        {
            Debug.Log("[SnakeRoom 6g] No SnakeRoomQuests in the room: the message times were not changed.");
            return;
        }
        quests.messageSeconds = lineSeconds;
        quests.pauseAfterMessage = pauseAfterLine;
        quests.pauseAfterTick = pauseAfterTick;
        quests.snakeMessageDelay = snakeLineDelay;
        quests.greenHintDelay = greenLineDelay;
        quests.leviHintDelay = leviLineDelay;
    }

    // ---------------------------------------------------------------- 2. victory sound

    void Update()
    {
        if (!victorySound || m_Source == null || m_Room == null || m_Room.basilisk == null)
            return;
        bool ending = m_Room.basilisk.IsEnding;
        if (ending && !m_WasEnding && m_Room.PlayerInside)
            m_PlayAt = Time.time + Mathf.Max(0f, victoryDelay);
        m_WasEnding = ending;
        if (m_PlayAt >= 0f && Time.time >= m_PlayAt)
        {
            m_PlayAt = -1f;
            m_Source.volume = victoryVolume;
            m_Source.Stop();
            m_Source.Play();
        }
        if (!ending && !m_Source.isPlaying)
            m_PlayAt = -1f;
    }

    Transform Find(string objectName)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == objectName)
                return t;
        return null;
    }

    // ---------------------------------------------------------------- boot: attach this to the room when the game starts

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        new GameObject("SnakeRoom6g_Boot").AddComponent<SnakeRoomStage6gBoot>();
    }
}

public class SnakeRoomStage6gBoot : MonoBehaviour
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
            if (room.GetComponent<SnakeRoomStage6g>() == null)
                room.gameObject.AddComponent<SnakeRoomStage6g>();
            Destroy(gameObject);
        }
        else if (m_GiveUp <= 0f)
        {
            Destroy(gameObject);
        }
    }
}

/// <summary>The victory piece, calculated sample by sample (about 4 seconds, mono, 32 kHz: small and quick to make).</summary>
public static class SnakeRoomVictoryClip
{
    const int Rate = 32000;
    const float TwoPi = 6.2831853f;

    public static AudioClip Build()
    {
        float seconds = 4.2f;
        int n = (int)(seconds * Rate);
        var d = new float[n];

        // 1. a bright rising arpeggio (D major): D5 F#5 A5 D6, then a high A5 to land on
        float[] arp = { 587.33f, 739.99f, 880f, 1174.66f, 1479.98f };
        float[] arpAt = { 0.00f, 0.13f, 0.26f, 0.39f, 0.60f };
        for (int k = 0; k < arp.Length; k++)
            Bell(d, arpAt[k], arp[k], 0.30f, 2.1f, 1.6f);

        // 2. a warm, wide chord that swells right after the arpeggio and rings out
        float[] chord = { 146.83f, 220f, 293.66f, 369.99f, 440f, 587.33f };
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float env = Mathf.Clamp01((t - 0.35f) / 0.25f) * Mathf.Exp(-(t - 0.35f) * 0.9f);
            if (env <= 0f) continue;
            float s = 0f;
            for (int k = 0; k < chord.Length; k++)
                s += Mathf.Sin(TwoPi * chord[k] * t) + 0.6f * Mathf.Sin(TwoPi * chord[k] * 1.004f * t);
            d[i] += s * env * 0.045f;
        }

        // 3. sparkles: small bells on a major pentatonic scale, thinning out
        var r = new System.Random(77);
        float[] scale = { 1174.66f, 1318.51f, 1479.98f, 1760f, 1975.53f, 2349.32f };
        for (int e = 0; e < 16; e++)
        {
            float at = 0.7f + 2.4f * Mathf.Pow((float)r.NextDouble(), 1.3f);
            float f = scale[r.Next(scale.Length)];
            Bell(d, at, f, 0.10f + 0.06f * (float)r.NextDouble(), 3.2f, 0.8f);
        }

        // 4. a soft echo, then normalise (peak 0.8) and fade the very end
        Echo(d, 0.23f, 0.28f);
        Echo(d, 0.47f, 0.16f);
        float peak = 0.0001f;
        for (int i = 0; i < n; i++)
            peak = Mathf.Max(peak, Mathf.Abs(d[i]));
        float g = 0.8f / peak;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            d[i] *= g * Mathf.Clamp01((seconds - t) / 0.5f);
        }
        var clip = AudioClip.Create("SR_Victory", n, 1, Rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    // one bell: a sine with two overtones and a fast attack
    static void Bell(float[] d, float at, float freq, float amp, float decay, float lengthSeconds)
    {
        int start = (int)(at * Rate);
        int len = (int)((lengthSeconds + 1.2f) * Rate);
        for (int i = 0; i < len && start + i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float e = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * decay);
            float s = Mathf.Sin(TwoPi * freq * t) + 0.35f * Mathf.Sin(TwoPi * freq * 2.01f * t) + 0.15f * Mathf.Sin(TwoPi * freq * 3.97f * t);
            d[start + i] += s * e * amp;
        }
    }

    static void Echo(float[] d, float delaySeconds, float gain)
    {
        int delay = (int)(delaySeconds * Rate);
        for (int i = d.Length - 1; i >= delay; i--)
            d[i] += d[i - delay] * gain;
    }
}
