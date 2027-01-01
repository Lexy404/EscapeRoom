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

    static readonly int s_GlowMap = Shader.PropertyToID("_NextGlowMap");
    static readonly int s_GlowBox = Shader.PropertyToID("_NextGlowBox");
    static readonly int s_GlowLevel = Shader.PropertyToID("_NextGlowLevel");
    static readonly int s_NextFold = Shader.PropertyToID("_NextRoomFold");
    static readonly int s_TorchSide = Shader.PropertyToID("_NextTorchSide");
    static readonly int s_TorchEnd = Shader.PropertyToID("_NextTorchEnd");
    static readonly int s_TorchColor = Shader.PropertyToID("_NextTorchColor");
    static readonly int s_ExtraA = Shader.PropertyToID("_ExtraLightA");
    static readonly int s_ExtraB = Shader.PropertyToID("_ExtraLightB");
    static readonly int s_ExtraColor = Shader.PropertyToID("_ExtraLightColor");

    /// <summary>One more light line that counts everywhere, on top of the room's and the next room's (a spotlight on
    /// something special, such as the light grazing up room 4's doors).</summary>
    public static void SetExtra(Vector3 from, Vector3 to, float range, Color color, float intensity)
    {
        Shader.SetGlobalVector(s_ExtraA, new Vector4(from.x, from.y, from.z, intensity > 0f ? range : 0f));
        Shader.SetGlobalVector(s_ExtraB, to);
        Shader.SetGlobalVector(s_ExtraColor, (Vector4)(color.linear * intensity));
    }

    public static void ExtraOff()
    {
        Shader.SetGlobalVector(s_ExtraA, Vector4.zero);
    }

    /// <param name="boost">How much brighter this line is than the side passage's.</param>
    public static void Set(Vector3 from, Vector3 to, float range, Color color, float intensity, float boost = 1f)
    {
        Shader.SetGlobalVector(s_A, new Vector4(from.x, from.y, from.z, intensity > 0f ? range : 0f));
        Shader.SetGlobalVector(s_B, new Vector4(to.x, to.y, to.z, boost));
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

    /// <summary>The next room's torches. They stand symmetrically about <paramref name="middle"/> (world): one point on a
    /// side wall and one on an end wall stand for all (x, z from the middle, positive).</summary>
    public static void SetNextTorches(Matrix4x4 middle, Vector3 side, Vector3 end, float range, Color color, float intensity)
    {
        Shader.SetGlobalMatrix(s_NextFold, middle.inverse);
        Shader.SetGlobalVector(s_TorchSide, new Vector4(side.x, side.y, side.z, range));
        Shader.SetGlobalVector(s_TorchEnd, new Vector4(end.x, end.y, end.z, range));
        Shader.SetGlobalVector(s_TorchColor, (Vector4)(color.linear * intensity));
    }

    /// <summary>The soft light of many small things in the next room (fungi, glowing moss), baked into a box of points:
    /// rgb = square root of the light, a = how much the moss glows there. <paramref name="worldToBox"/> maps it to 0..1.</summary>
    public static void SetNextGlow(Texture baked, Matrix4x4 worldToBox, float intensity)
    {
        Shader.SetGlobalTexture(s_GlowMap, baked);
        Shader.SetGlobalMatrix(s_GlowBox, worldToBox);
        Shader.SetGlobalFloat(s_GlowLevel, intensity);
    }

    public static void NextOff()
    {
        Shader.SetGlobalFloat(s_GlowLevel, 0f);
        Shader.SetGlobalVector(s_NextA, Vector4.zero);
        Shader.SetGlobalVector(s_TorchSide, Vector4.zero);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AllOff()
    {
        Off();
        NextOff();
        ExtraOff();
    }

    /// <summary>Puts out the first room's light.</summary>
    public static void Off()
    {
        Shader.SetGlobalVector(s_A, Vector4.zero);
        Shader.SetGlobalVector(s_C, Vector4.zero);
        Shader.SetGlobalVector(s_Color, Vector4.zero);
    }
}
