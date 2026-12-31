using UnityEngine;

/// <summary>
/// The one sound of the spider tunnel still made in code: the queen's mandibles clacking as she winds up for a
/// charge (with the recorded shriek on top). Every other spider sound is a recording (SpiderSwarm's clips).
/// </summary>
public static class SpiderSounds
{
    const int Rate = 32000;
    static AudioClip[] s_Chitter = new AudioClip[3];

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
}
