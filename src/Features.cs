using System;
using System.Collections.Generic;

// Per-feature switches in Mods → Probably Personal → settings.
//
// Each switch covers the patch classes of one self-contained feature; a
// feature that is off is simply not patched in (ModPatches.Apply asks here),
// so the game behaves as vanilla there. All on by default; a change takes
// effect after a restart, when the patches are applied.
public static class Features
{
    private sealed class Feature
    {
        public string Key;
        public Func<string> Label;
        public Func<string> Tip;
        public string[] Classes;
        public ConfigEntry<bool> Entry;
    }

    private static readonly List<Feature> All = new List<Feature>
    {
        F("tap_limit", () => Tr.T("Daily water from the tap"), () => Tr.T("The tap gives a few liters a day depending on the line's pressure, instead of unlimited water."),
            "FaucetLimitPatch", "FaucetTooltipPatch", "FaucetDayPatch", "FaucetTextPatch"),
        F("holdups", () => Tr.T("Hold-ups at gunpoint"), () => Tr.T("Raising the shotgun opens a menu: rob them, make them pay what they owe, or let them go, with consequences. Off: the game's own holster/shoot."),
            "GunpointRaisePatch", "GunpointReactionPatch", "GunpointHolsterPatch", "GunpointChoiceClickPatch", "GunpointCrimeNamePatch", "RobbedAugBountyPatch", "RobbedAugCashPatch", "RobbedAugSlipPatch", "DebtThreatenPatch"),
        F("confiscation", () => Tr.T("Security takes your shotgun"), () => Tr.T("After a shooting, Security may confiscate the shotgun for a few days."),
            "ConfiscationShootoutPatch", "ConfiscationHoldPatch", "ConfiscationDayPatch"),
        F("counterfeits", () => Tr.T("Fake goods and fake debts"), () => Tr.T("Sellers who sold you fakes owe you the difference and may come back to pay, refuse, or keep away."),
            "FakesNoticePatch", "FakesShrugPatch", "FakeOfferedPatch", "FakeBoughtPatch", "FakeReturnGeneratePatch", "FakeReturnDayPatch", "FakeExposedPatch", "FakeStreetPricePatch"),
        F("tabs", () => Tr.T("Credit for regulars"), () => Tr.T("Regulars who trust you can buy on a tab and pay it back later, or not."),
            "TabConfirmPatch", "TabDayPatch"),
        F("contraband_reports", () => Tr.T("Contraband goes on file only if reported"), () => Tr.T("Selling contraband is booked by Security only when the buyer reports you. Off: every sale is booked, as in the game."),
            "ReportSalePatch"),
        F("one_item", () => Tr.T("One-item buyers"), () => Tr.T("Some buyers only want one thing and leave once they have it."),
            "OneItemSellablePatch", "OneItemRefusalPatch", "OneItemBuyingPatch", "OneItemTradePatch", "OneItemDonePatch"),
        F("bargains", () => Tr.T("Bargaining remembered"), () => Tr.T("Squeezing customers on price, blackmail and threats change how they see you."),
            "BargainDiscountPatch", "BargainMarkupPatch", "BargainBuyingMarkupPatch", "BargainBuyingDiscountPatch", "BargainBlackmailPatch", "BargainThreatenPatch"),
        F("gifts", () => Tr.T("Gifts"), () => Tr.T("Give a customer something for free; they remember it."),
            "GiftButtonPatch", "GiftTradePatch", "GiftDayPatch"),
        F("fear", () => Tr.T("Fear keeps customers away"), () => Tr.T("Shootings and robberies at your counter scare customers off for a while."),
            "FearAttractivenessPatch", "FearMeterPatch"),
        F("food_supply", () => Tr.T("Food sellers when you run low"), () => Tr.T("A food seller is sent when nobody has offered food for a few days."),
            "FoodSupplyTradePatch", "FoodSupplyDayPatch", "FoodSupplyGeneratePatch", "FoodSupplyBarterPatch"),
        F("counter_room", () => Tr.T("Counter grows when full"), () => Tr.T("When a seller's goods don't fit on the front counter, it gets more room instead of losing the offer."),
            "CounterRoomIdPatch", "CounterRoomRescuePatch", "CounterRoomPageTurnPatch", "CounterRoomPagePurchasePatch", "CounterRoomShrinkPatch", "CounterRoomDayPatch"),
        F("rent_last", () => Tr.T("Rent collector comes last"), () => Tr.T("The landlord asking for rent is always the last customer of the day."),
            "RentLastPatch"),
        F("trade_rows", () => Tr.T("Price changes on every trade row"), () => Tr.T("Each item in the trade list shows what changes its price, not only the one you open."),
            "TradeRowPatch"),
        F("night_report", () => Tr.T("Readable morning report"), () => Tr.T("Morning report lines wrap at a readable size, and repeated lines are merged."),
            "NightReportPatch"),
    };

    private static Feature F(string key, Func<string> label, Func<string> tip, params string[] classes)
    {
        return new Feature { Key = key, Label = label, Tip = tip, Classes = classes };
    }

    private static readonly Dictionary<string, Feature> ByClass = new Dictionary<string, Feature>();
    private static bool _defined;

    public static void Define()
    {
        if (_defined)
        {
            return;
        }

        _defined = true;
        ModConfig cfg = ModConfig.For(Wild.ModId);
        foreach (Feature f in All)
        {
            Feature feature = f;
            ModSafety.Try("Features.Define " + f.Key, () =>
            {
                feature.Entry = cfg.Define("feature_" + feature.Key, true, "Features", feature.Label, () => feature.Tip() + " " + Tr.T("Takes effect after a restart."), true);
            });

            foreach (string c in f.Classes)
            {
                ByClass[c] = f;
            }
        }
    }

    // False when the class belongs to a feature switched off.
    public static bool On(string patchClass)
    {
        Feature f;
        return !ByClass.TryGetValue(patchClass, out f) || f.Entry == null || f.Entry.Value;
    }

    public static string Off()
    {
        var off = new List<string>();
        foreach (Feature f in All)
        {
            if (f.Entry != null && !f.Entry.Value)
            {
                off.Add(f.Key);
            }
        }

        return string.Join(", ", off.ToArray());
    }
}
