using UnityEngine;

/// <summary>
/// Stage 6f: MOVES THE PILLAR THAT HID THE EXIT GATE.
/// The room has six full-height pillars. The one at (4, 3) (room coordinates, "Pillar_4") stood exactly between the middle of the room
/// (the pedestal) and the exit gate (on the right wall at z = 4), so the gate was hidden behind it. This component slides that pillar (and its
/// decoration, "PillarDecor_4": base, cap, ring and the coiled snake) to a spot against the right side where it no longer blocks the view of the gate.
/// It happens once, when the game starts, in memory only (nothing is saved in the scene, nothing is deleted).
///
/// HONEST NOTE ABOUT THE COVER FROM THE BASILISK: pillars are also the player's cover. Moving this pillar means the shadow it cast moves too.
/// The new spot was chosen with a small calculation (not tested in Unity!): an estimate by calculation: about 89% of the viewing places in the room see the gate now (before: about 66%),
/// and the cover is moved, not removed (a pillar still stands on that side). If you want it back where it was, switch "Move Pillar" off.
/// On paper (numbers only, not in Unity) the tail's route and the snake's hatches stay about 2.7 m or more away from the new spot.
/// </summary>
public class SnakeRoomStage6f : MonoBehaviour
{
    [Tooltip("On = Pillar_4 is moved at the start of the game. Off = every pillar stays where it was.")]
    public bool movePillar = true;
    [Tooltip("The new place of Pillar_4, in room coordinates (metres). The old place was X 4, Z 3.")]
    public float pillarX = 6.5f;
    public float pillarZ = -2.0f;

    void Start()
    {
        if (!movePillar)
            return;
        Transform pillar = Find("Pillar_4");
        if (pillar == null)
        {
            Debug.LogWarning("[SnakeRoom 6f] Pillar_4 was not found, so no pillar was moved.");
            return;
        }
        Vector3 local = transform.InverseTransformPoint(pillar.position);
        if (Mathf.Abs(local.x - 4f) > 0.6f || Mathf.Abs(local.z - 3f) > 0.6f)
        {
            Debug.Log("[SnakeRoom 6f] Pillar_4 is not at its old place (4, 3) (it is at " + local.x.ToString("0.0") + ", " + local.z.ToString("0.0") + "), so it is left alone.");
            return;
        }
        Vector3 deltaLocal = new Vector3(pillarX - local.x, 0f, pillarZ - local.z);
        Vector3 deltaWorld = transform.TransformVector(deltaLocal);
        pillar.position += deltaWorld;
        int moved = 1;
        Transform decor = Find("PillarDecor_4");
        if (decor != null)
        {
            decor.position += deltaWorld;
            moved++;
        }
        Physics.SyncTransforms();      // the snake's cover checks (ray casts) must see the pillar in its new place at once
        Debug.Log("[SnakeRoom 6f] Pillar_4 moved from (4, 3) to (" + pillarX.ToString("0.0") + ", " + pillarZ.ToString("0.0") + ") (" + moved + " of 2 objects).");
    }

    Transform Find(string name)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }
}
