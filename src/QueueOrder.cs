using System;
using System.Collections.Generic;

// Buyers first (off by default). The game builds the morning line in a fixed
// order of steps (scripted visits, the landlord's wholesale, events, suppliers,
// random customers, couriers, rent day) and never sorts it, so a seller from
// an event or a supplier often opens the day. With the switch on, the ordinary
// trade customers are reordered among the places they already hold: buyers,
// then those who buy and sell, then sellers. Everyone else (story and
// scripted visits, Security, wanted people, the landlord, the merchant, the
// loan shark) keeps exactly the place the game gave them.
public static class QueueOrder
{
    public static void OnGenerate(StoreClientManager m)
    {
        if (m != null && Features.Enabled("buyers_first"))
        {
            Sort(m);
        }
    }

    public static void Sort(StoreClientManager m)
    {
        if (m == null || m.clientStack == null)
        {
            return;
        }

        List<int> slots = new List<int>();
        List<StoreClient> movers = new List<StoreClient>();
        for (int i = 0; i < m.clientStack.Count; i++)
        {
            StoreClient c = m.clientStack[i];
            if (Movable(c))
            {
                slots.Add(i);
                movers.Add(c);
            }
        }

        if (movers.Count < 2)
        {
            return;
        }

        // Stable: within a rank, the game's own order.
        List<StoreClient> sorted = new List<StoreClient>(movers);
        Dictionary<StoreClient, int> pos = new Dictionary<StoreClient, int>();
        for (int i = 0; i < movers.Count; i++)
        {
            pos[movers[i]] = i;
        }

        sorted.Sort((a, b) =>
        {
            int r = Rank(a).CompareTo(Rank(b));
            return r != 0 ? r : pos[a].CompareTo(pos[b]);
        });
        for (int i = 0; i < slots.Count; i++)
        {
            m.clientStack[slots[i]] = sorted[i];
        }
    }

    public static int Rank(StoreClient c)
    {
        switch (c.clientIntent)
        {
            case StoreClient.ClientIntent.BUY: return 0;
            case StoreClient.ClientIntent.SELLNBUY: return 1;
            default: return 2;
        }
    }

    public static bool Movable(StoreClient c)
    {
        if (c == null || c.identifier == null || !c.dismissable || c.nonShootable || c.isSecurity || !string.IsNullOrEmpty(c.wantedPosterId))
        {
            return false;
        }

        if (c.clientIntent != StoreClient.ClientIntent.BUY && c.clientIntent != StoreClient.ClientIntent.SELL && c.clientIntent != StoreClient.ClientIntent.SELLNBUY)
        {
            return false;
        }

        string id = c.identifier;
        return !id.StartsWith("landlord", StringComparison.OrdinalIgnoreCase) && id != "merchant" && !id.StartsWith("loanShark", StringComparison.OrdinalIgnoreCase)
            && !id.StartsWith("loan_shark", StringComparison.OrdinalIgnoreCase);
    }
}
