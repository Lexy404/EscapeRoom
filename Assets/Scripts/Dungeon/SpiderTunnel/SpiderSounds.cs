using UnityEngine;

/// <summary>Procedural sounds of the spider tunnel (mono, generated once), like DungeonSounds: no audio files.</summary>
public static class SpiderSounds
{
    const int Rate = 32000;
    static AudioClip[] s_Burst = new AudioClip[3];

    /// <summary>
    /// An egg bursting: the membrane tearing (a short dry rip), a fat wet splat, then slime dripping and bubbling
    /// with a few sticky pops. Three variants.
    /// </summary>
    public static AudioClip EggBurst(int variant)
    {
        variant = Mathf.Abs(variant) % s_Burst.Length;
        if (s_Burst[variant] != null)
            return s_Burst[variant];
        var rng = new System.Random(310 + variant * 17);
        float len = 1.7f;
        var data = new float[(int)(len * Rate)];
        float R() => (float)rng.NextDouble() * 2f - 1f;

        // 1. the tear: crackly noise, 60 ms, band-passed
        float lp = 0f, hp = 0f;
        for (int i = 0; i < (int)(0.07f * Rate); i++)
        {
            float t = (float)i / Rate;
            float x = R() * (rng.NextDouble() < 0.25 ? 1f : 0.25f);
            lp += (x - lp) * 0.35f;
            hp += (lp - hp) * 0.05f;
            data[i] += (lp - hp) * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 30f) * 0.8f;
        }

        // 2. the splat: low thump with a quickly closing low-pass on noise
        int s0 = (int)(0.035f * Rate);
        float body = 0f; double ph = 0;
        for (int i = 0; i < (int)(0.45f * Rate) && s0 + i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float cut = Mathf.Lerp(0.6f, 0.02f, Mathf.Clamp01(t / 0.18f));
            body += (R() - body) * cut;
            ph += 2.0 * Mathf.PI * Mathf.Lerp(120f, 55f, Mathf.Clamp01(t / 0.12f)) / Rate;
            data[s0 + i] += (body * 1.6f + (float)System.Math.Sin(ph) * 0.9f) * Mathf.Exp(-t * 9f);
        }

        // 3. slime: wet pops (falling-pitch blips) scattered over a second
        for (int p = 0; p < 9; p++)
        {
            int start = (int)((0.12f + (float)rng.NextDouble() * 1.2f) * Rate);
            float f0 = 260f + (float)rng.NextDouble() * 520f, amp = 0.15f + (float)rng.NextDouble() * 0.35f;
            amp *= Mathf.Exp(-(start / (float)Rate) * 1.2f);
            double q = 0;
            for (int i = 0; i < (int)(0.05f * Rate) && start + i < data.Length; i++)
            {
                float t = (float)i / Rate;
                q += 2.0 * Mathf.PI * f0 * Mathf.Lerp(1.5f, 0.7f, t / 0.05f) / Rate;
                data[start + i] += (float)System.Math.Sin(q) * amp * Mathf.Exp(-t * 90f);
            }
        }
        // a low cave tail
        float tail = 0f;
        for (int i = 1; i < data.Length; i++)
        {
            tail = tail * 0.9993f + data[i - 1] * 0.0035f;
            data[i] += tail;
        }
        float peak = 0f;
        foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
        if (peak > 0f)
            for (int i = 0; i < data.Length; i++) data[i] *= 0.85f / peak;
        var clip = AudioClip.Create("Spider_EggBurst_" + variant, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return s_Burst[variant] = clip;
    }

    static AudioClip[] s_Chitter = new AudioClip[3], s_Spit = new AudioClip[3], s_Death = new AudioClip[3];
    static AudioClip s_WebHit;

