using System;
using System.Collections.Generic;
using System.Text;

// The mod's own text, translatable from Localization/<language>.csv.
//
// Every player-facing string in the code goes through Tr.T("English text").
// tools/l10n.py writes each one into Localization/en.csv as
// "pp.<hash>,English text"; a translation is the same key in <language>.csv
// (es.csv, fr.csv...). In English, or for a line nobody translated yet, the
// English text is used as is, so English play never changes.
public static class Tr
{
    // Debug only (mcdbg lang <code>): show the mod's text in another language
    // without touching the game's own language setting.
    public static string Override;

    // Set once the store scene is up (FacesInitPatch, FacesDayPatch). Not
    // PlayerStore.Instance: that getter builds the store if it isn't there.
    public static bool Ready;

    private static string _lang;
    private static Dictionary<string, string> _table;
    private static readonly Dictionary<string, string> Keys = new Dictionary<string, string>();

    public static string Key(string en)
    {
        string k;
        if (Keys.TryGetValue(en, out k))
        {
            return k;
        }

        uint h = 2166136261;
        foreach (byte b in Encoding.UTF8.GetBytes(en))
        {
            h ^= b;
            h *= 16777619;
        }

        k = "pp." + h.ToString("x8");
        Keys[en] = k;
        return k;
    }

    public static string Language { get { return Lang(); } }

    private static string Lang()
    {
        if (Override != null)
        {
            return Override;
        }

        // Not before a save is loaded: asking Unity for the language while the
        // mod itself is loading starts the game's localization too early and
        // blanks all of its text. Nothing of ours shows on the main menu.
        if (!Ready)
        {
            return "";
        }

        try
        {
            return LocHelper.GetCurrentLocaleCode();
        }
        catch (Exception)
        {
            return "";
        }
    }

    private static Dictionary<string, string> Table(string lang)
    {
        if (lang == _lang)
        {
            return _table;
        }

        _lang = lang;
        _table = null;
        try
        {
            LoadedMod mod = ModLoader.Mods.Find(m => m.Manifest.ID == Wild.ModId);
            if (mod != null && mod.Localization != null)
            {
                Dictionary<string, string> t;
                int dash = lang.IndexOfAny(new[] { '-', '_' });
                if (mod.Localization.TryGetValue(lang, out t) || (dash > 0 && mod.Localization.TryGetValue(lang.Substring(0, dash), out t)))
                {
                    _table = t;
                }
            }
        }
        catch (Exception)
        {
            _table = null;
        }

        return _table;
    }

    // Arrays of lines (dialogue pools) are built once; they are registered
    // here with their English and rewritten in place when the language
    // changes, so the same array object (pools are compared by identity)
    // always holds the current language.
    private static readonly List<KeyValuePair<string[], string[]>> Arrays = new List<KeyValuePair<string[], string[]>>();
    private static string _applied = "en";

    public static string[] L(string[] en)
    {
        string[] copy = (string[])en.Clone();
        Arrays.Add(new KeyValuePair<string[], string[]>(en, copy));
        for (int i = 0; i < en.Length; i++)
        {
            en[i] = T(copy[i]);
        }

        return en;
    }

    private static void Follow(string lang)
    {
        string norm = string.IsNullOrEmpty(lang) || lang == "en" || lang.StartsWith("en-", StringComparison.Ordinal) ? "en" : lang;
        if (norm == _applied)
        {
            return;
        }

        _applied = norm;
        foreach (KeyValuePair<string[], string[]> a in Arrays.ToArray())
        {
            for (int i = 0; i < a.Value.Length; i++)
            {
                a.Key[i] = T(a.Value[i]);
            }
        }
    }

    public static string T(string en)
    {
        if (string.IsNullOrEmpty(en))
        {
            return en;
        }

        string lang = Lang();
        Follow(lang);
        if (string.IsNullOrEmpty(lang) || lang == "en" || lang.StartsWith("en-", StringComparison.Ordinal))
        {
            return en;
        }

        Dictionary<string, string> t = Table(lang);
        string v;
        return t != null && t.TryGetValue(Key(en), out v) && !string.IsNullOrEmpty(v) ? v : en;
    }
}
