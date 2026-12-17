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

    /// <summary>A magic candle catching fire: a soft puff of air and a tiny bright bell. note picks the bell's pitch.</summary>
    public static AudioClip CandleLight(int note)
    {
        float[] steps = { 0f, 4f, 7f, 11f, 12f, 16f, 19f, 24f };
        double w = 2.0 * Mathf.PI * 587f * Mathf.Pow(2f, steps[Mathf.Abs(note) % steps.Length] / 12f) / Rate;
        var rng = new System.Random(note + 300);
        var data = new float[(int)(1.5f * Rate)];
        float low = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            low += 0.06f * ((float)rng.NextDouble() * 2f - 1f - low);
            float puff = low * Mathf.Clamp01(t / 0.05f) * Mathf.Exp(-t * 9f) * 2.2f;
            float bell = (float)(System.Math.Sin(w * i) + 0.3 * System.Math.Sin(w * 2.76 * i) * Mathf.Exp(-t * 6f));
            data[i] = puff + bell * Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t * 4.5f) * 0.22f;
        }
        CaveReverb(data, 0.3f, rng);
        return Finish("CandleLight", data, 0.5f);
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

    /// <summary>
    /// Vines sliding over stone and each other: many short dry scrapes over a soft drag. Loops without a seam.
    /// </summary>
    public static AudioClip VineRustle(float seconds, int seed)
    {
        var rng = new System.Random(seed);
        int n = (int)(seconds * Rate);
        var data = new float[n];
        // Scrapes: band-limited noise grains, wrapped round the end of the loop.
        int grains = (int)(seconds * 55f);
        for (int g = 0; g < grains; g++)
        {
            int at = rng.Next(n);
            int len = (int)((0.015f + 0.06f * (float)rng.NextDouble()) * Rate);
            float f = 700f + 2300f * (float)rng.NextDouble();
            float c = 2f * Mathf.Sin(Mathf.PI * f / Rate);
            float amp = 0.15f + 0.85f * Mathf.Pow((float)rng.NextDouble(), 3f);
            float low = 0f, band = 0f;
            for (int i = 0; i < len; i++)
            {
                float x = (float)rng.NextDouble() * 2f - 1f;
                low += c * band;
                band += c * (x - low - 0.8f * band);
                data[(at + i) % n] += band * Mathf.Sin(Mathf.PI * i / len) * amp * 0.5f;
            }
        }
        var clip = AudioClip.Create("VineRustle", n, 1, Rate, false);
        float max = 1e-5f;
        foreach (var v in data)
            max = Mathf.Max(max, Mathf.Abs(v));
        for (int i = 0; i < n; i++)
            data[i] *= 0.7f / max;
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>The spell book leaving its lectern: a deep breath of air with a warm swelling chord.</summary>
    public static AudioClip BookRise()
    {
        var rng = new System.Random(21);
        var data = new float[(int)(3.2f * Rate)];
        float[] freqs = { 147f, 220f, 294f, 440f, 587f };
        for (int k = 0; k < freqs.Length; k++)
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.SmoothStep(0f, 1f, t / (0.7f + k * 0.2f)) * Mathf.Exp(-Mathf.Max(0f, t - 1.4f) * 2.2f);
                data[i] += (float)(System.Math.Sin(2.0 * System.Math.PI * freqs[k] * t)
                    + System.Math.Sin(2.0 * System.Math.PI * freqs[k] * 1.004 * t)) * env * 0.2f / (1f + k * 0.4f);
            }
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            lp += ((float)rng.NextDouble() * 2f - 1f - lp) * 0.12f;
            lp2 += (lp - lp2) * 0.12f;
            data[i] += lp2 * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.8f)) * 1.1f;
        }
        CaveReverb(data, 0.3f, rng);
        return Finish("BookRise", data, 0.65f);
    }

    /// <summary>A sheet of parchment turning over: a crackling swish and a soft slap at the end.</summary>
    public static AudioClip PageTurn(int seed, float seconds)
    {
        var rng = new System.Random(seed);
        var data = new float[(int)((seconds + 0.15f) * Rate)];
        float low = 0f, band = 0f, crackle = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float k = Mathf.Clamp01(t / seconds);
            float c = 2f * Mathf.Sin(Mathf.PI * Mathf.Lerp(1400f, 3200f, k) / Rate);
            float x = (float)rng.NextDouble() * 2f - 1f;
            low += c * band;
            band += c * (x - low - 0.9f * band);
            if (rng.NextDouble() < 0.0025)
                crackle = (float)rng.NextDouble();
            crackle *= 0.996f;
            data[i] = band * Mathf.Sin(Mathf.PI * k) * (0.35f + crackle);
            float slap = t - seconds * 0.9f;
            if (slap > 0f)
                data[i] += band * Mathf.Exp(-slap * 70f) * 0.7f;
        }
        return Finish("PageTurn", data, 0.5f);
    }

    /// <summary>The golden letters writing themselves: a scatter of small bells climbing a scale.</summary>
    public static AudioClip GoldWriting()
    {
        var rng = new System.Random(22);
        var data = new float[(int)(3.4f * Rate)];
        int[] scale = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };
        const int notes = 18;
        for (int n = 0; n < notes; n++)
        {
            float start = 1.9f * n / notes + (float)rng.NextDouble() * 0.03f;
            int step = Mathf.Clamp(n * scale.Length / notes + rng.Next(-1, 2), 0, scale.Length - 1);
            float f = 587f * Mathf.Pow(2f, scale[step] / 12f);
            int s0 = (int)(start * Rate);
            for (int i = 0; i < (int)(0.9f * Rate) && s0 + i < data.Length; i++)
            {
                float t = (float)i / Rate;
                data[s0 + i] += (Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 6f)
                    + 0.25f * Mathf.Sin(2f * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 14f)) * Mathf.Clamp01(t / 0.003f) * 0.25f;
            }
        }
        CaveReverb(data, 0.35f, rng);
        return Finish("GoldWriting", data, 0.55f);
    }

    /// <summary>Stone giving way: a few dry snaps, then grit trickling down.</summary>
    public static AudioClip StoneCrack(int seed)
    {
        var rng = new System.Random(seed);
        var data = new float[(int)(1.5f * Rate)];
        float lp = 0f, slow = 0f;
        float[] at = { 0.01f, 0.13f, 0.19f, 0.42f };
        float[] loud = { 1f, 0.5f, 0.75f, 0.6f };
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp += (n - lp) * 0.45f;
            slow += (n - slow) * 0.05f;
            for (int k = 0; k < at.Length; k++)
                if (t > at[k])
                    data[i] += loud[k] * (lp * Mathf.Exp(-(t - at[k]) * 70f) + slow * 3f * Mathf.Exp(-(t - at[k]) * 22f));
            float trickle = Mathf.Clamp01(t / 0.4f) * Mathf.Exp(-t * 2f);
            if (rng.NextDouble() < 0.004)
                data[i] += n * trickle;
            data[i] += (n - lp) * trickle * 0.05f;
        }
        CaveReverb(data, 0.35f, rng);
        return Finish("StoneCrack", data, 0.8f);
    }

    /// <summary>A ceiling coming down: a deep roar with stones breaking in it, dying away in falling grit.</summary>
    public static AudioClip Collapse(float seconds, int seed)
    {
        var rng = new System.Random(seed);
        var data = new float[(int)((seconds + 1f) * Rate)];
        float brown = 0f, low = 0f, mid = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            brown = Mathf.Clamp(brown + n * 0.05f, -1f, 1f) * 0.998f;
            low += (brown - low) * 0.06f;
            mid += (n - mid) * 0.22f;
            float env = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-Mathf.Max(0f, t - seconds * 0.45f) * 2.2f);
            float breaking = Mathf.PerlinNoise(t * 11f, seed * 0.37f);
            data[i] = env * (low * 2f + mid * 0.5f * breaking * breaking) + mid * 0.06f * Mathf.Exp(-t * 0.9f);
            if (rng.NextDouble() < 0.0015)
                data[i] += n * 0.4f * Mathf.Exp(-t * 1.1f);
        }
        CaveReverb(data, 0.35f, rng);
        return Finish("Collapse", data, 0.85f);
    }

    /// <summary>Something heavy set down: wood knocks hollow, stone is a dull blow with grit.</summary>
    public static AudioClip Thud(bool wood, int seed)
    {
        var rng = new System.Random(seed);
        var data = new float[(int)(0.9f * Rate)];
        float[] freqs = wood ? new[] { 165f, 290f, 455f, 720f } : new[] { 82f, 140f, 233f };
        float[] decays = wood ? new[] { 18f, 26f, 34f, 48f } : new[] { 16f, 24f, 40f };
        for (int k = 0; k < freqs.Length; k++)
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate;
                data[i] += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * Mathf.Exp(-t * decays[k]) * 0.5f / (1f + k * 0.5f);
            }
        float lp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            lp += ((float)rng.NextDouble() * 2f - 1f - lp) * (wood ? 0.25f : 0.4f);
            data[i] += lp * Mathf.Exp(-t * (wood ? 60f : 28f)) * 0.6f;
        }
        CaveReverb(data, 0.25f, rng);
        return Finish(wood ? "ThudWood" : "ThudStone", data, 0.8f);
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

    const int LoopRate = 16000; // low sounds only: half the work and memory

    /// <summary>
    /// The hum of the dungeon (stereo loop): air moving through far-off passages, a few hollow resonances that swell and
    /// fade out of step, and a low note under them. High enough to be heard on the headset's small speakers.
    /// </summary>
    public static AudioClip Hum(float seconds, int seed)
    {
        int n = (int)(seconds * LoopRate), cross = LoopRate * 2;
        var data = new float[n * 2];
        float[] centre = { 95f, 150f, 235f, 390f }, level = { 1f, 0.8f, 0.4f, 0.12f };
        for (int channel = 0; channel < 2; channel++)
        {
            var rng = new System.Random(seed + channel * 101);
            var raw = new float[n + cross];
            for (int band = 0; band < centre.Length; band++)
            {
                // Band-passed noise; whole swells per loop, so the end meets the start.
                float f = 2f * Mathf.Sin(Mathf.PI * centre[band] / LoopRate), low = 0f, mid = 0f;
                int swells = 1 + band;
                float phase = (float)rng.NextDouble() * 6.283f;
                for (int i = 0; i < raw.Length; i++)
                {
                    low += f * mid;
                    float high = ((float)rng.NextDouble() * 2f - 1f) - low - 0.12f * mid;
                    mid += f * high;
                    float swell = 0.6f + 0.4f * Mathf.Sin(6.2832f * swells * i / n + phase);
                    raw[i] += mid * level[band] * swell * f * 4f;
                }
            }
            for (int i = 0; i < n; i++)
            {
                float v = raw[i];
                if (i < cross)
                {
                    float k = (float)i / cross * Mathf.PI * 0.5f;
                    v = v * Mathf.Sin(k) + raw[n + i] * Mathf.Cos(k);
                }
                data[i * 2 + channel] = v;
            }
        }
        // The note: whole periods per loop.
        double turn = 2.0 * System.Math.PI / n;
        double a = System.Math.Round(55.0 * seconds), b = System.Math.Round(110.3 * seconds);
        float noise = Rms(data);
        for (int i = 0; i < n; i++)
        {
            float v = ((float)System.Math.Sin(turn * a * i) * 0.5f + (float)System.Math.Sin(turn * b * i) * 0.35f)
                * (0.7f + 0.3f * (float)System.Math.Sin(turn * i)) * noise;
            data[i * 2] += v;
            data[i * 2 + 1] += v;
        }
        return FinishLoop("DungeonHum", data, 2, 0.8f);
    }

    /// <summary>Wind in a deep pit (mono loop): breath-like gusts through a few hollow resonances, as over the neck of a huge bottle.</summary>
    public static AudioClip PitWind(float seconds, int seed)
    {
        var rng = new System.Random(seed);
        int n = (int)(seconds * LoopRate), cross = LoopRate;
        var raw = new float[n + cross];
        float[] centre = { 170f, 260f, 430f }, level = { 1f, 0.8f, 0.35f };
        for (int band = 0; band < centre.Length; band++)
        {
            float low = 0f, mid = 0f, phase = (float)rng.NextDouble() * 6.283f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = 6.2832f * i / n; // whole swells per loop
                float f = 2f * Mathf.Sin(Mathf.PI * centre[band] * (1f + 0.12f * Mathf.Sin(t * 2f + phase)) / LoopRate);
                low += f * mid;
                float high = ((float)rng.NextDouble() * 2f - 1f) - low - 0.09f * mid;
                mid += f * high;
                float gust = 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * (1 + band) + phase), 2f);
                raw[i] += mid * f * gust * level[band];
            }
        }
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float k = Mathf.Clamp01((float)i / cross) * Mathf.PI * 0.5f;
            data[i] = i < cross ? raw[i] * Mathf.Sin(k) + raw[n + i] * Mathf.Cos(k) : raw[i];
        }
        return FinishLoop("PitWind", data, 1, 0.8f);
    }

    /// <summary>Pebbles falling into the pit: they knock against its walls, each time further down, duller and quieter. No bottom is heard.</summary>
    public static AudioClip PebblesDown(int seed)
    {
        var rng = new System.Random(seed);
        var data = new float[(int)(3.4f * Rate)];
        for (int pebble = 0; pebble < 3; pebble++)
        {
            float at = 0.02f + pebble * 0.13f, gap = 0.3f + 0.15f * (float)rng.NextDouble();
            float pitch = 900f + 900f * (float)rng.NextDouble(), loud = 1f - pebble * 0.25f;
            for (int knock = 0; knock < 7 && at < 2.6f; knock++)
            {
                float depth = at / 2.6f, dull = Mathf.Lerp(0.5f, 0.1f, depth), lp = 0f, f = pitch * (0.85f + 0.3f * (float)rng.NextDouble());
                int start = (int)(at * Rate);
                for (int i = 0; i < Rate / 12 && start + i < data.Length; i++)
                {
                    float t = (float)i / Rate;
                    lp += ((float)rng.NextDouble() * 2f - 1f - lp) * dull;
                    data[start + i] += (lp + 0.35f * Mathf.Sin(6.2832f * f * t) * (1f - depth)) * Mathf.Exp(-t * 110f) * loud * Mathf.Pow(1f - depth, 1.6f);
                }
                at += gap;
                gap *= 0.72f + 0.35f * (float)rng.NextDouble();
            }
        }
        CaveReverb(data, 0.6f, rng);
        return Finish("PebblesDown", data, 0.7f);
    }

    /// <summary>Old iron under load, turning slowly: it sticks and slips, a dry creak that bends up and down.</summary>
    public static AudioClip IronCreak(int seed)
    {
        var rng = new System.Random(seed);
        float seconds = 0.9f + 0.5f * (float)rng.NextDouble();
        var data = new float[(int)((seconds + 0.8f) * Rate)];
        float[] partials = { 620f, 1130f, 1890f, 2750f }, level = { 1f, 0.7f, 0.4f, 0.2f };
        float tune = 0.85f + 0.3f * (float)rng.NextDouble(), next = 0f;
        while (next < seconds)
        {
            float k = next / seconds, push = Mathf.Sin(k * Mathf.PI);
            float loud = push * (0.6f + 0.4f * (float)rng.NextDouble());
            int start = (int)(next * Rate);
            for (int i = 0; i < Rate / 25 && start + i < data.Length; i++)
            {
                float t = (float)i / Rate, v = 0f;
                for (int p = 0; p < partials.Length; p++)
                    v += Mathf.Sin(6.2832f * partials[p] * tune * (1f + 0.1f * push) * t) * level[p] * Mathf.Exp(-t * (90f + 45f * p));
                data[start + i] += v * loud;
            }
            next += 1f / Mathf.Lerp(28f, 85f, push) * (0.85f + 0.3f * (float)rng.NextDouble()); // each slip
        }
        CaveReverb(data, 0.4f, rng);
        return Finish("IronCreak", data, 0.6f);
    }

    /// <summary>A torch burning (mono loop): a soft, breathing rush of air and small crackles.</summary>
    public static AudioClip Fire(float seconds, int seed)
    {
        var rng = new System.Random(seed);
        int n = (int)(seconds * LoopRate), cross = LoopRate / 2;
        var raw = new float[n + cross];
        float low = 0f, lower = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float t = 6.2832f * i / n; // whole swells per loop
            low += ((float)rng.NextDouble() * 2f - 1f - low) * 0.09f;
            lower += (low - lower) * 0.01f;
            raw[i] = (low - lower) * (0.7f + 0.2f * Mathf.Sin(t * 5f) + 0.15f * Mathf.Sin(t * 13f + 1f));
        }
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float k = Mathf.Clamp01((float)i / cross) * Mathf.PI * 0.5f;
            data[i] = i < cross ? raw[i] * Mathf.Sin(k) + raw[n + i] * Mathf.Cos(k) : raw[i];
        }
        for (int c = 0; c < seconds * 5f; c++)
        {
            int at = rng.Next(n);
            float loud = 0.08f + 0.4f * Mathf.Pow((float)rng.NextDouble(), 4f), decay = 250f + 500f * (float)rng.NextDouble();
            for (int i = 0; i < LoopRate / 40; i++)
                data[(at + i) % n] += ((float)rng.NextDouble() * 2f - 1f) * loud * Mathf.Exp(-decay * i / LoopRate);
        }
        return FinishLoop("TorchFire", data, 1, 0.8f);
    }

    /// <summary>Tension (loop, one heartbeat a second): two low notes that grate against each other, and a pulse under them.</summary>
    public static AudioClip Tension(int seconds, int seed)
    {
        int n = seconds * LoopRate;
        var rng = new System.Random(seed);
        var data = new float[n];
        double turn = 2.0 * System.Math.PI / LoopRate; // whole Hz and whole seconds: loops by itself
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / LoopRate;
            float swell = 0.75f - 0.25f * Mathf.Cos(6.2832f * t / seconds);
            float v = 0f;
            for (int h = 1; h <= 4; h++)
                v += ((float)System.Math.Sin(turn * 98 * h * i) + (float)System.Math.Sin(turn * 104 * h * i)) / (h * h + 1f);
            v += 0.22f * (float)System.Math.Sin(turn * 277 * i) * (0.5f - 0.5f * Mathf.Cos(6.2832f * 2f * t / seconds));
            data[i] = v * swell * 0.2f;
        }
        // lub-dub
        for (int beat = 0; beat < seconds; beat++)
            for (int half = 0; half < 2; half++)
            {
                int at = (int)((beat + 0.1f + half * 0.27f) * LoopRate);
                float strength = (half == 0 ? 1f : 0.65f) * (0.92f + 0.08f * (float)rng.NextDouble());
                double phase = 0;
                for (int i = 0; i < LoopRate * 0.28f; i++)
                {
                    float t = (float)i / LoopRate;
                    phase += turn * (62f + 75f * Mathf.Exp(-t * 28f));
                    data[at + i] += ((float)System.Math.Sin(phase) + 0.3f * (float)System.Math.Sin(2 * phase))
                        * Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t * 17f) * strength;
                }
            }
        return FinishLoop("Tension", data, 1, 0.85f);
    }

    /// <summary>"Solved": three soft bell notes going up in a vault.</summary>
    public static AudioClip Solved()
    {
        var data = new float[(int)(2.6f * Rate)];
        float[] notes = { 392f, 587.3f, 784f };
        float[] partial = { 1f, 2.01f, 3.02f }, level = { 1f, 0.3f, 0.1f };
        for (int note = 0; note < notes.Length; note++)
        {
            int at = (int)((0.02f + note * 0.15f) * Rate);
            for (int p = 0; p < partial.Length; p++)
            {
                double step = 2.0 * System.Math.PI * notes[note] * partial[p] / Rate;
                for (int i = 0; at + i < data.Length; i++)
                {
                    float t = (float)i / Rate;
                    data[at + i] += (float)System.Math.Sin(step * i) * Mathf.Clamp01(t / 0.004f)
                        * Mathf.Exp(-t * (2.6f + 2f * p)) * level[p] * 0.3f;
                }
            }
        }
        CaveReverb(data, 0.3f, new System.Random(43));
        return Finish("Solved", data, 0.7f);
    }

    static float Rms(float[] data)
    {
        double sum = 0;
        foreach (var v in data)
            sum += v * v;
        return (float)System.Math.Sqrt(sum / data.Length);
    }

    /// <summary>Like <see cref="Finish"/>, but the end runs on into the start: no fade.</summary>
    static AudioClip FinishLoop(string name, float[] data, int channels, float peak)
    {
        float max = 1e-6f;
        foreach (var v in data)
            max = Mathf.Max(max, Mathf.Abs(v));
        for (int i = 0; i < data.Length; i++)
            data[i] *= peak / max;
        var clip = AudioClip.Create(name, data.Length / channels, channels, LoopRate, false);
        clip.SetData(data, 0);
        return clip;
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
