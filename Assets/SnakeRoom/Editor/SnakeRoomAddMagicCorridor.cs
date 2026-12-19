#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Stage 16: the corridor behind the exit gate = "the Restricted Section": a long library hall with floor-to-ceiling bookshelves,
/// a red carpet runner, tall moonlit windows with light beams, clusters of floating candles (the light pools are painted into the carpet),
/// floating books, and an oak door at the end ("Room5Door"). Built in the room's own coordinates from the real opening of the exit wall
/// (local x 8.2, z 2.5..5.5, y 0..3). Menu: SnakeRoom > Build Lobby and Corridor (stage 17).</summary>
public static class SnakeRoomAddMagicCorridor
{
    const float X0 = 8.2f, Z0 = 4f;

    public static void Build(SnakeRoomController room, Material ice)
    {
        var rt = room.transform;
        SrBuild.Remove(rt, "MagicCorridor");
        var root = new GameObject("MagicCorridor").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "corridor");
        root.SetParent(rt, false);

        var stone = SrBuild.Mat("CorStone", "stone_b.png", new Color(0.8f, 0.8f, 0.85f), 0.8f, 0.2f);
        var stoneD = SrBuild.Mat("CorStoneDark", "stone_c.png", new Color(0.7f, 0.68f, 0.68f), 0.8f, 0.2f);
        var shelf = SrBuild.Mat("CorShelf", "bookshelf.png", new Color(1f, 0.93f, 0.85f), 0.78f, 0.22f);
        var wood = SrBuild.Mat("CorWood", "wood_floor.png", new Color(1f, 0.9f, 0.85f), 0.8f, 0.2f);
        var carpet = SrBuild.Mat("CorCarpet", "carpet.png", new Color(1f, 1f, 1f), 0.9f, 0.1f);
        var ceil = SrBuild.Mat("CorCeiling", "ceiling_wood.png", new Color(0.8f, 0.75f, 0.7f), 0.8f, 0.2f);
        var window = SrBuild.Mat("CorWindow", "window.png", new Color(1.1f, 1.1f, 1.25f), 1f, 0f);
        var oak = SrBuild.Mat("CorOak", "wood_floor.png", new Color(0.8f, 0.55f, 0.4f), 0.8f, 0.2f);
        var iron = SrBuild.Mat("CorIron", "stone_c.png", new Color(0.2f, 0.2f, 0.22f), 0.8f, 0.2f);
        var black = SrBuild.Mat("CorBlack", "stone_c.png", new Color(0.02f, 0.02f, 0.02f), 0.8f, 0f);
        var waxM = SrBuild.Mat("CorWax", "marble_white.png", new Color(0.95f, 0.9f, 0.78f), 1f, 0f);
        var bookA = SrBuild.Mat("CorBookA", "carpet.png", new Color(0.8f, 0.5f, 0.5f), 0.8f, 0.2f);
        var bookB = SrBuild.Mat("CorBookB", "bookshelf.png", new Color(1f, 1f, 1f), 0.8f, 0.2f);
        var flameM = SrBuild.Add("CorFlame", "flame.png", new Color(1f, 0.85f, 0.6f), 1.5f);
        var haloM = SrBuild.Add("CorHalo", "glow.png", new Color(1f, 0.62f, 0.3f), 0.45f);
        var beamM = SrBuild.Add("CorBeam", "shaft.png", new Color(0.5f, 0.65f, 1f), 0.8f);
        var moonM = SrBuild.Add("CorMoon", "glow.png", new Color(0.3f, 0.45f, 0.9f), 0.45f);
        var t3 = new Vector2(3f, 3f);

