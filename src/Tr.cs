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

    private static string Lang()
    {
        if (Override != null)
        {
            return Override;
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

    public static string T(string en)
    {
        if (string.IsNullOrEmpty(en))
        {
            return en;
        }

        string lang = Lang();
        if (string.IsNullOrEmpty(lang) || lang == "en" || lang.StartsWith("en-", StringComparison.Ordinal))
        {
            return en;
        }

        Dictionary<string, string> t = Table(lang);
        string v;
        return t != null && t.TryGetValue(Key(en), out v) && !string.IsNullOrEmpty(v) ? v : en;
    }
}
