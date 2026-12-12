using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

// Fakes are a market, not a dead end.
//
// Vanilla: nearly every buyer spots a counterfeit (or an expired / bad item),
// calls you out and costs you 4 reputation. So buying a fake was always a loss.
//
// Now, who notices depends on the person:
//   Sharp-eyed  notices 90% of the time
//   Trusting     5%
//   everyone else 35%
// Black market buyers, and broke customers, often want a fake on purpose: they
// spot it, shrug, and pay the knock-off price with no reputation loss.
// A fake that goes unnoticed can still be found out later (see Aftermath).

public static class Fakes
{
    private static readonly Random Rng = ModRandom.New();
    private static readonly ConditionalWeakTable<StoreClient, Dictionary<ItemFeature, bool>> Rolls = new ConditionalWeakTable<StoreClient, Dictionary<ItemFeature, bool>>();

    public static int NoticeChance(StoreClient c)
    {
        Person p = People.Of(c);
        if (p == null)
        {
            return 100;
        }

        switch (p.Trait)
        {
            case "sharp": return 90;
            case "gullible": return 5;
            default: return 35;
        }
    }

    public static bool Notices(StoreClient c, ItemFeature feature)
    {
        Dictionary<ItemFeature, bool> seen = Rolls.GetValue(c, k => new Dictionary<ItemFeature, bool>());
        bool result;
        if (!seen.TryGetValue(feature, out result))
        {
            result = Rng.Next(100) < NoticeChance(c);
            seen[feature] = result;
        }

        return result;
    }

    public static bool KnowingBuyer(StoreClient c)
    {
        if (c == null || c.isAug)
        {
            return false;
        }

        if (c.clientFaction == "FACTION_BLACK_MARKET")
        {
            return true;
        }

        Person p = People.Of(c);
        return p != null && p.Trait == "broke";
    }

    private static readonly string[] Shrugs =
    Tr.L(new[] {
        "Knock-off. Course it is. I'll pay knock-off prices, then.",
        "Fake? Don't care. Nobody I sell to will check.",
        "It's a copy. Good copy, though. Price it like one.",
        "I know what this is. That's why I'm here."
    });

    // Returns true when the buyer took the fake knowingly (and the game's
    // call-out should be skipped).
    public static bool TryShrug(StoreClient c, GameItem item)
    {
        if (!KnowingBuyer(c) || item == null || item.itemFeatures == null)
        {
            return false;
        }

        bool any = false;
        foreach (ItemFeature feature in item.itemFeatures)
        {
            if (FakeTrade.IsFakeFeature(feature) && c.CanClientExposeThisFeature(feature))
            {
                feature.ExposeFeature(true, true);
                any = true;
            }
        }

        if (!any)
        {
            return false;
        }

        FakeTrade.AddStreetDemand(item);
        Person p = People.Of(c);
        string who = p != null ? p.Name : c.displayName;
        Notice.Say(who, Shrugs[Rng.Next(Shrugs.Length)]);
        return true;
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClient), "CanClientExposeThisFeature")]
public static class FakesNoticePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __instance, ItemFeature itemFeature, ref bool __result)
    {
        if (!__result || itemFeature == null || !itemFeature.useCondition || !FakeTrade.IsFakeFeature(itemFeature))
        {
            return;
        }

        bool keep = true;
        ModSafety.Try("FakesNoticePatch.Postfix", () =>
        {
            if (!Fakes.KnowingBuyer(__instance))
            {
                keep = Fakes.Notices(__instance, itemFeature);
            }
        });
        __result = keep;
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClient), "ClientExposeFeature")]
public static class FakesShrugPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(StoreClient __instance, GameItem gameItem)
    {
        return ModSafety.TryGet("FakesShrugPatch.Prefix", () => !Fakes.TryShrug(__instance, gameItem), true);
    }
}

