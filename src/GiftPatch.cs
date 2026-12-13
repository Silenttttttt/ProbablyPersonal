using System;
using System.Collections.Generic;
using UnityEngine;

// Giving for free. Only visitors who come with a real need (a sick child, a
// wounded man, a family in trouble, the lover) get a "Give for free" button.
// A gift is not a sale:
//   - nothing is paid, and their budget does not limit it
//   - the person, their faction, and the people close to them remember it
//   - the need itself is resolved as "helped"
//   - a few days later the person comes back to repay you, in their own way

public sealed class GiftReturn
{
    public int Day;
    public string PersonId;
    public string Name;
    public string Sprite;
    public string Faction;
    public string Need;
    public int Value;
}

public static class Gift
{
    private static readonly System.Random Rng = ModRandom.New();
    public static StoreClient GiftTo;
    private static int _given;

    public static List<GameItem> Sellable(StoreClient c)
    {
        return HarmonyLib.AccessTools.Method(typeof(NegociationUIManager), "GetSellableBackInvItems").Invoke(null, new object[] { c }) as List<GameItem>;
    }

    public static bool Allowed(StoreClient c)
    {
        return c != null && Aftermath.IsPlea(c.identifier);
    }

    public static void Start(NegociationUIManager ui, StoreClient c)
    {
        if (ui == null || !Allowed(c))
        {
            return;
        }

        List<GameItem> items = Gift.Sellable(c);
        if (items == null || items.Count == 0)
        {
            return;
        }

        int total = (int)HarmonyLib.AccessTools.Method(typeof(NegociationUIManager), "SumNegociatedValue").Invoke(null, new object[] { items });
        if (GiftTo != c)
        {
            _given = 0;
        }

        GiftTo = c;
        // The sale spends their budget; a gift must not, so it is put back afterwards.
        int budget = c.GetBudget();
        if (c.useClientBudget && budget < total)
        {
            c.OverrideBudget(total);
        }

        int before = PlayerStore.Instance.playerCash;
        HarmonyLib.AccessTools.Method(typeof(NegociationUIManager), "OnSellAllClick").Invoke(ui, null);
        c.OverrideBudget(budget);

        // Whatever happened inside the sale, a gift never earns money.
        int gained = PlayerStore.Instance.playerCash - before;
        if (gained > 0)
        {
            PlayerStore.Instance.playerCash -= gained;
        }
    }

    // After the game has paid for the item, take the money back out.
    public static void AfterTrade(StoreClient c, bool playerSold, GameItem item, int paid)
    {
        if (c == null || c != GiftTo || !playerSold)
        {
            return;
        }

        PlayerStore store = PlayerStore.Instance;
        if (store != null)
        {
            store.playerCash -= Math.Abs(paid);
        }

        int worth = item != null ? (int)item.GetNegociatedValue() : Math.Abs(paid);
        bool first = _given == 0;
        _given += Math.Max(worth, Math.Abs(paid));
        string what = item != null ? item.GetDisplayName() : Tr.T("it");
        Person p = People.Of(c);
        string who = p != null ? p.Name : c.displayName;

        // Reputation, word of mouth and any return visit are settled the next
        // morning from the total given (see Aftermath.SettleGift).
        // One line in the night report for the whole gift (settled next
        // morning from the total); just a running toast while giving.
        if (!first)
        {
            Notice.Toast(Tr.T("Given to ") + who + Tr.T(" so far: ") + _given + Tr.T(" credits' worth."));
            return;
        }

        Notice.Toast(Tr.T("You gave ") + who + Tr.T(" the ") + what + Tr.T(" for free."));
    }

    public static void OnClientChanged(StoreClient c)
    {
        if (c != GiftTo)
        {
            GiftTo = null;
            _given = 0;
        }
    }

    // Each morning: anyone whose day has come walks back in.
    public static void OnDayStart(PlayerStore store)
    {
        if (store == null || store.storeClientManager == null)
        {
            return;
        }

        int today = People.Today();
        List<GiftReturn> due = Aftermath.State.Returns.FindAll(r => today >= r.Day);
        foreach (GiftReturn r in due)
        {
            Aftermath.State.Returns.Remove(r);
            Person p = null;
            if (r.PersonId != null && People.State.All.TryGetValue(r.PersonId, out p) && p.Fate != People.Alive)
            {
                continue;
            }

            store.storeClientManager.AddClient(Create(r));
        }
    }

