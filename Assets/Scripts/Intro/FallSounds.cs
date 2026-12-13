using UnityEngine;

/// <summary>
/// Procedural sounds for the fall (no assets needed): the ground trembling and giving way, the body sliding
/// down the earth chute (a loop whose volume and pitch follow the speed), the rush of air, and the impact on
/// the dungeon floor. All mono; played 2D, since they are the player's own body.
/// </summary>
public static class FallSounds
{
    const int Rate = 44100;

    /// <summary>Simple RBJ biquad filter.</summary>
    struct Biquad
    {
        float b0, b1, b2, a1, a2, x1, x2, y1, y2;

        public static Biquad LowPass(float freq, float q = 0.707f) => Make(freq, q, 0);
        public static Biquad HighPass(float freq, float q = 0.707f) => Make(freq, q, 1);
        public static Biquad BandPass(float freq, float q = 1f) => Make(freq, q, 2);

        static Biquad Make(float freq, float q, int type)
        {
            float w = 2f * Mathf.PI * Mathf.Clamp(freq, 10f, Rate * 0.45f) / Rate;
            float cos = Mathf.Cos(w), alpha = Mathf.Sin(w) / (2f * q);
            float a0 = 1f + alpha;
            var f = new Biquad();
            switch (type)
            {
                case 0:
                    f.b0 = (1f - cos) * 0.5f; f.b1 = 1f - cos; f.b2 = (1f - cos) * 0.5f;
                    break;
                case 1:
                    f.b0 = (1f + cos) * 0.5f; f.b1 = -(1f + cos); f.b2 = (1f + cos) * 0.5f;
                    break;
                default:
                    f.b0 = alpha; f.b1 = 0f; f.b2 = -alpha;
                    break;
            }
            f.a1 = -2f * cos;
            f.a2 = 1f - alpha;
            f.b0 /= a0; f.b1 /= a0; f.b2 /= a0; f.a1 /= a0; f.a2 /= a0;
            return f;
        }

        public float Process(float x)
        {
            float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x;
            y2 = y1; y1 = y;
            return y;
        }
    }

    static float Noise(System.Random rng) => (float)rng.NextDouble() * 2f - 1f;

    /// <summary>
    /// Deep tremor swelling for <paramref name="rumbleSeconds"/>, roots creaking and snapping, then the ground
    /// cracking open and crumbling away (starting exactly at rumbleSeconds).
    /// </summary>
    public static AudioClip Rumble(float rumbleSeconds, int seed = 1)
    {
        var rng = new System.Random(seed);
        float total = rumbleSeconds + 2.2f;
        int n = Mathf.RoundToInt(total * Rate);
        var data = new float[n];

        // Tremor: low-passed noise, wobbling.
        var low = Biquad.LowPass(70f, 0.9f);
        var low2 = Biquad.LowPass(140f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float swell = Mathf.SmoothStep(0f, 1f, t / rumbleSeconds);
            float after = t > rumbleSeconds ? Mathf.Exp(-(t - rumbleSeconds) * 1.6f) * 1.3f : 0f;
            float wobble = 0.65f + 0.35f * Mathf.Sin(t * 2f * Mathf.PI * (9f + 3f * Mathf.PerlinNoise(t * 2f, 0.5f)));
            float x = low2.Process(low.Process(Noise(rng)));
            data[i] = x * 9f * Mathf.Max(swell * wobble, after);
        }

        // Roots creaking and snapping: short cracks, more and more of them.
        float time = 0.25f;
        while (time < rumbleSeconds)
        {
            AddCrack(data, rng, time, 0.25f + 0.5f * time / rumbleSeconds, 1400f + 1800f * (float)rng.NextDouble());
            time += Mathf.Lerp(0.35f, 0.08f, time / rumbleSeconds) * (0.6f + 0.8f * (float)rng.NextDouble());
        }

        // The ground gives way: a big crack, then earth crumbling and pebbles pattering down.
        int start = Mathf.RoundToInt(rumbleSeconds * Rate);
        AddCrack(data, rng, rumbleSeconds, 1.2f, 900f);
        AddCrack(data, rng, rumbleSeconds + 0.03f, 0.9f, 2200f);
        var crumbleLow = Biquad.LowPass(500f);
        var crumbleBand = Biquad.BandPass(260f, 0.7f);
        for (int i = start; i < n; i++)
        {
            float t = (float)(i - start) / Rate;
            float env = (1f - Mathf.Exp(-t * 40f)) * Mathf.Exp(-t * 1.5f);
            float grain = 0.5f + 0.5f * Mathf.PerlinNoise(t * 35f, 3.3f);
            data[i] += (crumbleLow.Process(Noise(rng)) * 2.2f + crumbleBand.Process(Noise(rng)) * 1.5f) * env * grain;
        }
        AddPebbles(data, rng, rumbleSeconds + 0.1f, 1.9f, 45, 0.35f);

        Finish(data, 0.95f, loop: false);
        return Make("FallRumble", data);
    }

