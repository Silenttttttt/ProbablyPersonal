using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// Debug channel trade commands. They press the trade tablet's own buttons
// (sell, buy, wholesale, accept, give), so every hook a real trade fires
// (reputation, trust, barter, gifts) runs the same way.
public static class DebugTrade
{
    public static string Run(string verb, string rest)
    {
        switch (verb)
        {
            case "stock":
                return Stock(rest);
            case "counter":
                return "front rows: " + EmporiumEntry.Instance.frontInvinvElement.inventoryShape.height + " (extra " + CounterRoom.ExtraRows + ")\n" + Counter();
            case "put":
                return Put(rest);
            case "sell":
                return Press("OnSellAllClick");
            case "barter":
                PlayerStore.Instance.AcceptBarter();
                return "barter accepted";
            case "aid":
            {
                StringBuilder sb = new StringBuilder();
                foreach (var kv in Aftermath.State.Aid)
                {
                    sb.AppendLine(kv.Key + ": paid " + kv.Value.Paid + " fair " + kv.Value.Fair + " given " + kv.Value.Given + " items " + kv.Value.Items + " fullPrice " + kv.Value.FullPrice());
                }

                return sb.Length == 0 ? "no aid" : sb.ToString();
            }
            case "overdose":
                return Aftermath.DebugOverdose(string.IsNullOrEmpty(rest) ? 1 : int.Parse(rest));
            case "augtruth":
            {
                // Bring forward every pending "it was an aug" reveal.
                int n = 0;
                foreach (Person q in People.State.All.Values)
                {
                    if (q.AugTruthDay >= 0)
                    {
                        q.AugTruthDay = People.Today();
                        n++;
                    }

                    if (q.MorgueDay >= 0)
                    {
                        q.MorgueDay = People.Today();
                        n++;
                    }
                }

                Infection.RevealDue();
                return "revealed " + n;
            }
            case "patience":
                if (rest.StartsWith("set "))
                {
                    string[] n = rest.Substring(4).Split(' ');
                    Clerk.State.Postponed = int.Parse(n[0]);
                    Clerk.State.PromoPostponed = n.Length > 1 ? int.Parse(n[1]) : 0;
                }

                return "board postponed " + Clerk.State.Postponed + " promo " + Clerk.State.PromoPostponed + " | join fee " + PlayerStore.Instance.GetAppraisalJoinCost() + " introduced " + PlayerStore.Instance.isAppraisalIntroduced + " declined " + PlayerStore.Instance.appraisalPromotionDeclined + " | naloxgone out " + Naloxgone.Out() + " saved " + Naloxgone.State.Saved + " | queued " + string.Join(",", PlayerStore.Instance.futurStoreClientIdQueue.ToArray());
            case "event":
            {
                // Start one of the mod's events now (MoreEvents ids, or the short names).
                string id = rest.StartsWith("pp_") ? rest : "pp_" + rest;
                StoreEventBlueprint b = StoreEventManager.normalEventBlueprints.Find(x => x.identifier == id);
                if (b == null)
                {
                    return "no event " + id;
                }

                StoreStation.Instance.storeEventManager.ActivateEvent(b.storeEventFunc());
                return "started " + id + ": active=" + MoreEvents.Active(id);
            }
            case "back":
                // Drag the seller's goods to the back counter without buying.
                foreach (GameItem it in EmporiumEntry.Instance.GetAllNonOwnedItem())
                {
                    if (!EmporiumEntry.Instance.GetBackInvItems().Contains(it))
                    {
                        GraphUtils.TryAcceptAll(EmporiumEntry.Instance.backInvinvElement, it);
                    }
                }

                return "moved " + EmporiumEntry.Instance.GetBackInvItems().Count + " to the back";
            case "buy":
            {
                // The player drags a seller's goods from the front counter to the back before buying.
                foreach (GameItem it in EmporiumEntry.Instance.GetAllNonOwnedItem())
                {
                    if (!EmporiumEntry.Instance.GetBackInvItems().Contains(it))
                    {
                        GraphUtils.TryAcceptAll(EmporiumEntry.Instance.backInvinvElement, it);
                    }
                }

                return Press("OnBuyAllClick");
            }
            case "wholesale":
                // The game greys the button out when you can't pay; so does this.
                if (PlayerStore.Instance.GetWholesalePrice() > PlayerStore.Instance.playerCash)
                {
                    return "can't afford wholesale (" + PlayerStore.Instance.GetWholesalePrice() + " > " + PlayerStore.Instance.playerCash + ")";
                }

                return Press("OnWholesaleClick");
            case "accept":
                return Press("OnOfferAcceptClick");
            case "give":
            {
                StoreClient c = Client();
                if (c == null)
                {
                    return "nobody at the counter";
                }

                Gift.Start(NegociationUIManager.Instance, c);
                return "gift started; " + Counter();
            }
            case "tablet":
                return Tablet();
            case "shoot":
            {
                StoreClient c = Client();
                if (c == null)
                {
                    return "nobody at the counter";
                }

                Person p = People.Of(c);
                StoreUIManager.Instance.Shoot();
                return "shot " + c.displayName + " (" + c.identifier + ", survives " + c.survivesShot + ", aug " + c.isAug + ")" + (p != null ? " = " + People.Describe(p) : "");
            }
            case "wild":
                return WildCmd(rest);
            case "redeem":
            {
                // Double-click every food stamp you own, like the player does.
                int before = PlayerStore.Instance.commissaryData.redeemedCredit;
                CommissaryData.RedeemAllStampInInventory();
                return "redeemed credit " + before + " -> " + PlayerStore.Instance.commissaryData.redeemedCredit + "\n" + Stock("stamp");
            }
            case "fakes":
            {
                StringBuilder sb = new StringBuilder();
                foreach (GameItem it in Owned().Concat(EmporiumEntry.Instance.frontInvinvElement.childItems))
                {
                    if (it.IsTag(FakeTrade.SellerTag) || FakeTrade.HiddenBad(it) != null || FakeTrade.IsKnownFake(it))
                    {
                        sb.AppendLine(it.GetDisplayName() + " value " + (int)it.GetNegociatedValue() + " | hidden fake " + (FakeTrade.HiddenBad(it) != null) + " | known fake " + FakeTrade.IsKnownFake(it)
                            + " | seller " + (it.IsTag(FakeTrade.SellerTag) ? it.GetTagReadonly(FakeTrade.SellerTag).GetString() : "-")
                            + " | paid " + (it.IsTag(FakeTrade.PaidTag) ? it.GetTagReadonly(FakeTrade.PaidTag).GetInt().ToString() : "-")
                            + (it.IsTag(FakeTrade.FoundTag) ? " | FOUND" : "")
                            + (it.FindItemFeatureByID("mcStreetDemand") != null ? " | street demand" : ""));
                    }
                }

                return sb.Length == 0 ? "no fakes or tracked items" : sb.ToString();
            }
            case "owe":
            {
                // owe <name> <credits> [deny]: give someone a fake debt due today.
                string[] a = rest.Split(' ');
                int n;
                int numAt = a.Length - (a[a.Length - 1] == "deny" ? 2 : 1);
                string who = numAt > 0 ? string.Join(" ", a, 0, numAt) : "";
                Person p = a.Length >= 2 && int.TryParse(a[numAt], out n)
                    ? (People.State.All.Values.FirstOrDefault(q => q.Name != null && q.Name.Equals(who, StringComparison.OrdinalIgnoreCase))
                        ?? People.State.All.Values.FirstOrDefault(q => q.Name != null && q.Name.StartsWith(who, StringComparison.OrdinalIgnoreCase)))
                    : null;
                if (p == null)
                {
                    return "usage: owe <first name> <credits> [deny]";
                }

                int.TryParse(a[a.Length - (a[a.Length - 1] == "deny" ? 2 : 1)], out n);
                p.FakeDebt = n;
                p.FakeCount = Math.Max(1, p.FakeCount);
                p.FakeDenied = a[a.Length - 1] == "deny";
                p.FakeDueDay = People.Today();
                p.FakeWhat = p.FakeWhat ?? "a fake";
                return People.Describe(p) + " owes " + n + (p.FakeDenied ? ", denied (reportable)" : ", due today");
            }
            case "news":
                NewsUIManager.Instance.ToggleUI();
                return "newspaper toggled; mod stories: " + string.Join(" | ", News.Current(false).Select(h => h.Title).ToArray()) + "\n" + NewsPaperOverflowPatch.LastLog;
            case "reckon":
            {
                // reckon <name>: they blame you for their first family member's
                // death (as if you'd killed them) and come in next.
                Person p = People.State.All.Values.FirstOrDefault(q => q.Name != null && q.Name.StartsWith(rest, StringComparison.OrdinalIgnoreCase));
                Link fam = p == null ? null : Kin.LinksOf(p).FirstOrDefault(l => l.Kind == "family" && l.To != null && People.State.All.ContainsKey(l.To));
                if (fam == null)
                {
                    return "usage: reckon <name of someone with family>";
                }

                p.BloodFor = People.State.All[fam.To].Name;
                p.Settled = false;
                p.MournUntil = -1;
                StoreClient c = FakeTrade.Bring(p, true);
                return p.Name + " blames you for " + p.BloodFor + (c != null ? "; coming in next" : "; could not bring them");
            }
            case "robnews":
            {
                string[] a = rest.Split('|');
                int ago = 0;
                if (a.Length > 1)
                {
                    int.TryParse(a[1].Trim(), out ago);
                }

                return Gunpoint.DebugRobNews(a[0].Trim(), ago);
            }
            case "headlines":
            {
                // headlines <n>: n test stories in today's paper (layout and overflow checks).
                int n;
                int.TryParse(rest, out n);
                n = Math.Max(1, n);
                int today = People.Today();
                for (int i = 1; i <= n; i++)
                {
                    Aftermath.State.News.Add(new Headline { Day = today, Until = today + 1, Edition = today, Title = "Test story " + i, Body = "A short test story number " + i + " for checking how the paper lays out extra items." });
                }

                return "added " + n + " test stories; mod stories now: " + string.Join(" | ", News.Current(false).Select(h => h.Title).ToArray());
            }
            case "fillfront":
            {
                // Fill the front counter with your own items (to test sellers' goods fitting).
                GameGridInventory front = EmporiumEntry.Instance.frontInvinvElement;
                int n = 0;
                // Big items first, then smaller ones to plug the gaps.
                string[] ids = { "newspaper", "bottled_water", "glass_shard_shiv", "marking_pen", "caffeine_pill", "birth_control_pill", "flux_agent" };
                foreach (string id in ids)
                {
                    for (int i = 0; i < 80; i++)
                    {
                        GameItem it = ModHelper.SpawnItem(id);
                        GeneralHelper.SetItemOwned(it, true);
                        GraphUtils.TryAcceptAll(front, it);
                        if (it.parentInventory != front)
                        {
                            it.Destroy();
                            break;
                        }

                        n++;
                    }
                }

                return "put " + n + " of your items on the front counter; can take more: " + front.CanTakeAnything() + "; extra rows: " + CounterRoom.ExtraRows;
            }
            case "features":
            {
                // features: price features on the seller's goods.
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach (GameItem it in EmporiumEntry.Instance.GetAllNonOwnedItem())
                {
                    sb.Append(it.identifier).Append(":");
                    foreach (ItemFeature f in it.itemFeatures)
                    {
                        if (f != null && (f.identifier == "discount" || f.category == "discount"))
                        {
                            sb.Append(" [").Append(f.GetPublicDisplay()).Append("]");
                        }
                    }

                    sb.Append(" value ").Append((int)it.GetNegociatedValue()).AppendLine();
                }

                return sb.ToString();
            }
            case "street":
            {
                // street [n]: show or set how the underworld sees you.
                // street nights <k>: run k nights at the current standing.
                if (rest.StartsWith("nights", StringComparison.Ordinal))
                {
                    int k, cash0 = PlayerStore.Instance.playerCash, logs0 = PlayerStore.Instance.nightLogs.Count, cred0 = Aftermath.State.StreetCred;
                    int.TryParse(rest.Substring(6).Trim(), out k);
                    for (int i = 0; i < k; i++)
                    {
                        Aftermath.State.StreetCred = cred0;
                        Street.OnDay(1);
                    }

                    return k + " nights at " + cred0 + ": cash " + cash0 + " -> " + PlayerStore.Instance.playerCash + "\n" + string.Join("\n", PlayerStore.Instance.nightLogs.Skip(logs0).ToArray());
                }

                int n;
                if (int.TryParse(rest.Trim(), out n))
                {
                    Aftermath.State.StreetCred = n;
                }

                return "street cred " + Aftermath.State.StreetCred + " (band " + Aftermath.State.StreetBand + ")";
            }
            case "supplierwhy":
                return Supplier.Why + " | hooked " + Supplier.Hooked;
            case "rolltable":
            {
                string got = ModHelper.RollLootTable(rest.Trim());
                return "rolled " + (got ?? "(null)") + " | " + Supplier.Why;
            }
            case "tabwhy":
                return Tab.LastWhy + (Client() != null ? "\nnow: " + Tab.Why(Client()) : "");
            case "trustall":
            {
                // trustall <good trades>: everyone trusts you that much (tests Supplier tiers).
                int n;
                if (!int.TryParse(rest.Trim(), out n))
                {
                    return "usage: trustall <good trades>";
                }

                foreach (Person q in People.State.All.Values)
                {
                    q.GoodTrades = n;
                }

                return People.State.All.Count + " people now at " + n + " good trades (supplier tier " + Supplier.Tier(new Person { GoodTrades = n }) + ")";
            }
            case "tab":
            {
                // tab <first name> <credits>: put credits on someone's tab, due today.
                string[] a = rest.Split(' ');
                int n;
                Person p = a.Length == 2 && int.TryParse(a[1], out n) ? People.State.All.Values.FirstOrDefault(q => q.Name != null && q.Name.StartsWith(a[0], StringComparison.OrdinalIgnoreCase)) : null;
                if (p == null)
                {
                    return "usage: tab <first name> <credits>";
                }

                int.TryParse(a[1], out n);
                p.TabDebt = n;
                p.TabDueDay = People.Today();
                return People.Describe(p) + " owes " + n + " on tab, due today (trait " + p.Trait + ")";
            }
            case "dodge":
            {
                // dodge <first name> <credits>: they owe that much on a tab they dodged.
                string[] a = rest.Split(' ');
                int n;
                Person p = a.Length == 2 && int.TryParse(a[1], out n) ? People.State.All.Values.FirstOrDefault(q => q.Name != null && q.Name.StartsWith(a[0], StringComparison.OrdinalIgnoreCase)) : null;
                if (p == null)
                {
                    return "usage: dodge <first name> <credits>";
                }

                int.TryParse(a[1], out n);
                p.TabDebt = n;
                p.TabMisses = 2;
                p.TabDueDay = -1;
                return People.Describe(p) + " dodged a " + n + " tab; reportable " + FakeTrade.Reportable(p) + "; status " + Tab.Status(p);
            }
            case "tap":
            {
                // tap [n]: fill n empty pitchers at the faucet, as the player would.
                // tap gutter|rust: connect that line first (test saves without one).
                if (rest == "net")
                {
                    WildNetworkUI.Open();
                    foreach (UnityEngine.UI.ScrollRect sr in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.ScrollRect>())
                    {
                        sr.verticalNormalizedPosition = 0f;
                    }

                    string sizes = "";
                    foreach (WildNetworkFrame fr in UnityEngine.Object.FindObjectsOfType<WildNetworkFrame>())
                    {
                        if (fr.icons == null) continue;
                        foreach (UnityEngine.Sprite sp in fr.icons.Take(6))
                        {
                            if (sp != null) sizes += sp.name + " " + sp.rect.width + "x" + sp.rect.height + " ppu" + sp.pixelsPerUnit + "; ";
                        }
                    }

                    UnityEngine.Sprite mine = CustomUIManager.Instance.GetSprite(Wild.Icon("mc_roof_tank"), true);
                    return "opened Wild's network (scrolled to the bottom); icons " + sizes + " mine " + (mine != null ? mine.rect.width + "x" + mine.rect.height : "missing");
                }

                if (rest == "tank" || rest == "pump" || rest == "main")
                {
                    string uid = Faucet.AmountIds[rest == "tank" ? 0 : rest == "pump" ? 1 : 2];
                    NetworkUpgrade def = NetworkUpgrade.GetDefinition(uid);
                    NetworkUpgrade own;
                    bool listed = PlayerStore.Instance.networkUpgrade.TryGetValue(uid, out own);
                    string before = "defined " + (def != null) + ", prereqs " + (def != null ? string.Join("+", def.prerequisite.ToArray()) : "-") + ", in store " + listed + ", state " + (listed ? own.state : -1) + "; ";
                    NetworkUpgrade.MarkUnlockedSilently(uid);
                    Faucet.UpdateTooltip();
                    return before + "now unlocked " + NetworkUpgrade.IsUnlocked(uid) + "; tooltip: " + EmporiumEntry.Instance.faucet.shortDescription;
                }

                if (rest == "gutter" || rest == "rust")
                {
                    NetworkUpgrade.MarkUnlockedSilently("GUTTERFLOW_TAP");
                    if (rest == "rust") NetworkUpgrade.MarkUnlockedSilently("RUSTWATER_TAP");
                    Faucet.UpdateTooltip();
                    rest = "0";
                }

                int n;
                if (!int.TryParse(rest, out n)) n = 1;
                GameItem faucet = EmporiumEntry.Instance.faucet;
                List<string> got = new List<string>();
                for (int i = 0; i < n; i++)
                {
                    GameItem jug = ModHelper.SpawnItem("water_pitcher");
                    int before = WaterHelper.GetTotalVolume(jug);
                    if (jug.onThisTargetItemFunc != null)
                    {
                        jug.onThisTargetItemFunc(jug, faucet);
                    }

                    got.Add((WaterHelper.GetTotalVolume(jug) - before).ToString());
                    jug.Destroy();
                }

                return "filled: " + string.Join(", ", got.ToArray()) + "; left today " + Faucet.Left() + "; shut " + Faucet.Shut() + "; tooltip: " + (faucet != null ? faucet.shortDescription : "no faucet");
            }
            case "gun":
            {
                // gun: pick the shotgun up the way holding the click does, then put it down.
                StoreUIManager ui = StoreUIManager.Instance;
                bool can = UnityEngine.Object.FindObjectOfType<Shotgun>() != null && UnityEngine.Object.FindObjectOfType<Shotgun>().CanPickup();
                if (can)
                {
                    ui.EnterShootingMode();
                    ui.ExitShootingMode();
                }

                return "can pick up: " + can + "; cash now " + PlayerStore.Instance.playerCash;
            }
            case "feat":
            {
                // feat: what's on each item on the selling counter.
                StoreClient cl = Client();
                return string.Join("\n", EmporiumEntry.Instance.backInvinvElement.childItems.Select(i => i.identifier + " owned=" + GeneralHelper.IsItemOwned(i) + " buys=" + (cl != null && cl.IsClientBuyingThisItem(i)) + " value=" + i.unitValue + " features=" + string.Join(",", (i.itemFeatures ?? new List<ItemFeature>()).Select(f => f.identifier).ToArray())).ToArray());
            }
            case "bargain":
            {
                // bargain <discount|markup|buymarkup|buydiscount|blackmail|threaten> [percent]: press the game's bargain button.
                string[] a = rest.Split(' ');
                int pct = a.Length > 1 ? int.Parse(a[1]) : 25;
                BargainUIManager b = BargainUIManager.Instance;
                if (b == null) return "no bargain panel";
                switch (a[0])
                {
                    case "discount": b.OfferDiscount(pct); break;
                    case "markup": b.OfferMarkup(pct); break;
                    case "buymarkup": b.OfferBuyingMarkup(pct); break;
                    case "buydiscount": b.DemandBuyingDiscount(pct); break;
                    case "blackmail": b.Blackmail(); break;
                    case "threaten": b.ThreatenAug(); break;
                    default: return "unknown bargain";
                }

                StoreClient cl = Client();
                Person who = People.Of(cl);
                return cl == null ? "nobody" : cl.displayName + ": intent " + cl.clientIntent + (who != null ? ", trust " + who.GoodTrades + " (" + Math.Round(who.TrustXp, 2) + "), favoured " + who.Favoured + ", squeezed " + who.Squeezed + ", grudge " + who.Grudge : "") + ", street " + Street.Cred;
            }
            case "facevariety":
                return People.FaceVariety(20);
            case "nameaudit":
                return People.NameAudit();
            case "clearback":
            {
                // Test saves only: destroy up to n of your items on the back counter.
                int n;
                if (!int.TryParse(rest.Trim(), out n)) n = 5;
                int gone = 0;
                foreach (GameItem it in new List<GameItem>(EmporiumEntry.Instance.backInvinvElement.childItems))
                {
                    if (gone >= n) break;
                    if (it != null && GeneralHelper.IsItemOwned(it)) { it.Destroy(); gone++; }
                }
                return "cleared " + gone;
            }
            case "res":
            {
                string[] wh = rest.Trim().Split(' ');
                int rw, rh;
                if (wh.Length < 2 || !int.TryParse(wh[0], out rw) || !int.TryParse(wh[1], out rh)) return "usage: res <w> <h>";
                Screen.SetResolution(rw, rh, false);
                return "resolution " + rw + "x" + rh;
            }
            case "person":
            {
                Person q = People.State.All.Values.FirstOrDefault(x => x.Name != null && x.Name.IndexOf(rest.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
                return q == null ? "none" : q.Id + " arch=" + q.Archetype + " sprite=" + q.Sprite + " exists=" + Faces.Exists(q.Sprite ?? "") + " visits=" + q.Visits + " unique=" + q.Unique;
            }
            case "nightreport":
            {
                // Test saves only: a long night in the report, then open it.
                List<string> logs = PlayerStore.Instance.nightLogs;
                foreach (string n in new[] { "Ada Abara (Scavenger)", "Bo Chen (Junker)", "Cy Dorn (Merchant)", "Di Eve (Scav Addict)" })
                    Notice.Log("You shot " + n + " dead at your counter. She will not be back.", Notice.Bad);
                foreach (string n in new[] { "Ed Fox (friend of Ada Abara)", "Flo Gu (works with Bo Chen)", "Gus Ho (looks after Cy Dorn)" })
                    Notice.Log(n + " knows who killed her. Expect a visit.", Notice.Bad);
                for (int i = 0; i < 8; i++)
                    PlayerStore.Instance.AddNightLog("A fairly long test line number " + i + " about the storefront, the power bill and whatever else happened overnight on the station.", "#555555");
                StartOfDayUIManager.Instance.OpenUI();
                return "report lines " + logs.Count;
            }
            case "makeaug":
            {
                StoreClient c = Client();
                if (c == null)
                {
                    return "nobody at the counter";
                }

                int tier;
                if (!int.TryParse(rest, out tier) || tier < 1 || tier > 4) tier = 1;
                AugHelper.MakeDisguisedAug(c, tier);
                return c.displayName + " is now an aug (tier " + tier + ")";
            }
            case "gamelang":
                UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale = UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales.GetLocale(rest.Trim());
                return "game language set to " + rest.Trim();
            case "lang":
                // lang <code>|off: show the mod's text in that language (the game's setting is untouched).
                Tr.Override = rest.Trim() == "off" || rest.Trim() == "" ? null : rest.Trim();
                return "mod text language: " + (Tr.Override ?? "game setting") + "; sample: " + Tr.T("Not my problem.");
            case "contra":
            {
                // contra [id]: the game's "contraband sold" check on whoever is at the counter.
                StoreClient c = Client();
                GameItem item = ModHelper.SpawnItem(string.IsNullOrEmpty(rest.Trim()) ? "caffeine_pill" : rest.Trim());
                if (c == null || item == null)
                {
                    return "need a client and an item";
                }

                ContrabandHelper.InitContrabandItem(item);
                SecData sec = PlayerStore.Instance.secData;
                int before = sec.GetTotalCrimeValue();
                int chance = Report.Chance(c, item);
                sec.CheckSoldContraband(item, c);
                int after = sec.GetTotalCrimeValue();
                item.Destroy();
                return c.displayName + " (" + c.clientFaction + "): report chance " + chance + "%, crime " + before + " -> " + after;
            }
            case "sprite":
            {
                // sprite <key>: which portrait the game has under that key.
                UnityEngine.Sprite sp;
                if (SpriteDict.Instance == null || !SpriteDict.Instance.spriteDictionary.TryGetValue(rest.Trim(), out sp) || sp == null)
                {
                    return "no sprite " + rest;
                }

                return rest + ": " + sp.name + ", rect " + sp.rect.width + "x" + sp.rect.height + ", texture " + sp.texture.width + "x" + sp.texture.height + (sp.texture.width < sp.rect.width * 2 ? " (single image: ours or a portrait mod)" : " (game atlas)");
            }
            case "aim":
                StoreUIManager.Instance.EnterShootingMode();
                return "gun raised";
            case "lower":
                StoreUIManager.Instance.ExitShootingMode();
                return "gun lowered";
            case "foes":
                return string.Join("; ", People.State.All.Values.Where(q => q.Fate == People.Alive && !q.Unique && q.Visits > 0 && q.AugDay < 0
                    && (q.Links ?? new List<Link>()).Any(l => l.Kind == "rival" && People.State.All.ContainsKey(l.To) && People.State.All[l.To].Fate == People.Alive))
                    .Take(12).Select(q => q.Name + " (" + q.Archetype + ")").ToArray());
            case "feud":
                Feuds.ForceNext = true;
                if (rest.Trim() == "night") { Feuds.Night(); return "night run"; }
                return "next person with a foe asks for a weapon; their night is lethal";
            case "facesupply":
                return People.FaceSupply();
            case "disguised":
                return People.DisguisedDebug();
            case "facedupes":
            {
                var groups = People.State.All.Values.Where(q => !string.IsNullOrEmpty(q.Sprite)).GroupBy(q => People.HeadOf(q.Sprite)).Where(g => g.Count() > 1).ToList();
                string pools = string.Join(" ", new[] { "maleLower", "maleUpper", "maleScav", "femaleLower", "femaleUpper", "scavFemale", "merchant" }.Select(pl => pl + "=" + SpriteDict.GetPool(pl).Count + "/" + People.State.All.Values.Count(q => q.Sprite != null && q.Sprite.StartsWith(pl) && q.Sprite.TrimEnd('0','1','2','3','4','5','6','7','8','9') == pl)).ToArray());
                return pools + " | " + groups.Count + " shared faces: " + string.Join("; ", groups.Take(15).Select(g => g.Key + "=" + string.Join("/", g.Select(q => q.Name + ":" + q.Sprite + (q.Unique ? "*" : "")).ToArray())).ToArray());
            }
            case "peoplehover":
            {
                PeopleHover[] hs = UnityEngine.Object.FindObjectsOfType<PeopleHover>();
                int hi;
                if (!int.TryParse(rest.Replace("click", "").Trim(), out hi)) hi = 0;
                if (hs.Length == 0) return "no cards";
                PeopleHover h = hs[Math.Min(hi, hs.Length - 1)];
                if (rest.Contains("click")) h.OnPointerClick(null); else h.OnPointerEnter(null);
                return (rest.Contains("click") ? "clicked " : "hovered ") + h.Id + " (" + hs.Length + " faces)";
            }
            case "calrects":
            {
                AdvCalendarUIManager cm = AdvCalendarUIManager.Instance;
                System.Func<Transform, string> rr = t =>
                {
                    if (t == null) return "none";
                    RectTransform q = (RectTransform)t;
                    return t.name + " rect " + q.rect.width.ToString("0") + "x" + q.rect.height.ToString("0") + " anchors " + q.anchorMin + q.anchorMax + " pos " + q.anchoredPosition + " size " + q.sizeDelta + " pivot " + q.pivot;
                };
                return rr(cm.statusSection.transform) + "\n" + rr(cm.statusSection.transform.parent) + "\n" + rr(cm.calendarSection.transform) + "\n" + rr(cm.statusButton.transform.parent);
            }
            case "scavnudge":
            {
                // Test: push the Scavenge box left over the windows, to see it move back up.
                Transform nb = MapUIManager.Instance.UIScavengingPanel.transform.Find("Panel");
                RectTransform nrt = (RectTransform)nb;
                nrt.anchoredPosition += new Vector2(-350f, 0f);
                return "nudged";
            }
            case "scavrects":
            {
                GameObject pn = MapUIManager.Instance != null ? MapUIManager.Instance.UIScavengingPanel : null;
                System.Func<GameObject, string> r = go =>
                {
                    if (go == null) return "none";
                    Vector3[] c = new Vector3[4];
                    ((RectTransform)go.transform).GetWorldCorners(c);
                    return c[0].x.ToString("0") + "," + c[0].y.ToString("0") + " - " + c[2].x.ToString("0") + "," + c[2].y.ToString("0");
                };
                Transform bx = pn != null ? pn.transform.Find("Panel") : null;
                return "screen " + Screen.width + "x" + Screen.height + " | box " + r(bx != null ? bx.gameObject : null);
            }
            case "scavenge":
            {
                // Test saves: leave for the dumping grounds with the first backpack (as the pick does).
                List<GameItem> packs = EmporiumEntry.Instance.GetAllOwnedItemsByTag("BACKPACK_TAG");
                if (rest.Trim().StartsWith("big"))
                {
                    GameItem bigPack = ModHelper.SpawnItem("backpack_large_military");
                    GeneralHelper.SetItemOwned(bigPack, true);
                    packs.Insert(0, bigPack);
                    rest = "0";
                }
                int pick;
                if (!int.TryParse(rest.Trim(), out pick)) pick = 0;
                pick = Math.Max(0, Math.Min(pick, packs.Count - 1));
                if (packs.Count > 0) EmporiumEntry.Instance.selectedBackpack = packs[pick];
                EmporiumEntry.Instance.HideResponseWindow();
                MapUIManager.Instance.OpenUI();
                AfterhourLocation dump = AfterhourLocation.GetAll().FirstOrDefault(l => l is DumpingGroundLocation);
                if (dump == null) return "no dumping ground";
                MapUIManager.Instance.Travel(dump);
                return "travelling with " + (packs.Count > 0 ? packs[pick].name : "no backpack") + " (" + packs.Count + " packs: " + string.Join(", ", packs.Select(x => x.name).ToArray()) + ")";
            }
            case "lockstate":
                return "waiting " + PleaTalk.Waiting() + " | locked " + NegociationUIManager.IsTradeLocked() + " | current " + (DialogUIManager.Instance != null && DialogUIManager.Instance.GetCurrentDialog() != null ? DialogUIManager.Instance.GetCurrentDialog().GetHashCode().ToString() : "none");
            case "oneitem":
                return OneItem.Force(Client()) ? "one item only: " + Client().displayName : "no client";
            case "budget":
            {
                StoreClient cl = Client();
                Person who = People.Of(cl);
                return cl == null ? "nobody at the counter" : cl.identifier + " budget " + cl.GetBudget() + " (uses budget " + cl.useClientBudget + "), trust " + (who != null ? who.GoodTrades : -1) + ", tier " + Supplier.Tier(who);
            }
            case "supply":
            {
                // supply <TYPE> <sold days ago|-1> <seen days ago>: fake the history, run the morning check.
                string[] a = rest.Split(' ');
                int sold, seen;
                if (a.Length != 3 || !int.TryParse(a[1], out sold) || !int.TryParse(a[2], out seen))
                {
                    return "usage: supply <FOOD|MEDICAL|MATERIAL|HOUSEHOLD_GOOD> <sold days ago, -1 never> <seen days ago>";
                }

                int today = People.Today();
                if (sold >= 0) Aftermath.State.SupplySold[a[0]] = today - sold; else Aftermath.State.SupplySold.Remove(a[0]);
                if (a[0] == "FOOD") Aftermath.State.FoodSeenDay = today - seen; else Aftermath.State.SupplySeen[a[0]] = today - seen;
                int logs = PlayerStore.Instance.nightLogs.Count;
                FoodSupply.OnDayStart(PlayerStore.Instance);
                int before = PlayerStore.Instance.storeClientManager.clientStack.Count;
                FoodSupply.OnGenerate();
                List<StoreClient> added = PlayerStore.Instance.storeClientManager.clientStack.Skip(before).ToList();
                return "new log lines: " + string.Join(" / ", PlayerStore.Instance.nightLogs.Skip(logs).ToArray()) + "\nadded to queue: " + string.Join(", ", added.Select(c => c.identifier + " (" + c.displayName + ")").ToArray());
            }
            case "intelslip":
            {
                StoreEvent ev = EventListNormal.CreateWaterTreatmentPlantBreakdownDuration(3);
                GameItem slip = ev.CreateSlip(3);
                string body = slip.GetTagReadonly("SLIP_BODY").GetString();
                slip.Destroy();
                return body;
            }
            case "weaponstory":
                return Aftermath.DebugWeaponStory(rest.Trim());
            case "debt":
            {
                // debt <first name> <tab> <fake> [broke] [pay|gun|report]: set both debts, then run one way of settling.
                string[] a = rest.Split(' ');
                // "here" means whoever is at the counter.
                StoreClient here = PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
                Person p = a[0] == "here" ? People.Of(here) : People.State.All.Values.FirstOrDefault(q => q.Name != null && q.Name.StartsWith(a[0], StringComparison.OrdinalIgnoreCase));
                if (p == null || a.Length < 3)
                {
                    return "usage: debt <first name|here> <tab> <fake> [broke] [pay|gun|report]";
                }

                p.TabDebt = int.Parse(a[1]);
                p.TabMisses = p.TabDebt > 0 ? 2 : 0;
                p.FakeDebt = int.Parse(a[2]);
                p.FakeDenied = a.Contains("report");
                p.FakeDueDay = People.Today();
                p.FakeWhat = p.FakeWhat ?? "a fake";
                if (a.Contains("broke")) p.Trait = "broke";
                int cash = PlayerStore.Instance.playerCash;
                if (a.Contains("pay")) FakeTrade.PayBack(p);
                if (a.Contains("gun")) DebtCollect.OnGunRaised();
                if (a.Contains("report")) FakeTrade.OnFraudReported(p);
                return People.Describe(p) + ": got " + (PlayerStore.Instance.playerCash - cash) + "; now tab " + p.TabDebt + " fake " + p.FakeDebt + " misses " + p.FakeMisses + " due " + p.FakeDueDay + " denied " + p.FakeDenied + "; status " + Tab.Status(p);
            }
            case "dumpaugbase":
                return DebugSprites.DumpAugBases();
            case "wastetrace":
            {
                // wastetrace <n> [add]: optionally take a barrel the way the game hands it over, then trace n.
                string[] a = rest.Split(' ');
                int n;
                string added = a.Contains("add") ? "added " + PlayerStore.Instance.TryAddDirectSellingItemToTable("nuclear_waste", true) + "; " : "";
                return added + Aftermath.DebugWasteTrace(int.TryParse(a[0], out n) ? n : 1);
            }
            case "itemart":
                return DebugSprites.ItemArt(rest.Trim());
            case "water":
            {
                List<GameItem> owned = Owned();
                int idx;
                GameItem it = rest.Trim().StartsWith("#") && int.TryParse(rest.Trim().Substring(1), out idx) && idx >= 0 && idx < owned.Count ? owned[idx] : null;
                return it == null ? "no stock item " + rest : Bulletins.DebugWater(it);
            }
            case "netbuy":
            {
                // netbuy <id>: unlock a network upgrade (as if bought), or list ours.
                NetworkUpgrade u;
                if (!string.IsNullOrEmpty(rest.Trim()) && PlayerStore.Instance.networkUpgrade.TryGetValue(rest.Trim(), out u))
                {
                    u.Unlock();
                }

                return string.Join(", ", new[] { AugUpgrades.Ears, AugUpgrades.Hotline, AugUpgrades.Watch }.Select(id => id + " " + (PlayerStore.Instance.networkUpgrade.ContainsKey(id) ? (ModHelper.IsNetworkUpgradeUnlocked(id) ? "bought" : "for sale") : "missing") + (NetworkUpgrade.IsHiddenForRun(id) ? " (hidden)" : "")).ToArray()) + "; trusting regulars " + AugUpgrades.Trusting()
                    + "; ears told: " + string.Join(", ", People.State.All.Values.Where(q => q.EarsDay >= 0).Select(q => q.Name + " day " + q.EarsDay).ToArray());
            }
            case "personset":
            {
                // personset <name>|<Name or Sprite>|<value>: edit a record (to rebuild an older save's state).
                string[] a = rest.Split('|');
                Person who = a.Length == 3 ? People.State.All.Values.FirstOrDefault(q => q.Name == a[0].Trim()) : null;
                if (who == null)
                {
                    return "nobody named " + (a.Length > 0 ? a[0] : "");
                }

                if (a[1].Trim() == "Name") who.Name = a[2].Trim();
                else if (a[1].Trim() == "Sprite") who.Sprite = a[2].Trim();
                else
                {
                    System.Reflection.FieldInfo fi = typeof(Person).GetField(a[1].Trim());
                    if (fi == null)
                    {
                        return "no field " + a[1];
                    }

                    fi.SetValue(who, Convert.ChangeType(a[2].Trim(), fi.FieldType));
                    return who.Name + "." + fi.Name + " = " + fi.GetValue(who);
                }

                return who.Id + ": " + who.Name + " / " + who.Sprite;
            }
            case "fill":
            {
                // fill #n <grade>: pour water of that grade (2 Basewater, 4 Rustwater, 5 Gutterflow) into that stock item.
                string[] a = rest.Trim().Split(' ');
                List<GameItem> owned = Owned();
                int idx, grade = 2;
                GameItem it = a[0].StartsWith("#") && int.TryParse(a[0].Substring(1), out idx) && idx >= 0 && idx < owned.Count ? owned[idx] : null;
                if (it == null)
                {
                    return "no stock item " + rest;
                }

                if (a.Length > 1) int.TryParse(a[1], out grade);
                WaterHelper.AddWater(it, grade, 500000);
                StoreClient cur = PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
                return "filled " + it.GetDisplayName() + ": shows '" + WaterFeatureHelper.GetCurrentWaterDisplay(it) + "', accepted labels '" + WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY + "' / '" + WaterFeatureHelper.BASE_WATER_DISPLAY + "'"
                    + (cur != null ? ", " + cur.identifier + " buys it: " + cur.IsClientBuyingThisItem(it, false) + ", will accept: " + (cur.willAcceptItem != null ? cur.willAcceptItem(it).ToString() : "-") : "");
            }
            case "strip":
            {
                // strip #n: use a real testing strip item on that stock item, as the player does.
                List<GameItem> owned = Owned();
                int idx;
                GameItem it = rest.Trim().StartsWith("#") && int.TryParse(rest.Trim().Substring(1), out idx) && idx >= 0 && idx < owned.Count ? owned[idx] : null;
                if (it == null)
                {
                    return "no stock item " + rest;
                }

                GameItem strip = DirectoryMaster.Item("water_test_strip", true);
                if (!strip.mayItemTargetItemFunc(strip, it))
                {
                    return "a strip can't be used on " + it.GetDisplayName();
                }

                strip.onItemTargetItemFunc(strip, it);
                return "tested " + it.GetDisplayName() + " with " + strip.GetDisplayName();
            }
            case "finisher":
            {
                // finisher [new | recipe id]: the recipes on offer and what each Chem Finisher is set to
                // (or set them all). new: swaps your first water purifier for a finisher.
                if (rest.Trim() == "new")
                {
                    GameItem old = Owned().FirstOrDefault(i => i.identifier == "water_purifier");
                    if (old != null) old.Destroy();
                    GraphUtils.EmporiumTryAdd(EmporiumEntry.Instance.invElement, DirectoryMaster.Item("chem_finisher", true));
                    rest = "";
                }

                List<GameItem> machines = EmporiumEntry.Instance.GetAllItems().Where(m => m.identifier == "chem_finisher").ToList();
                foreach (GameItem m in machines)
                {
                    if (rest.Trim().Length > 0)
                    {
                        ChemFinisherUIManager.Instance.currentItem = m;
                        ChemFinisherUIManager.Instance.OnChemRecipeSelected(rest.Trim());
                    }
                }

                List<string> ids = ChemFinisherRecipe.chemFinisherRecipes.Select(r => r.identifier).ToList();
                return ids.Count + " recipes, " + ids.Count(i => i.StartsWith("mc_")) + " ours; finishers: " + string.Join(", ", machines.Select(m =>
                    m.IsTag("SELECTED_CHEM_ID_TAG") ? m.GetTagReadonly("SELECTED_CHEM_ID_TAG").GetString() + (ids.Contains(m.GetTagReadonly("SELECTED_CHEM_ID_TAG").GetString()) ? "" : " (NO SUCH RECIPE)") : "none").ToArray());
            }
            case "talkopts":
            {
                StoreClient cur = PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
                Person who = People.Of(cur);
                return who == null ? "nobody at the counter" : Talk.DebugOptions(who, cur);
            }
            case "augp":
            {
                // augp <n>: set the aug presence (as if augs had walked out or been put down).
                int v;
                if (int.TryParse(rest.Trim(), out v))
                {
                    PlayerStore.Instance.augPresence = v;
                }

                return "aug presence " + PlayerStore.Instance.augPresence + ", told step " + Aftermath.State.AugAlertBand;
            }
            case "augface":
            {
                // augface <key>: build that face's taken-over version and dump it.
                string k = Faces.AugKey(rest.Trim());
                return k == null ? "no aug version of " + rest.Trim() : DebugSprites.Dump(k);
            }
            case "dumpsprite":
                return DebugSprites.Dump(rest);
            case "slips":
                return string.Join("\n---\n", EmporiumEntry.Instance.frontInvinvElement.childItems.Where(i => i.IsTag("SLIP_TITLE") || i.IsTag("body")).Select(i => i.IsTag("SLIP_TITLE")
                    ? i.GetTagReadonly("SLIP_TITLE").GetString() + ": " + i.GetTagReadonly("SLIP_BODY").GetString()
                    : i.GetTagReadonly("title").GetString() + ": " + i.GetTagReadonly("body").GetString()).ToArray());
            case "con":
                PleaTalk.ForceCon = true;
                return "the next plea you helped settles as a con";
            case "spawn":
                return DebugItems.Spawn(rest);
            case "premade":
            {
                // premade hq|basehq: a water seller's bottle (honest High-Quality, or Basewater labelled High-Quality), put on the counter as yours.
                GameItem w = rest.Trim() == "basehq" ? WaterPremadeHelper.BaseWaterAsHQWater("large_bottled_water") : WaterPremadeHelper.AccurateHighQualityWater("large_bottled_water");
                PlayerStore.Instance.AddDirectSellingItemToTable(w, true);
                return "premade " + w.GetDisplayName() + ": shows '" + WaterFeatureHelper.GetCurrentWaterDisplay(w) + "'";
            }
            case "spawnwant":
            {
                int n;
                return DebugItems.SpawnWanted(int.TryParse(rest, out n) ? n : 2);
            }
            case "cash":
            {
                int n;
                if (int.TryParse(rest, out n))
                {
                    PlayerStore.Instance.playerCash = n;
                }

                return "cash " + PlayerStore.Instance.playerCash;
            }
            case "gunpoint":
                return Gunpoint.Debug(rest);
            case "confiscate":
            case "gunback":
            case "investigation":
                return Confiscation.DebugCmd(verb, rest);
            default:
                return null;
        }
    }

    public const string Help = "oneitem | budget | stock [filter] | put <stock #|name>[,...] | counter | sell | buy | wholesale | accept | give | tablet | cash [n] | spawn <id,...> | spawnwant [n] | wild [upgrade id] | shoot | makeaug | redeem | fakes | owe <name> <n> [deny] | tab <name> <n> | news | headlines <n> | robnews <name>[|days ago] | reckon <name> | fillfront | dodge <name> <n> | tap [n] | intelslip | slips | gunpoint | confiscate | gunback [force] | investigation [n]";

    private static StoreClient Client()
    {
        PlayerStore s = PlayerStore.Instance;
        return s != null && s.currentClientInstance != null ? s.currentClientInstance.GetClientBlueprint() : null;
    }

    private static List<GameItem> Owned()
    {
        List<GameItem> all = EmporiumEntry.Instance.GetAllOwnedItemsShallow();
        return all ?? new List<GameItem>();
    }

    private static string Wants(StoreClient c, GameItem item)
    {
        if (c == null)
        {
            return "";
        }

        try
        {
            if (!c.IsClientBuyingThisItem(item))
            {
                return "";
            }

            return PlayerStore.Instance.CanSellThisItem(item, true) || !EmporiumEntry.Instance.GetBackInvItems().Contains(item) ? "  WANTS" : "  wants (refused: " + NegociationUIManager.Instance.GetNotBuyingReason(item) + ")";
        }
        catch (Exception)
        {
            return "";
        }
    }

    private static string Stock(string filter)
    {
        StoreClient c = Client();
        List<GameItem> owned = Owned();
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < owned.Count; i++)
        {
            GameItem it = owned[i];
            string name = it.GetDisplayName();
            if (filter.Length > 0 && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 && it.identifier.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            bool onCounter = EmporiumEntry.Instance.GetBackInvItems().Contains(it);
            sb.AppendLine("#" + i + " " + name + " [" + it.identifier + "] x" + it.unitCount + " value " + (int)it.GetNegociatedValue() + (onCounter ? "  ON COUNTER" : "") + Wants(c, it) + (!string.IsNullOrEmpty(filter) && !string.IsNullOrEmpty(it.shortDescription) ? "\n    " + it.shortDescription : ""));
        }

        return sb.Length == 0 ? "no stock matches" : sb.ToString();
    }

    private static string Counter()
    {
        StringBuilder sb = new StringBuilder();
        foreach (GameItem it in EmporiumEntry.Instance.GetBackInvItems())
        {
            sb.AppendLine((GeneralHelper.IsItemOwned(it) ? "yours  " : "theirs ") + it.GetDisplayName() + " [" + it.identifier + "] value " + (int)it.GetNegociatedValue());
        }

        foreach (GameItem it in EmporiumEntry.Instance.frontInvinvElement.childItems)
        {
            sb.AppendLine((GeneralHelper.IsItemOwned(it) ? "yours  " : "theirs ") + it.GetDisplayName() + " [" + it.identifier + "] value " + (int)it.GetNegociatedValue() + " (front)");
        }

        return "cash " + PlayerStore.Instance.playerCash + "\n" + (sb.Length == 0 ? "counter empty" : sb.ToString());
    }

    private static string Put(string what)
    {
        List<GameItem> owned = Owned();
        StringBuilder sb = new StringBuilder();
        foreach (string raw in what.Split(','))
        {
            string key = raw.Trim();
            GameItem item = null;
            int idx;
            if (key.StartsWith("#") && int.TryParse(key.Substring(1), out idx))
            {
                item = idx >= 0 && idx < owned.Count ? owned[idx] : null;
            }
            else if (key.Length > 0)
            {
                item = owned.FirstOrDefault(i => !EmporiumEntry.Instance.GetBackInvItems().Contains(i) && (i.GetDisplayName().IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0 || i.identifier.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            if (item == null)
            {
                sb.AppendLine("no stock item '" + key + "'");
                continue;
            }

            int left = GraphUtils.TryAcceptAll(EmporiumEntry.Instance.backInvinvElement, item);
            bool ok = EmporiumEntry.Instance.GetBackInvItems().Contains(item);
            if (ok)
            {
                PlayerStore.Instance.AddedItemToClientArea(item);
            }

            sb.AppendLine((ok ? "put " : "could not put ") + item.GetDisplayName() + " (left " + left + ")");
        }

        if (NegociationUIManager.Instance != null)
        {
            NegociationUIManager.Instance.RefreshUI();
        }

        return sb + Counter();
    }

    private static string Press(string method)
    {
        NegociationUIManager ui = NegociationUIManager.Instance;
        if (ui == null || Client() == null)
        {
            return "nobody at the counter";
        }

        int before = PlayerStore.Instance.playerCash;
        HarmonyLib.AccessTools.Method(typeof(NegociationUIManager), method).Invoke(ui, null);
        return "pressed " + method + ", cash " + before + " -> " + PlayerStore.Instance.playerCash + "\n" + Counter();
    }

    // Wild's Network: list the mod's favors, or buy one exactly as his screen does.
    private static string WildCmd(string id)
    {
        PlayerStore s = PlayerStore.Instance;
        StringBuilder sb = new StringBuilder();
        if (string.IsNullOrEmpty(id))
        {
            foreach (KeyValuePair<string, NetworkUpgrade> e in s.networkUpgrade)
            {
                if (e.Key.StartsWith("MC_"))
                {
                    NetworkUpgrade u = e.Value;
                    sb.AppendLine(e.Key + ": " + u.GetLocalizedTitle() + " | cost " + u.GetCost() + " | ready " + u.IsReady() + " | unlocked " + u.IsUnlocked());
                    sb.AppendLine("   " + u.GetLocalizedDescription().Replace("\n", " ").Replace("\n", " "));
                }
            }

            return "favor " + s.wildFavor + ", cash " + s.playerCash + "\n" + (sb.Length == 0 ? "no mod favors registered" : sb.ToString());
        }

        NetworkUpgrade up;
        if (!s.networkUpgrade.TryGetValue(id, out up))
        {
            return "no upgrade " + id;
        }

        if (!up.IsReady() || up.IsUnlocked())
        {
            return id + " not available (ready " + up.IsReady() + ", unlocked " + up.IsUnlocked() + ")";
        }

        int cost = up.GetCost();
        int favor = s.wildFavor;
        int cash = s.playerCash;
        if (s.wildFavor >= cost)
        {
            s.wildFavor -= cost;
        }
        else
        {
            s.playerCash -= cost - s.wildFavor;
            s.wildFavor = 0;
        }

        up.Unlock();
        return "bought " + id + " for " + cost + ": favor " + favor + " -> " + s.wildFavor + ", cash " + cash + " -> " + s.playerCash + "\nnight log now:\n" + string.Join("\n", s.nightLogs.ToArray());
    }

    private static string Tablet()
    {
        NegociationUIManager ui = NegociationUIManager.Instance;
        if (ui == null)
        {
            return "no tablet";
        }

        ui.RefreshUI();
        NegotiationTabletFrame frame = HarmonyLib.AccessTools.Field(typeof(NegociationUIManager), "frame").GetValue(ui) as NegotiationTabletFrame;
        if (frame == null)
        {
            return "tablet not built (open it first)";
        }

        StringBuilder sb = new StringBuilder();
        foreach (TMPro.TMP_Text t in frame.GetComponentsInChildren<TMPro.TMP_Text>(false))
        {
            if (!string.IsNullOrEmpty(t.text))
            {
                sb.AppendLine(t.text.Replace("\n", " | "));
            }
        }

        return sb.ToString();
    }
}
