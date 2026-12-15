using UnityEngine;

/// <summary>
/// Procedural sounds of the dungeon (mono, generated once). Like SpellSounds / FallSounds: no audio files.
/// </summary>
public static class DungeonSounds
{
    const int Rate = 32000;

    /// <summary>
    /// A drop of water falling into a puddle: a soft splash, a short "bloop" (the bubble it traps, rising in pitch)
    /// and a dense cave tail. Mid-pitched and short: higher or longer turns it into a whistle, lower into a dull thud.
    /// </summary>
    public static AudioClip Drip(int seed)
    {
        var rng = new System.Random(seed);
        float len = 1.6f;
        var data = new float[(int)(len * Rate)];

        // 1. The splash: a few ms of noise, low-passed so it is a soft "tk", not a hiss.
        int splash = (int)(0.012f * Rate);
        float lp = 0f;
        for (int i = 0; i < splash; i++)
        {
            float t = (float)i / Rate;
            lp += (((float)rng.NextDouble() * 2f - 1f) - lp) * 0.5f;
            data[i] += lp * Mathf.Exp(-t * 420f) * 0.7f;
        }

        // 2. The bubble: a resonance that rises in pitch as it closes and dies within a few hundredths of a second.
        float f0 = 560f + (float)rng.NextDouble() * 300f;
        float rise = 1.3f + (float)rng.NextDouble() * 0.25f;
        double phase = 0;
        int n = (int)(0.08f * Rate);
        int start = (int)(0.002f * Rate);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float f = f0 * Mathf.Lerp(1f, rise, Mathf.Clamp01(t / 0.03f));
            phase += 2.0 * Mathf.PI * f / Rate;
            float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 70f);
            data[start + i] += ((float)System.Math.Sin(phase) + 0.12f * (float)System.Math.Sin(2.0 * phase)) * env * 0.75f;
        }

        // 3. A faint second droplet now and then (the splash throws one up and it falls back).
        if (rng.NextDouble() < 0.5)
        {
            int at = (int)((0.09f + (float)rng.NextDouble() * 0.08f) * Rate);
            float f2 = f0 * (1.3f + (float)rng.NextDouble() * 0.3f);
            phase = 0;
            for (int i = 0; i < (int)(0.03f * Rate) && at + i < data.Length; i++)
            {
                float t = (float)i / Rate;
                phase += 2.0 * Mathf.PI * f2 / Rate;
                data[at + i] += (float)System.Math.Sin(phase) * Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 150f) * 0.18f;
            }
        }

        CaveReverb(data, 0.38f, rng);
        return Finish("Drip", data, 0.7f);
    }

    /// <summary>
    /// A crystal lighting up: a soft glassy ring (a few inharmonic partials, like a struck glass bowl), mid-pitched.
    /// <paramref name="note"/> 0..3 picks a step of a minor chord, so the crystals of one door sound like a set.
    /// </summary>
    public static AudioClip CrystalChime(int note)
    {
        float[] steps = { 0f, 3f, 7f, 10f };
        float f0 = 392f * Mathf.Pow(2f, steps[Mathf.Clamp(note, 0, steps.Length - 1)] / 12f);
        float len = 2.2f;
        var data = new float[(int)(len * Rate)];
        float[] ratio = { 1f, 2.32f, 4.25f, 0.5f };
        float[] gain = { 0.6f, 0.22f, 0.07f, 0.12f };
        float[] decay = { 2.2f, 4.5f, 9f, 3f };
        for (int k = 0; k < ratio.Length; k++)
        {
            double w = 2.0 * Mathf.PI * f0 * ratio[k] / Rate;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * decay[k]);
                // a slow shimmer: two partials a hair apart beat against each other
                data[i] += (float)(System.Math.Sin(w * i) + 0.5 * System.Math.Sin(w * 1.003 * i)) * env * gain[k];
            }
        }
        CaveReverb(data, 0.3f, new System.Random(note + 100));
        return Finish("CrystalChime", data, 0.6f);
    }

    /// <summary>A snake's hiss: breathy band-limited noise that swells and fades (wrong crystal order).</summary>
    public static AudioClip Hiss(int seed)
    {
        var rng = new System.Random(seed);
        float len = 1.7f;
        var data = new float[(int)(len * Rate)];
        float lp1 = 0f, lp2 = 0f, hp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp1 += (n - lp1) * 0.55f;   // remove the harsh top
            lp2 += (lp1 - lp2) * 0.08f; // what is below ~1 kHz
            hp = lp1 - lp2;             // keep the band in between: "sss"
            float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.18f)) * Mathf.Exp(-Mathf.Max(0f, t - 0.25f) * 2.6f);
            float flutter = 0.85f + 0.15f * Mathf.Sin(t * 2f * Mathf.PI * 7f);
            data[i] = hp * env * flutter;
        }
        CaveReverb(data, 0.25f, rng);
        return Finish("Hiss", data, 0.55f);
    }

    /// <summary>A heavy stone slab grinding down into the floor: low rumble with crunches, <paramref name="seconds"/> long.</summary>
    public static AudioClip StoneGrind(float seconds, int seed)
    {
        var rng = new System.Random(seed);
        var data = new float[(int)((seconds + 0.8f) * Rate)];
        float brown = 0f, lp = 0f, grit = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            brown = Mathf.Clamp(brown + n * 0.04f, -1f, 1f) * 0.998f;
            lp += (brown - lp) * 0.05f;
            // stone on stone: bursts of grit whose strength wanders
            float wander = Mathf.PerlinNoise(t * 9f, seed * 0.37f);
            grit += (n - grit) * 0.3f;
            float body = lp * 2.2f + grit * 0.18f * wander * wander;
            float env = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((seconds - t) / 0.35f + 1f);
            env *= t > seconds ? Mathf.Exp(-(t - seconds) * 6f) : 1f;
            data[i] = body * env;
        }
        // the final thud when it hits the bottom
        int at = (int)(seconds * Rate);
        for (int i = 0; i < (int)(0.4f * Rate) && at + i < data.Length; i++)
        {
            float t = (float)i / Rate;
            data[at + i] += (float)System.Math.Sin(2.0 * Mathf.PI * 55.0 * t) * Mathf.Exp(-t * 9f) * 0.9f;
        }
        CaveReverb(data, 0.3f, rng);
        return Finish("StoneGrind", data, 0.8f);
    }

    /// <summary>A heavy iron latch giving way: a low thud, a short metallic clank and a rattle.</summary>
    public static AudioClip Clunk(int seed)
    {
        var rng = new System.Random(seed);
        var data = new float[(int)(1.4f * Rate)];
        float[] partials = { 415f, 1127f, 2213f, 3390f };
        float[] decays = { 9f, 14f, 22f, 30f };
        float lp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += (n - lp) * 0.2f;
            float thud = Mathf.Sin(2f * Mathf.PI * (68f - 20f * t) * t) * Mathf.Exp(-t * 11f);
            float clank = 0f;
            for (int p = 0; p < partials.Length; p++)
                clank += Mathf.Sin(2f * Mathf.PI * partials[p] * t + p) * Mathf.Exp(-t * decays[p]) / (p + 1.5f);
            float click = lp * Mathf.Exp(-t * 90f);
            // the bolt settles: two small knocks after the main one
            float rattle = 0f;
            foreach (var at in new[] { 0.11f, 0.19f })
                if (t > at)
                    rattle += Mathf.Sin(2f * Mathf.PI * 1127f * (t - at)) * Mathf.Exp(-(t - at) * 40f) * 0.25f;
            data[i] = thud * 1.1f + clank * 0.55f + click * 0.6f + rattle;
        }
        CaveReverb(data, 0.35f, rng);
        return Finish("Clunk", data, 0.85f);
    }

    /// <summary>
    /// A small Schroeder reverb (parallel damped combs into allpasses): a dense, dark tail like a stone hall, instead
    /// of distinct repeats. <paramref name="wet"/> is the tail's level against the dry sound.
    /// </summary>
    static void CaveReverb(float[] data, float wet, System.Random rng)
    {
        float[] combMs = { 29.7f, 37.1f, 41.1f, 43.7f, 47.9f, 53.3f };
        float feedback = 0.86f;
        float damp = 0.32f; // high frequencies die first: stone and water swallow the top
        var tail = new float[data.Length];
        foreach (var ms in combMs)
        {
            var buf = new float[(int)(ms * (1f + (float)rng.NextDouble() * 0.04f) * Rate / 1000f)];
            int idx = 0;
            float store = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float y = buf[idx];
                store = y * (1f - damp) + store * damp;
                buf[idx] = data[i] * 0.2f + store * feedback;
                idx = (idx + 1) % buf.Length;
                tail[i] += y;
            }
        }
        float[] apMs = { 5.0f, 1.7f };
        foreach (var ms in apMs)
        {
            var buf = new float[(int)(ms * Rate / 1000f)];
            int idx = 0;
            for (int i = 0; i < tail.Length; i++)
            {
                float b = buf[idx];
                float y = -tail[i] + b;
                buf[idx] = tail[i] + b * 0.5f;
                idx = (idx + 1) % buf.Length;
                tail[i] = y;
            }
        }
        // A little pre-delay so the bloop stays clear, then mix.
        int pre = (int)(0.018f * Rate);
        for (int i = data.Length - 1; i >= 0; i--)
            data[i] += (i >= pre ? tail[i - pre] : 0f) * wet;
    }

    static AudioClip Finish(string name, float[] data, float peak)
    {
        float max = 1e-6f;
        foreach (var v in data)
            max = Mathf.Max(max, Mathf.Abs(v));
        float k = peak / max;
        for (int i = 0; i < data.Length; i++)
            data[i] *= k;
        // Fade the very end so the clip never clicks.
        int fade = Mathf.Min(data.Length, Rate / 50);
        for (int i = 0; i < fade; i++)
            data[data.Length - 1 - i] *= (float)i / fade;
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
