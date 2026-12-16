using UnityEngine;

/// <summary>
/// Procedural sounds for the wand and the spell menu (mono, generated once at start-up).
/// Tuned for the headset's small speakers: most of the energy sits between 400 Hz and 5 kHz.
/// </summary>
public static class SpellSounds
{
    const int Rate = 32000;

    /// <summary>Lumos: a bright rising shimmer, like a match catching into a steady glow.</summary>
    public static AudioClip Lumos()
    {
        var rng = new System.Random(11);
        float len = 1.1f;
        var data = new float[(int)(len * Rate)];
        // Rising glissando chord.
        float[] ratios = { 1f, 1.5f, 2f, 2.52f };
        for (int k = 0; k < ratios.Length; k++)
        {
            double phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate;
                float f = Mathf.Lerp(520f, 1040f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.35f))) * ratios[k];
                phase += 2.0 * Mathf.PI * f / Rate;
                float env = Mathf.Clamp01(t / 0.05f) * Mathf.Exp(-t * (2.2f + k * 0.8f));
                data[i] += (float)System.Math.Sin(phase) * env * (0.32f / (1f + k * 0.6f));
            }
        }
        // Sparkles.
        for (int n = 0; n < 26; n++)
        {
            float t0 = 0.05f + (float)rng.NextDouble() * 0.7f;
            float f = 2600f + (float)rng.NextDouble() * 3400f;
            AddPing(data, t0, f, 0.05f + (float)rng.NextDouble() * 0.05f, 0.06f + (float)rng.NextDouble() * 0.06f);
        }
        // Airy "whoosh" under it.
        AddNoiseSweep(data, rng, 0f, 0.5f, 1500f, 5000f, 0.12f);
        return Finish("Lumos", data, 0.8f);
    }

    /// <summary>Nox: the light folds away — a soft falling sigh.</summary>
    public static AudioClip Nox()
    {
        var rng = new System.Random(12);
        float len = 0.7f;
        var data = new float[(int)(len * Rate)];
        double phase = 0;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float f = Mathf.Lerp(1100f, 380f, Mathf.Clamp01(t / 0.45f));
            phase += 2.0 * Mathf.PI * f / Rate;
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 5f);
            data[i] += (float)(System.Math.Sin(phase) + 0.3 * System.Math.Sin(phase * 2.0)) * env * 0.3f;
        }
        AddNoiseSweep(data, rng, 0f, 0.45f, 4000f, 900f, 0.14f);
        return Finish("Nox", data, 0.7f);
    }

    /// <summary>A light tick when the highlighted spell in the menu changes.</summary>
    public static AudioClip Tick()
    {
        var data = new float[(int)(0.12f * Rate)];
        AddPing(data, 0f, 1900f, 0.035f, 0.5f);
        AddPing(data, 0f, 3800f, 0.02f, 0.15f);
        return Finish("SpellTick", data, 0.6f);
    }

    /// <summary>The menu opening: a short upward breath with a soft chime.</summary>
    public static AudioClip MenuOpen()
    {
        var rng = new System.Random(13);
        var data = new float[(int)(0.45f * Rate)];
        AddNoiseSweep(data, rng, 0f, 0.3f, 900f, 3200f, 0.18f);
        AddPing(data, 0.08f, 1320f, 0.25f, 0.25f);
        AddPing(data, 0.12f, 1980f, 0.2f, 0.15f);
        return Finish("MenuOpen", data, 0.6f);
    }

    /// <summary>Choosing a spell: a clear two-note chime.</summary>
    public static AudioClip Select()
    {
        var data = new float[(int)(0.6f * Rate)];
        AddPing(data, 0f, 1175f, 0.3f, 0.35f);
        AddPing(data, 0.07f, 1760f, 0.35f, 0.3f);
        AddPing(data, 0.07f, 3520f, 0.12f, 0.08f);
        return Finish("SpellSelect", data, 0.65f);
    }

    /// <summary>A locked slot / nothing happens: a dull wooden knock.</summary>
    public static AudioClip Denied()
    {
        var data = new float[(int)(0.25f * Rate)];
        AddPing(data, 0f, 330f, 0.06f, 0.5f);
        AddPing(data, 0f, 520f, 0.04f, 0.3f);
        return Finish("SpellDenied", data, 0.6f);
    }

    /// <summary>Wingardium Leviosa catching an object: a soft upward swish that ends in a light chord.</summary>
    public static AudioClip Lift()
    {
        var rng = new System.Random(14);
        var data = new float[(int)(1.1f * Rate)];
        AddNoiseSweep(data, rng, 0f, 0.55f, 500f, 2600f, 0.3f);
        AddPing(data, 0.18f, 587f, 0.3f, 0.2f);
        AddPing(data, 0.26f, 784f, 0.32f, 0.2f);
        AddPing(data, 0.34f, 1175f, 0.35f, 0.16f);
        return Finish("Lift", data, 0.65f);
    }

    /// <summary>Letting it go: the swish backwards, falling.</summary>
    public static AudioClip Release()
    {
        var rng = new System.Random(15);
        var data = new float[(int)(0.6f * Rate)];
        AddNoiseSweep(data, rng, 0f, 0.4f, 2200f, 450f, 0.3f);
        AddPing(data, 0f, 784f, 0.15f, 0.14f);
        AddPing(data, 0.06f, 523f, 0.2f, 0.14f);
        return Finish("Release", data, 0.55f);
    }

    /// <summary>Incendio leaving the wand: a whoosh of flame that flies away.</summary>
    public static AudioClip FireCast()
    {
        var rng = new System.Random(16);
        var data = new float[(int)(0.9f * Rate)];
        AddNoiseSweep(data, rng, 0f, 0.3f, 350f, 1500f, 0.9f);
        AddNoiseSweep(data, rng, 0.08f, 0.75f, 1300f, 260f, 0.7f);
        AddNoiseSweep(data, rng, 0f, 0.35f, 2200f, 5200f, 0.16f);
        AddPing(data, 0f, 150f, 0.12f, 0.35f);
        return Finish("FireCast", data, 0.8f);
    }

    /// <summary>The ball of fire bursting on something: a dull thump, a flare and a few crackles.</summary>
    public static AudioClip FireHit()
    {
        var rng = new System.Random(17);
        var data = new float[(int)(1.1f * Rate)];
        AddPing(data, 0f, 95f, 0.14f, 0.8f);
        AddPing(data, 0f, 190f, 0.07f, 0.4f);
        AddNoiseSweep(data, rng, 0f, 0.7f, 1700f, 320f, 0.8f);
        for (int n = 0; n < 14; n++)
            AddNoiseSweep(data, rng, 0.1f + 0.8f * (float)rng.NextDouble(), 0.012f, 2500f, 4200f, 0.2f + 0.5f * (float)rng.NextDouble());
        return Finish("FireHit", data, 0.8f);
    }

    /// <summary>A quiet airy hum while something floats; loops without a seam.</summary>
    public static AudioClip LevitateLoop()
    {
        const int seconds = 4;
        var data = new float[seconds * Rate];
        // Whole numbers of cycles per loop, pairs a fraction of a hertz apart: slow beating.
        float[] freqs = { 294f, 294.5f, 440f, 440.75f, 587f, 587.5f };
        float[] gains = { 0.3f, 0.3f, 0.2f, 0.2f, 0.08f, 0.08f };
        for (int k = 0; k < freqs.Length; k++)
        {
            double w = 2.0 * System.Math.PI * freqs[k] / Rate;
            for (int i = 0; i < data.Length; i++)
                data[i] += (float)System.Math.Sin(w * i) * gains[k];
        }
        var clip = AudioClip.Create("LevitateLoop", data.Length, 1, Rate, false);
        for (int i = 0; i < data.Length; i++)
            data[i] *= 0.5f;
        clip.SetData(data, 0);
        return clip;
    }

    static void AddPing(float[] data, float start, float freq, float decay, float amp)
    {
        int s0 = (int)(start * Rate);
        int n = Mathf.Min(data.Length - s0, (int)(decay * 6f * Rate));
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t / decay);
            data[s0 + i] += Mathf.Sin(2f * Mathf.PI * freq * t) * env * amp;
        }
    }

    /// <summary>Band-passed noise whose centre sweeps from one frequency to another.</summary>
    static void AddNoiseSweep(float[] data, System.Random rng, float start, float length, float fromHz, float toHz, float amp)
    {
        int s0 = (int)(start * Rate);
        int n = Mathf.Min(data.Length - s0, (int)(length * Rate));
        float low = 0f, band = 0f;
        for (int i = 0; i < n; i++)
        {
            float k = (float)i / n;
            float f = Mathf.Lerp(fromHz, toHz, k);
            float c = 2f * Mathf.Sin(Mathf.PI * f / Rate);
            float x = (float)(rng.NextDouble() * 2.0 - 1.0);
            low += c * band;
            float high = x - low - 0.5f * band;
            band += c * high;
            float env = Mathf.Sin(Mathf.PI * k);
            data[s0 + i] += band * env * amp;
        }
    }

    static AudioClip Finish(string name, float[] data, float peak)
    {
        float max = 1e-5f;
        foreach (var v in data)
            max = Mathf.Max(max, Mathf.Abs(v));
        float gain = peak / max;
        int fade = Mathf.Min(data.Length, Rate / 50);
        for (int i = 0; i < data.Length; i++)
        {
            data[i] *= gain;
            if (i >= data.Length - fade)
                data[i] *= (float)(data.Length - i) / fade;
        }
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