// ---------------------------------------------------------------------------
// Buying fakes (2026-12-10 rework).
//
// Vanilla: a quarter of stamp sellers' stamps (and some cigarettes and
// injectors) are fakes priced as genuine. Only the magnifier mini-game catches
// them, and once you paid, nothing ever happens to the seller. Now:
//   * The seller of every item is remembered on the item (saved with it).
//   * Sellers who trust you (or are loyal) tell you up front when something is
//     a knock-off. Strangers sometimes give a nervous tell.
//   * When a fake you bought is found out (inspection, the Commissary, a
//     customer calling it out) the seller owes you the difference.
//   * Next visit they either pay it back or deny it. Deny it and a report is
//     a correct report: Security recovers the money and holds them.
//   * Black market and broke buyers pay a street price for known fakes, so
//     spotting one and buying it cheap is a real deal, not a dead end.
// ---------------------------------------------------------------------------
public static class FakeTrade
{
    public const string SellerTag = "MC_FAKE_SELLER";
    public const string PaidTag = "MC_FAKE_PAID";
    public const string FoundTag = "MC_FAKE_FOUND";

    private static readonly Random Rng = ModRandom.New();
    private static readonly HashSet<string> Bad = new HashSet<string>
    {
        "counterfeitStamp", "counterfeitCigarette", "counterfeitInjector", "expiredInjector", "unusableInjector"
    };

    private static readonly ConditionalWeakTable<StoreClient, object> Told = new ConditionalWeakTable<StoreClient, object>();
    private static readonly ConditionalWeakTable<StoreClient, object> Settled = new ConditionalWeakTable<StoreClient, object>();

    private static readonly string[] Honest =
    Tr.L(new[] {
        "That one's a knock-off, by the way. Priced it like one.",
        "Won't lie to you: that one's a copy.",
        "Heads up, that one isn't real. You've been straight with me."
    });

    private static readonly string[] Nervous =
    Tr.L(new[] {
        "No need to look at it too close. It's good.",
        "Got it off a friend. Totally legit.",
        "You buying or inspecting? I haven't got all day."
    });

    // Counterfeits and bad injectors: the only features the "who notices"
    // rules apply to. Dirty water and other conditions stay as the game has them.
    public static bool IsFakeFeature(ItemFeature f)
    {
        return f != null && f.useCondition && f.realCondition != null && Bad.Contains(f.realCondition.identifier ?? "");
    }

    public static ItemFeature HiddenBad(GameItem item)
    {
        if (item == null || item.itemFeatures == null)
        {
            return null;
        }

        foreach (ItemFeature f in item.itemFeatures)
        {
            if (f != null && f.useCondition && !f.IsExposed() && f.realCondition != null && Bad.Contains(f.realCondition.identifier ?? ""))
            {
                return f;
            }
        }

        return null;
    }

    public static bool IsKnownFake(GameItem item)
    {
        if (item == null || item.itemFeatures == null)
        {
            return false;
        }

        foreach (ItemFeature f in item.itemFeatures)
        {
            if (f != null && f.useCondition && f.IsExposed() && f.realCondition != null && Bad.Contains(f.realCondition.identifier ?? "") && f.realCondition.identifier != "unusableInjector")
            {
                return true;
            }
        }

        return false;
    }

    // A seller puts an item on the counter.
    public static void OnOffered(GameItem item, bool owned)
    {
        PlayerStore store = PlayerStore.Instance;
        if (owned || item == null || store == null || store.currentClientInstance == null)
        {
            return;
        }

        StoreClient c = store.currentClientInstance.GetClientBlueprint();
        Person p = People.Of(c);
        if (p != null)
        {
            item.ModifyTag(SellerTag, s => s.Enable().SetString(p.Id), false);
        }

        ItemFeature bad = HiddenBad(item);
        if (bad == null || c == null)
        {
            return;
        }

        object seen;
        bool trusted = p != null && (p.GoodTrades >= 4 || (p.Trait == "loyal" && p.GoodTrades >= 2));
        string who = p != null ? p.Name : c.displayName;
        if (trusted)
        {
            bad.ExposeFeature(true);
            if (!Told.TryGetValue(c, out seen))
            {
                Told.Add(c, new object());
                Notice.Say(who, Honest[Rng.Next(Honest.Length)]);
            }

            return;
        }

        // A first-time cheat gets nervous; someone who has cheated you before is practised.
        if (!Told.TryGetValue(c, out seen) && (p == null || p.FakeCount == 0) && Rng.Next(100) < 40)
        {
            Told.Add(c, new object());
            Notice.Say(who, Nervous[Rng.Next(Nervous.Length)]);
        }
    }

    // The player bought something: remember what was paid for it.
    public static void OnBought(GameItem item, int paid)
    {
        if (item == null || paid <= 0 || !item.IsTag(SellerTag))
        {
            return;
        }

        item.ModifyTag(PaidTag, s => s.Enable().SetInt(paid), false);
    }

