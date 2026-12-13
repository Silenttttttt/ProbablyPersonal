using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

// Brazilian Portuguese and Korean for the game itself, not just the mod.
//
// The game ships Portuguese (Brazil) ("ptBR") and Korean ("ko") locales with
// empty string tables and leaves them out of the language menu (it already
// has the fonts for both). The mod holds a translation of the game's own
// tables ("Table:entryId<TAB>text"); whenever such a table is loaded it gets
// those entries, and any entry nobody translated gets the English one, so
// nothing ever shows a missing-text key. The language menu gets both.
public static class GameText
{
    private static readonly ValueTuple<string, string>[] Langs =
    {
        new ValueTuple<string, string>("ptBR", "Português (Brasil)"),
        new ValueTuple<string, string>("ko", "Korean"),
    };

    public static bool Ours(string code)
    {
        return code != null && Array.Exists(Langs, x => x.Item1 == code);
    }

    private static readonly Dictionary<string, Dictionary<string, Dictionary<long, string>>> _texts = new Dictionary<string, Dictionary<string, Dictionary<long, string>>>();
    private static readonly ConditionalWeakTable<StringTable, object> Done = new ConditionalWeakTable<StringTable, object>();
    private static bool _hooked;

    public static bool Active()
    {
        try
        {
            Locale l = LocalizationSettings.InitializationOperation.IsDone ? LocalizationSettings.SelectedLocale : null;
            return l != null && Ours(l.Identifier.Code);
        }
        catch (Exception)
        {
            return false;
        }
    }

    // The game's lines live in Localization/<code>.csv next to the mod's own,
    // keyed "game:<Table>:<entry id>" (the game reads that file for us).
    private static Dictionary<string, Dictionary<long, string>> Text(string code)
    {
        Dictionary<string, Dictionary<long, string>> _text;
        if (_texts.TryGetValue(code, out _text))
        {
            return _text;
        }

        _texts[code] = _text = new Dictionary<string, Dictionary<long, string>>();
        LoadedMod mod = ModLoader.Mods.Find(m => m.Manifest.ID == Wild.ModId);
        Dictionary<string, string> all;
        if (mod == null || mod.Localization == null || !mod.Localization.TryGetValue(code, out all))
        {
            return _text;
        }

        foreach (KeyValuePair<string, string> kv in all)
        {
            if (!kv.Key.StartsWith("game:", StringComparison.Ordinal))
            {
                continue;
            }

            int colon = kv.Key.LastIndexOf(':');
            long id;
            if (colon <= 5 || !long.TryParse(kv.Key.Substring(colon + 1), out id))
            {
                continue;
            }

            string table = kv.Key.Substring(5, colon - 5);
            Dictionary<long, string> t;
            if (!_text.TryGetValue(table, out t))
            {
                _text[table] = t = new Dictionary<long, string>();
            }

            t[id] = kv.Value;
        }

        return _text;
    }

    // Fills one loaded table of ours (once per table object: Unity drops and
    // reloads tables whenever the language changes).
    public static void Fill(string tableName)
    {
        if (string.IsNullOrEmpty(tableName))
        {
            return;
        }

        LocalizedStringDatabase db = LocalizationSettings.StringDatabase;
        Locale pt = LocalizationSettings.SelectedLocale;
        Locale en = LocalizationSettings.AvailableLocales.GetLocale("en");
        if (db == null || pt == null || en == null || !Ours(pt.Identifier.Code))
        {
            return;
        }

        StringTable table = db.GetTable(tableName, pt);
        object seen;
        if (table == null || Done.TryGetValue(table, out seen))
        {
            return;
        }

        Done.Add(table, new object());
        StringTable english = db.GetTable(tableName, en);
        if (english == null)
        {
            return;
        }

        Dictionary<long, string> ours;
        Text(pt.Identifier.Code).TryGetValue(tableName, out ours);
        int translated = 0;
        foreach (StringTableEntry e in english.Values)
        {
            string v;
            if (ours != null && ours.TryGetValue(e.KeyId, out v) && !string.IsNullOrEmpty(v))
            {
                translated++;
            }
            else
            {
                v = e.Value;
            }

            StringTableEntry mine = table.GetEntry(e.KeyId) ?? table.AddEntry(e.KeyId, v);
            mine.Value = v;
            mine.IsSmart = e.IsSmart;
        }

        UnityEngine.Debug.Log("[MoreConsequences] " + pt.Identifier.Code + ": " + tableName + " " + translated + "/" + english.Count + " translated");
    }

    private static readonly string[] Tables = { "NetworkUpgrade", "Dialogue", "PhoneDialogue", "Hint", "Mechanic", "MainMenu", "UI", "Tutorial", "RepPerkTable", "NewGame", "Interactable", "ClientName", "PerkTable", "Item" };

    private static void OnLocale(Locale l)
    {
        // The game has set its language: asking for it is safe from now on
        // (the mod's own text on the main menu, like its settings, follows it).
        Tr.Ready = true;
        if (l == null || !Ours(l.Identifier.Code))
        {
            return;
        }

        // Unity drops and reloads the tables around this event, and menu text
        // may already have asked for its string: fill a couple of frames
        // later, then redraw every localized text on screen.
        new UnityEngine.GameObject("PP_GameTextFill").AddComponent<GameTextFiller>();
    }

