using System;

// The game's bargain panel (December update) lets you discount, mark up,
// squeeze a seller, blackmail a wanted customer or call someone an aug. The
// game settles the faction reputation; this makes the person remember it.
//
//   discount for a buyer, or paying a seller more   warms them up: trust, as
//                                                   if they'd traded more
//   a markup they swallowed, or a seller squeezed   costs trust; a big one
//                                                   (50%+), the third time, or
//                                                   a sharp-eyed person: a grudge
//   walking out over your price                     half of them hold a grudge
//   blackmail (works or not), or accusing a human   a grudge; shaking down a
//   of being an aug                                 wanted fugitive also costs
//                                                   you street standing
//
// Trust from a sale counts the item's value before any bargain, so a markup
// no longer earns more trust than an honest price.
public static class Bargains
{
    private static readonly Random Rng = ModRandom.New();

    private static bool OnCounter(string feature)
    {
        // Your goods sit on the back counter, a seller's on the front one.
        EmporiumEntry e = EmporiumEntry.Instance;
        foreach (GameGridInventory inv in new[] { e != null ? e.backInvinvElement : null, e != null ? e.frontInvinvElement : null })
        {
            if (inv == null)
            {
                continue;
            }

            foreach (GameItem it in inv.childItems)
            {
                if (it != null && it.FindItemFeatureByID(feature) != null)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static void After(BargainType type, int percent, StoreClient c, StoreClient.ClientIntent before)
    {
        Person p = People.Of(c);
        if (c == null || p == null || c == Gift.GiftTo)
        {
            return;
        }

        percent = Math.Abs(percent);
        bool walkedOut = c.clientIntent == StoreClient.ClientIntent.DIALOGUE && before != StoreClient.ClientIntent.DIALOGUE;
        switch (type)
        {
            case BargainType.Discount:
            case BargainType.BuyingMarkup:
                Favour(p, percent);
                break;
            case BargainType.Markup:
                if (OnCounter("bargainMarkup")) Squeeze(p, percent);
                else if (walkedOut) WalkedOut(p);
                break;
            case BargainType.BuyingDiscount:
                if (OnCounter("bargainBuyingDiscount")) Squeeze(p, percent);
                else if (walkedOut) WalkedOut(p);
                break;
            case BargainType.Blackmail:
                Grudge(p, Pron.Fill(p, Tr.T(" won't forget you tried to blackmail {them}.")), "you tried to blackmail them");
                if (!string.IsNullOrEmpty(c.wantedPosterId))
                {
                    Street.OnShakedown();
                }

                break;
            case BargainType.Threaten:
                if (!c.isAug)
                {
                    Grudge(p, Pron.Fill(p, Tr.T(" won't forget you called {them} an aug to {their} face.")), "you called them an aug to their face");
                }

                break;
        }
    }

    // A discount or a better price for their goods: remembered like good business.
    private static void Favour(Person p, int percent)
    {
        p.Favoured++;
        People.AddTrust(p, Math.Min(2.0, percent / 25.0));
        if (percent >= 50)
        {
            Notice.Log(p.Name + Pron.Fill(p, Tr.T(" won't forget the price you gave {them}.")), Notice.Good);
        }
    }

    private static void Squeeze(Person p, int percent)
    {
        p.Squeezed++;
        People.AddTrust(p, -percent / 25.0);
        if (percent >= 50 || p.Squeezed >= 3 || (p.Trait == "sharp" && percent >= 25))
        {
            Grudge(p, p.Squeezed >= 3 ? Tr.T(" is tired of being squeezed at your counter.") : Pron.Fill(p, Tr.T(" knows exactly how much you overcharged {them}.")), p.Squeezed >= 3 ? "you squeezed them at your counter one time too many" : "you overcharged them");
        }
    }

    private static void WalkedOut(Person p)
    {
        if (Rng.Next(100) < 50)
        {
            Grudge(p, Tr.T(" walked out over your price and is still angry about it."), "your price made them walk out");
        }
    }

    // why: the notice (translated); key: the reason kept on their record, in English (see People.WhyText).
    private static void Grudge(Person p, string why, string key)
    {
        if (p.Grudge)
        {
            return;
        }

        People.Hate(p, key);
        Notice.Log(p.Name + why, Notice.Bad);
    }

    // Before the game prices it; postfix decides what it meant.
    public struct Before
    {
        public bool Can;
        public StoreClient Client;
        public StoreClient.ClientIntent Intent;
    }

    public static Before Snapshot(bool can)
    {
        StoreClient c = Supplier.AtCounter();
        return new Before { Can = can && c != null, Client = c, Intent = c != null ? c.clientIntent : StoreClient.ClientIntent.UNDEFINED };
    }

    public static void Done(Before b, BargainType type, int percent)
    {
        if (b.Can)
        {
            ModSafety.Try("Bargains." + type, () => After(type, percent, b.Client, b.Intent));
        }
    }

    // The item's value before any bargain feature (game versions with bargains).
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static int PreBargainNow(GameItem item, int value)
    {
        return BargainUIManager.GetPreBargainValue(item, value);
    }

    private static bool _noBargains;

    public static int PreBargain(GameItem item, int value)
    {
        if (_noBargains || item == null)
        {
            return value;
        }

        try
        {
            return PreBargainNow(item, value);
        }
        catch (Exception)
        {
            _noBargains = true;
            return value;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(BargainUIManager), "OfferDiscount")]
public static class BargainDiscountPatch
{
    public static bool Prepare() { return ModPatches.Open; }
    public static void Prefix(BargainUIManager __instance, out Bargains.Before __state) { __state = Bargains.Snapshot(__instance.CanOfferDiscount()); }
    public static void Postfix(Bargains.Before __state, int percent) { Bargains.Done(__state, BargainType.Discount, percent); }
}

[HarmonyLib.HarmonyPatch(typeof(BargainUIManager), "OfferMarkup")]
public static class BargainMarkupPatch
{
    public static bool Prepare() { return ModPatches.Open; }
    public static void Prefix(BargainUIManager __instance, out Bargains.Before __state) { __state = Bargains.Snapshot(__instance.CanOfferMarkup()); }
    public static void Postfix(Bargains.Before __state, int percent) { Bargains.Done(__state, BargainType.Markup, percent); }
}

[HarmonyLib.HarmonyPatch(typeof(BargainUIManager), "OfferBuyingMarkup")]
public static class BargainBuyingMarkupPatch
{
    public static bool Prepare() { return ModPatches.Open; }
    public static void Prefix(BargainUIManager __instance, out Bargains.Before __state) { __state = Bargains.Snapshot(__instance.CanOfferBuyingMarkup()); }
    public static void Postfix(Bargains.Before __state, int percent) { Bargains.Done(__state, BargainType.BuyingMarkup, percent); }
}

[HarmonyLib.HarmonyPatch(typeof(BargainUIManager), "DemandBuyingDiscount")]
public static class BargainBuyingDiscountPatch
{
    public static bool Prepare() { return ModPatches.Open; }
    public static void Prefix(BargainUIManager __instance, out Bargains.Before __state) { __state = Bargains.Snapshot(__instance.CanDemandBuyingDiscount()); }
    public static void Postfix(Bargains.Before __state, int percent) { Bargains.Done(__state, BargainType.BuyingDiscount, percent); }
}

[HarmonyLib.HarmonyPatch(typeof(BargainUIManager), "Blackmail")]
public static class BargainBlackmailPatch
{
    public static bool Prepare() { return ModPatches.Open; }
    public static void Prefix(BargainUIManager __instance, out Bargains.Before __state) { __state = Bargains.Snapshot(__instance.CanBlackmail()); }
    public static void Postfix(Bargains.Before __state) { Bargains.Done(__state, BargainType.Blackmail, 20); }
}

[HarmonyLib.HarmonyPatch(typeof(BargainUIManager), "ThreatenAug")]
public static class BargainThreatenPatch
{
    public static bool Prepare() { return ModPatches.Open; }
    public static void Prefix(BargainUIManager __instance, out Bargains.Before __state) { __state = Bargains.Snapshot(__instance.CanThreatenAug()); }
    public static void Postfix(Bargains.Before __state) { Bargains.Done(__state, BargainType.Threaten, 20); }
}
