using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// SnakeRoom > Upgrade Room (Stage 5b - Shed Skin Match).
/// Makes the basilisk's skin (body, tail, head) use the team's own snake-skin picture, the one of the shed skin (the Easter egg in the
/// other room), so it is clearly the same snake. It only changes OUR material (Assets/SnakeRoom/Materials/SnakeScales.mat):
/// the other room's texture, material and import settings are used as they are and are never changed.
/// Safe to run again and again: it only sets what is not already set, and says what it changed.
/// To go back to the stage 5a look: select SnakeScales.mat and untick "Use the shed skin layout (stage 5b)" (and put "Scales (albedo)" back
/// to SnakeScales_Albedo in Assets/SnakeRoom/Generated).
/// Everything else of stage 5b (the tail, the retreat) is in the scripts and needs no menu.
/// </summary>
public static class SnakeRoomUpgradeStage5b
{
    const string ScalesMaterialPath = "Assets/SnakeRoom/Materials/SnakeScales.mat";
    const string ShedTextureGuid = "8e1caf3be24b0422e9597433774fb64b";        // T_SnakeSkin.png (the other room's shed skin)
    const string ShedTextureName = "T_SnakeSkin";

    // The live snake: a little darker and greener than the faded shed (which stays as it is, in the other room).
    static readonly Color LiveTint = new Color(0.62f, 0.78f, 0.55f, 1f);

    [MenuItem("SnakeRoom/Upgrade Room (Stage 5b - Shed Skin Match)")]
    public static void Run()
    {
        var report = new StringBuilder();
        int changes = Apply(report);
        if (changes > 0)
            AssetDatabase.SaveAssets();
        Debug.Log("[SnakeRoom 5b]\n" + report);
        EditorUtility.DisplayDialog("SnakeRoom - stage 5b", report.ToString().Trim(), "OK");
    }

    static int Apply(StringBuilder report)
    {
        var shader = Shader.Find("SnakeRoom/SnakeSkin");
        if (shader == null || shader.FindPropertyIndex("_ShedMode") < 0)
        {
            report.AppendLine("The skin shader is not ready (it must be the stage 5b version). Wait until Unity finishes importing, check the Console for red errors, and run this menu again.");
            return 0;
        }
        var material = AssetDatabase.LoadAssetAtPath<Material>(ScalesMaterialPath);
        if (material == null)
        {
            report.AppendLine("The material " + ScalesMaterialPath + " does not exist yet. Run SnakeRoom > Upgrade Room (Stage 5a - Basilisk Visuals) first, then this menu.");
            return 0;
        }
        string where;
        Texture2D shed = FindShedTexture(out where);
        if (shed == null)
        {
            report.AppendLine("The shed skin picture (" + ShedTextureName + ".png) was NOT found in this project, so nothing was changed.");
            report.AppendLine("It lives in the other room's art (Assets/Art/Dungeon/Textures). Bring that file into this project the usual way (merge / pull of main, with the team's approval), then run this menu again.");
            return 0;
        }

        int changes = 0;
        if (material.shader != shader)
        {
            material.shader = shader;
            changes++;
        }
        if (material.GetTexture("_BaseMap") != shed)
        {
            material.SetTexture("_BaseMap", shed);
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetTextureOffset("_BaseMap", Vector2.zero);
            changes++;
        }
        // The layout numbers describe the picture's 512 pixels: the scales' window starts at pixel 128 and is 3 columns (85 px) wide, and is repeated
        // so that the picture goes round a body as thick as the basilisk with scales of the same size as the shed's. Other sizes: scaled.
        float s = shed.width / 512f;
        changes += SetFloat(material, "_ShedMode", 1f);
        changes += SetVector(material, "_Shed", new Vector4(128f * s, 85f * s, 4f, shed.width));
        changes += SetFloat(material, "_VRepeat", 4.3f);
        changes += SetFloat(material, "_ShedBump", 1f);
        changes += SetFloat(material, "_DetailNorm", 0.45f);
        changes += SetColor(material, "_Tint", LiveTint);
        changes += SetFloat(material, "_Gloss", 0.5f);
        if (changes > 0)
            EditorUtility.SetDirty(material);

        report.AppendLine("Shed skin picture: " + where);
        report.AppendLine(changes > 0
            ? "The snake's material now uses it (" + changes + " setting(s) changed). The other room's files were not touched."
            : "Nothing to change: the snake's material already uses it.");
        if (shed.wrapModeU != TextureWrapMode.Repeat || shed.wrapModeV != TextureWrapMode.Repeat)
            report.AppendLine("Warning: the picture's Wrap Mode is not Repeat. The skin needs Repeat; it was NOT changed (it is the other room's file). Tell me and I will adapt.");
        report.AppendLine("Press Play to look at it.");
        return changes;
    }

    static Texture2D FindShedTexture(out string where)
    {
        where = null;
        string path = AssetDatabase.GUIDToAssetPath(ShedTextureGuid);
        if (!string.IsNullOrEmpty(path))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null)
            {
                where = path;
                return tex;
            }
        }
        foreach (string guid in AssetDatabase.FindAssets(ShedTextureName + " t:Texture2D"))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(p) != ShedTextureName)
                continue;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (tex != null)
            {
                where = p;
                return tex;
            }
        }
        return null;
    }

    static int SetFloat(Material m, string name, float value)
    {
        if (!m.HasProperty(name) || Mathf.Approximately(m.GetFloat(name), value))
            return 0;
        m.SetFloat(name, value);
        return 1;
    }

    static int SetVector(Material m, string name, Vector4 value)
    {
        if (!m.HasProperty(name) || (m.GetVector(name) - value).sqrMagnitude < 1e-6f)
            return 0;
        m.SetVector(name, value);
        return 1;
    }

    static int SetColor(Material m, string name, Color value)
    {
        if (!m.HasProperty(name))
            return 0;
        Color c = m.GetColor(name);
        if (Mathf.Approximately(c.r, value.r) && Mathf.Approximately(c.g, value.g) && Mathf.Approximately(c.b, value.b))
            return 0;
        m.SetColor(name, value);
        return 1;
    }
}