    private static StoreClient Create(GiftReturn r)
    {
        string[] lines = Lines(r);
        StoreClient client = new StoreClient();
        client.identifier = "md_gift_return";
        client.displayName = r.Name;
        client.spriteName = r.Sprite;
        client.clientFaction = r.Faction;
        client.dismissable = true;
        client.nonShootable = true;
        client.mainDialogue
            .SetText(client.displayName, lines[0])
            .NextDialogue()
            .SetText(client.displayName, lines[1])
            .NextDialogue()
            .SetText(client.displayName, lines[2])
            .SetEndAction(() => ModSafety.Try("Gift.Repay", () => Repay(r)));
        client.AddBasicDialog();
        client.CompleteClientCreation(false);
        return client;
    }

    private static string[] Lines(GiftReturn r)
    {
        string[][] sets;
        switch (r.Need)
        {
            case "sickChildCaretaker":
                sets = new[]
                {
                    new[] { Tr.T("She's walking again. Eating, even."), Tr.T("The clinic said she wouldn't make the week. You didn't even charge me."), Tr.T("It isn't much. It's everything I saved since. Take it.") },
                    new[] { Tr.T("She drew you a picture. I told her not to, it's embarrassing. Here it is anyway."), Tr.T("The fever broke the night after. I sat up watching her breathe."), Tr.T("And this. Don't argue with me.") },
                    new[] { Tr.T("Do you remember me? The girl with the fever?"), Tr.T("She's back at school. Complaining about it, which means she's well."), Tr.T("I promised I'd come back. Here.") }
                };
                break;
            case "woundedMan":
                sets = new[]
                {
                    new[] { Tr.T("Remember me? You patched me up and asked for nothing."), Tr.T("My people asked who helped me. I told them."), Tr.T("This is from them. And if anyone gives you trouble down here, say my name.") },
                    new[] { Tr.T("Stitches came out yesterday. Ugly scar. I like it."), Tr.T("The ones who shot me had a bad week after. Not your concern."), Tr.T("This is your share. We pay our debts.") },
                    new[] { Tr.T("You probably thought I died in some vent."), Tr.T("Nearly did. Then I remembered I owed a shopkeeper."), Tr.T("Take it. And keep your back door locked on Fridays. Trust me.") }
                };
                break;
            case "lover":
                sets = new[]
                {
                    new[] { Tr.T("I'm doing better. I don't know what I was thinking that night."), Tr.T("You treated me like a person when I wasn't acting like one."), Tr.T("I found work. Here, for what you gave me.") },
                    new[] { Tr.T("I'm seeing someone new. Slowly. Carefully."), Tr.T("That night... I'm glad you didn't sell me what I asked for first."), Tr.T("This is for listening. Nobody else did.") },
                    new[] { Tr.T("I moved decks. New cabin, new neighbours, new me. Mostly."), Tr.T("I kept thinking about how kind you were."), Tr.T("Please. For you.") }
                };
                break;
            case "desperateAddict":
                sets = new[]
                {
                    new[] { Tr.T("I'm clean. Eleven days."), Tr.T("Nobody gave me anything for free before. Not once."), Tr.T("I don't have much. Take this anyway.") },
                    new[] { Tr.T("Three weeks. Still shaky, but three weeks."), Tr.T("I got a job sorting scrap. Pays nothing. It's honest."), Tr.T("Here. The first credits I didn't spend on a fix.") },
                    new[] { Tr.T("I relapsed once. Then I remembered you didn't give up on me."), Tr.T("So I didn't either."), Tr.T("This is yours.") }
                };
                break;
            case "panickedShopkeeperWeaponBuyer":
                sets = new[]
                {
                    new[] { Tr.T("They came back, the ones who robbed me. I was ready this time."), Tr.T("Shopkeepers have to look out for each other down here."), Tr.T("I owe you. Here.") },
                    new[] { Tr.T("Nobody's tried anything since. Word gets around."), Tr.T("My stall's doing better than ever."), Tr.T("Your cut. Partners look after partners.") }
                };
                break;
            case "familyMother":
                sets = new[]
                {
                    new[] { Tr.T("The kids haven't been sick since. The cabin finally feels like a home."), Tr.T("My neighbours keep asking where I got help. I tell them."), Tr.T("Please, take this. Don't argue.") },
                    new[] { Tr.T("Their father's money finally came through."), Tr.T("I told the kids about the shopkeeper who helped. They want to meet you."), Tr.T("First thing I did was come here. Take it.") }
                };
                break;
            default:
                sets = new[]
                {
                    new[] { Tr.T("You probably don't remember me."), Tr.T("You helped me when I couldn't pay. I'm back on my feet now."), Tr.T("This is for you. Thank you.") },
                    new[] { Tr.T("I said I'd be back. People never believe that."), Tr.T("Things turned around. Slowly, then all at once."), Tr.T("Here. With interest.") },
                    new[] { Tr.T("Remember the day I came in with nothing?"), Tr.T("You didn't make me beg. That matters more than you think."), Tr.T("Take this. Please.") }
                };
                break;
        }

        return sets[Rng.Next(sets.Length)];
    }

