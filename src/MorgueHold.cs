using System;
using System.Linq;

// Security waits for the morgue (1.0.71).
//
// A killing the field scan can't rule on goes to the morgue, and the charge
// sat on the file the whole time: it sped up the investigation every night
// and could bring the sentence officer (prison for manslaughter) before the
// autopsy found the implants, so shooting a real aug could end the run. Now,
// while any autopsy is pending:
//   * its charge doesn't count toward the nightly investigation growth;
//   * Security doesn't send the sentence officer: they act on the file once
//     the morgue has reported (a real aug's charge is gone by then).
public static class MorgueHold
{
    private static int _toldDay = -1;

    public static bool IsPending(Person p)
    {
        return p != null && p.Fate == People.Dead && ((p.AugMorgue && p.AugTruthDay >= 0) || p.MorgueDay >= 0);
    }

    public static int PendingCharge(out int cases)
    {
        int charge = 0;
        int n = 0;
        foreach (Person p in People.State.All.Values)
        {
            if (!IsPending(p))
            {
                continue;
            }

            n++;
            charge += (p.AugMorgue ? p.AugSecCharge : 0) + p.MorgueCharge;
        }

        cases = n;
        return charge;
    }

    public static bool Enabled()
    {
        return Features.Enabled("morgue_hold");
    }

    // A sentence officer already on the way is called back while an autopsy
    // is pending; Security re-sends him once the morgue has reported.
    public static void Recall()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.secData == null || !Enabled())
        {
            return;
        }

        int cases;
        PendingCharge(out cases);
        if (cases == 0)
        {
            return;
        }

        int removed = 0;
        if (store.futurStoreClientIdQueue != null)
        {
            removed += store.futurStoreClientIdQueue.RemoveAll(SecData.IsSentenceOfficerId);
        }

        if (store.storeClientManager != null && store.storeClientManager.clientStack != null)
        {
            removed += store.storeClientManager.clientStack.RemoveAll(c => c != null && SecData.IsSentenceOfficerId(c.identifier));
        }

        if (removed > 0)
        {
            store.secData.state = 0;
            Told();
        }
    }

    // Takes the charges waiting on the morgue off the file for a moment
    // (what the record and the sentence warning read); Restore puts them back.
    public static int Lift()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.secData == null || !Enabled())
        {
            return 0;
        }

        int cases;
        int charge = PendingCharge(out cases);
        int i = store.secData.crimeTypes.IndexOf("MANSLAUGHTER");
        if (charge <= 0 || i < 0)
        {
            return 0;
        }

        int taken = Math.Min(charge, store.secData.crimeAmount[i]);
        store.secData.crimeAmount[i] -= taken;
        return taken;
    }

    public static void Restore(int taken)
    {
        PlayerStore store = PlayerStore.Instance;
        int i = store != null && store.secData != null ? store.secData.crimeTypes.IndexOf("MANSLAUGHTER") : -1;
        if (taken > 0 && i >= 0)
        {
            store.secData.crimeAmount[i] += taken;
        }
    }

    public static void Told()
    {
        int today = People.Today();
        if (_toldDay == today)
        {
            return;
        }

        _toldDay = today;
        Notice.Log(Tr.T("Security's case on you is ready, but they're waiting for the morgue before acting on it."), Notice.Neutral);
    }
}

// The nightly investigation step leaves pending charges out.
[HarmonyLib.HarmonyPatch(typeof(SecData), "OnNewDay")]
public static class MorgueHoldNightPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(SecData __instance, out int __state)
    {
        int taken = 0;
        ModSafety.Try("MorgueHoldNightPatch.Prefix", () =>
        {
            if (!MorgueHold.Enabled())
            {
                return;
            }

            taken = MorgueHold.Lift();
        });
        __state = taken;
    }

    public static void Postfix(SecData __instance, int __state)
    {
        ModSafety.Try("MorgueHold.Recall", MorgueHold.Recall);
        if (__state <= 0)
        {
            return;
        }

        ModSafety.Try("MorgueHoldNightPatch.Postfix", () =>
        {
            int i = __instance.crimeTypes.IndexOf("MANSLAUGHTER");
            if (i >= 0)
            {
                __instance.crimeAmount[i] += __state;
            }
        });
    }
}

// No sentence officer while an autopsy is pending.
[HarmonyLib.HarmonyPatch(typeof(SecData), "SendOfficer")]
public static class MorgueHoldOfficerPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(SecData __instance)
    {
        return ModSafety.TryGet("MorgueHoldOfficerPatch.Prefix", () =>
        {
            if (!MorgueHold.Enabled() || __instance.state != 0)
            {
                return true;
            }

            int cases;
            MorgueHold.PendingCharge(out cases);
            if (cases == 0)
            {
                return true;
            }

            MorgueHold.Told();
            return false;
        }, true);
    }
}

// The Security record while an autopsy is pending: the charge waiting on the
// morgue is listed as such, and left out of the total, the case officer and
// the expected sentence until the morgue rules (1.0.98). The game books
// manslaughter the moment you shoot, so it read as settled before the autopsy.
[HarmonyLib.HarmonyPatch(typeof(RecordUIManager), "Init")]
public static class MorgueHoldRecordPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(out int __state)
    {
        __state = 0;
        int taken = 0;
        ModSafety.Try("MorgueHoldRecordPatch.Prefix", () => taken = MorgueHold.Lift());
        __state = taken;
    }

    public static void Postfix(RecordUIManager __instance, int __state)
    {
        if (__state <= 0)
        {
            return;
        }

        ModSafety.Try("MorgueHoldRecordPatch.Postfix", () =>
        {
            MorgueHold.Restore(__state);
            if (__instance.suspectedCrimeTMP != null)
            {
                __instance.suspectedCrimeTMP.text = string.Format(Tr.T("MANSLAUGHTER, AWAITING AUTOPSY ({0}<sprite name=\"c\" tint=1 >)"), __state) + "\n" + __instance.suspectedCrimeTMP.text;
            }
        });
    }
}
