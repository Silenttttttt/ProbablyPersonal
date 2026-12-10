using System;

// Nobody selling you food for days (bad luck in the game's random customer
// draw) stalls anything that needs it, like feeding animals. After three days
// without a food seller at your counter (two full days), word gets round and a scavenger brings some.
public static class FoodSupply
{
    public static bool IsFood(GameItem item)
    {
        return item != null && (item.IsTag("FOOD") || item.IsTag("FRESH_FOOD") || item.IsTag("PROCESSED_FOOD"));
    }

    public static void Seen()
    {
        Aftermath.State.FoodSeenDay = People.Today();
    }

    // A food seller only counts once they are actually at the counter: a seller
    // drawn into the day's line who never gets served (closing time, a long
    // queue) used to reset the count and starve the fallback.
    public static void OnAtCounter(StoreClient c)
    {
        if (c == null || string.IsNullOrEmpty(c.identifier))
        {
            return;
        }

        string id = c.identifier;
        bool sells = c.clientIntent == StoreClient.ClientIntent.SELL || c.clientIntent == StoreClient.ClientIntent.SELLNBUY || c.clientIntent == StoreClient.ClientIntent.BARTER;
        if (sells && id.IndexOf("food", StringComparison.OrdinalIgnoreCase) >= 0 && id.IndexOf("buyer", StringComparison.OrdinalIgnoreCase) < 0
            && id.IndexOf("thief", StringComparison.OrdinalIgnoreCase) < 0 && id.IndexOf("tourist", StringComparison.OrdinalIgnoreCase) < 0)
        {
            Seen();
        }
    }

    // Selling food to the food bank (half price, triple Lower Levels standing in
    // the base game) also feeds the corridor: nobody needs to steal food from
    // you for a while, and the morning report says so.
    public static void OnFoodBankSale(GameItem item, int paid)
    {
        if (!IsFood(item))
        {
            return;
        }

        int today = People.Today();
        Aftermath.State.FoodBankGiven += Math.Max(1, paid * 2);
        Aftermath.State.FoodBankUntil = Math.Max(Aftermath.State.FoodBankUntil, today + 5);
    }

    public static void OnDayStart(PlayerStore store)
    {
        if (store == null || store.storeClientManager == null)
        {
            return;
        }

        int today = People.Today();
        if (Aftermath.State.FoodBankGiven > 0)
        {
            Notice.Log("The food bank handed out the food you sold them (about " + Aftermath.State.FoodBankGiven + "₵ worth). Nobody on your corridor needs to steal food from you until day " + Aftermath.State.FoodBankUntil + ".", Notice.Good);
            Aftermath.State.FoodBankGiven = 0;
        }

        if (today < 4)
        {
            return;
        }

        if (Aftermath.State.FoodSeenDay < 0 || Aftermath.State.FoodSeenDay > today)
        {
            Aftermath.State.FoodSeenDay = today;
            return;
        }

        if (today - Aftermath.State.FoodSeenDay < 2)
        {
            return;
        }

        Aftermath.State.FoodPromisedDay = today;
        Seen();
        Notice.Log("Word got round that nobody has brought you food in days. A scavenger with a bag of it is coming today.", Notice.Neutral);
    }

    // The promised seller joins when the day's customers are drawn (shutter
    // open), so a reload after the morning report does not lose them.
    public static void OnGenerate()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.storeClientManager == null || Aftermath.State.FoodPromisedDay != People.Today())
        {
            return;
        }

        foreach (StoreClient c in store.storeClientManager.clientStack)
        {
            if (c != null && c.identifier == "scavGenericFoodSeller")
            {
                return;
            }
        }

        StoreClient seller = StoreClientListSupplier.CreateScavFoodSeller();
        if (seller != null)
        {
            store.storeClientManager.AddClient(seller);
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class FoodSupplyTradePatch
{
    public static void Postfix(bool isPlayerSold, GameItem gameItem, StoreClient storeClient, int originalValue)
    {
        ModSafety.Try("FoodSupplyTradePatch.Postfix", () =>
        {
            if (!isPlayerSold && FoodSupply.IsFood(gameItem))
            {
                FoodSupply.Seen();
            }

            if (isPlayerSold && storeClient != null && storeClient.identifier == "foodBankBuyer")
            {
                FoodSupply.OnFoodBankSale(gameItem, originalValue);
            }
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class FoodSupplyDayPatch
{
    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("FoodSupplyDayPatch.Postfix", () => FoodSupply.OnDayStart(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
public static class FoodSupplyGeneratePatch
{
    public static void Postfix()
    {
        ModSafety.Try("FoodSupplyGeneratePatch.Postfix", FoodSupply.OnGenerate);
    }
}