    // A feature was just exposed: if it shows a fake the player paid full price for, the seller owes the difference.
    public static void OnExposed(ItemFeature f)
    {
        if (f == null || !f.useCondition || !f.IsExposed() || f.realCondition == null || !Bad.Contains(f.realCondition.identifier ?? ""))
        {
            return;
        }

        GameItem item = f.GetParentItem();
        if (item == null || item.IsTag(FoundTag) || !item.IsTag(PaidTag) || !item.IsTag(SellerTag) || !GeneralHelper.IsItemOwned(item))
        {
            return;
        }

        item.EnableTag(FoundTag, false);
        int paid = item.GetTagReadonly(PaidTag).GetInt();
        int worth = (int)Math.Max(0L, item.unitValue);
        int owed = paid - worth;
        Person p;
        if (owed <= 0 || !People.State.All.TryGetValue(item.GetTagReadonly(SellerTag).GetString() ?? "", out p))
        {
            return;
        }

        p.FakeDebt += owed;
        p.FakeCount++;
        p.FakeDenied = false;
        p.FakeWhat = item.GetDisplayName();
        if (p.FakeDueDay < 0)
        {
            p.FakeDueDay = People.Today() + 1 + Rng.Next(3);
        }

        // Not everyone comes back to face it: some just keep away.
        int avoid = p.Trait == "loyal" || p.Trait == "trusting" ? 10 : p.Trait == "broke" ? 45 : 30;
        p.FakeAvoids = Rng.Next(100) < avoid;

        p.GoodTrades = Math.Max(0, p.GoodTrades - 3);
        p.TrustXp = 0;
        Notice.Post(p.Name + Tr.T(" sold you a fake and owes you ") + owed + "₵.",
            p.Name + Tr.T(" sold you ") + p.FakeWhat + Tr.T(" for ") + paid + Tr.T("₵. It's worth ") + worth + "₵. " + Pron.Fill(p, Tr.T("Trust in {them} drops, and {they} owe{s} you ")) + p.FakeDebt + Pron.Fill(p, Tr.T("₵. {They} might come in to pay it or deny it, or just keep away. If {they} deny{s} it or keep{s} away, you can report {them} for fraud.")),
            Notice.Bad);
    }

    // The seller is back at the counter with a debt.
    public static void OnSpeaks(StoreClient c)
    {
        Person p = People.Of(c);
        object done;
        if (p == null || p.FakeDebt <= 0 || p.FakeDenied || Settled.TryGetValue(c, out done))
        {
            return;
        }

        Settled.Add(c, new object());
        p.FakeDueDay = -1;
        int chance = 55;
        if (p.Trait == "loyal") chance = 90;
        else if (p.Trait == "broke") chance = 35;
        else if (p.Faction == "FACTION_BLACK_MARKET") chance = 30;
        if (p.Shot > 0 || p.Grudge) chance -= 25;

        if (Rng.Next(100) < chance)
        {
            PayBack(p);
            return;
        }

        p.FakeDenied = true;
        Notice.Say(p.Name, One(Tr.T("Never sold you nothing."), Tr.T("A fake? Not from me. Check your own stock."), Tr.T("You can't prove that was mine.")));
        Notice.Post(p.Name + Pron.Fill(p, Tr.T(" denies selling you a fake.")),
            p.Name + Tr.T(" won't admit to ") + (p.FakeWhat ?? Tr.T("the fake")) + ". " + Pron.Fill(p, Tr.T("Report {them} and Security counts it as fraud: {they} get{s} held and you get your ")) + DebtCollect.Owed(p) + Pron.Fill(p, Tr.T("₵ back. Or pull the shotgun on {them} and see if {they} pay{s} up.")),
            Notice.Bad);
    }

    private static string One(params string[] lines)
    {
        return lines[Rng.Next(lines.Length)];
    }

    // Settled in full: they take their fake back if you still have it, and
    // pay what it's worth on top, so you get back everything you paid.
    public static int TakeBack(Person p)
    {
        int worth = 0;
        if (p == null || EmporiumEntry.Instance == null)
        {
            return 0;
        }

        foreach (GameItem item in EmporiumEntry.Instance.GetAllOwnedItems(false, false).ToList())
        {
            if (item != null && item.IsTag(SellerTag) && item.IsTag(FoundTag) && item.GetTagReadonly(SellerTag).GetString() == p.Id)
            {
                worth += (int)Math.Max(0L, item.unitValue);
                item.Destroy();
            }
        }

        return worth;
    }

