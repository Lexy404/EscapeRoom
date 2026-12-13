// TEMPORARY dev tool (delete when the hand pose is final): builds the hands in edit mode with the given
// curls, measures how much of the hand mesh is inside the wand's handle and renders close-ups.
using System.Collections;
using System.Reflection;
using System.Text;
using UnityEngine;

public static class HandLab
{
    const BindingFlags S = BindingFlags.NonPublic | BindingFlags.Static;

    // curls: 5 rows (Index, Middle, Ring, Little, Thumb) x 3; null keeps the current set.
    public static void SetCurls(string set, float[][] v)
    {
        if (v == null) return;
        string[] names = { "Index", "Middle", "Ring", "Little", "Thumb" };
        var curlType = typeof(PlayerHands).GetNestedType("Curl", BindingFlags.NonPublic);
        var dict = (IDictionary)typeof(PlayerHands).GetField("CurlLimits", S).GetValue(null);
        for (int i = 0; i < 5; i++)
            dict[names[i]] = System.Activator.CreateInstance(curlType, v[i][0], v[i][1], v[i][2]);
    }

    public static Vector3[] Normals;
    public static bool RaiseWand;

    public static PlayerHands Rebuild()
    {
        var hands = Object.FindAnyObjectByType<PlayerHands>();
        foreach (var n in new[] { "RightHandRig", "LeftHandRig" })
        {
            var g = GameObject.Find(n);
            while (g != null) { Object.DestroyImmediate(g); g = GameObject.Find(n); }
        }
        hands.Build();
        return hands;
    }

    /// <summary>Hand vertices inside the wand handle (radial distance below the handle radius minus tol).</summary>
    public static string Measure(float tol)
    {
        var wand = GameObject.Find("RightHandRig/Wand").transform;
        var mf = GameObject.Find("RightHandRig/RightHand/Mesh").GetComponent<MeshFilter>();
        var verts = mf.sharedMesh.vertices;
        int inside = 0, near = 0;
        float minD = 1f;
        var sb = new StringBuilder();
        foreach (var v in verts)
        {
            var w = wand.InverseTransformPoint(mf.transform.TransformPoint(v));
            if (w.z < -0.01f || w.z > 0.16f) continue;
            float d = new Vector2(w.x, w.y).magnitude;
            float r = w.z < 0.118f ? 0.0095f : Mathf.Lerp(0.0072f, 0.0058f, (w.z - 0.118f) / 0.082f);
            if (d < r - tol) inside++;
            if (d < r + 0.004f) near++;
            if (d < minD) minD = d;
        }
        sb.Append("inside=" + inside + " near=" + near + " minD=" + minD.ToString("F4"));
        return sb.ToString();
    }

    /// <summary>
    /// The right hand and wand as in Assets/hand_example.jpg: from the thumb side, a little above, fingers to the
    /// left, the hand tilted by roll (degrees) so the wand runs down to the left. Sleeve hidden. Width x height.
    /// </summary>
    public static void RenderReference(string file, float roll, float distance, int width, int height)
    {
        RenderReference(file, roll, distance, width, height, 0.3f);
    }

