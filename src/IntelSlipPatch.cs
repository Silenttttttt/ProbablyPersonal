using System;

// The intel slip says what was bought, not just when.
//
// Vanilla: an informant tells you what's coming ("water will be in short
// supply, prices are gonna spike") but the slip only says "Water Supply
// Crisis in 3 days, lasts for 3 days". Now the slip also lists what the
// event does to prices (or, for events without price changes, what it is).
[HarmonyLib.HarmonyPatch(typeof(StoreEvent), "BuildSlipBody")]
public static class IntelSlipPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreEvent __instance, ref string __result)
    {
        string extra = "";
        try
        {
            string effect = __instance.negociationDatas != null ? __instance.GetEventPriceEffect() : "";
            if (!string.IsNullOrEmpty(effect))
            {
                extra = Tr.T("\n\nPrices while it lasts:\n") + effect.TrimEnd('\n');
            }
            else if (!string.IsNullOrEmpty(__instance.newsDescription))
            {
                extra = "\n\n" + __instance.newsDescription;
            }
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("[MoreConsequences] IntelSlipPatch: " + e.Message);
        }

        __result += extra;
    }
}