    /// <summary>
    /// Seamless loop of a body scraping down an earth chute: gritty band-passed noise in grains (bumps), a dull
    /// body rumble and pebbles knocked loose. Play with volume/pitch following the slide speed.
    /// </summary>
    public static AudioClip SlideLoop(int seed = 2)
    {
        var rng = new System.Random(seed);
        const float seconds = 3f;
        int n = Mathf.RoundToInt(seconds * Rate);
        var data = new float[n];
        var scrape = Biquad.BandPass(1100f, 0.55f);
        var scrapeLow = Biquad.BandPass(380f, 0.7f);
        var grit = Biquad.HighPass(2800f);
        var body = Biquad.LowPass(120f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            // Uneven, violent contact: the scrape surges and drops as the body is thrown over bumps,
            // with a fast chatter of clothes and skin dragging over grit.
            float contact = 0.3f + 0.7f * Mathf.PerlinNoise(t * 7f, 1.7f);
            contact = contact * contact * 1.4f;
            float chatter = 0.6f + 0.4f * Mathf.PerlinNoise(t * 45f, 8.1f);
            float x = scrape.Process(Noise(rng)) * 2.4f * contact * chatter
                      + scrapeLow.Process(Noise(rng)) * 2.2f * contact
                      + grit.Process(Noise(rng)) * 0.5f * contact * chatter
                      + body.Process(Noise(rng)) * 7f * (0.45f + 0.55f * contact);
            data[i] = x;
        }
        // Body thumps on the bumps.
        for (float bump = 0.15f; bump < seconds - 0.3f; bump += 0.35f + 0.6f * (float)rng.NextDouble())
            AddThump(data, rng, bump, 0.6f + 0.5f * (float)rng.NextDouble(), 70f + 50f * (float)rng.NextDouble(), 0.12f);
        AddPebbles(data, rng, 0f, seconds, 55, 0.3f);
        Saturate(data, 2.2f); // drive: denser and more aggressive
        MakeLoop(ref data);
        Finish(data, 0.9f, loop: true);
        return Make("FallSlide", data);
    }

    /// <summary>
    /// A failed attempt to grab the chute wall: a hand slapping the earth, fingers clawing and dragging through
    /// it (skipping and catching), a clod tearing off and crumbling away. Each seed sounds different.
    /// </summary>
    public static AudioClip Grab(int seed)
    {
        var rng = new System.Random(100 + seed * 31);
        float drag = 0.28f + 0.3f * (float)rng.NextDouble();
        float seconds = drag + 1.1f;
        int n = Mathf.RoundToInt(seconds * Rate);
        var data = new float[n];

        // Slap of the palm against the wall.
        AddThump(data, rng, 0f, 1.1f, 140f + 60f * (float)rng.NextDouble(), 0.07f);
        var slap = Biquad.BandPass(1800f, 0.8f);
        for (int i = 0; i < Mathf.Min(n, Rate / 20); i++)
            data[i] += slap.Process(Noise(rng)) * 2.2f * Mathf.Exp(-(float)i / Rate * 90f);

        // Fingers clawing: harsh, band-limited friction that catches and skips (fast AM), pitch falling as
        // the hand loses its grip.
        float start = 0.03f;
        var claw = Biquad.BandPass(2300f, 0.9f);
        var clawLow = Biquad.BandPass(700f, 0.8f);
        float skipRate = 22f + 18f * (float)rng.NextDouble();
        int i0 = Mathf.RoundToInt(start * Rate), i1 = Mathf.RoundToInt((start + drag) * Rate);
        for (int i = i0; i < i1 && i < n; i++)
        {
            float u = (float)(i - i0) / (i1 - i0);
            float t = (float)i / Rate;
            float env = Mathf.Sin(Mathf.Min(u * 3f, 1f) * Mathf.PI * 0.5f) * (1f - u * u * 0.6f);
            float skip = 0.35f + 0.65f * Mathf.Max(0f, Mathf.Sin(t * skipRate * (1f - 0.4f * u) * Mathf.PI * 2f));
            skip *= 0.7f + 0.3f * Mathf.PerlinNoise(t * 80f, seed);
            data[i] += (claw.Process(Noise(rng)) * 3.2f + clawLow.Process(Noise(rng)) * 2.4f) * env * skip;
        }

        // The clod gives way: a crack, then earth and pebbles falling.
        float rip = start + drag;
        AddCrack(data, rng, rip, 1f, 1200f + 900f * (float)rng.NextDouble());
        int r0 = Mathf.RoundToInt(rip * Rate);
        var crumble = Biquad.LowPass(700f);
        for (int i = r0; i < n; i++)
        {
            float t = (float)(i - r0) / Rate;
            data[i] += crumble.Process(Noise(rng)) * 1.6f * (1f - Mathf.Exp(-t * 60f)) * Mathf.Exp(-t * 4.5f);
        }
        AddPebbles(data, rng, rip + 0.03f, 0.8f, 18, 0.35f);

        Saturate(data, 1.8f);
        data = AddReverb(data, rng, 0.18f, 0.55f, 0.25f, 0.6f); // short, earthy tunnel ring
        Finish(data, 0.95f, loop: false);
        return Make("FallGrab_" + seed, data);
    }