    public static void RenderReference(string file, float roll, float distance, int width, int height, float above)
    {
        var hand = GameObject.Find("RightHandRig/RightHand").transform;
        // Only the right hand and its wand, on a layer of their own.
        var rigObjects = GameObject.Find("RightHandRig").GetComponentsInChildren<Transform>(true);
        var layers = new int[rigObjects.Length];
        for (int i = 0; i < rigObjects.Length; i++) { layers[i] = rigObjects[i].gameObject.layer; rigObjects[i].gameObject.layer = 31; }
        var sleeves = new System.Collections.Generic.List<Renderer>();
        foreach (var r in GameObject.Find("RightHandRig").GetComponentsInChildren<Renderer>())
            if (r.transform.parent != null && r.transform.parent.name == "Sleeve") { sleeves.Add(r); r.enabled = false; }
        Vector3 target = hand.TransformPoint(new Vector3(-0.01f, -0.03f, 0.02f));
        Vector3 eye = target + (-hand.right + hand.up * above).normalized * distance;
        var go = new GameObject("TmpShotCam");
        var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.05f, 0.05f);
        cam.nearClipPlane = 0.005f;
        cam.fieldOfView = 30f;
        cam.cullingMask = 1 << 31;
        var look = Quaternion.LookRotation(target - eye, hand.up);
        go.transform.SetPositionAndRotation(eye, look * Quaternion.Euler(0f, 0f, roll));
        WandLighting.Set(target + hand.up * 0.25f - hand.right * 0.15f, 3f, new Color(1f, 0.97f, 0.95f), 1.6f);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
        foreach (var r in sleeves) r.enabled = true;
        for (int i = 0; i < rigObjects.Length; i++) rigObjects[i].gameObject.layer = layers[i];
        WandLighting.Off();
    }

    /// <summary>
    /// The left hand from the inside (the middle of the body, where its palm faces), as the player holds it: side on,
    /// side and front, side and from behind above; top row without the sleeve, bottom row with it.
    /// </summary>
    public static void RenderLeftInside(string file)
    {
        var hands = Object.FindAnyObjectByType<PlayerHands>();
        var rig = GameObject.Find("RightHandRig").transform; var lrig = GameObject.Find("LeftHandRig").transform;
        var rc = rig.parent; var lcc = lrig.parent;
        var rcp = rc.position; var rcr = rc.rotation; var lcp = lcc.position; var lcr = lcc.rotation;
        var head = Camera.main.transform.position;
        var flat = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
        var side = Vector3.Cross(Vector3.up, flat);
        rc.SetPositionAndRotation(head + flat * 0.38f + side * 0.2f + Vector3.down * 0.3f, Quaternion.LookRotation(flat) * Quaternion.Euler(5f, -8f, 0f));
        lcc.SetPositionAndRotation(head + flat * 0.36f - side * 0.2f + Vector3.down * 0.33f, Quaternion.LookRotation(flat) * Quaternion.Euler(10f, 5f, 0f));
        hands.UpdateSleeves();
        var lhand = GameObject.Find("LeftHandRig/LeftHand").transform;
        Vector3 c = lhand.TransformPoint(new Vector3(0f, -0.02f, 0.01f));
        var sleeves = new System.Collections.Generic.List<Renderer>();
        foreach (var r in lrig.GetComponentsInChildren<Renderer>())
            if (r.transform.parent != null && r.transform.parent.name == "Sleeve") sleeves.Add(r);
        var objs = lrig.GetComponentsInChildren<Transform>(true); var layers = new int[objs.Length];
        for (int i = 0; i < objs.Length; i++) { layers[i] = objs[i].gameObject.layer; objs[i].gameObject.layer = 31; }
        var go = new GameObject("TmpShotCam"); var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0.28f, 0.35f);
        cam.nearClipPlane = 0.005f; cam.fieldOfView = 35f; cam.cullingMask = 1 << 31;
        var inward = lcc.right; var fwd = lcc.forward; var up = lcc.up;
        Vector3[] eyes = { inward, (inward + fwd * 0.8f).normalized, (inward - fwd * 0.8f + up * 0.4f).normalized };
        const int N = 400; var sheet = new Texture2D(N * 3, N * 2, TextureFormat.RGB24, false);
        WandLighting.Set(c + Vector3.up * 0.25f + inward * 0.15f, 3f, new Color(1f, 0.95f, 0.9f), 1.4f);
        for (int row = 0; row < 2; row++)
        {
            foreach (var r in sleeves) r.enabled = row == 1;
            for (int v = 0; v < 3; v++)
            {
                var eye = c + eyes[v] * (row == 1 ? 0.32f : 0.25f);
                go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(c - eye, Vector3.up));
                var rt = new RenderTexture(N, N, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(N, N, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, N, N), 0, 0); tex.Apply();
                sheet.SetPixels(v * N, (1 - row) * N, N, N, tex.GetPixels());
                cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
        }
        foreach (var r in sleeves) r.enabled = true;
        for (int i = 0; i < objs.Length; i++) objs[i].gameObject.layer = layers[i];
        rc.SetPositionAndRotation(rcp, rcr); lcc.SetPositionAndRotation(lcp, lcr);
        WandLighting.Off();
        System.IO.File.WriteAllBytes(file, sheet.EncodeToPNG());
        Object.DestroyImmediate(go); Object.DestroyImmediate(sheet);
    }

    /// <summary>Renders close-ups (in the right controller's frame) to a contact sheet; views: 3x2.</summary>
    public static void Render(string file) { Render(file, 0); }

    public static void Render(string file, int mode)
    {
        var hands = Object.FindAnyObjectByType<PlayerHands>();
        var rig = GameObject.Find("RightHandRig").transform;
        // Hold the controllers apart, as in play (in edit mode they sit together at the rig's origin).
        var rc = rig.parent; var lcc = GameObject.Find("LeftHandRig").transform.parent;
        var rcp = rc.position; var rcr = rc.rotation; var lcp = lcc.position; var lcr = lcc.rotation;
        var head = Camera.main.transform.position;
        var flat = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
        var side = Vector3.Cross(Vector3.up, flat);
        rc.SetPositionAndRotation(head + flat * 0.38f + side * 0.2f + Vector3.down * 0.3f, Quaternion.LookRotation(flat) * Quaternion.Euler(5f, -8f, 0f));
        lcc.SetPositionAndRotation(head + flat * 0.36f - side * 0.2f + Vector3.down * 0.33f, Quaternion.LookRotation(flat) * Quaternion.Euler(10f, 5f, 0f));
        if (RaiseWand) rc.SetPositionAndRotation(head + flat * 0.42f + side * 0.18f + Vector3.down * 0.12f, Quaternion.LookRotation(flat) * Quaternion.Euler(-45f, -5f, 0f));
        hands.UpdateSleeves();
        var wand = GameObject.Find("RightHandRig/Wand").transform;
        var left = GameObject.Find("LeftHandRig/LeftHand");
        Vector3 c = wand.TransformPoint(new Vector3(0, 0, 0.05f));
        Vector3 fwd = wand.forward, up = rig.up, right = rig.right;
        WandLighting.Set(c + up * 0.3f + fwd * 0.2f, 3f, new Color(1f, 0.95f, 0.9f), 1.4f);

        var go = new GameObject("TmpShotCam");
        var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.25f, 0.28f, 0.35f);
        cam.nearClipPlane = 0.005f;
        cam.fieldOfView = 35f;
        const int N = 400;
        var sheet = new Texture2D(N * 3, N * 2, TextureFormat.RGB24, false);
        var hand = GameObject.Find("RightHandRig/RightHand").transform;
        Vector3 hc = hand.TransformPoint(new Vector3(0f, -0.02f, -0.01f));
        var sleeves = new System.Collections.Generic.List<Renderer>();
        foreach (var rr in new[] { rig, GameObject.Find("LeftHandRig").transform })
            foreach (var r in rr.GetComponentsInChildren<Renderer>())
                if (r.transform.parent != null && r.transform.parent.name == "Sleeve") sleeves.Add(r);
        var lhand = left != null ? left.transform : null;
        var lc = lhand != null ? lhand.parent.parent : null;
        Vector3 lcen = lhand != null ? lhand.TransformPoint(new Vector3(0, -0.02f, -0.01f)) : Vector3.zero;
        for (int v = 0; v < 6; v++)
        {
            // 0: right hand as seen from the eye; 1: from the outside; 2: from the front (facing the player);
            // 3: from above, closer; 4: left hand from the eye; 5: left hand from the outside.
            Vector3 target = hc, eye, upv = up;
            bool hideSleeve = false;
            foreach (var r in sleeves) r.enabled = !hideSleeve;
            cam.fieldOfView = v == 0 ? 85f : 35f;
            if (v == 0) { eye = head; target = head + flat * 0.4f + Vector3.down * 0.3f; upv = Vector3.up; }
            else if (v == 1) eye = hc + right * 0.24f + up * 0.04f - fwd * 0.04f;
            else if (v == 2) eye = hc + fwd * 0.24f + up * 0.06f - right * 0.06f;
            else if (v == 3) eye = hc + up * 0.22f - fwd * 0.08f;
            else
            {
                if (lhand == null) continue;
                target = lcen;
                eye = v == 4 ? lcen - lc.forward * 0.33f + lc.up * 0.22f + lc.right * 0.08f
                             : lcen - lc.right * 0.24f + lc.up * 0.04f - lc.forward * 0.04f;
                upv = lc.up;
                WandLighting.Set(lcen + Vector3.up * 0.3f, 3f, new Color(1f, 0.95f, 0.9f), 1.4f);
            }
            if (v == 3) upv = fwd;
            if (mode > 0)
            {
                // Anatomical views of one hand, sleeve hidden: thumb side, back, palm, little side, fingertips, eye.
                var h = mode == 1 ? hand : lhand;
                if (h == null) continue;
                foreach (var r in sleeves) r.enabled = false;
                cam.fieldOfView = 35f;
                Vector3 hx = h.right * (mode == 1 ? 1f : -1f); // towards the little finger
                Vector3 hcen = h.TransformPoint(new Vector3(0f, -0.02f, -0.015f));
                target = hcen; upv = h.up;
                if (v == 0) eye = hcen - hx * 0.2f;
                else if (v == 1) { eye = hcen + h.up * 0.2f; upv = h.forward; }
                else if (v == 2) { eye = hcen - h.up * 0.2f; upv = h.forward; }
                else if (v == 3) eye = hcen + hx * 0.2f;
                else if (v == 4) eye = hcen + h.forward * 0.2f;
                else { var ctl = mode == 1 ? rig : lc; eye = hcen - ctl.forward * 0.25f + ctl.up * 0.15f; upv = ctl.up; }
                WandLighting.Set(hcen + h.up * 0.25f + h.forward * 0.1f, 3f, new Color(1f, 0.95f, 0.9f), 1.4f);
            }
            go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, upv));
            var rt = new RenderTexture(N, N, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, N, N), 0, 0);
            tex.Apply();
            sheet.SetPixels((v % 3) * N, (1 - v / 3) * N, N, N, tex.GetPixels());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
        foreach (var r in sleeves) r.enabled = true;
        rc.SetPositionAndRotation(rcp, rcr);
        lcc.SetPositionAndRotation(lcp, lcr);
        WandLighting.Off();
        System.IO.File.WriteAllBytes(file, sheet.EncodeToPNG());
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(sheet);
    }
}
