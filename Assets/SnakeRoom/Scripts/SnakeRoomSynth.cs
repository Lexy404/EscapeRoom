using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stage 6c: the room's sounds, made from maths at run time (like the room's hiss and the team's DungeonSounds / SpellSounds), so the project
/// needs no audio file and there is no licence to worry about. They are the "built-in" sounds of SnakeRoomAudio: any of them can be replaced by a real
/// recording by dragging an audio clip into the matching slot of the SnakeRoomAudio component (see README_stage6c).
/// All clips are mono, generated once, and cached. The long music loop is built in small pieces over several frames (MusicBuilder).
/// </summary>
public static class SnakeRoomSynth
{
    public const int Rate = 24000;
    const float TwoPi = 6.2831853f;
    static readonly Dictionary<string, AudioClip> s_Cache = new Dictionary<string, AudioClip>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s_Cache.Clear(); }

    // ---------------------------------------------------------------- tiny helpers

    static float Noise(System.Random r) { return (float)(r.NextDouble() * 2.0 - 1.0); }
    static float Frac(float x) { return x - Mathf.Floor(x); }
    static float Saw(float phase) { return 2f * Frac(phase) - 1f; }
    static float LpCoef(float cutoffHz) { return 1f - Mathf.Exp(-TwoPi * cutoffHz / Rate); }
    static float Pow3(float x) { return x * x * x; }

    static AudioClip Finish(string name, float[] data, float peak)
    {
        float max = 0.0001f;
        for (int i = 0; i < data.Length; i++)
            max = Mathf.Max(max, Mathf.Abs(data[i]));
        float g = peak / max;
        for (int i = 0; i < data.Length; i++)
            data[i] *= g;
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Cached(string key, System.Func<AudioClip> make)
    {
        AudioClip c;
        if (s_Cache.TryGetValue(key, out c) && c != null)
            return c;
        c = make();
        s_Cache[key] = c;
        return c;
    }

    // A few feedback echoes: the sound of a big stone room.
    static void Echo(float[] d, float[] delaysSeconds, float[] gains)
    {
        for (int k = 0; k < delaysSeconds.Length; k++)
        {
            int delay = Mathf.Max(1, (int)(delaysSeconds[k] * Rate));
            for (int i = delay; i < d.Length; i++)
                d[i] += d[i - delay] * gains[k];
        }
    }

    // Makes a loop seamless: the last "fade" samples are mixed into the first ones, then cut off.
    static float[] MakeLoop(float[] d, int fade)
    {
        int n = d.Length - fade;
        var o = new float[n];
        for (int i = 0; i < n; i++)
            o[i] = d[i];
        for (int i = 0; i < fade; i++)
        {
            float w = (float)i / fade;                // 0 -> 1
            o[i] = d[i] * w + d[n + i] * (1f - w);
        }
        return o;
    }

    // ---------------------------------------------------------------- one-shot sounds

    /// <summary>A drop of water in a big stone room: a soft tick, a rising "bloop", echoes.</summary>
    public static AudioClip Drip(int variant)
    {
        int v = Mathf.Abs(variant) % 4;
        return Cached("drip" + v, () =>
        {
            var r = new System.Random(100 + v);
            var d = new float[(int)(2.2f * Rate)];
            float f0 = 520f + 140f * v + (float)r.NextDouble() * 120f;
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < (int)(0.09f * Rate); i++)
            {
                float t = (float)i / Rate;
                float f = f0 * Mathf.Lerp(1f, 1.35f, Mathf.Clamp01(t / 0.03f));
                phase += f / Rate;
                float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 62f);
                lp += (Noise(r) - lp) * 0.4f;
                d[i] = Mathf.Sin(TwoPi * phase) * env * 0.9f + lp * Mathf.Exp(-t * 400f) * 0.5f;
            }
            Echo(d, new[] { 0.19f, 0.37f, 0.61f, 0.93f }, new[] { 0.34f, 0.25f, 0.17f, 0.1f });
            return Finish("SR_Drip" + v, d, 0.6f);
        });
    }

    /// <summary>The first emergence of the basilisk: a deep rumble, stone grinding, a low swell, a long hiss. About 4.5 seconds.</summary>
    public static AudioClip Emerge()
    {
        return Cached("emerge", () =>
        {
            var r = new System.Random(21);
            int n = (int)(4.6f * Rate);
            var d = new float[n];
            float lpA = 0f, lpB = 0f, lpC = 0f, lpD = 0f;
            float p1 = 0f, p2 = 0f, p3 = 0f, p4 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = Noise(r);
                // deep rumble
                lpA += (noise - lpA) * LpCoef(90f);
                float rumbleEnv = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 3.6f)), 1.5f);
                p1 += 38f / Rate; p2 += 57f / Rate;
                float rumble = (lpA * 9f + Mathf.Sin(TwoPi * p1) * 0.7f + Mathf.Sin(TwoPi * p2) * 0.4f) * rumbleEnv;
                // stone grinding (band of noise, catching and slipping)
                lpB += (noise - lpB) * LpCoef(900f);
                lpC += (noise - lpC) * LpCoef(160f);
                float wobble = 0.6f + 0.4f * Mathf.Sin(TwoPi * 4.3f * t);
                float grindEnv = Mathf.Clamp01((t - 0.3f) / 0.6f) * Mathf.Clamp01((3.1f - t) / 0.8f);
                float grind = (lpB - lpC) * 3.2f * wobble * grindEnv;
                // a low "brass" swell
                p3 += 55f / Rate; p4 += 55.6f / Rate;
                lpD += ((Saw(p3) + Saw(p4)) * 0.5f - lpD) * LpCoef(260f);
                float swell = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.8f) / 3.2f)), 2f);
                float brass = lpD * 1.6f * swell;
                // the hiss as the head comes out
                float hiss = (noise - lpB) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 2.0f) / 2.4f)), 2f) * 0.55f;
                d[i] = rumble * 0.55f + grind + brass * 0.6f + hiss;
            }
            Echo(d, new[] { 0.23f, 0.47f }, new[] { 0.28f, 0.16f });
            return Finish("SR_Emerge", d, 0.85f);
        });
    }

    /// <summary>A snake whisper: airy "s-s-sh" syllables. About 1.8 seconds.</summary>
    public static AudioClip Whisper(int variant)
    {
        int v = Mathf.Abs(variant) % 3;
        return Cached("whisper" + v, () =>
        {
            var r = new System.Random(300 + v);
            int n = (int)(1.8f * Rate);
            var d = new float[n];
            // three syllables
            float[] start = { 0.05f, 0.55f + 0.1f * v, 1.0f + 0.12f * v };
            float[] len = { 0.38f, 0.32f, 0.6f };
            float lpLo = 0f, lpHi = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = Noise(r);
                lpLo += (noise - lpLo) * LpCoef(1700f + 250f * v);
                lpHi += (noise - lpHi) * LpCoef(4800f);
                float band = lpHi - lpLo;
                float env = 0f;
                for (int s = 0; s < 3; s++)
                {
                    float u = (t - start[s]) / len[s];
                    if (u > 0f && u < 1f) env = Mathf.Max(env, Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2f) * (s == 2 ? 1f : 0.75f));
                }
                d[i] = band * env;
            }
            Echo(d, new[] { 0.14f, 0.31f }, new[] { 0.3f, 0.18f });
            return Finish("SR_Whisper" + v, d, 0.5f);
        });
    }

    /// <summary>A long, low exhale (the breath of something very big). About 1.8 seconds.</summary>
    public static AudioClip Breath()
    {
        return Cached("breath", () =>
        {
            var r = new System.Random(41);
            int n = (int)(1.9f * Rate);
            var d = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / 1.9f;
                float noise = Noise(r);
                float cutoff = Mathf.Lerp(1500f, 380f, u);
                lp += (noise - lp) * LpCoef(cutoff);
                lp2 += (noise - lp2) * LpCoef(120f);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.7f)), 2f);
                d[i] = (lp * 1.6f + lp2 * 3f) * env;
            }
            return Finish("SR_Breath", d, 0.55f);
        });
    }

    /// <summary>The body of the tail dragging over stone: a loop. About 2 seconds.</summary>
    public static AudioClip TailLoop()
    {
        return Cached("tail", () =>
        {
            var r = new System.Random(61);
            int fade = (int)(0.3f * Rate);
            int n = (int)(2.0f * Rate) + fade;
            var d = new float[n];
            float lp = 0f, lp2 = 0f, lp3 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = Noise(r);
                lp += (noise - lp) * LpCoef(330f);
                lp2 += (noise - lp2) * LpCoef(2200f);
                lp3 += (noise - lp3) * LpCoef(900f);
                float slow = 0.65f + 0.35f * Mathf.Sin(TwoPi * 1.5f * t);
                float rub = (lp2 - lp3) * (0.5f + 0.5f * Mathf.Sin(TwoPi * 3f * t + 1.3f));
                d[i] = (lp * 3.2f * slow + rub * 1.8f);
            }
            return Finish("SR_TailLoop", MakeLoop(d, fade), 0.6f);
        });
    }

    /// <summary>Fire: a soft roar with crackles and pops, a loop. About 3 seconds.</summary>
    public static AudioClip FireLoop()
    {
        return Cached("fire", () =>
        {
            var r = new System.Random(77);
            int fade = (int)(0.35f * Rate);
            int n = (int)(3.0f * Rate) + fade;
            var d = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float noise = Noise(r);
                lp += (noise - lp) * LpCoef(220f);
                lp2 += (noise - lp2) * LpCoef(1200f);
                d[i] = lp * 2.4f + (lp2 - lp) * 0.25f * (0.6f + 0.4f * Noise(r));
            }
            // crackles: short bursts of noise at random moments
            int events = 85;
            for (int e = 0; e < events; e++)
            {
                int at = r.Next(0, n - 400);
                float amp = 0.25f + 1.6f * Pow3((float)r.NextDouble());
                int len = 40 + r.Next(0, 260);
                float lpPop = 0f;
                float cut = 0.25f + 0.6f * (float)r.NextDouble();
                for (int k = 0; k < len && at + k < n; k++)
                {
                    float env = Mathf.Exp(-k / (len * 0.28f));
                    lpPop += (Noise(r) - lpPop) * cut;
                    d[at + k] += (Noise(r) - lpPop * 0.5f) * env * amp * 0.6f;
                }
            }
            return Finish("SR_FireLoop", MakeLoop(d, fade), 0.6f);
        });
    }

    /// <summary>Incendio: the fire catches (a soft whoosh and a low thump). About 1.6 seconds.</summary>
    public static AudioClip Ignite()
    {
        return Cached("ignite", () =>
        {
            var r = new System.Random(88);
            int n = (int)(1.7f * Rate);
            var d = new float[n];
            float lp = 0f, ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = Noise(r);
                float cutoff = Mathf.Lerp(150f, 2600f, Mathf.Clamp01(t / 0.5f));
                lp += (noise - lp) * LpCoef(cutoff);
                float env = Mathf.Clamp01(t / 0.12f) * Mathf.Exp(-Mathf.Max(0f, t - 0.3f) * 2.4f);
                ph += 60f / Rate;
                d[i] = lp * 2.2f * env + Mathf.Sin(TwoPi * ph) * Mathf.Exp(-t * 7f) * 0.9f;
            }
            return Finish("SR_Ignite", d, 0.75f);
        });
    }

    /// <summary>The green flames go out: a falling magic tone, a hiss, a few sparkles. About 2.2 seconds.</summary>
    public static AudioClip Extinguish()
    {
        return Cached("extinguish", () =>
        {
            var r = new System.Random(93);
            int n = (int)(2.3f * Rate);
            var d = new float[n];
            float ph = 0f, ph2 = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / 2.3f;
                float f = Mathf.Lerp(1500f, 260f, Mathf.Pow(u, 0.6f)) * (1f + 0.02f * Mathf.Sin(TwoPi * 6f * t));
                ph += f / Rate; ph2 += f * 1.5f / Rate;
                float env = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 1.9f);
                float noise = Noise(r);
                lp += (noise - lp) * 0.35f;
                float hiss = (noise - lp) * Mathf.Exp(-t * 3.2f) * Mathf.Clamp01(t / 0.02f);
                d[i] = (Mathf.Sin(TwoPi * ph) * 0.6f + Mathf.Sin(TwoPi * ph2) * 0.25f) * env + hiss * 0.5f;
            }
            float[] notes = { 2349f, 2793f, 3520f, 2637f };
            for (int k = 0; k < notes.Length; k++)
            {
                int at = (int)((0.15f + 0.22f * k) * Rate);
                for (int i = 0; i < (int)(0.6f * Rate) && at + i < n; i++)
                {
                    float t = (float)i / Rate;
                    d[at + i] += Mathf.Sin(TwoPi * notes[k] * t) * Mathf.Exp(-t * 7f) * 0.22f;
                }
            }
            Echo(d, new[] { 0.21f, 0.43f }, new[] { 0.25f, 0.14f });
            return Finish("SR_Extinguish", d, 0.7f);
        });
    }

    /// <summary>A heavy metal ring: the shield lands, or is moved. About 2 seconds.</summary>
    public static AudioClip ShieldClang()
    {
        return Cached("clang", () =>
        {
            var r = new System.Random(105);
            int n = (int)(2.2f * Rate);
            var d = new float[n];
            float[] ratio = { 1f, 2.76f, 5.4f, 8.93f };
            float[] decay = { 2.6f, 3.6f, 5.5f, 8f };
            float[] amp = { 0.6f, 0.4f, 0.25f, 0.15f };
            const float f0 = 392f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float s = 0f;
                for (int k = 0; k < 4; k++)
                    s += Mathf.Sin(TwoPi * f0 * ratio[k] * t) * Mathf.Exp(-t * decay[k]) * amp[k];
                lp += (Noise(r) - lp) * 0.5f;
                d[i] = s * Mathf.Clamp01(t / 0.002f) + lp * Mathf.Exp(-t * 90f) * 0.7f;
            }
            Echo(d, new[] { 0.17f, 0.36f }, new[] { 0.22f, 0.12f });
            return Finish("SR_ShieldClang", d, 0.7f);
        });
    }

    /// <summary>The light is gathered by the shield and thrown back: a rising shimmer. About 1.7 seconds.</summary>
    public static AudioClip RayReturn()
    {
        return Cached("ray", () =>
        {
            var r = new System.Random(111);
            int n = (int)(1.8f * Rate);
            var d = new float[n];
            float ph = 0f, ph2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / 1.8f;
                float f = Mathf.Lerp(420f, 2200f, u * u);
                ph += f / Rate; ph2 += f * 2.01f / Rate;
                float trem = 0.7f + 0.3f * Mathf.Sin(TwoPi * 11f * t);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)), 1.6f);
                d[i] = (Mathf.Sin(TwoPi * ph) * 0.6f + Mathf.Sin(TwoPi * ph2) * 0.2f) * env * trem;
            }
            float[] sp = { 2637f, 3136f, 3951f };
            for (int k = 0; k < 7; k++)
            {
                int at = (int)((0.5f + 0.15f * k) * Rate);
                float fq = sp[r.Next(0, sp.Length)];
                for (int i = 0; i < (int)(0.35f * Rate) && at + i < n; i++)
                {
                    float t = (float)i / Rate;
                    d[at + i] += Mathf.Sin(TwoPi * fq * t) * Mathf.Exp(-t * 11f) * 0.18f;
                }
            }
            Echo(d, new[] { 0.2f, 0.41f }, new[] { 0.2f, 0.1f });
            return Finish("SR_RayReturn", d, 0.6f);
        });
    }

    /// <summary>The basilisk turns to stone: a deep boom, cracking stone that gets denser and then dies, a falling tone. About 5 seconds.</summary>
    public static AudioClip Petrify()
    {
        return Cached("petrify", () =>
        {
            var r = new System.Random(121);
            int n = (int)(5.2f * Rate);
            var d = new float[n];
            float lp = 0f, ph = 0f, ph2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = Noise(r);
                lp += (noise - lp) * LpCoef(170f);
                ph += 44f / Rate;
                float boom = Mathf.Sin(TwoPi * ph) * Mathf.Exp(-t * 1.1f) * Mathf.Clamp01(t / 0.03f);
                float rumble = lp * 6f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 4.6f)), 1.4f);
                float f = Mathf.Lerp(150f, 38f, Mathf.Clamp01(t / 4.5f));
                ph2 += f / Rate;
                float fall = Mathf.Sin(TwoPi * ph2) * 0.35f * Mathf.Clamp01((t - 0.2f) / 0.6f) * Mathf.Clamp01((4.8f - t) / 1.2f);
                d[i] = boom * 1.1f + rumble * 0.6f + fall * 0.5f;
            }
            // cracks: dense at the start of the petrification, thinning out
            for (int e = 0; e < 70; e++)
            {
                float tAt = 0.25f + 3.6f * Mathf.Pow((float)r.NextDouble(), 1.7f);
                int at = (int)(tAt * Rate);
                int len = 200 + r.Next(0, 900);
                float amp = 0.3f + 1.2f * (float)r.NextDouble();
                float lpc = 0f;
                float cut = 0.1f + 0.5f * (float)r.NextDouble();
                for (int k = 0; k < len && at + k < n; k++)
                {
                    lpc += (Noise(r) - lpc) * cut;
                    d[at + k] += lpc * Mathf.Exp(-k / (len * 0.25f)) * amp;
                }
            }
            Echo(d, new[] { 0.29f, 0.6f }, new[] { 0.28f, 0.16f });
            return Finish("SR_Petrify", d, 0.9f);
        });
    }

    /// <summary>A bright, major resolution after the snake is defeated: a D-major chord and a rising bell arpeggio (D F# A D). About 3.4 seconds.</summary>
    public static AudioClip Success()
    {
        // Stage 8b: MAJOR (stage 7 was D minor). D major chord pad + a rising bell arpeggio D5 F#5 A5 D6 and a last long D6 bell.
        return Cached("success8b", () =>
        {
            int n = (int)(3.4f * Rate);
            var d = new float[n];
            float[] chord = { 146.83f, 220f, 293.66f, 369.99f };                 // D3 A3 D4 F#4: D major
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((3.2f - t) / 1.6f);
                float s = 0f;
                for (int k = 0; k < chord.Length; k++)
                    s += Mathf.Sin(TwoPi * chord[k] * t) * 0.16f + Mathf.Sin(TwoPi * chord[k] * 1.003f * t) * 0.1f;
                d[i] = s * env * env;
            }
            float[] notes = { 587.33f, 739.99f, 880f, 1174.66f };                 // D5 F#5 A5 D6
            float[] when = { 0.15f, 0.40f, 0.65f, 0.95f };
            for (int b = 0; b < notes.Length; b++)
            {
                int at = (int)(when[b] * Rate);
                float bell = notes[b];
                float decay = b == notes.Length - 1 ? 1.4f : 2.6f;
                for (int i = 0; i < (int)(2.2f * Rate) && at + i < n; i++)
                {
                    float t = (float)i / Rate;
                    float e = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * decay);
                    d[at + i] += (Mathf.Sin(TwoPi * bell * t) + 0.35f * Mathf.Sin(TwoPi * bell * 2.01f * t) + 0.12f * Mathf.Sin(TwoPi * bell * 3.97f * t)) * e * 0.16f;
                }
            }
            Echo(d, new[] { 0.27f, 0.53f }, new[] { 0.25f, 0.15f });
            return Finish("SR_Success", d, 0.6f);
        });
    }

    /// <summary>Glacius: icy sparkles and a short freezing crackle. About 3 seconds.</summary>
    public static AudioClip GlaciusChime()
    {
        return Cached("glacius", () =>
        {
            var r = new System.Random(131);
            int n = (int)(3.2f * Rate);
            var d = new float[n];
            float[] fq = { 1568f, 1976f, 2349f, 2637f, 3136f, 3951f };
            for (int k = 0; k < 14; k++)
            {
                float tAt = 0.05f + 1.7f * Mathf.Pow((float)r.NextDouble(), 1.2f);
                int at = (int)(tAt * Rate);
                float f = fq[r.Next(0, fq.Length)];
                float amp = 0.2f + 0.5f * (float)r.NextDouble();
                for (int i = 0; i < (int)(1.1f * Rate) && at + i < n; i++)
                {
                    float t = (float)i / Rate;
                    d[at + i] += Mathf.Sin(TwoPi * f * t) * Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 5.5f) * amp;
                }
            }
            float lp = 0f;
            for (int i = 0; i < (int)(0.7f * Rate); i++)
            {
                float t = (float)i / Rate;
                lp += (Noise(r) - lp) * 0.6f;
                float crackle = Noise(r) > 0.93f ? Noise(r) : 0f;
                d[i] += (crackle * 0.8f + (Noise(r) - lp) * 0.08f) * Mathf.Exp(-t * 4f);
            }
            Echo(d, new[] { 0.19f, 0.4f, 0.7f }, new[] { 0.3f, 0.2f, 0.12f });
            return Finish("SR_Glacius", d, 0.55f);
        });
    }

    /// <summary>The iron gate groaning as it rises (it plays together with the stone grinding sound the room already has). About 3.2 seconds.</summary>
    public static AudioClip GateGroan()
    {
        return Cached("gate", () =>
        {
            var r = new System.Random(141);
            int n = (int)(3.3f * Rate);
            var d = new float[n];
            float p1 = 0f, p2 = 0f, lp = 0f, lpB = 0f, lpC = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / 3.3f;
                float f = 62f + 26f * Mathf.Sin(Mathf.PI * u) + 4f * Mathf.Sin(TwoPi * 5f * t);
                p1 += f / Rate; p2 += f * 1.505f / Rate;
                lp += ((Saw(p1) + 0.6f * Saw(p2)) - lp) * LpCoef(420f);
                float noise = Noise(r);
                lpB += (noise - lpB) * LpCoef(2600f);
                lpC += (noise - lpC) * LpCoef(700f);
                float env = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((3.3f - t) / 0.7f);
                float squeal = (lpB - lpC) * 2.4f * (0.4f + 0.6f * Mathf.Abs(Mathf.Sin(TwoPi * 1.7f * t)));
                d[i] = (lp * 0.9f + squeal * 0.45f) * env;
            }
            return Finish("SR_GateGroan", d, 0.7f);
        });
    }

    // ---------------------------------------------------------------- the music

    /// <summary>
    /// The three moods of the room's music (see MusicBuilder). Replace any of them with a real recording in SnakeRoomAudio (Music Clip, Music Tense Clip, Music Victory Clip).
    /// </summary>
    public enum Mood { Calm, Tense, Victory }

    /// <summary>
    /// Stage 6d: the room's music, three moods, each a seamless 32-second loop (all made from maths; no file, no licence).
    ///   Calm    - dark and mysterious: a low drone, a slow soft pad, far bells. Almost no noise.
    ///   Tense   - after the basilisk appears: a lower, uneasy drone (a half-step rub), a slow heartbeat, rare thin high notes.
    ///   Victory - after it turned to stone: a warm, calm major pad and gentle bells.
    /// It is built 2,500 samples per frame (Step) so the game never stutters. Every frequency of the drones is a whole number of
    /// cycles in 32 s (a multiple of 1/32 Hz), and everything else repeats inside the loop, so the loop point has no click.
    /// </summary>
    public class MusicBuilder
    {
        const float Seconds = 32f;
        const int Total = (int)(Seconds * Rate);
        const int PerStep = 2500;
        readonly float[] m_Data = new float[Total];
        readonly Mood m_Mood;
        int m_Index;
        float m_LpWind, m_LpPad;
        readonly System.Random m_Rng;

        static readonly float[][] CalmChords =
        {
            new[] { 110.00f, 130.81f, 164.81f, 220.00f },     // A minor
            new[] { 87.31f, 130.81f, 164.81f, 220.00f },      // F major 7, open
            new[] { 73.42f, 110.00f, 146.83f, 174.61f },      // D minor
            new[] { 82.41f, 123.47f, 164.81f, 207.65f },      // E, open and tense
        };
        static readonly float[][] TenseChords =
        {
            new[] { 110.00f, 130.81f, 155.56f, 220.00f },     // A diminished
            new[] { 116.54f, 138.59f, 174.61f, 233.08f },     // B-flat minor
            new[] { 98.00f, 116.54f, 146.83f, 196.00f },      // G minor
            new[] { 103.83f, 123.47f, 155.56f, 207.65f },     // A-flat / G-sharp, uneasy
        };
        static readonly float[][] VictoryChords =
        {
            new[] { 146.83f, 185.00f, 220.00f, 293.66f },     // D major
            new[] { 110.00f, 138.59f, 164.81f, 220.00f },     // A major
            new[] { 123.47f, 146.83f, 185.00f, 246.94f },     // B minor
            new[] { 98.00f, 123.47f, 146.83f, 196.00f },      // G major
        };

        static readonly float[] StingPitches = { 932.25f, 698.5f, 830.5f, 622.25f };

        public MusicBuilder() : this(Mood.Calm) { }

        public MusicBuilder(Mood mood)
        {
            m_Mood = mood;
            m_Rng = new System.Random(2026 + (int)mood * 17);
        }

        public bool Done { get { return m_Index >= Total; } }
        public AudioClip Result { get; private set; }
        public Mood MoodOf { get { return m_Mood; } }

        public void Step()
        {
            if (Done) return;
            int end = Mathf.Min(Total, m_Index + PerStep);
            for (; m_Index < end; m_Index++)
                m_Data[m_Index] = Sample(m_Index);
            if (Done)
                Finalise();
        }

        // the sum of overlapping chords, each fading in and out over 16 s (they start 8 s apart)
        float Pad(float t, float[][] chords)
        {
            float pad = 0f;
            for (int c = 0; c < 4; c++)
            {
                float start = c * 8f - 4f;
                float local = t - start;
                local = local - Seconds * Mathf.Floor(local / Seconds);          // 0..32, continuous through the loop point
                if (local >= 16f) continue;
                float w = Mathf.Sin(Mathf.PI * local / 16f);
                w *= w;
                float acc = 0f;
                var notes = chords[c];
                for (int k = 0; k < notes.Length; k++)
                {
                    float f = notes[k] * 2f;          // an octave up: small speakers and headset speakers can't reproduce the lowest notes
                    acc += Saw(f * local) + Saw(f * 1.004f * local + 0.31f) + Saw(f * 0.996f * local + 0.67f);
                }
                pad += acc * w;
            }
            return pad;
        }

        float Sample(int i)
        {
            float t = (float)i / Rate;
            float s = 0f;
            float noise = Noise(m_Rng);
            switch (m_Mood)
            {
                case Mood.Calm:
                {
                    float breath = 0.75f + 0.25f * Mathf.Sin(TwoPi * 2f * t / Seconds);
                    s += (Mathf.Sin(TwoPi * 55f * t) * 0.10f + Mathf.Sin(TwoPi * 82.5f * t) * 0.07f + Mathf.Sin(TwoPi * 110f * t) * 0.06f + Mathf.Sin(TwoPi * 27.5f * t) * 0.05f) * breath;
                    m_LpPad += (Pad(t, CalmChords) - m_LpPad) * LpCoef(900f + 200f * Mathf.Sin(TwoPi * t / 16f));
                    s += m_LpPad * 0.085f;
                    // a very thin, low breath of air (it was too loud in 6c and sounded like static)
                    m_LpWind += (noise - m_LpWind) * LpCoef(240f);
                    s += m_LpWind * (0.5f + 0.5f * Mathf.Sin(TwoPi * 3f * t / Seconds + 1.1f)) * 0.07f;
                    break;
                }
                case Mood.Tense:
                {
                    // the drone and its half-step neighbour rub against each other (a slow, uneasy beating)
                    float breath = 0.7f + 0.3f * Mathf.Sin(TwoPi * 4f * t / Seconds);
                    s += (Mathf.Sin(TwoPi * 55f * t) * 0.10f + Mathf.Sin(TwoPi * 58.28125f * t) * 0.09f + Mathf.Sin(TwoPi * 110f * t) * 0.07f
                        + Mathf.Sin(TwoPi * 116.5625f * t) * 0.06f + Mathf.Sin(TwoPi * 27.5f * t) * 0.05f) * breath;
                    m_LpPad += (Pad(t, TenseChords) - m_LpPad) * LpCoef(700f + 150f * Mathf.Sin(TwoPi * t / 8f));
                    s += m_LpPad * 0.075f;
                    // a slow heartbeat: a soft double thump every 1.6 s (20 per loop)
                    float tau = t - 1.6f * Mathf.Floor(t / 1.6f);
                    float beat = (Mathf.Sin(TwoPi * 46f * tau) + 0.7f * Mathf.Sin(TwoPi * 92f * tau)) * Mathf.Exp(-tau * 16f) * Mathf.Clamp01(tau / 0.004f);
                    float tau2 = tau - 0.30f;
                    if (tau2 > 0f) beat += 0.6f * (Mathf.Sin(TwoPi * 40f * tau2) + 0.7f * Mathf.Sin(TwoPi * 80f * tau2)) * Mathf.Exp(-tau2 * 18f) * Mathf.Clamp01(tau2 / 0.004f);
                    s += beat * 0.16f;
                    // a rare thin high note that swells and fades (every 8 s, a different pitch each time)
                    float sting = t - 8f * Mathf.Floor(t / 8f);
                    int which = (int)(t / 8f) % 4;
                    float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(sting / 6f)), 2f);
                    s += Mathf.Sin(TwoPi * StingPitches[which] * sting + 1.5f * Mathf.Sin(TwoPi * 4.5f * sting)) * env * 0.05f;
                    m_LpWind += (noise - m_LpWind) * LpCoef(200f);
                    s += m_LpWind * 0.05f;
                    break;
                }
                default:        // Victory: warm and calm, no noise at all
                {
                    float breath = 0.8f + 0.2f * Mathf.Sin(TwoPi * 2f * t / Seconds);
                    s += (Mathf.Sin(TwoPi * 73.4375f * t) * 0.08f + Mathf.Sin(TwoPi * 110.15625f * t) * 0.06f + Mathf.Sin(TwoPi * 146.875f * t) * 0.05f) * breath;
                    m_LpPad += (Pad(t, VictoryChords) - m_LpPad) * LpCoef(1300f + 250f * Mathf.Sin(TwoPi * t / 16f));
                    s += m_LpPad * 0.10f;
                    break;
                }
            }
            return s;
        }

        void AddBell(float freq, float whenSeconds, float lengthSeconds, float amp, float decay)
        {
            int at = (int)(whenSeconds * Rate);
            int len = (int)(lengthSeconds * Rate);
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / Rate;
                float e = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * decay);
                float v = (Mathf.Sin(TwoPi * freq * t) + 0.3f * Mathf.Sin(TwoPi * freq * 2.0f * t) + 0.12f * Mathf.Sin(TwoPi * freq * 2.76f * t)) * e * amp;
                m_Data[(at + i) % Total] += v;            // wraps round, so a tail continues over the loop point
            }
        }

        void Finalise()
        {
            if (m_Mood == Mood.Calm)
            {
                float[] notes = { 440f, 523.25f, 659.25f, 392f, 587.33f, 329.63f };
                float[] when = { 3.0f, 9.5f, 14.0f, 19.2f, 24.5f, 28.8f };
                for (int b = 0; b < notes.Length; b++) AddBell(notes[b], when[b], 5.5f, 0.12f, 0.9f);
            }
            else if (m_Mood == Mood.Victory)
            {
                // a slow, gentle D-major pentatonic phrase, one bell every 2 s, twice through
                float[] phrase = { 587.33f, 739.99f, 880f, 739.99f, 659.25f, 880f, 987.77f, 880f };
                for (int k = 0; k < 16; k++) AddBell(phrase[k % 8], 0.5f + k * 2f, 4.5f, 0.10f, 1.1f);
            }
            // a soft echo of everything (circular)
            int d1 = (int)(0.37f * Rate), d2 = (int)(0.83f * Rate);
            var echo = new float[Total];
            for (int i = 0; i < Total; i++)
                echo[i] = m_Data[i] + 0.22f * m_Data[(i - d1 + Total) % Total] + 0.13f * m_Data[(i - d2 + Total) % Total];
            Result = Finish("SR_Music_" + m_Mood, echo, 0.7f);
        }
    }

    // ---------------------------------------------------------------- stage 6d: a torch catching fire

    /// <summary>A torch lighting: a soft "whoomp" of air, a short rising flare and a few crackles. About 1.6 seconds.</summary>
    public static AudioClip TorchIgnite()
    {
        return Cached("torchIgnite", () =>
        {
            var r = new System.Random(77);
            int n = (int)(1.6f * Rate);
            var d = new float[n];
            float lpA = 0f, lpB = 0f, ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = Noise(r);
                lpA += (noise - lpA) * LpCoef(700f + 1800f * Mathf.Clamp01(t / 0.35f));
                float whoomp = lpA * Mathf.Clamp01(t / 0.06f) * Mathf.Exp(-Mathf.Max(0f, t - 0.12f) * 3.2f);
                ph += Mathf.Lerp(70f, 45f, Mathf.Clamp01(t / 0.5f)) / Rate;
                float thump = Mathf.Sin(TwoPi * ph) * Mathf.Exp(-t * 6f) * Mathf.Clamp01(t / 0.01f);
                lpB += (noise - lpB) * 0.5f;
                d[i] = whoomp * 0.9f + thump * 0.7f;
            }
            for (int e = 0; e < 18; e++)
            {
                int at = (int)((0.15f + 1.2f * (float)r.NextDouble()) * Rate);
                int len = 120 + r.Next(0, 500);
                float amp = 0.12f + 0.25f * (float)r.NextDouble();
                float lp = 0f;
                for (int k = 0; k < len && at + k < n; k++)
                {
                    lp += (Noise(r) - lp) * 0.6f;
                    d[at + k] += lp * Mathf.Exp(-k / (len * 0.25f)) * amp;
                }
            }
            Echo(d, new[] { 0.21f }, new[] { 0.2f });
            return Finish("SR_TorchIgnite", d, 0.7f);
        });
    }
}