        // ---- sections (u = metres from the wall): A stone vestibule, B the library, C stone alcove with the door
        const float L = 20f, UA = 2f, UB = 18f, HWn = 1.5f, HWl = 2.2f, Hn = 3.2f, Hl = 4.2f;
        // floors start under the room's own floor (x 7.0) and sit 2 mm lower, so there is no step and no gap at the threshold
        SrBuild.Slab(root, "FloorA", new Vector3(X0 - 0.6f + UA * 0.5f, -0.102f, Z0), new Vector3(UA + 1.2f, 0.2f, 2 * HWn + 0.6f), wood, new Vector2(2f, 2f));
        const float CH0 = 9.2f, CH1 = 10.8f;                       // the water channel across the library (u from the wall)
        SrBuild.Slab(root, "FloorB1", new Vector3(X0 + (UA + CH0) * 0.5f, -0.102f, Z0), new Vector3(CH0 - UA, 0.2f, 2 * HWl + 0.6f), wood, new Vector2(2f, 2f));
        SrBuild.Slab(root, "FloorB2", new Vector3(X0 + (CH1 + UB) * 0.5f, -0.102f, Z0), new Vector3(UB - CH1, 0.2f, 2 * HWl + 0.6f), wood, new Vector2(2f, 2f));
        SrBuild.Slab(root, "FloorC", new Vector3(X0 + (UB + L) * 0.5f, -0.102f, Z0), new Vector3(L - UB, 0.2f, 2 * HWn + 0.6f), wood, new Vector2(2f, 2f));
        // the red runner (its painted light pools are every 4 m, the first at u = 4)
        SrBuild.Slab(root, "Runner1", new Vector3(X0 + CH0 * 0.5f, 0.012f, Z0), new Vector3(CH0, 0.02f, 1.4f), carpet, new Vector2(1.4f, 4f), false, false, true, new Vector2(0f, -0.5f));
        SrBuild.Slab(root, "Runner2", new Vector3(X0 + (CH1 + 18f) * 0.5f, 0.012f, Z0), new Vector3(18f - CH1, 0.02f, 1.4f), carpet, new Vector2(1.4f, 4f), false, false, true, new Vector2(0f, -0.5f - CH1 / 4f));
        SrBuild.Slab(root, "CeilingA", new Vector3(X0 + UA * 0.5f, Hn + 0.1f, Z0), new Vector3(UA, 0.2f, 2 * HWn + 0.6f), stoneD, t3);
        SrBuild.Slab(root, "CeilingB", new Vector3(X0 + (UA + UB) * 0.5f, Hl + 0.1f, Z0), new Vector3(UB - UA, 0.2f, 2 * HWl + 0.6f), ceil, new Vector2(2f, 2f), true, false);
        SrBuild.Slab(root, "CeilingC", new Vector3(X0 + (UB + L) * 0.5f, Hn + 0.1f, Z0), new Vector3(L - UB, 0.2f, 2 * HWn + 0.6f), stoneD, t3);
        // vestibule and alcove walls (stone), and the step walls between the sections
        foreach (float sg in new[] { -1f, 1f })
        {
            SrBuild.Slab(root, "WallA", new Vector3(X0 + UA * 0.5f, Hn * 0.5f, Z0 + sg * (HWn + 0.15f)), new Vector3(UA, Hn, 0.3f), stone, t3);
            SrBuild.Slab(root, "WallC", new Vector3(X0 + (UB + L) * 0.5f, Hn * 0.5f, Z0 + sg * (HWn + 0.15f)), new Vector3(L - UB, Hn, 0.3f), stone, t3);
            float step = HWl - HWn;
            SrBuild.Slab(root, "StepA", new Vector3(X0 + UA, Hl * 0.5f, Z0 + sg * (HWn + step * 0.5f + 0.15f)), new Vector3(0.3f, Hl, step + 0.3f), stone, t3);
            SrBuild.Slab(root, "StepC", new Vector3(X0 + UB, Hl * 0.5f, Z0 + sg * (HWn + step * 0.5f + 0.15f)), new Vector3(0.3f, Hl, step + 0.3f), stone, t3);
        }
        SrBuild.Slab(root, "HeaderA", new Vector3(X0 + UA, Hn + (Hl - Hn) * 0.5f, Z0), new Vector3(0.3f, Hl - Hn, 2 * HWn + 0.3f), stoneD, t3);
        SrBuild.Slab(root, "HeaderC", new Vector3(X0 + UB, Hn + (Hl - Hn) * 0.5f, Z0), new Vector3(0.3f, Hl - Hn, 2 * HWn + 0.3f), stoneD, t3);
        // a heavy stone frame at the entrance and two stone arches in the vestibule/alcove
        foreach (float sg in new[] { -1f, 1f })
            SrBuild.Slab(root, "EntrancePost", new Vector3(X0 + 0.25f, 1.6f, Z0 + sg * (HWn - 0.1f)), new Vector3(0.5f, 3.2f, 0.4f), stoneD, t3, false);
        SrBuild.Slab(root, "EntranceLintel", new Vector3(X0 + 0.25f, 3.0f, Z0), new Vector3(0.5f, 0.4f, 2 * HWn), stoneD, t3, false);

