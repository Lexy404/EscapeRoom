using System;

/// <summary>
/// An original, procedurally synthesised piece for the opening slideshow: a slow, mysterious waltz in E minor
/// (fairy-tale style) on celesta, harp and soft strings, with a flute taking the tune the second time round
/// and a little sparkle on top, all in a large hall reverb.
///
/// Pure math, no Unity API: <see cref="Render"/> may run on a worker thread. Returns interleaved stereo at
/// <see cref="Rate"/>; turn it into an AudioClip on the main thread.
/// </summary>
public static class IntroMusic
{
    public const int Rate = 32000;
    public const int Channels = 2;

    const double Bpm = 96.0;
    const double Beat = 60.0 / Bpm;
    const double Bar = Beat * 3.0;

    // Chord tones (MIDI) in a comfortable middle register; the first one is the root.
    static readonly int[] Em = { 52, 55, 59 };
    static readonly int[] C = { 48, 52, 55 };
    static readonly int[] B7 = { 47, 51, 54, 57 };
    static readonly int[] Am = { 45, 48, 52 };

    // One chord per bar of the 16-bar tune.
    static readonly int[][] Chords =
    {
        Em, C, B7, Em,
        Am, C, B7, B7,
        Em, C, Am, B7,
        Am, C, B7, Em,
    };

    // The tune: (MIDI note, length in beats) per bar, 3 beats a bar.
    static readonly double[][] Tune =
    {
        new double[] { 76, 1, 78, 1, 79, 1 },   // E F# G
        new double[] { 83, 2, 81, 1 },          // B   A
        new double[] { 81, 1, 79, 1, 78, 1 },   // A G F#
        new double[] { 76, 3 },                 // E
        new double[] { 84, 1, 83, 1, 81, 1 },   // C B A
        new double[] { 79, 1.5, 81, 0.5, 79, 1 },
        new double[] { 78, 1, 76, 1, 75, 1 },   // F# E D#
        new double[] { 71, 3 },                 // B
        new double[] { 76, 1, 79, 1, 83, 1 },   // E G B
        new double[] { 88, 2, 86, 1 },          // E   D
        new double[] { 84, 1, 83, 1, 81, 1 },   // C B A
        new double[] { 83, 3 },                 // B
        new double[] { 81, 1, 84, 1, 81, 1 },   // A C A
        new double[] { 79, 1, 76, 1, 79, 1 },   // G E G
        new double[] { 83, 1, 81, 1, 78, 1 },   // B A F#
        new double[] { 76, 3 },                 // E
    };

    const int IntroBars = 2;
    const int OutroBars = 2;
    const double TailSeconds = 4.5;

    /// <summary>Total length of the piece in seconds (including the reverb tail).</summary>
    public static double Length => (IntroBars + 32 + OutroBars) * Bar + TailSeconds;

    public static float[] Render(int seed = 7)
    {
        var rng = new Random(seed);
        int frames = (int)(Length * Rate);
        var left = new float[frames];
        var right = new float[frames];

        double tuneStart = IntroBars * Bar;
        double secondPass = tuneStart + 16 * Bar;
        double outro = secondPass + 16 * Bar;

        // Strings and harp under everything: intro on the first chord, the tune twice, outro on the last one.
        for (int bar = 0; bar < IntroBars + 32 + OutroBars; bar++)
        {
            int tuneBar = bar - IntroBars;
            int[] chord = tuneBar < 0 ? Em : tuneBar >= 32 ? Em : Chords[tuneBar % 16];
            double t0 = bar * Bar;
            bool last = bar == IntroBars + 32 + OutroBars - 1;
            Pad(left, right, chord, t0, last ? Bar + 3.0 : Bar, tuneBar < 0 ? 0.6 : 1.0);
            if (bar < IntroBars + 32 + 1)
                Harp(left, right, chord, t0, rng, tuneBar < 0 ? 0.7 : 1.0);
        }

        // First pass: the tune on celesta.
        PlayTune(tuneStart, (t, note, len) => Celesta(left, right, t, note, 0.32, rng));

        // Second pass: a soft flute has the tune, the celesta twinkles chord tones above it.
        PlayTune(secondPass, (t, note, len) => Flute(left, right, t, note - 12, len * Beat, 0.2));
        for (int bar = 0; bar < 16; bar++)
        {
            int[] chord = Chords[bar];
            double t0 = secondPass + bar * Bar;
            Celesta(left, right, t0 + 1.5 * Beat, chord[2] + 24, 0.12, rng);
            Celesta(left, right, t0 + 2.5 * Beat, chord[1] + 24, 0.1, rng);
        }

        // Sparkles: high notes from the E minor pentatonic, mostly in the intro and at the ends of phrases.
        int[] sparkle = { 88, 91, 93, 95, 98, 100, 103 };
        for (double t = 0.3; t < IntroBars * Bar; t += 0.35 + rng.NextDouble() * 0.5)
            Celesta(left, right, t, sparkle[rng.Next(sparkle.Length)], 0.07 + rng.NextDouble() * 0.05, rng);
        foreach (int phraseEnd in new[] { 3, 7, 11, 15, 19, 23, 27, 31 })
        {
            double t0 = tuneStart + phraseEnd * Bar + Beat;
            for (int i = 0; i < 3; i++)
                Celesta(left, right, t0 + i * Beat * 0.5 + rng.NextDouble() * 0.05, sparkle[rng.Next(sparkle.Length)], 0.06, rng);
        }

        // Outro: the tune's last note rings out over the final chord.
        Celesta(left, right, outro, 88, 0.22, rng);
        Celesta(left, right, outro + Beat * 1.5, 83, 0.14, rng);
        Celesta(left, right, outro + Beat * 3, 76, 0.18, rng);

        Reverb(left, right);

        // Normalise and interleave.
        float peak = 1e-6f;
        for (int i = 0; i < frames; i++)
            peak = Math.Max(peak, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
        float gain = 0.85f / peak;
        var data = new float[frames * Channels];
        for (int i = 0; i < frames; i++)
        {
            data[i * 2] = left[i] * gain;
            data[i * 2 + 1] = right[i] * gain;
        }
        return data;
    }

    static void PlayTune(double start, Action<double, int, double> play)
    {
        double t = start;
        foreach (var bar in Tune)
        {
            for (int i = 0; i < bar.Length; i += 2)
            {
                play(t, (int)bar[i], bar[i + 1]);
                t += bar[i + 1] * Beat;
            }
        }
    }

    static double Freq(double midi) => 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);

