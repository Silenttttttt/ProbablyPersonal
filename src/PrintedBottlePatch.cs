using System;
using System.Collections.Generic;

// The Bottle Printer marks every bottle it prints Shabby (-75%). The label is
// about the plastic, but it cuts the price of whatever is inside it: a small
// bottle of High-Quality Water sold for 7 instead of ~25. With this on (the
// default), printed bottles are ordinary bottles, and a shabby water bottle
// you already own loses the label the next morning.
public static class PrintedBottles
{
    private static readonly HashSet<string> Ids = new HashSet<string> { "small_bottled_water", "bottled_water", "large_bottled_water" };

    public static bool IsBottle(GameItem item)
    {
        return item != null && item.identifier != null && Ids.Contains(item.identifier);
    }
}

[HarmonyLib.HarmonyPatch(typeof(ItemFeatureHelper), "SetShabby")]
public static class PrintedBottleShabbyPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(GameItem gameItem, ref GameItem __result)
    {
        if (!PrintedBottles.IsBottle(gameItem))
        {
            return true;
        }

        __result = gameItem;
        return false;
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class PrintedBottleRepairPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("PrintedBottleRepairPatch.Postfix", () => Repair());
    }

    public static int Repair()
    {
        EmporiumEntry e = EmporiumEntry.Instance;
        if (e == null)
        {
            return 0;
        }

        int n = 0;
        foreach (GameItem item in e.GetAllOwnedItems())
        {
            if (!PrintedBottles.IsBottle(item))
            {
                continue;
            }

            ItemFeature f = item.FindItemFeatureByCategory("CATEGORY_SHABBY");
            if (f != null)
            {
                item.RemoveItemFeature(f);
                n++;
            }
        }

        return n;
    }
}

// SetShabby is small enough for Mono to inline into the printer's code, which
// would skip the patch above: the label is also refused where every feature
// is added.
[HarmonyLib.HarmonyPatch(typeof(GameItem), "AddItemFeature")]
public static class PrintedBottleFeaturePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(GameItem __instance, ItemFeature itemFeature)
    {
        return itemFeature == null || itemFeature.category != "CATEGORY_SHABBY" || !PrintedBottles.IsBottle(__instance);
    }
}

// A save loaded mid-day: its shabby bottles are fixed when the shop opens.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "OnShutterOpened")]
public static class PrintedBottleShutterPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("PrintedBottleShutterPatch.Postfix", () => PrintedBottleRepairPatch.Repair());
    }
}
