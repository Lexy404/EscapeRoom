using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>The cave's rock must be drawn triplanar. Without it the texture is projected per vertex and smears over uneven
/// rock into flat grey patches (seen only on the headset: the editor's tunnel is too dark). The builder's own SetFloat has
/// twice been found undone in the saved material, for no reason we could reproduce, so the value is written into the
/// file here, after every rebuild of the tunnel and before every player build, and a build that still lacks it is stopped.</summary>
class CaveRockCheck : IPreprocessBuildWithReport
{
    static readonly string[] Rocks = { "M_SpiderRock", "M_GateStone" };

    public int callbackOrder { get { return 0; } }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (!Ensure()) throw new BuildFailedException("The cave's rock is not triplanar: it would show flat grey patches");
    }

    /// <summary>Returns false if a material could not be put right.</summary>
    public static bool Ensure()
    {
        bool ok = true;
        foreach (var rock in Rocks)
        {
            var path = "Assets/Materials/Dungeon/SpiderTunnel/" + rock + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) continue;
            if (!Saved(path))
            {
                Debug.LogWarning(rock + " had lost _Triplanar; set again");
                m.SetFloat("_Triplanar", 1f);
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
            if (!Saved(path))
            {
                // SetFloat has been seen to do nothing right after a rebuild: write the saved value itself
                var so = new SerializedObject(m);
                var floats = so.FindProperty("m_SavedProperties.m_Floats");
                for (int i = 0; i < floats.arraySize; i++)
                    if (floats.GetArrayElementAtIndex(i).FindPropertyRelative("first").stringValue == "_Triplanar")
                        floats.GetArrayElementAtIndex(i).FindPropertyRelative("second").floatValue = 1f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
            ok &= Saved(path) && m.GetFloat("_Triplanar") > 0.5f;
        }
        return ok;
    }

    static bool Saved(string path)
    {
        return System.IO.File.ReadAllText(path).Contains("- _Triplanar: 1");
    }
}