    static AudioClip Make(string name, float[] data, float peakTo)
    {
        float peak = 0f;
        foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
        if (peak > 0f)
            for (int i = 0; i < data.Length; i++) data[i] *= peakTo / peak;
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>A spider's chatter: a quick run of dry clicks (mandibles), uneven in time and pitch.</summary>
    public static AudioClip Chitter(int variant)
    {
        variant = Mathf.Abs(variant) % 3;
        if (s_Chitter[variant] != null)
            return s_Chitter[variant];
        var rng = new System.Random(410 + variant * 13);
        float R() => (float)rng.NextDouble();
        var data = new float[(int)(0.6f * Rate)];
        float t0 = 0.01f;
        int clicks = 7 + rng.Next(6);
        for (int c = 0; c < clicks && t0 < 0.5f; c++)
        {
            int start = (int)(t0 * Rate);
            float f = 2200f + R() * 2600f, amp = 0.4f + R() * 0.6f;
            float hp = 0f, prev = 0f;
            for (int i = 0; i < (int)(0.012f * Rate) && start + i < data.Length; i++)
            {
                float t = (float)i / Rate;
                float x = (R() * 2f - 1f);
                hp = 0.8f * (hp + x - prev); prev = x; // crude high-pass: clicky
                data[start + i] += (hp * 0.7f + Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f) * amp * Mathf.Exp(-t * 600f);
            }
            t0 += 0.018f + R() * 0.05f;
        }
        return s_Chitter[variant] = Make("Spider_Chitter_" + variant, data, 0.8f);
    }

    /// <summary>The spit: a short wet hiss with a pop at the start.</summary>
    public static AudioClip Spit(int variant)
    {
        variant = Mathf.Abs(variant) % 3;
        if (s_Spit[variant] != null)
            return s_Spit[variant];
        var rng = new System.Random(450 + variant * 7);
        float R() => (float)rng.NextDouble() * 2f - 1f;
        var data = new float[(int)(0.42f * Rate)];
        float lp = 0f, bp = 0f;
        double ph = 0;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float x = R();
            lp += (x - lp) * 0.5f;
            bp += (lp - bp) * 0.08f;
            float hiss = (lp - bp) * Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t * 9f);
            ph += 2.0 * Mathf.PI * Mathf.Lerp(420f, 140f, Mathf.Clamp01(t / 0.05f)) / Rate;
            float pop = (float)System.Math.Sin(ph) * Mathf.Exp(-t * 70f);
            data[i] = hiss * 0.8f + pop * 0.7f;
        }
        return s_Spit[variant] = Make("Spider_Spit_" + variant, data, 0.8f);
    }

    /// <summary>Web slapping onto the player: a soft wet thud and a sticky stretch.</summary>
    public static AudioClip WebHit()
    {
        if (s_WebHit != null)
            return s_WebHit;
        var rng = new System.Random(470);
        float R() => (float)rng.NextDouble() * 2f - 1f;
        var data = new float[(int)(0.5f * Rate)];
        float body = 0f, st = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float cut = Mathf.Lerp(0.5f, 0.03f, Mathf.Clamp01(t / 0.08f));
            body += (R() - body) * cut;
            st += (R() - st) * 0.25f;
            float stretch = st * (0.5f + 0.5f * Mathf.Sin(t * 90f)) * Mathf.Exp(-Mathf.Pow((t - 0.18f) / 0.09f, 2f)) * 0.35f;
            data[i] = body * 1.5f * Mathf.Exp(-t * 18f) + stretch;
        }
        return s_WebHit = Make("Spider_WebHit", data, 0.85f);
    }

    /// <summary>A burning spider: a high rasping screech falling away, with crackle.</summary>
    public static AudioClip Death(int variant)
    {
        variant = Mathf.Abs(variant) % 3;
        if (s_Death[variant] != null)
            return s_Death[variant];
        var rng = new System.Random(490 + variant * 11);
        float R() => (float)rng.NextDouble() * 2f - 1f;
        var data = new float[(int)(1.1f * Rate)];
        double ph = 0;
        float f0 = 900f + variant * 160f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float f = f0 * Mathf.Lerp(1.3f, 0.45f, Mathf.Clamp01(t / 0.8f)) * (1f + 0.04f * Mathf.Sin(t * 70f));
            ph += 2.0 * Mathf.PI * f / Rate;
            // a rasp: a pulse train buzzing at the pitch, gated by noise
            float saw = (float)(ph / (2.0 * Mathf.PI) % 1.0) * 2f - 1f;
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 3.2f);
            float rasp = saw * (0.6f + 0.4f * R()) * env;
            float crackle = (rng.NextDouble() < 0.004 ? R() * 2f : 0f) * Mathf.Exp(-t * 1.5f);
            data[i] = rasp * 0.6f + crackle;
        }
        return s_Death[variant] = Make("Spider_Death_" + variant, data, 0.85f);
    }
}