    private static void Repay(GiftReturn r)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null)
        {
            return;
        }

        int cash = Math.Max(20, (int)(r.Value * (1.2 + Rng.NextDouble())));
        string extra = "";
        switch (r.Need)
        {
            case "woundedMan":
                cash = Math.Max(cash, 120);
                Rep.Mod("FACTION_BLACK_MARKET", 4, false);
                extra = Tr.T(" Black market reputation +4.");
                break;
            case "sickChildCaretaker":
            case "familyMother":
                Rep.Mod("FACTION_LOWER_LEVEL", 4, false);
                extra = Tr.T(" Their neighbours are talking about it: Lower Levels reputation +4.");
                break;
            case "panickedShopkeeperWeaponBuyer":
                Aftermath.State.PressureUntil = 0;
                extra = Tr.T(" {They} also called in a favour with Security: any extra inspection pressure on you is gone.");
                break;
        }

        store.ModCash(cash, true);
        News.Add(Tr.T("Corridor shop's quiet kindness"), r.Name + Pron.Fill(r.Name, Tr.T(" says a Lower Levels shopkeeper gave {them} what {they} needed when {they} could not pay, and came back this week to settle the debt.")), 2);
        Notice.Post(r.Name + Tr.T(" came back and paid you ") + cash + Tr.T(" credits."), r.Name + Tr.T(" came back to repay your gift: ") + cash + Tr.T(" credits.") + Pron.Fill(r.Name, extra), Notice.Good);
        Slip.Give(Tr.T("Gift repaid"), Slip.Dated(r.Name + Tr.T(" paid you back ") + cash + Tr.T("₵ for what you gave ") + Pron.Fill(r.Name, "{them}") + Tr.T(" when ") + Pron.Fill(r.Name, Tr.T("{they} could not pay.")) + Pron.Fill(r.Name, extra)));
    }
}

[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "BuildBuying")]
public static class GiftButtonPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(NegociationUIManager __instance, StoreClient storeClient, bool locked, NegotiationTabletFrame ___frame, TabletButton ___primaryButton)
    {
        ModSafety.Try("GiftButtonPatch.Postfix", () =>
        {
            Gift.OnClientChanged(storeClient);
            if (!Gift.Allowed(storeClient) || ___frame == null || ___primaryButton == null)
            {
                return;
            }

            List<GameItem> items = Gift.Sellable(storeClient);
            NegociationUIManager ui = __instance;
            StoreClient client = storeClient;

            // Rebuild Sell at half width with the game's own builder (resizing
            // the existing one leaves its inner pieces full size), then put
            // Give for free in the other half.
            string sellLabel = ___primaryButton.label != null ? ___primaryButton.label.text : Tr.T("Sell");
            bool sellOn = ___primaryButton.Interactable;
            System.Reflection.MethodInfo sellAll = HarmonyLib.AccessTools.Method(typeof(NegociationUIManager), "OnSellAllClick");
            TabletButton sell = TabletUI.BigButton(___frame, ___frame.buttonHost, 153f, 0f, sellLabel, () => sellAll.Invoke(ui, null), 124f);
            sell.SetInteractable(sellOn);
            UnityEngine.Object.Destroy(___primaryButton.gameObject);
            HarmonyLib.AccessTools.Field(typeof(NegociationUIManager), "primaryButton").SetValue(ui, sell);

            TabletButton give = TabletUI.BigButton(___frame, ___frame.buttonHost, 285f, 0f, "Give for free", () => ModSafety.Try("Gift.Start", () => Gift.Start(ui, client)), 124f);
            give.SetInteractable(items != null && items.Count > 0 && !locked);
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class GiftTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    // originalValue is what the customer paid. (The game rewrites "value"
    // into a reputation amount inside this method, so a postfix must not
    // read it.)
    public static void Postfix(StoreClient storeClient, bool isPlayerSold, GameItem gameItem, int originalValue)
    {
        ModSafety.Try("GiftTradePatch.Postfix", () => Gift.AfterTrade(storeClient, isPlayerSold, gameItem, originalValue));
    }
}

// Runs when the shutter opens and the day's customers are drawn, not at the
// start of the day: the game saves after the start of the day and draws the
// queue again after a reload, so a visitor added earlier would be lost.
[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
public static class GiftDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("GiftDayPatch.Postfix", () => Gift.OnDayStart(PlayerStore.Instance));
    }
}
