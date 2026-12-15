using System;
using System.Collections.Generic;

// Customers who sell some things and buy others.
//
//  - The trade window only lists what a customer buys while they are in
//    buying mode, so someone who opens by selling (blood for food and water)
//    never shows what they want in return. The header now says it.
//  - A wholesale seller who also wants something (Gus: "do you have alcohol
//    or cigarettes?") knocks 3-8% more off the wholesale price (by their trait) for each item of
//    that kind you sell them, up to 30% extra. The header says so up front.
public static class Barter
{
    // Every seller sets their own terms: how much each wanted item is worth to
    // them and how far they will go. Broke and desperate sellers bend more;
    // well-off and sharp ones less.
    private sealed class Terms
    {
        public int Step;
        public int Cap;
        public int Start;
        public int Credit;   // value of wanted goods not yet turned into a step
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, Terms> Deal =
        new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, Terms>();

    private static Terms TermsFor(StoreClient c)
    {
        Terms t;
        if (Deal.TryGetValue(c, out t))
        {
            return t;
        }

        System.Random rng = ModRandom.New();
        int step = 3 + rng.Next(6);      // 3-8% per item
        int cap = step * (2 + rng.Next(3)); // two to four items' worth
        Person p = People.Of(c);
        if (p != null)
        {
            switch (p.Trait)
            {
                case "broke": step += 2; cap += 6; break;
                case "flush": step = Math.Max(2, step - 2); cap = Math.Max(step, cap - 5); break;
                case "sharp": cap = Math.Max(step, cap - 4); break;
                case "loyal": if (p.GoodTrades >= 3) { cap += 5; } break;
            }

            if (p.Grudge)
            {
                step = Math.Max(2, step / 2);
                cap = Math.Max(step, cap / 2);
            }
        }

        t = new Terms { Step = step, Cap = Math.Min(30, cap), Start = c.wholesaleDiscount };
        Deal.Add(c, t);
        return t;
    }


    private static List<string> Wants(StoreClient c)
    {
        List<string> tags = new List<string>();
        if (c == null || c.clientBuyingTagList == null)
        {
            return tags;
        }

        foreach (string t in c.clientBuyingTagList)
        {
            if (!string.IsNullOrEmpty(t))
            {
                tags.Add(t);
            }
        }

        return tags;
    }

    private static string Label(string tag)
    {
        try
        {
            string name = TypeHelper.GetTypeDisplayName(tag == "ALL_TYPE_EXCEPT_CONTRABAND" ? "ALL_TYPE" : tag);
            return string.IsNullOrEmpty(name) ? tag : name;
        }
        catch (Exception)
        {
            return tag;
        }
    }

    private static bool Sells(StoreClient c)
    {
        return c.isOfferWholesale && c.wholesaleDiscount < 0;
    }

    private static string Capital(string s)
    {
        return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }

    public static string Hint(StoreClient c)
    {
        if (c == null)
        {
            return null;
        }

        List<string> tags = Wants(c);
        if (tags.Count == 0)
        {
            return null;
        }

        bool buyingNow = false;
        try
        {
            buyingNow = c.IsClientBuying();
        }
        catch (Exception)
        {
        }

        if (buyingNow && !Sells(c))
        {
            return null;
        }

        List<string> names = new List<string>();
        foreach (string t in tags)
        {
            names.Add(Label(t));
        }

        string text = Tr.T("Wants: ") + string.Join(", ", names.ToArray());
        if (Sells(c))
        {
            Terms t = TermsFor(c);
            text += "  (+" + t.Step + Tr.T("% off each, max ") + t.Cap + "%)";
        }

        return text;
    }

