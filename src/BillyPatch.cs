using System.Collections.Generic;
// Billy (cut content the mod brings back) comes asking for food, but the game
// never finished him: both his answers are refusals, and the food offer only
// opened behind "Sorry, can't help", which then sends him away. So nobody
// could actually feed him. He now gets a real third answer that opens the
// offer; the two refusals are kept as written.
[HarmonyLib.HarmonyPatch(typeof(StoreClientListUnused), "CreateBilly1")]
public static class BillyPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("BillyPatch.Postfix", () => Fix(__result));
    }

    private static readonly string[] Edible = { "FOOD", "PROCESSED_FOOD", "TREAT", "BREVAGE", "WATER", "WATER_RATION" };

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BarterOffer, object> Offers =
        new System.Runtime.CompilerServices.ConditionalWeakTable<BarterOffer, object>();

    public static bool IsBillys(BarterOffer offer)
    {
        object seen;
        return offer != null && Offers.TryGetValue(offer, out seen);
    }

    // What changes hands: only what he can eat or drink. The game's own
    // accept hands over everything on your side of the counter.
    public static List<GameItem> EdibleOnCounter()
    {
        List<GameItem> give = new List<GameItem>();
        EmporiumEntry e = EmporiumEntry.Instance;
        if (e == null)
        {
            return give;
        }

        foreach (GameItem it in e.GetOwnedItemsBack())
        {
            foreach (string tag in Edible)
            {
                if (it != null && it.IsGameItemType(tag))
                {
                    give.Add(it);
                    break;
                }
            }
        }

        return give;
    }

    private static bool HasEdible()
    {
        EmporiumEntry e = EmporiumEntry.Instance;
        if (e == null)
        {
            return false;
        }

        foreach (string tag in Edible)
        {
            if (e.IsBackInvContainItemTag(tag))
            {
                return true;
            }
        }

        return false;
    }

    private static void Fix(StoreClient c)
    {
        if (c == null || c.barterOffer == null)
        {
            return;
        }

        string me = c.displayName;
        System.Action leave = () => PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
        Dialogue give = new Dialogue();
        give.SetText("PLAYER", Tr.T("Let me see what I have.")).NextDialogue()
            .SetText(me, Tr.T("Anything helps. Really."))
            .SetEndAction(() => { BillyStory.OnHungryAnswer(0); c.barterOffer.InstanciateOffer(); });

        Dialogue sorry = new Dialogue();
        sorry.SetText("PLAYER", Tr.T("Sorry, can't help.")).NextDialogue()
            .SetText(me, Tr.T("I guess the economy is tough on small business too.")).NextDialogue()
            .SetText(me, Tr.T("Thanks anyway."))
            .SetEndAction(() => { BillyStory.OnHungryAnswer(1); leave(); });

        Dialogue job = new Dialogue();
        job.SetText("PLAYER", Tr.T("Go get a job.")).NextDialogue()
            .SetText("PLAYER", Tr.T("This is not a charity.")).NextDialogue()
            .SetText(me, Tr.T("Fine, I'll be back."))
            .SetEndAction(() => { BillyStory.OnHungryAnswer(2); leave(); });

        c.mainDialogue = new Dialogue();
        BillyStory.HungryIntro(c, c.mainDialogue)
            .AddChoice(DirectoryMaster.Item("$", true), "", "", give)
            .AddChoice(DirectoryMaster.Item("$", true), "", "", sorry)
            .AddChoice(DirectoryMaster.Item("$", true), "", "", job);
        // Anything to eat or drink, not just what the game tags FOOD (a soda,
        // a snack bar or water should do for a hungry man; alcohol won't).
        foreach (string tag in Edible)
        {
            if (!c.clientBuyingTagList.Contains(tag))
            {
                c.clientBuyingTagList.Add(tag);
            }
        }

        Offers.Add(c.barterOffer, new object());
        c.barterOffer.getBarterResult = () => HasEdible()
            ? new BarterResult { isAccepted = true, response = Tr.T("That looks good!") }
            : new BarterResult { isAccepted = false, response = Tr.T("Can you spare some food?") };
    }
}

[HarmonyLib.HarmonyPatch(typeof(BarterOffer), "OnBarterAccepted")]
public static class BillyGivesOnlyFoodPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(BarterOffer __instance)
    {
        return ModSafety.TryGet("BillyGivesOnlyFood", () =>
        {
            if (!BillyPatch.IsBillys(__instance))
            {
                return true;
            }

            List<GameItem> food = BillyPatch.EdibleOnCounter();
            PlayerStore.Instance.OnItemsSold(food);
            if (food.Count > 0)
            {
                BillyStory.OnFed();
            }

            return false;
        }, true);
    }
}
