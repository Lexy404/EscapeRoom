using UnityEngine;

/// <summary>
/// The light of a room as seen by our shaders (WandLight.hlsl), apart from the wand's: it shines from a line between
/// two points, so one light fills a corridor. Room 1 sets the main one; <see cref="SetNext"/> is the light of the room
/// behind it, which counts only beyond its entrance, so both can be seen at once through the opening.
/// </summary>
public static class RoomLighting
{
    static readonly int s_A = Shader.PropertyToID("_RoomLightA");
    static readonly int s_B = Shader.PropertyToID("_RoomLightB");
    static readonly int s_C = Shader.PropertyToID("_RoomLightC");
    static readonly int s_D = Shader.PropertyToID("_RoomLightD");
    static readonly int s_Plane = Shader.PropertyToID("_RoomLightPlane");
    static readonly int s_Color = Shader.PropertyToID("_RoomLightColor");
    static readonly int s_NextA = Shader.PropertyToID("_NextRoomA");
    static readonly int s_NextB = Shader.PropertyToID("_NextRoomB");
    static readonly int s_NextPlane = Shader.PropertyToID("_NextRoomPlane");
    static readonly int s_NextColor = Shader.PropertyToID("_NextRoomColor");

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

    /// <summary>The next room's light. It begins at the entrance (a plane facing into that room) and has fully taken over
    /// from the first room's light <paramref name="blend"/> metres further in.</summary>
    public static void SetNext(Vector3 from, Vector3 to, float range, Color color, float intensity, Plane entrance, float blend)
    {
        Shader.SetGlobalVector(s_NextA, new Vector4(from.x, from.y, from.z, range));
        Shader.SetGlobalVector(s_NextB, new Vector4(to.x, to.y, to.z, blend));
        Shader.SetGlobalVector(s_NextPlane, new Vector4(entrance.normal.x, entrance.normal.y, entrance.normal.z, -entrance.distance));
        Shader.SetGlobalVector(s_NextColor, (Vector4)(color.linear * intensity));
    }

    public static void NextOff() => Shader.SetGlobalVector(s_NextA, Vector4.zero);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AllOff()
    {
        Off();
        NextOff();
    }

    /// <summary>Puts out the first room's light.</summary>
    public static void Off()
    {
        Shader.SetGlobalVector(s_A, Vector4.zero);
        Shader.SetGlobalVector(s_C, Vector4.zero);
        Shader.SetGlobalVector(s_Color, Vector4.zero);
    }
}