    // They pay up, in full or (broke, first time) in part.
    public static void PayBack(Person p)
    {
        // Broke sellers pay what they can the first time and owe the rest,
        // the same way a tab works; the second time they pay it all.
        string what = p.FakeWhat ?? Tr.T("the fake");
        bool part = p.Trait == "broke" && p.FakeMisses == 0 && p.FakeDebt >= 4;
        int total = p.FakeDebt;
        int pay = part ? p.FakeDebt / 2 : p.FakeDebt;
        PlayerStore.Instance.playerCash += pay;
        p.FakeDebt -= pay;
        if (part)
        {
            p.FakeMisses++;
            p.FakeDueDay = People.Today() + 2 + Rng.Next(3);
            Notice.Say(p.Name, Tr.T("It's all I've got. ") + pay + Tr.T("₵ now, the other ") + p.FakeDebt + Tr.T("₵ in a couple of days. I swear."));
            Notice.Post(p.Name + Tr.T(" paid half of what ") + Pron.Fill(p, Tr.T("{they} owe{s}")) + ".",
                p.Name + Tr.T(" could only pay ") + pay + Tr.T("₵ of the ") + total + Tr.T("₵ for ") + what + Tr.T(". The other ") + p.FakeDebt + Tr.T("₵ is due by day ") + p.FakeDueDay + ".",
                Notice.Neutral);
            Slip.Give(Tr.T("Fake: half paid"), Slip.Dated(p.Name + Tr.T(" could only pay half: ") + pay + Tr.T("₵ of the ") + total + Tr.T("₵ for ") + what + Tr.T(". The other ") + p.FakeDebt + Tr.T("₵ is due by day ") + p.FakeDueDay + "."));
            return;
        }

        p.FakeMisses = 0;
        int back = TakeBack(p);
        PlayerStore.Instance.playerCash += back;
        Notice.Say(p.Name, back > 0 ? Tr.T("Here. And give me that thing back. We're square.") : Tr.T("Didn't know it was bad. We're square."));
        string took = back > 0 ? " " + Pron.Fill(p, Tr.T("{They} took ")) + what + Tr.T(" back and paid its ") + back + Tr.T("₵ on top, so you got back everything you paid.") : "";
        Notice.Post(p.Name + Tr.T(" pays you back ") + (pay + back) + "₵.",
            p.Name + Tr.T(" paid ") + pay + Tr.T("₵ for ") + what + "." + took,
            Notice.Good);
        Slip.Give(Tr.T("Fake paid back"), Slip.Dated(p.Name + Tr.T(" paid you ") + (pay + back) + Tr.T("₵ for ") + what + "." + took + DebtCollect.Left(p)));
        p.GoodTrades += 1;
    }

    private static bool CanReturn(Person p)
    {
        return p != null && p.FakeDebt > 0 && p.FakeDueDay >= 0 && p.Fate == People.Alive && p.AugDay < 0
            && !string.IsNullOrEmpty(p.Archetype) && !string.IsNullOrEmpty(p.Sprite) && StoreClientListDict.storeClientDict.ContainsKey(p.Archetype);
    }

    // Each morning: a debtor who keeps not turning up (you closed early, sent
    // them off, or the line was too long) is avoiding you, which counts as a denial.
    public static void OnDayStart()
    {
        int today = People.Today();
        foreach (Person p in People.State.All.Values)
        {
            // Debts found before returns existed get a visit too.
            if (p.FakeDebt > 0 && p.FakeDueDay < 0 && !p.FakeDenied)
            {
                p.FakeDueDay = today;
            }

            if (!CanReturn(p) || p.FakeDenied || today - p.FakeDueDay < 3)
            {
                continue;
            }

            p.FakeDenied = true;
            Notice.Log(p.Name + Pron.Fill(p, Tr.T(" has been avoiding your shop since you found the fake. If {they} show{s} up again, you can report {them} for fraud and get your ")) + p.FakeDebt + Tr.T("₵ back."), Notice.Bad);
        }
    }

