using UnityEngine;

/// <summary>
/// Effect sounds of room 3, generated in code like <see cref="DungeonSounds"/>: the orbs' scream, glass, the melting
/// lock, fire and water. Each clip is made once and cached. The orbs' prophecies are real recorded Hebrew voices
/// (Assets/Audio/Dungeon/Room3), not generated here. Every component that plays one of these also has a clip field that wins.
/// </summary>
public static class ProphecySounds
{
    const int Rate = 22050;

    static AudioClip s_Scream, s_Shatter, s_Melt, s_Whoosh, s_Crackle, s_FireLoop, s_Water;

    static AudioClip Make(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Noise(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0xFFFFFF) / (float)0x800000 - 1f;
    }

    static void Normalize(float[] data, float peak)
    {
        float max = 1e-5f;
        foreach (var v in data)
            max = Mathf.Max(max, Mathf.Abs(v));
        float k = peak / max;
        for (int i = 0; i < data.Length; i++)
            data[i] *= k;
    }

    /// <summary>A shrill, inhuman scream: a wrong orb.</summary>
    public static AudioClip Scream()
    {
        if (s_Scream != null)
            return s_Scream;
        int n = (int)(1.3f * Rate);
        var data = new float[n];
        uint state = 98765u;
        float phase = 0f, phase2 = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float k = t / 1.3f;
            float f = Mathf.Lerp(700f, 1500f, Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.6f))) * (1f + 0.06f * Mathf.Sin(t * 2f * Mathf.PI * 11f));
            phase += f / Rate;
            phase2 += f * 1.51f / Rate;
            float saw = 2f * (phase - Mathf.Floor(phase)) - 1f;
            float saw2 = 2f * (phase2 - Mathf.Floor(phase2)) - 1f;
            float noise = Noise(ref state);
            lp += 0.35f * (noise - lp);
            float env = Mathf.Clamp01(t / 0.04f) * Mathf.Pow(1f - k, 0.7f);
            data[i] = (saw * 0.55f + saw2 * 0.3f + lp * 0.5f) * env;
        }
        Normalize(data, 0.85f);
        return s_Scream = Make("Prophecy_Scream", data);
    }

    /// <summary>Glass ringing and cracking.</summary>
    public static AudioClip Shatter()
    {
        if (s_Shatter != null)
            return s_Shatter;
        int n = (int)(0.9f * Rate);
        var data = new float[n];
        uint state = 4242u;
        var rnd = new System.Random(7);
        float[] freqs = new float[7];
        for (int j = 0; j < freqs.Length; j++)
            freqs[j] = 2200f + (float)rnd.NextDouble() * 4800f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float v = 0f;
            for (int j = 0; j < freqs.Length; j++)
                v += Mathf.Sin(2f * Mathf.PI * freqs[j] * t) * Mathf.Exp(-t * (6f + j * 2f)) / freqs.Length;
            v += Noise(ref state) * Mathf.Exp(-t * 30f) * 0.8f;
            data[i] = v;
        }
        Normalize(data, 0.7f);
        return s_Shatter = Make("Prophecy_Shatter", data);
    }

    /// <summary>Metal softening: a low groan under a sizzle.</summary>
    public static AudioClip Melt()
    {
        if (s_Melt != null)
            return s_Melt;
        int n = (int)(3.4f * Rate);
        var data = new float[n];
        uint state = 1357u;
        float lp = 0f, hp = 0f, phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float k = t / 3.4f;
            float x = Noise(ref state);
            lp += 0.01f * (x - lp);
            hp += 0.5f * (x - hp);
            phase += Mathf.Lerp(70f, 42f, k) / Rate;
            float groan = Mathf.Sin(2f * Mathf.PI * phase) * (0.6f + 0.4f * Mathf.Sin(t * 5f));
            float sizzle = (x - hp) * (0.3f + 0.7f * Mathf.PerlinNoise(t * 9f, 0.5f));
            float env = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((3.4f - t) / 0.8f);
            data[i] = (groan * 0.5f + lp * 6f + sizzle * 0.35f) * env;
        }
        Normalize(data, 0.8f);
        return s_Melt = Make("Prophecy_Melt", data);
    }

    /// <summary>A burst of flame leaving the wand.</summary>
    public static AudioClip FireWhoosh()
    {
        if (s_Whoosh != null)
            return s_Whoosh;
        int n = (int)(0.7f * Rate);
        var data = new float[n];
        uint state = 2468u;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float k = t / 0.7f;
            float cut = Mathf.Lerp(0.05f, 0.35f, Mathf.Sin(Mathf.PI * k));
            lp += cut * (Noise(ref state) - lp);
            data[i] = lp * Mathf.Clamp01(t / 0.03f) * Mathf.Pow(1f - k, 1.3f);
        }
        Normalize(data, 0.8f);
        return s_Whoosh = Make("Incendio_Whoosh", data);
    }

    static float[] Crackles(float seconds, int seed, float clicksPerSecond, float bed)
    {
        int n = (int)(seconds * Rate);
        var data = new float[n];
        uint state = (uint)seed | 1u;
        var rnd = new System.Random(seed);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            lp += 0.04f * (Noise(ref state) - lp);
            data[i] = lp * bed;
        }
        int clicks = (int)(seconds * clicksPerSecond);
        for (int c = 0; c < clicks; c++)
        {
            int at = rnd.Next(n);
            float amp = 0.2f + 0.8f * (float)rnd.NextDouble();
            int len = 60 + rnd.Next(240);
            for (int j = 0; j < len && at + j < n; j++)
                data[at + j] += Noise(ref state) * amp * Mathf.Exp(-j / (len * 0.25f));
        }
        return data;
    }

    /// <summary>Cobwebs catching fire.</summary>
    public static AudioClip FireCrackle()
    {
        if (s_Crackle != null)
            return s_Crackle;
        var data = Crackles(2.4f, 777, 40f, 6f);
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            data[i] *= Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((2.4f - t) / 0.7f);
        }
        Normalize(data, 0.8f);
        return s_Crackle = Make("Incendio_Crackle", data);
    }

    /// <summary>A brazier burning (loop).</summary>
    public static AudioClip FireLoop()
    {
        if (s_FireLoop != null)
            return s_FireLoop;
        var data = Crackles(4f, 999, 14f, 9f);
        int fade = Rate / 4, n = data.Length;
        for (int i = 0; i < fade; i++)
        {
            float k = (float)i / fade;
            data[i] = data[i] * k + data[n - fade + i] * (1f - k);
        }
        System.Array.Resize(ref data, n - fade);
        Normalize(data, 0.6f);
        return s_FireLoop = Make("Brazier_FireLoop", data);
    }

    /// <summary>A jet of water splashing.</summary>
    public static AudioClip Water()
    {
        if (s_Water != null)
            return s_Water;
        int n = (int)(0.9f * Rate);
        var data = new float[n];
        uint state = 3141u;
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float x = Noise(ref state);
            lp += 0.3f * (x - lp);
            lp2 += 0.02f * (x - lp2);
            float bubbles = Mathf.Sin(2f * Mathf.PI * (300f + 200f * Mathf.PerlinNoise(t * 30f, 0f)) * t) * 0.15f;
            data[i] = (lp - lp2 + bubbles) * Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 3f);
        }
        Normalize(data, 0.7f);
        return s_Water = Make("Aguamenti_Water", data);
    }
}
