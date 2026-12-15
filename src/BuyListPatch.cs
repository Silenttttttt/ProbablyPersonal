using System;
using System.Collections.Generic;

// The trade tablet lists what a customer is interested in only when they ask
// for a whole category (food, medical...). Customers who ask for particular
// items (Basewater, High-Quality water...) showed nothing at all. List those
// items too, the same way.
[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "BuildInfoBlock")]
public static class BuyListPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, NegotiationTabletFrame ___frame, ref float __result)
    {
        try
        {
            if (storeClient == null || ___frame == null || ___frame.infoHost == null)
            {
                return;
            }

            // A seller who also wants something: what, and what it is worth.
            string barter = Barter.Hint(storeClient);
            if (!string.IsNullOrEmpty(barter))
            {
                ModSafety.Try("Teach.barter", () => FieldManualHelper.Teach("barter", Tr.T("This seller wants something in return, and will cut the price for it.")));
                // While the game's own Interests row is showing, it already
                // names what they want: this row only adds the deal.
                bool interestsShown = storeClient.IsClientBuying();
                List<TabletUI.TagSpec> wants = new List<TabletUI.TagSpec>();
                string[] parts = barter.Replace(Tr.T("Wants: "), "").Split(new[] { "  (" }, StringSplitOptions.None);
                for (int i = 0; i < parts.Length; i++)
                {
                    string text = parts[i].TrimEnd(')').Trim();
                    if (text.Length > 0 && !(i == 0 && interestsShown && parts.Length > 1))
                    {
                        wants.Add(new TabletUI.TagSpec(text, TabletStyle.TAG_INTEREST_BG, TabletStyle.TAG_INTEREST_TEXT));
                    }
                }

                float by = __result > 0f ? __result + 8f : 0f;
                __result = by + TabletUI.InfoRow(___frame, ___frame.infoHost, by, interestsShown && parts.Length > 1 ? "Deal" : "Wants", wants);
            }

            // A buyer who only wants one thing (OneItem).
            if (OneItem.Is(storeClient))
            {
                float oy = __result > 0f ? __result + 8f : 0f;
                __result = oy + TabletUI.InfoRow(___frame, ___frame.infoHost, oy, "Limit", new List<TabletUI.TagSpec>
                {
                    new TabletUI.TagSpec(OneItem.Done(storeClient) ? Tr.T("One item (bought)") : Tr.T("One item"), TabletStyle.TAG_VARIETY_BG, TabletStyle.TAG_VARIETY_TEXT)
                });
            }

            if (!storeClient.IsClientBuying())
            {
                return;
            }

            List<string> ids = storeClient.clientBuyingIdList ?? new List<string>();

            bool hasTypes = false;
            if (storeClient.clientBuyingTagList != null)
            {
                foreach (string t in storeClient.clientBuyingTagList)
                {
                    if (TypeHelper.ALL_TYPES_LIST.Contains(t))
                    {
                        hasTypes = true;
                        break;
                    }
                }
            }

            List<TabletUI.TagSpec> tags = new List<TabletUI.TagSpec>();
            HashSet<string> seen = new HashSet<string>();
            foreach (string id in ids)
            {
                if (tags.Count >= 6 || string.IsNullOrEmpty(id))
                {
                    continue;
                }

                string label = GeneralHelper.GetDisplayNameFromID(id);
                if (string.IsNullOrEmpty(label) || !seen.Add(label))
                {
                    continue;
                }

                tags.Add(new TabletUI.TagSpec(label, TabletStyle.TAG_INTEREST_BG, TabletStyle.TAG_INTEREST_TEXT));
            }

            string rowLabel = hasTypes ? "Also" : LocHelper.GetLocalizedUI("ui_nego_interests");

            // The lottery representative only buys back winning tickets.
            if (tags.Count == 0 && storeClient.clientBuyingTagList != null && storeClient.clientBuyingTagList.Contains("LOTTERY_IS_WINNING_TAG"))
            {
                tags.Add(new TabletUI.TagSpec(Tr.T("Winning lottery tickets"), TabletStyle.TAG_INTEREST_BG, TabletStyle.TAG_INTEREST_TEXT));
                rowLabel = Tr.T("Would buy");
            }

            // Customers who decide item by item (no list at all): ask that same
            // check about what you have in stock.
            if (tags.Count == 0 && !hasTypes)
            {
                EmporiumEntry stock = EmporiumEntry.Instance;
                List<GameItem> owned = stock != null ? stock.GetAllOwnedItemsShallow() : null;
                if (owned != null)
                {
                    foreach (GameItem item in owned)
                    {
                        if (tags.Count >= 6 || item == null)
                        {
                            continue;
                        }

                        string name = item.GetDisplayName();
                        if (string.IsNullOrEmpty(name) || seen.Contains(name))
                        {
                            continue;
                        }

                        bool wants;
                        try
                        {
                            wants = storeClient.IsClientBuyingThisItem(item);
                        }
                        catch (Exception)
                        {
                            wants = false;
                        }

                        if (wants)
                        {
                            seen.Add(name);
                            tags.Add(new TabletUI.TagSpec(name, TabletStyle.TAG_INTEREST_BG, TabletStyle.TAG_INTEREST_TEXT));
                        }
                    }
                }

                rowLabel = Tr.T("Would buy");
                if (tags.Count == 0)
                {
                    tags.Add(new TabletUI.TagSpec(Tr.T("nothing you have right now"), TabletStyle.TAG_INTEREST_BG, TabletStyle.TAG_INTEREST_TEXT));
                }
            }

            if (tags.Count == 0)
            {
                return;
            }

            float y = __result > 0f ? __result + 8f : 0f;
            float h = TabletUI.InfoRow(___frame, ___frame.infoHost, y, rowLabel, tags);
            __result = y + h;
        }
        catch (Exception e)
        {
            ModSafety.Try("BuyListPatch.Log", () => UnityEngine.Debug.Log("[MoreConsequences] BuyListPatch: " + e.Message));
        }
    }
}

// While a seller is selling, the tablet uses another layout that has no info
// block, so the Wants row shown during their opening lines vanished once
// trading started. Add it under the stock-page selector there too.
[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "BuildStockPageSelector")]
public static class BuyListSellingPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, NegotiationTabletFrame ___frame, ref float __result)
    {
        try
        {
            if (storeClient == null || ___frame == null || ___frame.infoHost == null || storeClient.IsClientBuying() || storeClient.gunOrderData != null)
            {
                return;
            }

            string barter = Barter.Hint(storeClient);
            if (string.IsNullOrEmpty(barter))
            {
                return;
            }

            List<TabletUI.TagSpec> wants = new List<TabletUI.TagSpec>();
            foreach (string part in barter.Replace(Tr.T("Wants: "), "").Split(new[] { "  (" }, StringSplitOptions.None))
            {
                string text = part.TrimEnd(')').Trim();
                if (text.Length > 0)
                {
                    wants.Add(new TabletUI.TagSpec(text, TabletStyle.TAG_INTEREST_BG, TabletStyle.TAG_INTEREST_TEXT));
                }
            }

            float by = __result > 0f ? __result + 8f : 0f;
            __result = by + TabletUI.InfoRow(___frame, ___frame.infoHost, by, "Wants", wants);
        }
        catch (Exception e)
        {
            ModSafety.Try("BuyListSellingPatch.Log", () => UnityEngine.Debug.Log("[MoreConsequences] BuyListSellingPatch: " + e.Message));
        }
    }
}