    /// <summary>
    /// Adds a decaying sine partial (recursive oscillator, cheap) with a short linear attack.
    /// </summary>
    static void Partial(float[] l, float[] r, double start, double freq, double amp, double tau, double attack,
        double length, double pan)
    {
        if (freq >= Rate * 0.45)
            return;
        int s0 = (int)(start * Rate);
        int n = (int)(length * Rate);
        if (s0 >= l.Length)
            return;
        n = Math.Min(n, l.Length - s0);
        double w = 2.0 * Math.PI * freq / Rate;
        double c2 = 2.0 * Math.Cos(w);
        double y1 = Math.Sin(-w), y2 = Math.Sin(-2.0 * w);
        double decay = Math.Exp(-1.0 / (tau * Rate));
        double env = amp;
        int attackN = Math.Max(1, (int)(attack * Rate));
        int releaseN = Math.Min(n, (int)(0.05 * Rate));
        float gl = (float)Math.Sqrt(0.5 * (1.0 - pan)), gr = (float)Math.Sqrt(0.5 * (1.0 + pan));
        for (int i = 0; i < n; i++)
        {
            double y = c2 * y1 - y2;
            y2 = y1;
            y1 = y;
            double a = env;
            if (i < attackN)
                a *= (double)i / attackN;
            if (i > n - releaseN)
                a *= (double)(n - i) / releaseN;
            float v = (float)(y * a);
            l[s0 + i] += v * gl;
            r[s0 + i] += v * gr;
            env *= decay;
        }
    }

    /// <summary>Celesta / music box: a bell-like bar with a bright, quickly fading "ting".</summary>
    static void Celesta(float[] l, float[] r, double t, int midi, double amp, Random rng)
    {
        double f = Freq(midi);
        double pan = (rng.NextDouble() - 0.5) * 0.5;
        double ring = 1.6 * Math.Pow(440.0 / f, 0.25);
        Partial(l, r, t, f, amp, ring, 0.003, ring * 3.0, pan);
        Partial(l, r, t, f * 2.0, amp * 0.22, ring * 0.35, 0.002, ring, pan);
        Partial(l, r, t, f * 3.98, amp * 0.3, 0.07, 0.001, 0.4, pan);
        Partial(l, r, t, f * 6.1, amp * 0.1, 0.035, 0.001, 0.2, pan);
    }

    /// <summary>Harp: a plucked string, upper harmonics dying faster than the fundamental.</summary>
    static void Harp(float[] l, float[] r, int[] chord, double t0, Random rng, double level)
    {
        int bass = chord[0] - 12;
        if (bass < 38)
            bass += 12;
        int third = chord[1], fifth = chord[2];
        int[] pattern = { bass, third, fifth, chord[0] + 12, fifth, third };
        for (int i = 0; i < pattern.Length; i++)
        {
            double t = t0 + i * Beat * 0.5 + rng.NextDouble() * 0.012;
            double f = Freq(pattern[i]);
            double amp = (i == 0 ? 0.16 : 0.1) * level;
            double pan = -0.35 + 0.7 * i / (pattern.Length - 1);
            for (int k = 1; k <= 5; k++)
            {
                double tau = 1.5 / (1.0 + 0.7 * (k - 1));
                Partial(l, r, t, f * k * (1.0 + 0.0004 * (k - 1)), amp / Math.Pow(k, 1.4), tau, 0.002, tau * 3.0, pan);
            }
        }
    }

