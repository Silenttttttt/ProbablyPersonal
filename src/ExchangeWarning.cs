using System;
using System.Collections.Generic;

// The Underground Exchange turns away a shop the Black Market distrusts
// (standing below -40), without a word: the janitor empties the trash as
// usual and whatever was left for the exchange is gone. Say so, when the
// shutter comes down (there's still time to take it back out) and in the
// morning report.
public static class ExchangeWarning
{
    public static bool Blocked()
    {
        PlayerStore ps = PlayerStore.Instance;
        return ps != null && ps.exchangeManager != null && ps.exchangeManager.isExchangeUnlocked && StoreReputation.IsPerkUnlocked("BM_DISTRUSTED");
    }

    // Would anything in the trash have been traded tonight?
    public static bool TrashHasTrade()
    {
        ExchangeManager m = PlayerStore.Instance.exchangeManager;
        List<ExchangeBarter> all = new List<ExchangeBarter>();
        if (m.activeBarter != null) all.AddRange(m.activeBarter);
        if (m.promotionalBarter != null && m.activePromotionalBarterIds != null)
        {
            all.AddRange(m.promotionalBarter.FindAll(b => m.activePromotionalBarterIds.Contains(b.identifier)));
        }

        foreach (ExchangeBarter b in all)
        {
            if (b.FindPayment(true) != null)
            {
                return true;
            }
        }

        return false;
    }

    public static void OnShutterClosed()
    {
        if (Features.Enabled("exchange_warning") && Blocked() && TrashHasTrade())
        {
            Notice.Toast(Tr.T("The Underground Exchange won't trade with you while the Black Market distrusts you (standing below -40). What's in the trash goes out with the janitor tonight."));
        }
    }

    public static void BeforeJanitor()
    {
        if (!Features.Enabled("exchange_warning") || !Blocked() || !StoreService.GetJanitorialService().unlocked || !StoreService.GetJanitorialService().isUsing)
        {
            return;
        }

        if (TrashHasTrade())
        {
            Notice.Log(Tr.T("The Underground Exchange left your trade in the trash: the Black Market distrusts you (standing below -40). The janitor took it out with the rest."), Notice.Bad);
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "HandleJanitorial")]
public static class ExchangeWarningPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("ExchangeWarningPatch.Prefix", ExchangeWarning.BeforeJanitor);
    }
}
