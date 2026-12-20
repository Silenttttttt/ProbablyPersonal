using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

// The Trade Board official's "donation": the game prices every item at 0 in
// the trade window (its "Donation" modifier is -999%) and only the Donate
// button shows the total, so you can't see what each item counts for. Each
// row now shows what that item counts toward the donation (the game's own
// GetDonationCreditValue, the same number the button adds up). For any other
// customer that's the item's normal price, so nothing else changes.
[HarmonyPatch(typeof(NegociationUIManager), "BuildBuying")]
public static class DonationRowPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo price = AccessTools.Method(typeof(GameItem), "GetNegociatedValue", new System.Type[0]);
        MethodInfo donation = AccessTools.Method(typeof(GameItem), "GetDonationCreditValue");
        bool done = false;
        foreach (CodeInstruction ci in instructions)
        {
            if (!done && price != null && donation != null && ci.Calls(price))
            {
                ci.operand = donation;
                done = true;
            }

            yield return ci;
        }
    }
}
