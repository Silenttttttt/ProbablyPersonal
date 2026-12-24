using System;
using System.Collections.Generic;

// What happened in your shop shows on its walls (1.0.104), drawn with the
// store decorations the game added in 102-Rev2. They're not decorations you
// pick: they come and go with what happened.
//  - Vandalized: whoever did it sprayed the wall (the faction's colour and
//    word, or RAT from the Butcher's or John Smith's people) and crossed out
//    your poster, until the janitorial service cleans it, the same moment the
//    game stops counting the store as vandalized.
//  - A shooting at the counter leaves blood on it until the janitorial
//    service next cleans the store (or three days, if nobody ever does).
//  - While Security's evidence on you is at half or more, its notice hangs on
//    the wall.
// They live in slots of their own the Decoration tab doesn't list, so they
// can't be switched off there, and nothing about them is kept in the save
// beyond what already decides them.
public static class ShopMarks
{
    private const string Mod = "local.silent.moreconsequences";
    public const string WallSlot = "pp_marks_wall";
    public const string CounterSlot = "pp_marks_counter";
    public const string NoticeSlot = "pp_marks_notice";

    private static readonly Dictionary<string, StoreDecorationDefinition> Defs = new Dictionary<string, StoreDecorationDefinition>();
    private static bool _registered;

    public static void Register()
    {
        if (_registered)
        {
            return;
        }

        _registered = true;
        Slot(WallSlot, () => Tr.T("Wall"));
        Slot(CounterSlot, () => Tr.T("Counter"));
        Slot(NoticeSlot, () => Tr.T("Notice"));
        foreach (string tag in new[] { "ll", "bm", "rev", "sec", "rat", "any" })
        {
            Def("pp_mark_tag_" + tag, WallSlot, 4);
        }

        Def("pp_mark_blood", CounterSlot, 8);
        Def("pp_mark_notice", NoticeSlot, 4);
    }

    private static void Slot(string id, Func<string> label)
    {
        if (StoreDecorationHelper.GetSlot(id) == null)
        {
            ModHelper.AddStoreDecorationSlot(Mod, id, label);
        }
    }

    private static void Def(string id, string slot, int order)
    {
        StoreDecorationDefinition d = StoreDecorationHelper.Get(id) ?? ModHelper.AddStoreDecoration(Mod, id, slot, Mod + ":" + id, null, null, order, false);
        if (d != null)
        {
            Defs[id] = d;
        }
    }

    public static bool Ours(string slot)
    {
        return slot == WallSlot || slot == CounterSlot || slot == NoticeSlot;
    }

    // What the slot shows right now, or null.
    public static StoreDecorationDefinition Showing(string slot)
    {
        if (!Features.Enabled("shop_marks") || People.State == null)
        {
            return null;
        }

        string id = null;
        switch (slot)
        {
            case WallSlot:
                id = Tag();
                break;
            case CounterSlot:
                id = People.Today() - People.State.BloodDay <= 3 ? "pp_mark_blood" : null;
                break;
            case NoticeSlot:
                id = Confiscation.Investigation() >= 50 ? "pp_mark_notice" : null;
                break;
        }

        StoreDecorationDefinition d;
        return id != null && Defs.TryGetValue(id, out d) ? d : null;
    }

    private static string Tag()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || !store.isVandalized)
        {
            return null;
        }

        string who;
        if (Wreck.Cause(out who) == "revenge")
        {
            return "pp_mark_tag_rat";
        }

        string by = People.State.WreckBy ?? "";
        if (People.Today() - People.State.WreckDay > 6)
        {
            return "pp_mark_tag_any";
        }

        if (by.EndsWith(StoreClient.FACTION_LOWER, StringComparison.Ordinal))
        {
            return "pp_mark_tag_ll";
        }

        if (by.EndsWith(StoreClient.FACTION_CRIME, StringComparison.Ordinal))
        {
            return "pp_mark_tag_bm";
        }

        if (by.EndsWith("FACTION_REVOLUTION", StringComparison.Ordinal))
        {
            return "pp_mark_tag_rev";
        }

        if (by.EndsWith(StoreClient.FACTION_SECURITY, StringComparison.Ordinal))
        {
            return "pp_mark_tag_sec";
        }

        return "pp_mark_tag_any";
    }

    public static void Shot()
    {
        if (People.State != null)
        {
            People.State.BloodDay = People.Today();
        }

        Refresh();
    }

    public static void Refresh()
    {
        ModSafety.Try("ShopMarks.Refresh", StoreDecorationHelper.RefreshScene);
    }
}

// Our slots show what happened, not a choice.
[HarmonyLib.HarmonyPatch(typeof(StoreDecorationHelper), "GetActive")]
public static class ShopMarksActivePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(string slotId, ref StoreDecorationDefinition __result)
    {
        if (ShopMarks.Ours(slotId))
        {
            StoreDecorationDefinition shown = null;
            ModSafety.Try("ShopMarks.Showing", () => shown = ShopMarks.Showing(slotId));
            __result = shown;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class ShopMarksDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ShopMarks.Refresh();
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "LoadGame")]
public static class ShopMarksLoadPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ShopMarks.Refresh();
    }
}

[HarmonyLib.HarmonyPatch(typeof(AugHelper), "OnGoodKill")]
public static class ShopMarksAugKillPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ShopMarks.Shot();
    }
}

[HarmonyLib.HarmonyPatch(typeof(AugHelper), "CleanupKill")]
public static class ShopMarksKillPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ShopMarks.Shot();
    }
}

// A paid cleaning night washes the blood off too (the game clears vandalism
// in the same step, before the night's new vandalism).
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "HandleJanitorial")]
public static class ShopMarksCleanPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("ShopMarks.Clean", () =>
        {
            StoreService j = StoreService.GetJanitorialService();
            if (j != null && j.unlocked && j.isUsing && People.State != null)
            {
                People.State.BloodDay = -100;
            }
        });
    }
}
