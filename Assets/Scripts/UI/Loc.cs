using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The game's language: Hebrew, English or Russian, chosen before the opening slideshow (and kept for the next run).
/// Every text in the game is written in Hebrew in the scene and the code; <see cref="T"/> looks it up in
/// Resources/Localization.json (key = that Hebrew text) and gives it in the chosen language. The Hebrew column is the
/// text addressed to one boy (the scene's texts address a group). Texts that are not in the table are shown as they are.
/// </summary>
public static class Loc
{
    public enum Language { Hebrew, English, Russian }

    const string PrefKey = "language";

    [Serializable] class Row { public string key, he, en, ru; }
    [Serializable] class Table { public Row[] rows; }

    static Dictionary<string, Row> s_Rows;   // by the Hebrew text of the scene and the code
    static Dictionary<string, Row> s_Alias;  // by a text already translated
    static bool s_Loaded;
    static Language s_Current;

    /// <summary>Raised when the language changes (texts already on screen are laid out again).</summary>
    public static event Action Changed;

    public static Language Current
    {
        get { Load(); return s_Current; }
        set
        {
            Load();
            s_Current = value;
            PlayerPrefs.SetInt(PrefKey, (int)value);
            PlayerPrefs.Save();
            ApplyToScene();
            Changed?.Invoke();
        }
    }

    /// <summary>Hebrew is laid out right to left.</summary>
    public static bool RightToLeft => Current == Language.Hebrew;

    /// <summary>The text in the current language.</summary>
    public static string T(string hebrew)
    {
        if (string.IsNullOrEmpty(hebrew))
            return hebrew;
        Load();
        if (!s_Rows.TryGetValue(hebrew, out var row) && !s_Rows.TryGetValue(Normalize(hebrew), out row)
            && !s_Alias.TryGetValue(hebrew, out row))
            return hebrew;
        switch (s_Current)
        {
            case Language.English: return row.en;
            case Language.Russian: return row.ru;
            default: return row.he;
        }
    }

    /// <summary>Whether this is one of the game's Hebrew texts (not one already translated).</summary>
    public static bool Has(string hebrew)
    {
        Load();
        return !string.IsNullOrEmpty(hebrew) && (s_Rows.ContainsKey(hebrew) || s_Rows.ContainsKey(Normalize(hebrew)));
    }

    static string Normalize(string s) => s.Replace("\r", "").Trim();

