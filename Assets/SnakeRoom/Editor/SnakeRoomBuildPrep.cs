#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Stage 17 - makes the room safe for a BUILD (Quest). Shaders that the code looks up by name (Shader.Find) are left out of a build when no
/// material in a scene or in a Resources folder uses them: in the headset those parts would be pink or missing although the Editor shows them fine.
/// This creates one tiny material per such shader in Assets/SnakeRoom/Resources/KeepShaders (our own folder; no shared setting is touched).
/// It runs by itself just before every build, and by hand with the menu SnakeRoom > Keep Shaders In Build (stage 17).
/// </summary>
public class SnakeRoomBuildPrep : IPreprocessBuildWithReport
{
    public int callbackOrder => -100;

    static readonly string[] Shaders =
    {
        "SnakeRoom/Baked", "SnakeRoom/BakedAdd", "SnakeRoom/BakedFog", "SnakeRoom/IceReveal",
        "SnakeRoom/FireLit", "SnakeRoom/Flame", "SnakeRoom/SnakeSkin",
        "SnakeRoom/StencilMask", "SnakeRoom/MirrorSnake", "SnakeRoom/PuddleWater",
        "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Lit",
    };

    public void OnPreprocessBuild(BuildReport report) { Run(false); }

    [MenuItem("SnakeRoom/Keep Shaders In Build (stage 17)")]
    static void Menu() { Run(true); }

    static void Run(bool verbose)
    {
        const string dir = "Assets/SnakeRoom/Resources/KeepShaders";
        if (!AssetDatabase.IsValidFolder("Assets/SnakeRoom/Resources"))
            AssetDatabase.CreateFolder("Assets/SnakeRoom", "Resources");
        if (!AssetDatabase.IsValidFolder(dir))
            AssetDatabase.CreateFolder("Assets/SnakeRoom/Resources", "KeepShaders");
        var made = new List<string>(); var missing = new List<string>();
        foreach (var name in Shaders)
        {
            var sh = Shader.Find(name);
            if (sh == null) { missing.Add(name); continue; }
            string path = dir + "/Keep_" + name.Replace("/", "_").Replace(" ", "") + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null && existing.shader == sh) continue;
            if (existing != null) { existing.shader = sh; EditorUtility.SetDirty(existing); continue; }
            AssetDatabase.CreateAsset(new Material(sh), path);
            made.Add(name);
        }
        AssetDatabase.SaveAssets();
        string msg = "[SnakeRoom 17] Shaders kept in the build: " + (Shaders.Length - missing.Count) + " (new materials: " + made.Count + ")."
            + (missing.Count > 0 ? " Not found (fine if the room does not use them): " + string.Join(", ", missing) : "");
        if (verbose || made.Count > 0 || missing.Count > 0) Debug.Log(msg);
    }
}
#endif
