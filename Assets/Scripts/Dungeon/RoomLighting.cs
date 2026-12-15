using UnityEngine;

/// <summary>
/// The light of a room as seen by our shaders (WandLight.hlsl), apart from the wand's: it shines from a line between
/// two points, so one light fills a corridor. There is one for the whole dungeon: the room the player is in sets it.
/// </summary>
public static class RoomLighting
{
    static readonly int s_A = Shader.PropertyToID("_RoomLightA");
    static readonly int s_B = Shader.PropertyToID("_RoomLightB");
    static readonly int s_C = Shader.PropertyToID("_RoomLightC");
    static readonly int s_D = Shader.PropertyToID("_RoomLightD");
    static readonly int s_Plane = Shader.PropertyToID("_RoomLightPlane");
    static readonly int s_Color = Shader.PropertyToID("_RoomLightColor");

    public static void Set(Vector3 from, Vector3 to, float range, Color color, float intensity)
    {
        Shader.SetGlobalVector(s_A, new Vector4(from.x, from.y, from.z, intensity > 0f ? range : 0f));
        Shader.SetGlobalVector(s_B, to);
        Shader.SetGlobalVector(s_Color, (Vector4)(color.linear * intensity));
    }

    /// <summary>A second line of the same light, for a side passage. It lights only what is in front of wall.</summary>
    public static void SetSidePassage(Vector3 from, Vector3 to, Plane wall)
    {
        Shader.SetGlobalVector(s_C, new Vector4(from.x, from.y, from.z, 1f));
        Shader.SetGlobalVector(s_D, to);
        Shader.SetGlobalVector(s_Plane, new Vector4(wall.normal.x, wall.normal.y, wall.normal.z, -wall.distance));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Off()
    {
        Shader.SetGlobalVector(s_A, Vector4.zero);
        Shader.SetGlobalVector(s_C, Vector4.zero);
        Shader.SetGlobalVector(s_Color, Vector4.zero);
    }
}