    private static bool Matches(StoreClient c, GameItem item)
    {
        List<string> tags = Wants(c);
        if (tags.Count == 0 || item == null)
        {
            return false;
        }

        if (tags.Contains("ALL_TYPE") || tags.Contains("ALL_TYPE_EXCEPT_CONTRABAND"))
        {
            return true;
        }

        List<string> types = item.GetGameItemType();
        if (types == null)
        {
            return false;
        }

        foreach (string t in types)
        {
            if (tags.Contains(t))
            {
                return true;
            }
        }

        return false;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Dialogue, object> Offered =
        new System.Runtime.CompilerServices.ConditionalWeakTable<Dialogue, object>();
    private static readonly Random Rng = ModRandom.New();

    // The seller says the deal out loud, right after their wholesale offer.
    public static void OnAdmitted(StoreClient c)
    {
        if (c == null || c.mainDialogue == null || !Sells(c))
        {
            return;
        }

        List<string> tags = Wants(c);
        if (tags.Count == 0)
        {
            return;
        }

        object seen;
        if (Offered.TryGetValue(c.mainDialogue, out seen))
        {
            return;
        }

        Offered.Add(c.mainDialogue, new object());

        // Some of the game's sellers carry a wish list but only ever sell (the
        // ice miner wants substance), so the trade window never lets you hand
        // them anything. Now that they ask out loud, let them buy too.
        if (c.clientIntent == StoreClient.ClientIntent.SELL)
        {
            c.clientIntent = StoreClient.ClientIntent.SELLNBUY;
        }

        List<string> names = new List<string>();
        foreach (string t in tags)
        {
            names.Add(Label(t).ToLowerInvariant());
        }

        string what = names.Count == 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " or " + names[names.Count - 1];
        Terms deal = TermsFor(c);
        int StepPercent = deal.Step;
        int MaxExtra = deal.Cap;
        string S = StepPercent + "%", M = MaxExtra + "%";
        string[] offers =
        new[] {
            Tr.T("Got any ") + what + Tr.T("? Each one you sell me takes another ") + S + Tr.T(" off what I'm selling, up to ") + M + ".",
            Tr.T("Tell you what: sell me some ") + what + Tr.T(" and I'll take ") + S + Tr.T(" off my prices for each one, ") + M + Tr.T(" at most."),
            Tr.T("I'm short on ") + what + Tr.T(". Sell me some and I'll knock ") + S + Tr.T(" off my goods per piece, up to ") + M + ".",
            Tr.T("Trade me ") + what + Tr.T(" and I'll go lower: ") + S + Tr.T(" off my prices for every piece, up to ") + M + ".",
            Tr.T("I need ") + what + Tr.T(". You've got ") + what + Tr.T("? Then we both win: ") + S + Tr.T(" off my goods for each one, stops at ") + M + ".",
            Tr.T("Price is the price. Unless you sell me ") + what + Tr.T(": then it drops ") + S + Tr.T(" a piece. Not past ") + M + Tr.T(", don't get greedy."),
            Tr.T("My people are short on ") + what + Tr.T(". Sell me some and my prices drop ") + S + Tr.T(" per piece, as far as ") + M + ".",
            Tr.T("I'd rather trade than haggle. Sell me ") + what + Tr.T(" and every piece takes ") + S + Tr.T(" off what I'm selling, up to ") + M + ".",
            Tr.T("Credits are fine. ") + Capital(what) + Tr.T(" is better: each one you sell me knocks ") + S + Tr.T(" off my prices, up to ") + M + ".",
            Tr.T("You want a discount? Sell me ") + what + ". " + S + Tr.T(" off my goods for each piece, capped at ") + M + "."
        };

        // Find the line where they offer the wholesale discount.
        Dialogue at = c.mainDialogue;
        Dialogue d = c.mainDialogue;
        int guard = 0;
        while (d != null && guard++ < 60)
        {
            if (d.choices != null && d.choices.Count > 0)
            {
                break;
            }

            if (!string.IsNullOrEmpty(d.plainText) && d.plainText.Contains("%"))
            {
                at = d;
                break;
            }

            at = d;
            if (d.nextDialogue == null)
            {
                break;
            }

            d = d.nextDialogue;
        }

        Dialogue line = new Dialogue();
        line.SetText(c.displayName, offers[Rng.Next(offers.Length)]);
        // Some sellers already ask for it in their own words on the next line
        // (Gus: "And do you have alcohol or cigarettes?"). Ours says the same
        // and more, so it takes that line's place instead of asking twice.
        Dialogue next = at.nextDialogue;
        bool asks = next != null && (next.choices == null || next.choices.Count == 0) && next.startAction == null && next.endAction == null
            && next.title == at.title && !string.IsNullOrEmpty(next.plainText) && next.plainText.Trim().EndsWith("?");
        line.nextDialogue = asks ? next.nextDialogue : next;
        at.nextDialogue = line;
    }

    // A seller who asks for something came able to pay for the pieces their
    // deal counts, even when their budget says otherwise (early on it covers
    // one or two). Past the deal's cap, the budget is the budget again.
    private static readonly System.Reflection.FieldInfo Budget = HarmonyLib.AccessTools.Field(typeof(StoreClient), "clientBudget");

    public const int MinWorth = 20;

    public static bool CoverWish(StoreClient c, GameItem item)
    {
        Terms t;
        if (c == null || item == null || !Deal.TryGetValue(c, out t) || !Sells(c) || !Matches(c, item) || c.wholesaleDiscount <= t.Start - t.Cap)
        {
            return false;
        }

        int cost = (int)Math.Ceiling((double)item.GetNegociatedValue());
        if (Budget != null && (int)Budget.GetValue(c) < cost)
        {
            Budget.SetValue(c, cost);
        }

        return true;
    }

    public static void OnTrade(StoreClient c, bool playerSold, GameItem item)
    {
        if (c == null || !playerSold || !Sells(c) || !Matches(c, item))
        {
            return;
        }

        Credit(c, (int)Math.Round((double)item.GetNegociatedValue()));
    }

    public static void Credit(StoreClient c, int value)
    {
        Terms t = TermsFor(c);
        int floor = t.Start - t.Cap;
        if (c.wholesaleDiscount <= floor)
        {
            return;
        }

        // Every MinWorth credits of what they asked for earns a step, however
        // it's made up: three Nutrifruit seeds or two beers count, a glass
        // shiv alone doesn't knock a few percent off a whole order.
        t.Credit += value;
        Person p = People.Of(c);
        string who = p != null ? p.Name : c.displayName;
        if (t.Credit < MinWorth)
        {
            Notice.Toast(who + string.Format(Tr.T(" takes it. Another {0}₵ of what's on the list and the price comes down."), MinWorth - t.Credit));
            return;
        }

        while (t.Credit >= MinWorth && c.wholesaleDiscount > floor)
        {
            t.Credit -= MinWorth;
            c.wholesaleDiscount = Math.Max(floor, c.wholesaleDiscount - t.Step);
        }

        Notice.Toast(who + Tr.T(" is pleased: wholesale discount now ") + Math.Abs(c.wholesaleDiscount) + "%.");
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class BarterTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, bool isPlayerSold, GameItem gameItem)
    {
        ModSafety.Try("BarterTradePatch.Postfix", () => Barter.OnTrade(storeClient, isPlayerSold, gameItem));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClient), "HasBudgetLeftToBuy")]
public static class BarterWishBudgetPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __instance, GameItem gameItem, ref bool __result)
    {
        if (!__result)
        {
            bool covered = false;
            ModSafety.Try("BarterWishBudgetPatch", () => covered = Barter.CoverWish(__instance, gameItem));
            __result = covered;
        }
    }
}
