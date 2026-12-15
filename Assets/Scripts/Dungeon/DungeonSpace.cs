using UnityEngine;

/// <summary>
/// Tells the dungeon shaders where the dungeon is (global _DungeonWorldToLocal). Materials with "Dungeon space"
/// on (EscapeRoom/DungeonStone) project their masonry in this space, so walls built from several boxes share one
/// continuous grid of blocks and the joints line up, even after the dungeon has been moved or turned.
/// Put it on Dungeon_Zone. Runs in the editor too, so the walls look right while building.
/// </summary>
[ExecuteAlways]
public class DungeonSpace : MonoBehaviour
{
    static readonly int s_WorldToLocal = Shader.PropertyToID("_DungeonWorldToLocal");

    Matrix4x4 m_Last;

    void OnEnable() => Push(true);

    void LateUpdate() => Push(false);

    void Push(bool force)
    {
        // Rotation and position only: a scaled dungeon would stretch the blocks.
        var m = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one).inverse;
        if (!force && m == m_Last)
            return;
        m_Last = m;
        Shader.SetGlobalMatrix(s_WorldToLocal, m);
    }
}