    /// <summary>Seamless loop of rushing air (louder and brighter with speed via volume/pitch).</summary>
    public static AudioClip WindLoop(int seed = 3)
    {
        var rng = new System.Random(seed);
        const float seconds = 3f;
        int n = Mathf.RoundToInt(seconds * Rate);
        var data = new float[n];
        var band = Biquad.BandPass(500f, 0.5f);
        var low = Biquad.LowPass(1800f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float gust = 0.6f + 0.4f * Mathf.PerlinNoise(t * 3f, 4.2f);
            data[i] = low.Process(band.Process(Noise(rng))) * gust;
        }
        MakeLoop(ref data);
        Finish(data, 0.8f, loop: true);
        return Make("FallWind", data);
    }

    /// <summary>
    /// Landing on the backside on a stone floor, in a big stone hall. Headset speakers reproduce almost no bass,
    /// so the weight of the hit is carried by the low mids (body slam, ~200-900 Hz), grit crunching under the body
    /// and harmonics from heavy saturation; then loud, distinct echoes off the walls and a long hall tail.
    /// </summary>
    public static AudioClip Impact(int seed = 4)
    {
        var rng = new System.Random(seed);
        const float seconds = 1.4f;
        int n = Mathf.RoundToInt(seconds * Rate);
        var data = new float[n];

        // Thud: a falling low tone; after saturation its harmonics keep it audible on small speakers.
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float freq = Mathf.Lerp(55f, 160f, Mathf.Exp(-t * 14f));
            phase += freq / Rate;
            float env = (1f - Mathf.Exp(-t * 1200f)) * Mathf.Exp(-t * 7f);
            data[i] = Mathf.Sin((float)(phase * 2.0 * Mathf.PI)) * env * 1.6f;
        }

        // Body slam: a dense burst in the low mids, the main "weight" of the impact.
        var slamLow = Biquad.BandPass(220f, 0.9f);
        var slamMid = Biquad.BandPass(520f, 0.8f);
        var slamHigh = Biquad.BandPass(1300f, 0.9f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float env = (1f - Mathf.Exp(-t * 2000f)) * Mathf.Exp(-t * 16f);
            data[i] += (slamLow.Process(Noise(rng)) * 5f + slamMid.Process(Noise(rng)) * 4f + slamHigh.Process(Noise(rng)) * 1.8f) * env;
        }

        // A second, smaller knock: the back and then the head/shoulders hitting the floor.
        AddThump(data, rng, 0.09f, 0.8f, 130f, 0.08f);
        var knock = Biquad.BandPass(700f, 1f);
        int k0 = Mathf.RoundToInt(0.09f * Rate);
        for (int i = k0; i < n; i++)
        {
            float t = (float)(i - k0) / Rate;
            data[i] += knock.Process(Noise(rng)) * 2.5f * Mathf.Exp(-t * 30f) * (1f - Mathf.Exp(-t * 2000f));
        }