        // ---- the library: bookshelves on both sides, in bays of 1.5 m (two bays of 2.1 m stacked = 4.2 m). Some bays on the left hold a window.
        float bay = 1.5f;
        int bays = Mathf.FloorToInt((UB - UA) / bay);
        var flames = new List<Transform>();
        var candleHolders = new List<Transform>();
        var windowBays = new HashSet<int> { 2, 5, 8 };
        for (int b = 0; b < bays; b++)
        {
            float ux = X0 + UA + b * bay + bay * 0.5f;
            foreach (float sg in new[] { -1f, 1f })
            {
                bool win = sg < 0 && windowBays.Contains(b);
                float zc = Z0 + sg * (HWl + 0.15f);
                if (win)
                {
                    SrBuild.Slab(root, "WindowWall", new Vector3(ux, Hl * 0.5f, zc), new Vector3(bay, Hl, 0.3f), stone, t3);
                    float zs = Z0 + sg * (HWl - 0.02f);
                    SrBuild.Quad(root, "Window", new Vector3(ux, 2.35f, zs), new Vector3(0, sg < 0 ? 180 : 0, 0), new Vector2(1.3f, 2.8f), window);
                    SrBuild.Quad(root, "MoonGlow", new Vector3(ux, 2.35f, zs - sg * 0.3f), Vector3.zero, new Vector2(3.2f, 4f), moonM);
                    // the moonbeam: a long soft quad from the window down to the floor, leaning across the corridor
                    Vector3 top = new Vector3(ux, 3.3f, Z0 + sg * 2.2f), bot = new Vector3(ux, 0.03f, Z0 - sg * 0.4f);
                    var beam = SrBuild.Quad(root, "Moonbeam", (top + bot) * 0.5f, Vector3.zero, new Vector2(1.8f, (top - bot).magnitude), beamM);
                    beam.localRotation = Quaternion.FromToRotation(Vector3.up, top - bot);
                }
                else
                {
                    var s = SrBuild.Slab(root, "Shelf", new Vector3(ux, Hl * 0.5f, zc - sg * 0.0f), new Vector3(bay, Hl, 0.5f), shelf, new Vector2(bay, 2.1f), true, false);
                }
            }
        }
        // the walls beyond the last full bay (so there is no gap), in stone
        float rest = (UB - UA) - bays * bay;
        if (rest > 0.05f)
            foreach (float sg in new[] { -1f, 1f })
                SrBuild.Slab(root, "WallRest", new Vector3(X0 + UB - rest * 0.5f, Hl * 0.5f, Z0 + sg * (HWl + 0.15f)), new Vector3(rest, Hl, 0.3f), stone, t3);

