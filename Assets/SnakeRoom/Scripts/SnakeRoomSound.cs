using UnityEngine;

/// <summary>A hissing sound made from noise, so we don't need any audio file.</summary>
public static class SnakeRoomSound
{
    static AudioClip s_Hiss, s_Grind, s_Thud;

    /// <summary>Stage 16: how loud the snake's sounds are (1 = as before). The hiss came back so often that it was tiring.</summary>
    public static float HissGain = 0.45f;
    public static float StoneGain = 0.7f;

    // Stage 4c: a few AudioSources are reused instead of making (and destroying) a new object for every hiss.
    const int PoolSize = 8;
    static AudioSource[] s_Pool;
    static int s_Next;

    public static AudioClip Hiss()
    {
        if (s_Hiss != null)
            return s_Hiss;
        int rate = 22050;
        int count = rate * 2;
        var data = new float[count];
        var random = new System.Random(7);
        float low = 0f;
        for (int i = 0; i < count; i++)
        {
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            low = low * 0.85f + noise * 0.15f;
            float high = noise - low;                    // only the high, hissy part of the noise
            float t = (float)i / count;
            float fade = Mathf.Sin(t * Mathf.PI);        // quiet - loud - quiet
            data[i] = high * fade * fade * 0.45f;
        }
        s_Hiss = AudioClip.Create("Hiss", count, 1, rate, false);
        s_Hiss.SetData(data, 0);
        return s_Hiss;
    }

    /// <summary>Stage 4e: heavy stone scraping (a hatch cover sliding), made from noise like the hiss. About 1.6 seconds.</summary>
    public static AudioClip Grind()
    {
        if (s_Grind != null)
            return s_Grind;
        int rate = 22050;
        int count = (int)(rate * 1.6f);
        var data = new float[count];
        var random = new System.Random(11);
        float low = 0f, rumble = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            low = low * 0.93f + noise * 0.07f;                       // a dull, low scrape
            rumble = rumble * 0.998f + noise * 0.002f;                // the deep rumble underneath
            float wobble = 0.65f + 0.35f * Mathf.Sin(t * 1.6f * 2f * Mathf.PI * 5.5f);      // stone catching and slipping
            float fade = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((1f - t) / 0.35f);
            data[i] = (low * 2.2f + rumble * 14f) * wobble * fade * 0.5f;
        }
        s_Grind = AudioClip.Create("Grind", count, 1, rate, false);
        s_Grind.SetData(data, 0);
        return s_Grind;
    }

    /// <summary>Stage 4e: a short heavy thud (a hatch cover dropping into place). About 0.5 seconds.</summary>
    public static AudioClip Thud()
    {
        if (s_Thud != null)
            return s_Thud;
        int rate = 22050;
        int count = (int)(rate * 0.5f);
        var data = new float[count];
        var random = new System.Random(5);
        float low = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            low = low * 0.9f + noise * 0.1f;
            float body = Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-t * 9f);
            float crack = low * Mathf.Exp(-t * 22f);
            data[i] = Mathf.Clamp(body * 0.8f + crack * 1.6f, -1f, 1f) * 0.8f;
        }
        s_Thud = AudioClip.Create("Thud", count, 1, rate, false);
        s_Thud.SetData(data, 0);
        return s_Thud;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_Pool = null;
        s_Hiss = null;
        s_Grind = null;
        s_Thud = null;
        s_Next = 0;
    }

    static AudioSource Next()
    {
        if (s_Pool == null || s_Pool.Length != PoolSize)
            s_Pool = new AudioSource[PoolSize];
        for (int k = 0; k < PoolSize; k++)
        {
            int i = (s_Next + k) % PoolSize;
            if (s_Pool[i] == null)
            {
                var go = new GameObject("HissSound " + i);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.minDistance = 2f;
                source.maxDistance = 40f;
                source.clip = Hiss();
                s_Pool[i] = source;
            }
            if (!s_Pool[i].isPlaying)
            {
                s_Next = (i + 1) % PoolSize;
                return s_Pool[i];
            }
        }
        // all busy: take the next one in turn (the oldest hiss is cut short)
        int j = s_Next;
        s_Next = (s_Next + 1) % PoolSize;
        if (s_Pool[j] == null)
            return Next();
        return s_Pool[j];
    }

    /// <summary>Plays a hiss at a place in the room (3D sound).</summary>
    public static void Play(Vector3 position, float volume)
    {
        PlayClip(Hiss(), position, volume * HissGain, Random.Range(0.88f, 1.12f));      // stage 16: quieter, and a slightly different pitch each time
    }

    /// <summary>Stage 4e: stone scraping at a place in the room (a hatch opening or closing).</summary>
    public static void PlayGrind(Vector3 position, float volume, float pitch = 1f)
    {
        PlayClip(Grind(), position, volume * StoneGain, pitch * Random.Range(0.94f, 1.06f));
    }

    /// <summary>Stage 4e: a heavy thud at a place in the room (a hatch closing).</summary>
    public static void PlayThud(Vector3 position, float volume, float pitch = 1f)
    {
        PlayClip(Thud(), position, volume * StoneGain, pitch * Random.Range(0.94f, 1.06f));
    }

    static void PlayClip(AudioClip clip, Vector3 position, float volume, float pitch)
    {
        var source = Next();
        source.transform.position = position;
        source.volume = volume;
        source.pitch = pitch;
        source.clip = clip;
        source.Play();
    }
}