        // Grit and pebbles crunching under the body, dust settling.
        var crunch = Biquad.BandPass(2600f, 0.7f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float grain = Mathf.PerlinNoise(t * 260f, 1.3f);
            data[i] += crunch.Process(Noise(rng)) * 1.6f * grain * grain * Mathf.Exp(-t * 9f);
        }
        AddPebbles(data, rng, 0.02f, 0.9f, 30, 0.35f);

        // Sub-bass is inaudible on the headset but eats headroom: cut it so the level goes where it is heard.
        HighPass(data, 110f);
        Saturate(data, 4f); // heavy drive: far louder at the same peak, and audible harmonics of the thud

        // The hall answers: strong discrete echoes, then a long reverberant tail.
        data = AddReverb(data, rng, 1f, 0.9f, 1.1f, 3.6f, earlyEchoes: true, echoGain: 0.85f);
        HighPass(data, 90f);
        Saturate(data, 2.2f); // limit the summed peaks again, so hit and echoes are both loud
        Finish(data, 1f, loop: false);
        return Make("FallImpact", data);
    }

    // ---------------------------------------------------------------- helpers

    static void AddCrack(float[] data, System.Random rng, float start, float amp, float freq)
    {
        var band = Biquad.BandPass(freq, 1.2f);
        var body = Biquad.LowPass(400f);
        int i0 = Mathf.RoundToInt(start * Rate);
        int len = Mathf.RoundToInt(0.09f * Rate);
        for (int k = 0; k < len && i0 + k < data.Length; k++)
        {
            float t = (float)k / Rate;
            // A crack is a few rapid clicks (fibres snapping) inside a short burst.
            float clicks = 0.5f + 0.5f * Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 140f));
            float env = Mathf.Exp(-t * 55f);
            data[i0 + k] += (band.Process(Noise(rng)) * 3f * clicks + body.Process(Noise(rng)) * 2f) * env * amp;
        }
    }

    static void AddPebbles(float[] data, System.Random rng, float start, float duration, int count, float amp)
    {
        for (int p = 0; p < count; p++)
        {
            float u = (float)rng.NextDouble();
            float t0 = start + duration * u * u; // denser at the start
            float freq = 1500f + 3500f * (float)rng.NextDouble();
            float a = amp * (0.4f + 0.6f * (float)rng.NextDouble()) * (1f - 0.6f * u);
            int i0 = Mathf.RoundToInt(t0 * Rate);
            int len = Mathf.RoundToInt(0.02f * Rate);
            double phase = rng.NextDouble();
            for (int k = 0; k < len && i0 + k < data.Length; k++)
            {
                float t = (float)k / Rate;
                phase += freq / Rate;
                data[i0 + k] += Mathf.Sin((float)(phase * 2.0 * Mathf.PI)) * Mathf.Exp(-t * 300f) * a;
            }
        }
    }

    /// <summary>A dull, pitched-down knock (body hitting earth).</summary>
    static void AddThump(float[] data, System.Random rng, float start, float amp, float freq, float length)
    {
        int i0 = Mathf.RoundToInt(start * Rate);
        int len = Mathf.RoundToInt(length * 3f * Rate);
        var low = Biquad.LowPass(600f);
        double phase = 0.0;
        for (int k = 0; k < len && i0 + k < data.Length; k++)
        {
            float t = (float)k / Rate;
            float f = freq * (0.6f + 0.4f * Mathf.Exp(-t * 30f));
            phase += f / Rate;
            float env = (1f - Mathf.Exp(-t * 1500f)) * Mathf.Exp(-t / length * 2.5f);
            data[i0 + k] += (Mathf.Sin((float)(phase * 2.0 * Mathf.PI)) * 1.2f + low.Process(Noise(rng)) * 1.5f) * env * amp;
        }
    }

    static void HighPass(float[] data, float freq)
    {
        var a = Biquad.HighPass(freq);
        var b = Biquad.HighPass(freq);
        for (int i = 0; i < data.Length; i++)
            data[i] = b.Process(a.Process(data[i]));
    }

    /// <summary>Soft clipping (tanh): raises loudness and grit without hard clicks.</summary>
    static void Saturate(float[] data, float drive)
    {
        float peak = 1e-4f;
        foreach (var v in data)
            peak = Mathf.Max(peak, Mathf.Abs(v));
        float norm = 1f / (float)System.Math.Tanh(drive);
        for (int i = 0; i < data.Length; i++)
            data[i] = (float)System.Math.Tanh(data[i] / peak * drive) * norm;
    }

    /// <summary>
    /// Schroeder reverb (4 combs + 2 allpasses) with damping, plus optional discrete early echoes.
    /// roomScale stretches the delays (1 = mid-size room); feedback sets the tail length; wet is the tail level.
    /// The clip is extended by <paramref name="tailSeconds"/>.
    /// </summary>
    static float[] AddReverb(float[] dry, System.Random rng, float roomScale, float feedback, float wet, float tailSeconds,
        bool earlyEchoes = false, float echoGain = 0.5f)
    {
        int n = dry.Length + Mathf.RoundToInt(tailSeconds * Rate);
        var input = new float[n];
        System.Array.Copy(dry, input, dry.Length);
        var output = new float[n];
        System.Array.Copy(dry, output, dry.Length);

        float[] combMs = { 29.7f, 37.1f, 41.1f, 43.7f };
        var combOut = new float[n];
        foreach (float ms in combMs)
        {
            int d = Mathf.Max(1, Mathf.RoundToInt(ms * (0.6f + roomScale * 1.6f) * Rate / 1000f));
            var buf = new float[d];
            int pos = 0;
            float damp = 0f;
            for (int i = 0; i < n; i++)
            {
                float y = buf[pos];
                damp = y * 0.6f + damp * 0.4f; // high frequencies die faster (stone, earth)
                buf[pos] = input[i] + damp * feedback;
                pos = (pos + 1) % d;
                combOut[i] += y * 0.25f;
            }
        }
        foreach (float ms in new[] { 5f, 1.7f })
        {
            int d = Mathf.Max(1, Mathf.RoundToInt(ms * Rate / 1000f));
            var buf = new float[d];
            int pos = 0;
            for (int i = 0; i < n; i++)
            {
                float b = buf[pos];
                float y = -0.7f * combOut[i] + b;
                buf[pos] = combOut[i] + 0.7f * b;
                pos = (pos + 1) % d;
                combOut[i] = y;
            }
        }
        var tone = Biquad.LowPass(3000f);
        for (int i = 0; i < n; i++)
            output[i] += tone.Process(combOut[i]) * wet;

        if (earlyEchoes)
        {
            // Distinct slaps from the walls of the hall, each darker and quieter.
            float[] delays = { 0.12f, 0.21f, 0.34f, 0.5f, 0.71f, 0.97f };
            for (int e = 0; e < delays.Length; e++)
            {
                int d = Mathf.RoundToInt((delays[e] + 0.02f * (float)rng.NextDouble()) * Rate);
                float g = echoGain * Mathf.Pow(0.7f, e);
                var lp = Biquad.LowPass(3500f / (1f + e * 0.45f));
                for (int i = 0; i + d < n && i < dry.Length; i++)
                    output[i + d] += lp.Process(dry[i]) * g;
            }
        }

        // Fade out the very end of the tail.
        int fade = Mathf.Min(n / 4, Rate / 2);
        for (int i = 0; i < fade; i++)
            output[n - 1 - i] *= (float)i / fade;
        return output;
    }

    /// <summary>Cross-fades the end into the start so the clip loops without a click.</summary>
    static void MakeLoop(ref float[] data)
    {
        int fade = Rate / 5;
        int n = data.Length;
        for (int i = 0; i < fade; i++)
        {
            float k = (float)i / fade;
            data[i] = data[i] * k + data[n - fade + i] * (1f - k);
        }
        System.Array.Resize(ref data, n - fade);
    }

    static void Finish(float[] data, float peakTarget, bool loop)
    {
        float peak = 1e-4f;
        foreach (var v in data)
            peak = Mathf.Max(peak, Mathf.Abs(v));
        for (int i = 0; i < data.Length; i++)
            data[i] = Mathf.Clamp(data[i] * peakTarget / peak, -1f, 1f);
        if (loop)
            return; // loops are already seamless
        // Tiny fade at the very end against clicks.
        int tail = Mathf.Min(Rate / 100, data.Length);
        for (int i = 0; i < tail; i++)
            data[data.Length - 1 - i] *= (float)i / tail;
    }

    static AudioClip Make(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