        // ---- floating candles: a cluster above the runner every 4 m (u = 4, 8, 12, 16), each with a soft warm halo
        var rnd = new System.Random(16);
        var books = new List<Transform>();
        for (int c = 0; c < 4; c++)
        {
            float cx = X0 + 4f + c * 4f;
            var cluster = new GameObject("CandleCluster" + c).transform;
            cluster.SetParent(root, false);
            cluster.localPosition = new Vector3(cx, 0f, Z0);
            for (int k = 0; k < 9; k++)
            {
                var holder = new GameObject("Candle" + k).transform;
                holder.SetParent(cluster, false);
                holder.localPosition = new Vector3(((float)rnd.NextDouble() - 0.5f) * 2.4f, 2.7f + (float)rnd.NextDouble() * 1.1f, ((float)rnd.NextDouble() - 0.5f) * 1.6f);
                SrBuild.Slab(holder, "Wax", Vector3.zero, new Vector3(0.06f, 0.26f, 0.06f), waxM, new Vector2(0.3f, 0.3f), false, false);
                var f1 = SrBuild.Quad(holder, "Flame", new Vector3(0, 0.26f, 0), new Vector3(0, 0, 0), new Vector2(0.14f, 0.28f), flameM);
                var f2 = SrBuild.Quad(holder, "Flame", new Vector3(0, 0.26f, 0), new Vector3(0, 90, 0), new Vector2(0.14f, 0.28f), flameM);
                flames.Add(f1); flames.Add(f2);
                candleHolders.Add(holder);
            }
            SrBuild.Quad(cluster, "Halo", new Vector3(0, 3.1f, 0), new Vector3(0, 0, 0), new Vector2(5.5f, 5.5f), haloM);
            SrBuild.Quad(cluster, "Halo", new Vector3(0, 3.1f, 0), new Vector3(0, 90, 0), new Vector2(5.5f, 5.5f), haloM);
        }
        // a few books floating among the candles (slowly turning)
        for (int i = 0; i < 6; i++)
        {
            var bk = SrBuild.Slab(root, "FloatingBook" + i, new Vector3(X0 + 3f + i * 2.6f, 2.2f + (i % 3) * 0.45f, Z0 + (i % 2 == 0 ? -0.7f : 0.7f)), new Vector3(0.24f, 0.06f, 0.32f), i % 2 == 0 ? bookA : bookB, new Vector2(0.4f, 0.4f), false, true);
            bk.localRotation = Quaternion.Euler(rnd.Next(-25, 25), rnd.Next(0, 360), rnd.Next(-25, 25));
            books.Add(bk);
        }

        // ---- the water channel across the corridor: a shallow basin with water; an invisible barrier keeps the way shut until Glacius freezes it
        var waterM = SrBuild.Mat("CorWater", "water.png", new Color(1.2f, 1.3f, 1.4f), 1f, 0f);
        float cw = 2 * HWl + 0.6f, chx = X0 + (CH0 + CH1) * 0.5f;
        SrBuild.Slab(root, "Basin", new Vector3(chx, -0.26f, Z0), new Vector3(CH1 - CH0, 0.2f, cw), stoneD, t3);
        var channel = new GameObject("WaterChannel").transform;
        channel.SetParent(root, false);
        channel.localPosition = new Vector3(chx, 0f, Z0);
        var wq = SrBuild.Quad(channel, "Water", new Vector3(0f, -0.12f, 0f), new Vector3(90, 0, 0), new Vector2(CH1 - CH0, cw), waterM);
        var barrierGo = new GameObject("WaterBarrier");
        barrierGo.transform.SetParent(channel, false);
        barrierGo.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        var bc = barrierGo.AddComponent<BoxCollider>();
        bc.size = new Vector3(CH1 - CH0 - 0.1f, 2.6f, cw);
        var fz = channel.gameObject.AddComponent<SnakeRoomFreezable>();
        fz.water = wq.GetComponent<Renderer>();
        fz.iceMaterial = ice;
        fz.barrier = bc;
        fz.iceTopY = 0f;
        fz.iceThickness = 0.3f;

