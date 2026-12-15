using UnityEngine;

/// <summary>
/// Stone and iron: the wand's light does not get through the colliders on this object and its children. Put it on the
/// root of a room's walls, ceiling, doors. Without it vines, hidden writing etc. react to a beam from behind the wall.
/// A door's leaves let the light through once they have swung out of the way: their colliders turn with them.
/// </summary>
public class LightBarrier : MonoBehaviour
{
    // What is being lit may itself lie on the wall or stick in it a little.
    const float Margin = 0.15f;

    static readonly RaycastHit[] s_Hits = new RaycastHit[16];
    static int s_Frame = -1;
    static bool s_WandBehind;

    /// <summary>Is there a wall between the wand's light and this point?</summary>
    public static bool Hides(Vector3 point)
    {
        if (s_Frame != Time.frameCount)
        {
            // The wand pushed through a wall or a shut door does not shine on the other side.
            s_Frame = Time.frameCount;
            var cam = Camera.main;
            s_WandBehind = cam != null && Between(cam.transform.position, WandLighting.Position, 0f);
        }
        return s_WandBehind || Between(WandLighting.Position, point, Margin);
    }

    static bool Between(Vector3 from, Vector3 to, float margin)
    {
        var way = to - from;
        float distance = way.magnitude - margin;
        if (distance <= 0f)
            return false;
        int count = Physics.RaycastNonAlloc(from, way, s_Hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (s_Hits[i].collider.GetComponentInParent<LightBarrier>() != null)
                return true;
        return false;
    }
}
