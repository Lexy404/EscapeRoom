using UnityEngine;

/// <summary>A hissing sound made from noise, so we don't need any audio file.</summary>
public static class SnakeRoomSound
{
    static AudioClip s_Hiss;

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

    /// <summary>Plays a hiss at a place in the room (3D sound).</summary>
    public static void Play(Vector3 position, float volume)
    {
        var go = new GameObject("HissSound");
        go.transform.position = position;
        var source = go.AddComponent<AudioSource>();
        source.clip = Hiss();
        source.spatialBlend = 1f;
        source.minDistance = 2f;
        source.maxDistance = 40f;
        source.volume = volume;
        source.Play();
        UnityEngine.Object.Destroy(go, 2.5f);
    }
}