        // ---- the end: a stone wall with the door opening, the oak door, a black backdrop
        float end = X0 + L;
        const float dw = 1.3f, dh = 2.4f;
        float side = (2 * HWn - dw) * 0.5f;
        SrBuild.Slab(root, "EndL", new Vector3(end + 0.15f, Hn * 0.5f, Z0 - (dw * 0.5f + side * 0.5f)), new Vector3(0.3f, Hn, side), stone, t3);
        SrBuild.Slab(root, "EndR", new Vector3(end + 0.15f, Hn * 0.5f, Z0 + (dw * 0.5f + side * 0.5f)), new Vector3(0.3f, Hn, side), stone, t3);
        SrBuild.Slab(root, "EndTop", new Vector3(end + 0.15f, dh + (Hn - dh) * 0.5f, Z0), new Vector3(0.3f, Hn - dh, dw), stoneD, t3);
        SrBuild.Slab(root, "DoorBackdrop", new Vector3(end + 1.3f, 1.6f, Z0), new Vector3(0.1f, 3.2f, 3.2f), black, new Vector2(1, 1));
        // door frame (stone) and a lantern-like pair of torch flames on both sides of the door
        SrBuild.Slab(root, "DoorFrameL", new Vector3(end - 0.05f, dh * 0.5f, Z0 - dw * 0.5f - 0.12f), new Vector3(0.5f, dh, 0.24f), stoneD, t3, false);
        SrBuild.Slab(root, "DoorFrameR", new Vector3(end - 0.05f, dh * 0.5f, Z0 + dw * 0.5f + 0.12f), new Vector3(0.5f, dh, 0.24f), stoneD, t3, false);
        SrBuild.Slab(root, "DoorFrameTop", new Vector3(end - 0.05f, dh + 0.12f, Z0), new Vector3(0.5f, 0.24f, dw + 0.48f), stoneD, t3, false);
        foreach (float sg in new[] { -1f, 1f })
        {
            Vector3 tp = new Vector3(end - 0.3f, 2.1f, Z0 + sg * 1.15f);
            SrBuild.Slab(root, "Cup", tp, new Vector3(0.2f, 0.12f, 0.2f), iron, t3, false, false);
            flames.Add(SrBuild.Quad(root, "Flame", tp + Vector3.up * 0.35f, new Vector3(0, 90, 0), new Vector2(0.4f, 0.75f), flameM));
            flames.Add(SrBuild.Quad(root, "Flame", tp + Vector3.up * 0.35f, new Vector3(0, 0, 0), new Vector2(0.4f, 0.75f), flameM));
            SrBuild.Quad(root, "Halo", tp + new Vector3(-0.3f, 0.3f, 0), new Vector3(0, 90, 0), new Vector2(3f, 3f), haloM);
        }
        var door = new GameObject("Room5Door");
        door.transform.SetParent(root, false);
        door.transform.localPosition = new Vector3(end + 0.15f, 0f, Z0);
        door.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);          // the door's +Z = the way ahead = the room's +X
        var hinge = new GameObject("Leaf").transform;
        hinge.SetParent(door.transform, false);
        hinge.localPosition = new Vector3(-dw * 0.5f, 0f, 0f);
        var plank = SrBuild.Slab(hinge, "Board", new Vector3(dw * 0.5f, dh * 0.5f, 0f), new Vector3(dw, dh, 0.1f), oak, new Vector2(1.3f, 1.3f), true, false);
        SrBuild.Slab(plank, "Band0", new Vector3(0f, 0.7f, 0f), new Vector3(dw + 0.02f, 0.08f, 0.14f), iron, t3, false, false);
        SrBuild.Slab(plank, "Band1", new Vector3(0f, -0.7f, 0f), new Vector3(dw + 0.02f, 0.08f, 0.14f), iron, t3, false, false);
        var comp = door.AddComponent<SnakeRoomEntranceDoor>();
        comp.buildGeometry = false;
        comp.closeBehindPlayer = false;
        comp.affectsRoomAir = false;
        comp.width = dw; comp.height = dh;
        comp.openDistance = 2.2f;
        var inside = new GameObject("Room5InsidePoint").transform;
        inside.SetParent(door.transform, false);
        inside.localPosition = new Vector3(0, 0, 1.2f);
        comp.insidePoint = inside;

        var fx = root.gameObject.AddComponent<SnakeRoomMagicCorridorFx>();
        fx.lights = new Light[0]; fx.crystals = new Transform[0];
        fx.orbs = candleHolders.ToArray();
        fx.flames = flames.ToArray();
        fx.spinners = books.ToArray();
        fx.bobHeight = 0.07f; fx.bobSpeed = 0.7f;
        Selection.activeGameObject = root.gameObject;
    }
}
#endif
