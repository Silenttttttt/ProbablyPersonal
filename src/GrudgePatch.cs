using System;

// Someone with a grudge doesn't deal at the going rate: they pay 15% less for
// what they buy from you and ask 15% more for what they sell you. The tag on
// the item says why. Built like the game's own Variety buyer bonus.
public static class GrudgePrice
{
    public const int BasePct = 15;
    public static int Pct { get { return Severity.Scale(BasePct); } }
    private const string PayLess = "mcGrudgePaysLess";
    private const string AskMore = "mcGrudgeAsksMore";

    private static ItemFeature Feature(string id, int mod)
    {
        ItemFeature f = new ItemFeature(ItemFeature.FeatureType.ClientTemporary);
        f.identifier = id;
        f.category = id;
        f.valueStage = ItemFeature.ValueStage.Market;
        const string label = "Holds a grudge"; // the game adds the percentage
        f.SetPublicDisplay(label);
        f.SetActualDisplay(label);
        f.isFeatureMatch = true;
        f.SetPreExposedValueMod(mod);
        return f;
    }

    public static void OnAdmitted(StoreClient c)
    {
        Person p = People.Of(c);
        if (c == null || p == null || !p.Grudge || p.Unique || c.isSecurity || p.Fate != People.Alive)
        {
            return;
        }

        bool buys = c.IsClientBuying();
        bool sells = c.IsClientSelling();
        if (!buys && !sells)
        {
            return;
        }

        c.onItemAddedToCounters = (Action<GameItem>)Delegate.Combine(c.onItemAddedToCounters, (Action<GameItem>)(item => Stamp(item, buys, sells)));
        c.onItemRemovedToCounters = (Action<GameItem>)Delegate.Combine(c.onItemRemovedToCounters, (Action<GameItem>)(item =>
        {
            if (item != null && item.itemFeatures != null)
            {
                item.itemFeatures.Remove(item.FindItemFeatureByID(PayLess));
                item.itemFeatures.Remove(item.FindItemFeatureByID(AskMore));
            }
        }));
    }

    private static void Stamp(GameItem item, bool buys, bool sells)
    {
        if (item == null)
        {
            return;
        }

        bool owned = GeneralHelper.IsItemOwned(item);
        bool added = false;
        if (owned && buys && item.FindItemFeatureByID(PayLess) == null)
        {
            item.AddItemFeature(Feature(PayLess, -Pct));
            added = true;
        }
        else if (!owned && sells && item.FindItemFeatureByID(AskMore) == null)
        {
            item.AddItemFeature(Feature(AskMore, Pct));
            added = true;
        }

        // The counter priced it before the tag was on: price it again.
        if (added && PlayerStore.Instance != null)
        {
            PlayerStore.Instance.RefreshCounterItem();
        }
    }
}