    /// <summary>Soft strings: detuned saws through a warm low-pass, slow attack, long release.</summary>
    static void Pad(float[] l, float[] r, int[] chord, double t0, double length, double level)
    {
        double attack = 0.45, release = 0.9;
        int s0 = (int)(t0 * Rate);
        int n = Math.Min((int)((length + release) * Rate), l.Length - s0);
        if (n <= 0)
            return;
        int sustainEnd = (int)(length * Rate);
        var notes = new int[chord.Length + 1];
        Array.Copy(chord, notes, chord.Length);
        notes[chord.Length] = chord[0] - 12;

        double cutoff = 2.0 * Math.Sin(Math.PI * 650.0 / Rate); // state-variable filter coefficient
        foreach (int midi in notes)
        {
            for (int side = 0; side < 2; side++)
            {
                double f = Freq(midi) * (side == 0 ? 0.9977 : 1.0023);
                double inc = f / Rate;
                double phase = (midi * 0.137 + side * 0.5) % 1.0;
                double low = 0, band = 0;
                var dst = side == 0 ? l : r;
                double amp = 0.022 * level * (midi < chord[0] ? 1.2 : 1.0);
                for (int i = 0; i < n; i++)
                {
                    phase += inc;
                    if (phase >= 1.0)
                        phase -= 1.0;
                    double saw = 2.0 * phase - 1.0;
                    low += cutoff * band;
                    double high = saw - low - 0.9 * band;
                    band += cutoff * high;
                    double env;
                    double ts = (double)i / Rate;
                    if (ts < attack)
                        env = ts / attack;
                    else if (i < sustainEnd)
                        env = 1.0;
                    else
                        env = Math.Max(0.0, 1.0 - (double)(i - sustainEnd) / (release * Rate));
                    // Gentle swell inside the bar.
                    env *= 0.85 + 0.15 * Math.Sin(Math.PI * Math.Min(1.0, ts / Math.Max(0.1, length)));
                    dst[s0 + i] += (float)(low * amp * env);
                }
            }
        }
    }

    /// <summary>A soft flute: sine with a little second harmonic, breathy attack and delayed vibrato.</summary>
    static void Flute(float[] l, float[] r, double t, int midi, double length, double amp)
    {
        double f = Freq(midi);
        int s0 = (int)(t * Rate);
        int n = Math.Min((int)((length + 0.12) * Rate), l.Length - s0);
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double ts = (double)i / Rate;
            double vib = ts > 0.25 ? 0.004 * Math.Min(1.0, (ts - 0.25) * 3.0) * Math.Sin(2.0 * Math.PI * 5.2 * ts) : 0.0;
            phase += 2.0 * Math.PI * f * (1.0 + vib) / Rate;
            double env = Math.Min(1.0, ts / 0.07);
            if (ts > length)
                env *= Math.Max(0.0, 1.0 - (ts - length) / 0.12);
            double v = (Math.Sin(phase) + 0.18 * Math.Sin(2.0 * phase) + 0.04 * Math.Sin(3.0 * phase)) * env * amp;
            l[s0 + i] += (float)(v * 0.8);
            r[s0 + i] += (float)v;
        }
    }

    /// <summary>A big, soft hall: per channel four damped combs and two all-passes (Schroeder/Freeverb style).</summary>
    static void Reverb(float[] l, float[] r)
    {
        var wetL = ReverbChannel(l, 0);
        var wetR = ReverbChannel(r, 37);
        const float wet = 0.42f, dry = 0.8f;
        for (int i = 0; i < l.Length; i++)
        {
            l[i] = l[i] * dry + wetL[i] * wet;
            r[i] = r[i] * dry + wetR[i] * wet;
        }
    }

    static float[] ReverbChannel(float[] input, int spread)
    {
        int n = input.Length;
        var output = new float[n];
        int preDelay = (int)(0.03 * Rate);
        int[] combs = { 1188, 1263, 1356, 1431 };
        const float feedback = 0.86f, damp = 0.35f;
        foreach (int baseDelay in combs)
        {
            int d = baseDelay + spread;
            var buf = new float[d];
            int idx = 0;
            float filter = 0f;
            for (int i = 0; i < n; i++)
            {
                float x = i >= preDelay ? input[i - preDelay] : 0f;
                float y = buf[idx];
                filter = y * (1f - damp) + filter * damp;
                buf[idx] = x + filter * feedback;
                if (++idx >= d)
                    idx = 0;
                output[i] += y * 0.25f;
            }
        }
        foreach (int baseDelay in new[] { 410, 321 })
        {
            int d = baseDelay + spread / 2;
            var buf = new float[d];
            int idx = 0;
            for (int i = 0; i < n; i++)
            {
                float b = buf[idx];
                float x = output[i];
                buf[idx] = x + b * 0.5f;
                output[i] = b - x;
                if (++idx >= d)
                    idx = 0;
            }
        }
        return output;
    }
}