    public static void FillAll()
    {
        foreach (string t in Tables)
        {
            ModSafety.Try("GameText.Fill " + t, () => Fill(t));
        }

        foreach (UnityEngine.Localization.Components.LocalizeStringEvent c in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Localization.Components.LocalizeStringEvent>())
        {
            // A plain refresh reuses the failed lookup: give it a new
            // reference to the same entry so it looks the string up anew.
            ModSafety.Try("GameText.Refresh", () =>
            {
                LocalizedString r = c.StringReference;
                if (r != null && !r.IsEmpty)
                {
                    LocalizedString fresh = new LocalizedString(r.TableReference, r.TableEntryReference);
                    fresh.Arguments = r.Arguments;
                    c.StringReference = fresh;
                }

                c.RefreshString();
            });
        }
    }

    // Called when the game first sets its language (LocHelper.SetLocale), so
    // nothing touches Unity's localization while the mod itself is loading.
    public static void Hook()
    {
        if (_hooked)
        {
            return;
        }

        _hooked = true;
        LocalizationSettings.SelectedLocaleChanged += l => ModSafety.Try("GameText.OnLocale", () => OnLocale(l));
    }

    public static void Unhook()
    {
        _hooked = false;
    }

    // The language menu and first-launch detection only know eight languages.
    public static void AddToMenu()
    {
        System.Reflection.FieldInfo menu = HarmonyLib.AccessTools.Field(typeof(MainMenuUIController), "LOCALE_DROPDOWN");
        if (menu != null)
        {
            var list = new List<ValueTuple<string, string>>((ValueTuple<string, string>[])menu.GetValue(null));
            foreach (ValueTuple<string, string> lang in Langs)
            {
                if (!list.Exists(x => x.Item1 == lang.Item1))
                {
                    list.Add(lang);
                }
            }

            menu.SetValue(null, list.ToArray());
        }

        System.Reflection.FieldInfo auto = HarmonyLib.AccessTools.Field(typeof(LocHelper), "AUTO_DETECT_LOCALES");
        if (auto != null)
        {
            var codes = new List<string>((string[])auto.GetValue(null));
            foreach (ValueTuple<string, string> lang in Langs)
            {
                if (!codes.Contains(lang.Item1))
                {
                    codes.Add(lang.Item1);
                }
            }

            auto.SetValue(null, codes.ToArray());
        }
    }
}

// Saves keep each item's name and description as text, in the language the
// item was made in: a save started in English showed English item names in
// any other language. Shown names that match the game's English item text
// are swapped for the current language's, from the game's own tables (any
// language the game has, not only Portuguese).
public static class ItemText
{
    private static string _code;
    private static Dictionary<string, string> _map;

    public static string Local(string s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return s;
        }

        string code = Tr.Language;
        if (string.IsNullOrEmpty(code) || code == "en")
        {
            return s;
        }

        if (code != _code)
        {
            Build(code);
        }

        string v;
        return _map != null && _map.TryGetValue(s, out v) ? v : s;
    }

    private static void Build(string code)
    {
        _code = code;
        _map = new Dictionary<string, string>();
        ModSafety.Try("ItemText.Build", () =>
        {
            LocalizedStringDatabase db = LocalizationSettings.StringDatabase;
            Locale cur = LocalizationSettings.SelectedLocale;
            Locale en = LocalizationSettings.AvailableLocales.GetLocale("en");
            if (db == null || cur == null || en == null)
            {
                return;
            }

            if (GameText.Ours(code))
            {
                GameText.Fill("Item");
            }

            StringTable now = db.GetTable("Item", cur);
            StringTable english = db.GetTable("Item", en);
            if (now == null || english == null)
            {
                return;
            }

            foreach (StringTableEntry e in english.Values)
            {
                StringTableEntry t = now.GetEntry(e.KeyId);
                if (t != null && !string.IsNullOrEmpty(e.Value) && !string.IsNullOrEmpty(t.Value) && t.Value != e.Value && !_map.ContainsKey(e.Value))
                {
                    _map[e.Value] = t.Value;
                }
            }
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(GameItem), "GetDisplayName")]
public static class ItemTextNamePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem __instance, ref string __result)
    {
        string name = __result;
        ModSafety.Try("ItemTextNamePatch", () =>
        {
            name = ItemText.Local(name);
            // The tooltip shows the description right after the name.
            if (!string.IsNullOrEmpty(__instance.shortDescription))
            {
                __instance.shortDescription = ItemText.Local(__instance.shortDescription);
            }
        });

        __result = name;
    }
}

public class GameTextFiller : UnityEngine.MonoBehaviour
{
    private int _frames;

    private void Update()
    {
        if (++_frames < 3)
        {
            return;
        }

        if (GameText.Active())
        {
            GameText.FillAll();
        }

        Destroy(gameObject);
    }
}

[HarmonyLib.HarmonyPatch(typeof(LocHelper), "SetLocale")]
public static class GameTextHookPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("GameTextHookPatch", GameText.Hook);
    }
}

// Every game line read through LocHelper: make sure its table is filled first.
[HarmonyLib.HarmonyPatch(typeof(LocHelper), "Get")]
public static class GameTextGetPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(string table)
    {
        if (GameText.Active())
        {
            ModSafety.Try("GameTextGetPatch", () => GameText.Fill(table));
        }
    }
}