    // When the day's line is drawn, anyone due back about a fake joins it as themselves.
    public static void OnGenerate()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.storeClientManager == null)
        {
            return;
        }

        int today = People.Today();
        foreach (Person p in People.State.All.Values.ToList())
        {
            if (p.FakeDebt > 0 && p.FakeDueDay < 0 && !p.FakeDenied)
            {
                p.FakeDueDay = today;
            }

            int due = CanReturn(p) && !p.FakeAvoids ? p.FakeDueDay : Tab.CanReturn(p) ? p.TabDueDay : -1;
            if (due < 0 || due > today)
            {
                continue;
            }

            bool already = store.storeClientManager.clientStack.Any(q => q != null && q.identifier == p.Archetype && q.spriteName == p.Sprite);
            if (already)
            {
                continue;
            }

            Bring(p, false);
        }
    }

    // Send one known person into the line as themselves (their own job and face).
    public static StoreClient Bring(Person p, bool next)
    {
        PlayerStore store = PlayerStore.Instance;
        if (p == null || store == null || string.IsNullOrEmpty(p.Archetype) || !StoreClientListDict.storeClientDict.ContainsKey(p.Archetype))
        {
            return null;
        }

        StoreClient c = StoreClientListDict.CreateStoreClient(p.Archetype);
        if (c == null || c.identifier != p.Archetype)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(p.Sprite))
        {
            c.spriteName = p.Sprite;
        }

        People.Pin(c, p);
        if (next)
        {
            store.storeClientManager.AddNextClient(c);
        }
        else
        {
            store.storeClientManager.AddClient(c);
        }

        return c;
    }

    public static bool Reportable(Person p)
    {
        return p != null && ((p.FakeDebt > 0 && p.FakeDenied) || Tab.Dodged(p));
    }

    // Report of a denying fraudster went through (Security already paid its usual reward).
    public static Person LastFraud;

    public static void OnFraudReported(Person p)
    {
        LastFraud = p;
        // Once they're held, Security takes everything they owe you: tab and fakes alike.
        int tab = Math.Max(0, p.TabDebt);
        int fake = Math.Max(0, p.FakeDebt);
        bool fraud = p.FakeDenied && fake > 0;
        PlayerStore.Instance.playerCash += fake + tab;
        DebtCollect.Clear(p);
        if (!fraud)
        {
            Notice.Log(Tr.T("Security recovered the ") + (tab + fake) + "₵ " + p.Name + Tr.T(" owed you."), Notice.Good);
            Slip.Give(Tr.T("Debt recovered"), Slip.Dated(Tr.T("Security recovered ") + (tab + fake) + Tr.T("₵ from ") + p.Name + (tab > 0 ? Tr.T(" for the tab ") + Pron.Fill(p, "{they}") + Tr.T(" refused to pay") : "") + (fake > 0 ? (tab > 0 ? Tr.T(" and ") : Tr.T(" for ")) + (p.FakeWhat ?? Tr.T("a fake")) : "") + Tr.T(". Added to your account.")));
            return;
        }

        int debt = fake + tab;
        Rep.Mod(StoreClient.FACTION_SECURITY, 1);
        News.Add(Tr.T("Fraud arrest on the Lower Levels"), People.Describe(p) + Tr.T(" was detained for selling forged goods after a shopkeeper pressed charges."), 2);
        Notice.Log(Tr.T("Security recovered the ") + debt + "₵ " + p.Name + Tr.T(" owed you for ") + (p.FakeWhat ?? Tr.T("the fake")) + (tab > 0 ? Tr.T(" and ") + Pron.Fill(p, "{their}") + Tr.T(" tab") : "") + ".", Notice.Good);
        Slip.Give(Tr.T("Fraud: money recovered"), Slip.Dated(Tr.T("Security recovered ") + debt + Tr.T("₵ from ") + p.Name + Tr.T(" for ") + (p.FakeWhat ?? Tr.T("the fake")) + (tab > 0 ? " (" + fake + Tr.T("₵) and ") + Pron.Fill(p, "{their}") + Tr.T(" unpaid tab (") + tab + "₵)" : "") + Tr.T(". Added to your account.")));
    }

    public static string Status(Person p)
    {
        if (p == null || p.FakeCount == 0)
        {
            return null;
        }

        if (p.FakeDebt > 0)
        {
            return Tr.T("Owes you ") + p.FakeDebt + Tr.T("₵ for a fake") + (p.FakeDenied ? Tr.T(" · Reportable") : "");
        }

        return Tr.T("Sold you a fake before");
    }

    // Street price a knowing buyer pays for a fake that's out in the open.
    public static int StreetPrice(GameItem item)
    {
        foreach (ItemFeature f in item.itemFeatures)
        {
            if (f == null || !f.useCondition || f.realCondition == null)
            {
                continue;
            }

            switch (f.realCondition.identifier)
            {
                case "counterfeitStamp":
                    return (int)(0.4 * item.GetTagReadonly("STAMP_AMOUNT").GetInt());
                case "counterfeitCigarette":
                    return 80;
                case "counterfeitInjector":
                    return 100;
                case "expiredInjector":
                    return 110;
            }
        }

        return 0;
    }

    public static void AddStreetDemand(GameItem item)
    {
        if (item == null || item.FindItemFeatureByID("mcStreetDemand") != null)
        {
            return;
        }

        int street = StreetPrice(item);
        long now = item.GetNegociatedValue();
        if (street <= 0 || now <= 0 || street <= now)
        {
            return;
        }

        int pct = (int)Math.Round((street / (double)now - 1.0) * 100.0);
        ItemFeature f = new ItemFeature(ItemFeature.FeatureType.TemporaryBuying);
        f.identifier = "mcStreetDemand";
        f.category = "mcStreetDemand";
        f.valueStage = ItemFeature.ValueStage.Market;
        f.SetPublicDisplay(Tr.T("Street demand for knock-offs"));
        f.SetActualDisplay(Tr.T("Street demand for knock-offs"));
        f.isFeatureMatch = true;
        f.SetPreExposedValueMod(pct);
        item.AddItemFeature(f);
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "TryAddDirectSellingItemToTable", new Type[] { typeof(GameItem), typeof(bool), typeof(bool), typeof(bool), typeof(int) })]
public static class FakeOfferedPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem gameItem, bool isOwend, bool __result)
    {
        if (__result)
        {
            ModSafety.Try("FakeOfferedPatch.Postfix", () => FakeTrade.OnOffered(gameItem, isOwend));
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class FakeBoughtPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(bool isPlayerSold, GameItem gameItem, int originalValue)
    {
        if (!isPlayerSold)
        {
            ModSafety.Try("FakeBoughtPatch.Postfix", () => FakeTrade.OnBought(gameItem, originalValue));
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
public static class FakeReturnGeneratePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FakeReturnGeneratePatch.Postfix", FakeTrade.OnGenerate);
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class FakeReturnDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FakeReturnDayPatch.Postfix", FakeTrade.OnDayStart);
    }
}

[HarmonyLib.HarmonyPatch(typeof(ItemFeature), "SetExposed")]
public static class FakeExposedPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ItemFeature __instance, bool value)
    {
        if (value)
        {
            ModSafety.Try("FakeExposedPatch.Postfix", () => FakeTrade.OnExposed(__instance));
        }
    }
}

// A knowing buyer (black market, broke) looking at a fake that's already out in the open pays street price.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "AddedItemToClientArea")]
public static class FakeStreetPricePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem gameItem)
    {
        ModSafety.Try("FakeStreetPricePatch.Postfix", () =>
        {
            PlayerStore s = PlayerStore.Instance;
            StoreClient c = s != null && s.currentClientInstance != null ? s.currentClientInstance.GetClientBlueprint() : null;
            if (c != null && Fakes.KnowingBuyer(c) && GeneralHelper.IsItemOwned(gameItem) && FakeTrade.IsKnownFake(gameItem))
            {
                FakeTrade.AddStreetDemand(gameItem);
            }
        });
    }
}

// A customer reaches the counter. Many sellers say nothing at all, so the
// debt talk (and the food seller count) can't wait for a line of dialogue.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "GetNextClient")]
public static class CounterArrivalPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("CounterArrivalPatch.Postfix", () =>
        {
            StoreClient c = __instance.currentClientInstance != null ? __instance.currentClientInstance.GetClientBlueprint() : null;
            if (c != null)
            {
                FakeTrade.OnSpeaks(c);
                Tab.OnArrive(c, People.Of(c));
                FoodSupply.OnAtCounter(c);
            }
        });
    }
}