    static void Load()
    {
        if (s_Loaded)
            return;
        s_Loaded = true;
        s_Rows = new Dictionary<string, Row>();
        s_Alias = new Dictionary<string, Row>();
        s_Current = (Language)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, 2);
        var asset = Resources.Load<TextAsset>("Localization");
        if (asset == null)
        {
            Debug.LogWarning("[Loc] Resources/Localization.json is missing: the game stays in Hebrew.");
            return;
        }
        var table = JsonUtility.FromJson<Table>(asset.text);
        foreach (var row in table.rows)
        {
            s_Rows[row.key] = row;
            s_Rows[Normalize(row.key)] = row;
            // A text already translated is looked up again by some scripts (a message dismissed by its text).
            if (!string.IsNullOrEmpty(row.he)) s_Alias[row.he] = row;
            if (!string.IsNullOrEmpty(row.en)) s_Alias[row.en] = row;
            if (!string.IsNullOrEmpty(row.ru)) s_Alias[row.ru] = row;
        }
    }

    // ---------------------------------------------------------------- texts placed in the scene (book pages)

    class Placed { public TMP_Text text; public string source; public bool rightToLeft; public TextAlignmentOptions alignment; public TMP_FontAsset font; public Material material; public float sizeMin, size; public bool autoSize; public Vector4 margin; }
    static readonly List<Placed> s_Placed = new List<Placed>();

    /// <summary>
    /// Translates the TextMeshPro texts laid out in the scene (the spell books' pages): those whose text is in the
    /// table. Their Hebrew original is remembered, so the language can change more than once.
    /// </summary>
    public static void ApplyToScene()
    {
        foreach (var text in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (text == null || s_Placed.Exists(p => p.text == text) || !Has(text.text))
                continue;
            s_Placed.Add(new Placed { text = text, source = text.text, rightToLeft = text.isRightToLeftText, alignment = text.alignment, font = text.font, material = text.fontSharedMaterial, sizeMin = text.fontSizeMin, size = text.fontSize, autoSize = text.enableAutoSizing, margin = text.margin });
        }
        s_Placed.RemoveAll(p => p.text == null);
        foreach (var p in s_Placed)
        {
            p.text.text = T(p.source);
            p.text.isRightToLeftText = p.rightToLeft && RightToLeft;
            p.text.alignment = p.rightToLeft && !RightToLeft ? Mirror(p.alignment) : p.alignment;
            // The book's Hebrew hands have no Latin or Cyrillic: in English and Russian the pages get hands of their own.
            var ru = Hand(Current, p.text.name);
            // Voldemort's notes in Bad Script stay readable: the fitting doesn't shrink them below this.
            p.text.fontSizeMin = Current == Language.Russian && p.text.name == "MarginNote" ? Mathf.Max(p.sizeMin, RussianNoteMin) : p.sizeMin;
            if (ru != null)
            {
                if (p.text.font != ru)
                    p.text.font = ru;
                // The note grows upwards, away from the signature under it; the signature keeps its full size (the
                // script hands' tall loops would otherwise shrink it to fit its narrow box).
                if (p.text.name == "MarginNote")
                {
                    p.text.alignment = (TextAlignmentOptions)(((int)p.text.alignment & 0xFF) | (int)VerticalAlignmentOptions.Bottom);
                    p.text.margin = p.margin + new Vector4(0f, 0f, 0f, NoteGap);
                }
                if (p.text.name == "Signature")
                {
                    p.text.enableAutoSizing = false;
                    // Great Vibes writes small for its size.
                    p.text.fontSize = Current == Language.English ? EnglishSignatureSize : p.text.fontSizeMax;
                }
            }
            else
            {
                p.text.enableAutoSizing = p.autoSize;
                p.text.fontSize = p.size;
                p.text.margin = p.margin;
            }
            if (ru == null && p.text.font != p.font)
            {
                p.text.font = p.font;
                p.text.fontSharedMaterial = p.material;
            }
        }
    }

    const float RussianNoteMin = 0.18f;
    const float NoteGap = 0.014f;
    const float EnglishSignatureSize = 0.32f;

    static readonly Dictionary<string, TMP_FontAsset> s_Hands = new Dictionary<string, TMP_FontAsset>();

    /// <summary>
    /// The font for a spell book text in English or Russian, by its name (Resources/Fonts). Voldemort's signature:
    /// Great Vibes / Marck Script; his notes in the margin: Kaushan Script / Bad Script; the spell's description:
    /// Pirata One / Ruslan Display. Null for any other text, and in Hebrew.
    /// </summary>
    static TMP_FontAsset Hand(Language language, string name)
    {
        if (language == Language.Hebrew)
            return null;
        bool ru = language == Language.Russian;
        string file;
        switch (name)
        {
            case "Signature": file = ru ? "MarckScript SDF" : "GreatVibes SDF"; break;
            case "MarginNote": file = ru ? "BadScript SDF" : "KaushanScript SDF"; break;
            case "Description": file = ru ? "RuslanDisplay SDF" : "PirataOne SDF"; break;
            default: return null;
        }
        TMP_FontAsset font;
        if (!s_Hands.TryGetValue(file, out font))
        {
            font = Resources.Load<TMP_FontAsset>("Fonts/" + file);
            s_Hands[file] = font;
        }
        return font;
    }

    /// <summary>Right-aligned Hebrew becomes left-aligned in a left-to-right language (and the other way round).</summary>
    public static TextAlignmentOptions Mirror(TextAlignmentOptions a)
    {
        switch (a)
        {
            case TextAlignmentOptions.TopRight: return TextAlignmentOptions.TopLeft;
            case TextAlignmentOptions.TopLeft: return TextAlignmentOptions.TopRight;
            case TextAlignmentOptions.Right: return TextAlignmentOptions.Left;
            case TextAlignmentOptions.Left: return TextAlignmentOptions.Right;
            case TextAlignmentOptions.BottomRight: return TextAlignmentOptions.BottomLeft;
            case TextAlignmentOptions.BottomLeft: return TextAlignmentOptions.BottomRight;
            case TextAlignmentOptions.BaselineRight: return TextAlignmentOptions.BaselineLeft;
            case TextAlignmentOptions.BaselineLeft: return TextAlignmentOptions.BaselineRight;
            case TextAlignmentOptions.MidlineRight: return TextAlignmentOptions.MidlineLeft;
            case TextAlignmentOptions.MidlineLeft: return TextAlignmentOptions.MidlineRight;
            default: return a;
        }
    }
}
