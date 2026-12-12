using System.Collections.Generic;

// Price changes on every row of the trade list, not only the open one.
//
// Vanilla: the tablet lists the items on the counter; only the selected row
// opens to show what moves its price (events, stolen discount, perfume,
// addiction...), and with a single item that row opens by itself. With two or
// more you had to click each one to see whether anything changed its price.
// Now each closed row shows those changes next to the price, green when they
// work for you and red when against you.
[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "BuildItemRow")]
public static class TradeRowPatch
{
    private static readonly System.Reflection.FieldInfo Selected = HarmonyLib.AccessTools.Field(typeof(NegociationUIManager), "selectedItem");

    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(NegociationUIManager __instance, GameItem item, ref string right)
    {
        string extra = null;
        ModSafety.Try("TradeRowPatch.Prefix", () =>
        {
            if (item != null && (Selected == null || !ReferenceEquals(item, Selected.GetValue(__instance))))
            {
                extra = Changes(item);
            }
        });

        if (!string.IsNullOrEmpty(extra))
        {
            right = extra + " " + right;
        }
    }

    // The same features the open row lists under market and final price.
    public static string Changes(GameItem item)
    {
        if (item.itemFeatures == null)
        {
            return null;
        }

        // Owned: you're selling it, so a higher price is good for you.
        bool selling = GeneralHelper.IsItemOwned(item);
        var parts = new List<string>();
        foreach (ItemFeature f in item.itemFeatures)
        {
            ItemFeature.ValueStage stage = f.GetValueStage();
            if ((stage != ItemFeature.ValueStage.Market && stage != ItemFeature.ValueStage.Final) || f.isDisabled || !f.IsInitiallyShown() || (f.GetPublicHidden() && !f.IsExposed()))
            {
                continue;
            }

            int v = f.GetCurrentValueMod();
            if (v == 0)
            {
                continue;
            }

            bool good = selling ? v > 0 : v < 0;
            parts.Add("<color=" + (good ? "#39a78e" : "#CC4849") + ">" + (v > 0 ? "+" : "-") + System.Math.Abs(v) + "%</color>");
        }

        return parts.Count == 0 ? null : "<size=75%>" + string.Join(" ", parts.ToArray()) + "</size>";
    }
}
