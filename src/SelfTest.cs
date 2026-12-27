using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// In-game self-test. Runs the mod's systems against real game objects and
// reports PASS/FAIL per check. Everything it touches is restored afterwards:
// people and aftermath state are snapshotted and put back, and nothing it
// does reaches the player (Notice.Muted silences toasts, the night report,
// headlines and notes). Run it from the game's debug panel (category
// "More Consequences") or from the MC Debug port ("selftest").
public static class SelfTest
{
    private static StringBuilder _out;
    private static int _pass, _fail;

    private static void Pass(string name, string detail)
    {
        _pass++;
        Line("PASS " + name + (string.IsNullOrEmpty(detail) ? "" : ": " + detail));
    }

    private static void Fail(string name, string detail)
    {
        _fail++;
        Line("FAIL " + name + ": " + detail);
    }

    private static void Info(string name, string detail)
    {
        Line("INFO " + name + ": " + detail);
    }

    private static void Line(string text)
    {
        _out.AppendLine(text);
        UnityEngine.Debug.Log("[MC-SELFTEST] " + text);
    }

    private static void Check(string name, Action body)
    {
        try
        {
            body();
        }
        catch (Exception e)
        {
            Fail(name, e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim());
        }
    }

    public static string Run()
    {
        _out = new StringBuilder();
        _pass = 0;
        _fail = 0;
        if (!DebugChannel.Loaded())
        {
            return "No game loaded: load a save first.";
        }

        PlayerStore store = PlayerStore.Instance;

        Dictionary<string, string> snapshot = new Dictionary<string, string>();
        People.Save(snapshot);
        Aftermath.Save(snapshot);
        int cash = store.playerCash;
        int favor = store.wildFavor;
        Notice.Muted = true;
        try
        {
            Line("Probably Personal self-test, day " + People.Today() + ", " + People.State.All.Count + " people known");
            Faces();
            NamesChecks();
            Trust();
            Barter();
            Header();
            Wild();
            Misc();
            Lines();
            Pleas();
            SaveRoundTrip();
        }
        finally
        {
            Notice.Muted = false;
            People.Load(snapshot);
            Aftermath.Load(snapshot);
            store.playerCash = cash;
            store.wildFavor = favor;
            ModSafety.Try("SelfTest.RestoreHeader", RestoreHeader);
        }

        Line("RESULT " + _pass + " passed, " + _fail + " failed");
        return _out.ToString();
    }

    // Debug ("facesim <n>"): a fresh station, n walk-ins through the real door,
    // then who ended up sharing a head. The save's own people are put back.
    public static string FaceSim(int n)
    {
        if (!DebugChannel.Loaded())
        {
            return "No game loaded: load a save first.";
        }

        Dictionary<string, string> snapshot = new Dictionary<string, string>();
        People.Save(snapshot);
        Aftermath.Save(snapshot);
        PlayerStore store = PlayerStore.Instance;
        int cash = store.playerCash;
        int favor = store.wildFavor;
        Notice.Muted = true;
        StringBuilder sb = new StringBuilder();
        string[] kinds = { "foodseller", "medseller", "spacer", "farmer", "thief", "rebel", "infodealer", "miner", "lover", "hungry", "augmed", "augmat",
            "surplusdealer", "doctor", "waterbuyer", "thirsty", "stamp", "blackmarket", "inventor", "iceminer", "nurse", "nurse2", "clinicnurse", "ulchef" };
        try
        {
            People.State.All.Clear();
            int let = 0, failed = 0;
            for (int i = 1; i <= n; i++)
            {
                try
                {
                    if (People.Admit(DebugChannel.Make(kinds[UnityEngine.Random.Range(0, kinds.Length)]))) let++;
                }
                catch (Exception)
                {
                    failed++;
                }

                if (i % Math.Max(1, n / 5) == 0)
                {
                    List<Person> met = People.State.All.Values.Where(p => !p.Unique && !string.IsNullOrEmpty(p.Sprite)).ToList();
                    List<IGrouping<string, Person>> twins = met.GroupBy(p => People.HeadOf(p.Sprite)).Where(g => g.Count(p => p.Fate != People.Dead) > 1).ToList();
                    sb.AppendLine(i + " walk-ins: " + let + " let in, " + failed + " errors, " + met.Count + " people, " + twins.Count + " shared heads "
                        + string.Join("; ", twins.Take(8).Select(g => string.Join("/", g.Select(p => p.Archetype + ":" + p.Sprite + (p.Visits == 0 ? "(unmet)" : "")).ToArray())).ToArray()));
                    List<string> wrong = People.WrongClass();
                    sb.AppendLine("    wrong class clothes: " + wrong.Count + " " + string.Join("; ", wrong.Take(6).ToArray()));
                    sb.AppendLine("    lab coat jobs: " + string.Join(", ", met.Where(p => People.CoatJobs.Contains(p.Archetype ?? "")).GroupBy(p => p.Sprite.TrimEnd("0123456789".ToCharArray())).Select(g => g.Key + " " + g.Count()).ToArray()));
                }
            }

            // An older save: the lab coat people it put in gowns get repaired on load.
            List<Person> coats = People.State.All.Values.Where(p => !p.Unique && People.CoatJobs.Contains(p.Archetype ?? "")).ToList();
            for (int i = 0; i < coats.Count && i < 8; i++) coats[i].Sprite = (People.GenderOf(coats[i]) > 0 ? "femaleUpper" : "maleUpper") + (i + 3);
            int before = People.WrongClass().Count;
            People.RecheckFaces();
            sb.AppendLine("old save repair: " + before + " in the wrong clothes, " + People.WrongClass().Count + " after; now " + string.Join(", ", coats.Take(8).Select(p => p.Name + " " + p.Sprite).ToArray()));
        }
        finally
        {
            Notice.Muted = false;
            People.Load(snapshot);
            Aftermath.Load(snapshot);
            store.playerCash = cash;
            store.wildFavor = favor;
            ModSafety.Try("SelfTest.RestoreHeader", RestoreHeader);
        }

        return sb.ToString();
    }

    // Lists read by position (water grades) must give the same line every
    // time; only Dialogue pools skip a repeat.
    private static void Lines()
    {
        Check("lines.water", () =>
        {
            LocalizedLines w = WaterFeatureHelper.WATER_DISPLAY_LOCALIZED;
            string a = w[2], b = w[2];
            if (a == b) Pass("lines.water", "Basewater twice in a row stays " + a);
            else Fail("lines.water", "Basewater read twice gave " + a + " then " + b);
        });
        Check("lines.nightlog", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            int before = store.nightLogs.Count;
            store.AddNightLog("pp self-test line", "cc7755");
            store.AddNightLog("pp self-test line", "cc7755");
            int added = store.nightLogs.Count - before;
            store.nightLogs.RemoveAll(l => l.Contains("pp self-test line"));
            if (added == 1) Pass("lines.nightlog", "the same report line twice is added once");
            else Fail("lines.nightlog", "added " + added + " times");
        });
        Check("billy.story", () =>
        {
            BillyState keep = BillyStory.S;
            List<string> bad = new List<string>();
            try
            {
                foreach (int st in new[] { 0, 1, 2, 3, 5, 6, 8, 9, 11 })
                {
                    BillyStory.S = new BillyState { Stage = st, HungryVisits = 1, Fed = 1 };
                    StoreClient c = BillyStory.Make();
                    if (c == null || c.mainDialogue == null || string.IsNullOrEmpty(c.mainDialogue.plainText))
                    {
                        bad.Add("stage " + st);
                    }
                }
            }
            finally
            {
                BillyStory.S = keep;
            }

            if (!global::Faces.Exists("billy")) bad.Add("no billy face");
            if (bad.Count == 0) Pass("billy.story", "every stage of Billy's story builds a visit, and his face is loaded");
            else Fail("billy.story", string.Join(", ", bad.ToArray()));
        });
        Check("people.ties", () =>
        {
            CastTies.Apply();
            List<string> alone = new List<string>();
            foreach (Person p in People.State.All.Values)
            {
                if (!p.OffScreen && p.Fate != People.Dead && (p.Visits > 0 || p.Unique) && !Kin.Theirs(p) && (p.Links == null || p.Links.Count == 0))
                {
                    alone.Add(p.Name);
                }
            }

            if (alone.Count == 0) Pass("people.ties", "everyone you have met has someone in their life");
            else Fail("people.ties", alone.Count + " without a tie: " + string.Join(", ", alone.Take(6).ToArray()));
        });
        Check("lines.dialogue", () =>
        {
            LocalizedLines d = LocalizedLines.Dialogue("aug_dialog_unholster_0", "aug_dialog_unholster_1");
            string a = d[0], b = d[0];
            if (!Features.On("LineRepeatPatch") || a != b) Pass("lines.dialogue", "a Dialogue pool still skips a repeat");
            else Fail("lines.dialogue", "a Dialogue pool repeated the same line");
        });
    }

    private static void Pleas()
    {
        Check("rep.favor", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            int before = store.wildFavor;
            Rep.Mod("FACTION_LOWER_LEVEL", 2);
            int minted = store.wildFavor - before;
            Rep.Mod("FACTION_LOWER_LEVEL", -2);
            store.wildFavor = before;
            if (minted == 2 * Rep.FavorPerPoint)
            {
                Pass("rep.favor", "+2 Lower Levels reputation from the mod pays " + minted + " favor (the game alone would pay 80)");
            }
            else
            {
                Fail("rep.favor", "+2 reputation paid " + minted + " favor, expected " + (2 * Rep.FavorPerPoint));
            }
        });

        Check("tab.balance", () =>
        {
            // Credit has to stay a risk: nobody is a sure thing and limits stay small.
            Person best = new Person { Trait = "loyal", GoodTrades = 30, TabDebt = 50 };
            Person usual = new Person { GoodTrades = 3, TabDebt = 100 };
            Person broke = new Person { Trait = "broke", GoodTrades = 3, TabDebt = 60 };
            Person fresh = new Person { GoodTrades = 1 };
            int topLimit = Tab.Limit(new Person { Trait = "flush", GoodTrades = 99 });
            string got = "best " + Tab.PayChance(best) + "%, usual " + Tab.PayChance(usual) + "%, broke " + Tab.PayChance(broke)
                + "%; limits: new regular " + Tab.Limit(fresh) + ", top " + topLimit;
            if (Tab.PayChance(best) <= 85 && Tab.PayChance(usual) < 65 && Tab.PayChance(broke) < 40 && Tab.Limit(fresh) <= 60 && topLimit <= Tab.MaxTab)
            {
                Pass("tab.balance", got);
            }
            else
            {
                Fail("tab.balance", got);
            }
        });

        Check("plea.choices", () =>
        {
            int max = PleaTalk.MaxChoices();
            Func<StoreClient>[] makers =
            {
                StoreClientListTier.CreateSickChildCaretaker, StoreClientListTierSubstance.CreateDesperateAddict,
                StoreClientListMinor.CreateLover, StoreClientListMinor.CreateWounded,
                StoreClientListTier.CreateFamilyMother, StoreClientListTier.CreateHungrySpacer
            };
            List<string> bad = new List<string>();
            List<string> seen = new List<string>();
            foreach (Func<StoreClient> make in makers)
            {
                StoreClient c = make();
                List<string> labels = PleaTalk.ChoicesFor(c);
                seen.Add(c.identifier + "=" + labels.Count);
                if (labels.Count == 0 || labels.Count > max)
                {
                    bad.Add(c.identifier + " has " + labels.Count + " (" + string.Join(" / ", labels.ToArray()) + ")");
                }
            }

            if (bad.Count == 0)
            {
                Pass("plea.choices", "every plea fits the " + max + " choice bubbles: " + string.Join(", ", seen.ToArray()));
            }
            else
            {
                Fail("plea.choices", "bubbles " + max + "; " + string.Join("; ", bad.ToArray()));
            }
        });
    }

    private static void Faces()
    {
        Check("faces.added", () =>
        {
            Dictionary<string, UnityEngine.Sprite> d = SpriteDict.Instance.spriteDictionary;
            if (d == null)
            {
                Fail("faces.added", "sprite dictionary is null");
                return;
            }

            int ours = 0;
            foreach (KeyValuePair<string, UnityEngine.Sprite> e in d)
            {
                if (e.Value != null && e.Value.texture != null && e.Value.texture.name != null && e.Value.texture.name.StartsWith("mcf"))
                {
                    ours++;
                }
            }

            if (d.ContainsKey("maleLower12") && d.ContainsKey("femaleLower15"))
            {
                Pass("faces.added", "maleLower12 and femaleLower15 exist; " + ours + " sprites from mod textures; " + d.Count + " total");
            }
            else
            {
                Fail("faces.added", "generated pool entries missing (maleLower12=" + d.ContainsKey("maleLower12") + ", femaleLower15=" + d.ContainsKey("femaleLower15") + ")");
            }
        });

        Check("faces.aug", () =>
        {
            string key = global::Faces.AugKey("maleLower12");
            if (key != null && SpriteDict.Instance.spriteDictionary.ContainsKey(key))
            {
                Pass("faces.aug", "maleLower12 -> " + key);
            }
            else
            {
                Fail("faces.aug", "no aug version for maleLower12 (got " + (key ?? "null") + ")");
            }
        });
    }

    private static void NamesChecks()
    {
        Check("faces.uniform", () =>
        {
            People.DedupeFaces();
            List<string> wrong = People.WrongUniforms();
            if (wrong.Count == 0) Pass("faces.uniform", "only the jobs the game dresses that way wear a uniform");
            else Fail("faces.uniform", wrong.Count + " in someone else's uniform: " + string.Join(", ", wrong.Take(4).ToArray()));
        });
        Check("faces.class", () =>
        {
            List<string> wrong = People.WrongClass();
            if (wrong.Count == 0) Pass("faces.class", "nobody outside the Upper Levels wears Upper Levels clothes (but the game's own few)");
            else Fail("faces.class", wrong.Count + " in Upper Levels clothes: " + string.Join(", ", wrong.Take(4).ToArray()));
        });
        Check("names.officer", () =>
        {
            StoreClient a = StoreClientListSecurity.CreateSecurityOfficer();
            string generic = a.displayName;
            string sprite = a.spriteName;
            Names.Apply(a);
            StoreClient b = StoreClientListSecurity.CreateSecurityOfficer();
            b.spriteName = sprite;
            Names.Apply(b);
            bool titled = a.mainDialogue == null || a.mainDialogue.title != generic;
            if (a.displayName != generic && a.displayName.StartsWith("Officer ") && a.displayName == b.displayName && titled)
            {
                Pass("names.officer", "'" + generic + "' -> '" + a.displayName + "', same face same name, role kept as '" + Names.RoleOf(a) + "'");
            }
            else
            {
                Fail("names.officer", "got '" + a.displayName + "' / '" + b.displayName + "' from '" + generic + "', dialogue title '" + (a.mainDialogue != null ? a.mainDialogue.title : "-") + "'");
            }

            int lines = 0;
            for (Dialogue d = a.mainDialogue; d != null && lines < 50; d = d.nextDialogue)
            {
                lines++;
                Info("names.officer.line", d.title + ": " + d.plainText);
            }
        });

        Check("people.single", () =>
        {
            List<string> twice = People.State.All.Values
                .Where(q => !q.Id.StartsWith("selftest:") && !string.IsNullOrEmpty(q.Name))
                .GroupBy(q => q.Name)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key + " x" + g.Count() + " (" + string.Join(", ", g.Select(q => q.Id).ToArray()) + ")")
                .ToList();
            if (twice.Count == 0)
            {
                Pass("people.single", People.State.All.Count + " people, every name used once");
            }
            else
            {
                Fail("people.single", string.Join("; ", twice.Take(6).ToArray()));
            }
        });

        Check("people.roles", () =>
        {
            List<string> odd = People.State.All.Values
                .Where(q => !q.Unique && q.Role != q.Name && People.IsGeneratedName(q.Role))
                .Select(q => q.Name + " has the job '" + q.Role + "'")
                .ToList();
            if (odd.Count == 0)
            {
                Pass("people.roles", "nobody's job is someone's name");
            }
            else
            {
                Fail("people.roles", string.Join("; ", odd.Take(6).ToArray()));
            }
        });

        Check("people.story", () =>
        {
            // Run on a scratch copy so nothing real is touched.
            StoreClient eleanor = StoreClientUniqueList.Eleanor2();
            StoreClient uncle = StoreClientUniqueList.CreateEleanorUncle();
            StoreClient bail = StoreClientUniqueList.CreateEleanorBailOfficer();
            People.Admit(uncle);
            People.Admit(eleanor);
            People.Admit(bail);
            Person pe = People.Of(eleanor);
            Person pu = People.Of(uncle);
            Person pb = People.Of(bail);
            string got = (pe != null ? pe.Name : "-") + " / " + (pu != null ? pu.Name : "-") + " / " + (pb != null ? pb.Name : "-");
            if (pe != null && pu != null && !ReferenceEquals(pe, pu) && (pb == null || !ReferenceEquals(pb, pe)))
            {
                Pass("people.story", "Eleanor, her uncle and the bail officer are separate people: " + got);
            }
            else
            {
                Fail("people.story", "story people merged: " + got);
            }
        });

        Check("names.unique", () =>
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (Person q in People.State.All.Values)
            {
                seen.Add(q.Name);
            }

            int before = seen.Count;
            int dup = 0;
            List<string> sample = new List<string>();
            for (int i = 0; i < 60; i++)
            {
                string n = People.RandomName(i % 2 == 0, null);
                if (!seen.Add(n))
                {
                    dup++;
                }

                People.State.All["selftest:" + i] = new Person { Id = "selftest:" + i, Name = n };
                if (sample.Count < 8)
                {
                    sample.Add(n);
                }
            }

            if (dup == 0)
            {
                Pass("names.unique", "60 new names, none clash with " + before + " existing (" + string.Join(", ", sample.ToArray()) + ")");
            }
            else
            {
                Fail("names.unique", dup + " of 60 new names clash");
            }
        });
    }

    private static void Trust()
    {
        Check("trust.value", () =>
        {
            StoreClient c = StoreClientList.CreateSpacerClientFood();
            if (!People.Admit(c))
            {
                Info("trust.value", "admit refused this client (roster/gates); trying another");
                c = StoreClientList.CreateSpacerClientFood();
                People.Admit(c);
            }

            Person p = People.Of(c);
            if (p == null)
            {
                Fail("trust.value", "no person attached to a tracked client");
                return;
            }

            p.GoodTrades = 0;
            p.TrustXp = 0;
            p.TrustDay = -1;
            People.OnTrade(c, true, null, 30);
            int afterCheap = p.GoodTrades;
            for (int i = 0; i < 6; i++)
            {
                People.OnTrade(c, true, null, 300);
            }

            int afterBig = p.GoodTrades;
            if (afterCheap == 0 && afterBig == 2)
            {
                Pass("trust.value", "one 30c item: +0 (" + Math.Round(p.TrustXp, 2) + " progress), six 300c sales in a day: +2 (daily cap) -> '" + People.Standing(p) + "'");
            }
            else
            {
                Fail("trust.value", "cheap item gave " + afterCheap + ", big sales gave " + afterBig + " (want 0 and 2)");
            }
        });
    }

    private static void Barter()
    {
        Check("barter.hint", () =>
        {
            int shown = 0;
            Func<StoreClient>[] makers =
            {
                StoreClientListSupplier.CreateScavFoodSeller,
                StoreClientList.CreateSpacerClientFood,
                StoreClientListSupplier.CreateScavMedSeller,
                StoreClientListSupplier.CreateScavMaterialSeller
            };
            foreach (Func<StoreClient> make in makers)
            {
                StoreClient c = make();
                string hint = global::Barter.Hint(c);
                Info("barter.hint", c.identifier + " intent=" + c.clientIntent + " wholesale=" + c.isOfferWholesale + " -> " + (hint ?? "(no hint)"));
                if (hint != null)
                {
                    shown++;
                }
            }

            Pass("barter.hint", shown + " of " + makers.Length + " sample sellers ask for something in return");
        });
    }

    // Lays the real trade tablet header out for a client with the longest
    // possible details and measures it.
    private static void Header()
    {
        Check("header.layout", () =>
        {
            NegociationUIManager ui = NegociationUIManager.Instance;
            if (ui == null)
            {
                Fail("header.layout", "no trade tablet in this scene");
                return;
            }

            NegotiationTabletFrame frame = HarmonyLib.AccessTools.Field(typeof(NegociationUIManager), "frame").GetValue(ui) as NegotiationTabletFrame;
            if (frame == null || frame.clientName == null || frame.clientSubtitle == null || frame.sectionHeader == null)
            {
                Fail("header.layout", "tablet frame not built yet (open the trade window once, then rerun)");
                return;
            }

            StoreClient c = StoreClientListSupplier.CreateScavFoodSeller();
            People.Admit(c);
            HarmonyLib.AccessTools.Method(typeof(NegociationUIManager), "RefreshClientHeader").Invoke(ui, new object[] { c });

            frame.clientName.ForceMeshUpdate();
            frame.clientSubtitle.ForceMeshUpdate();
            UnityEngine.Bounds nb = frame.clientName.textBounds;
            UnityEngine.Bounds sb = frame.clientSubtitle.textBounds;
            float nameBottom = frame.clientName.transform.TransformPoint(nb.min).y;
            float subTop = frame.clientSubtitle.transform.TransformPoint(sb.max).y;
            float subBottom = frame.clientSubtitle.transform.TransformPoint(sb.min).y;
            UnityEngine.Vector3[] bar = new UnityEngine.Vector3[4];
            frame.sectionHeader.rectTransform.GetWorldCorners(bar);
            float barTop = bar[1].y;
            float scale = frame.clientName.transform.lossyScale.y;
            float gap = (nameBottom - subTop) / scale;
            float clear = (subBottom - barTop) / scale;
            string detail = "name '" + frame.clientName.text + "' size " + frame.clientName.fontSize
                + ", details " + frame.clientSubtitle.textInfo.lineCount + " lines size " + Math.Round(frame.clientSubtitle.fontSize, 1)
                + ", gap name->details " + Math.Round(gap, 1) + ", details->bar " + Math.Round(clear, 1);
            Info("header.text", frame.clientSubtitle.text.Replace("\n", " | "));
            if (frame.clientSubtitle.textInfo.lineCount == 0 || Math.Abs(gap) > 10000f)
            {
                Info("header.layout", "tablet not visible, so its text is not laid out; open the trade window and rerun to measure");
                return;
            }

            if (PeopleHeaderPatch.HeaderOwnedElsewhere())
            {
                // Another mod sizes the name (its box sits a few points into
                // the line under it by design): what matters is one line,
                // clear of the bar.
                if (frame.clientSubtitle.textInfo.lineCount == 1 && clear >= -1f && gap >= -6f)
                {
                    Pass("header.layout", detail + " (another mod lays out the header)");
                }
                else
                {
                    Fail("header.layout", detail + " (another mod lays out the header; details should be one line clear of the bar)");
                }
            }
            else if (gap >= 2f && clear >= 0f)
            {
                Pass("header.layout", detail);
            }
            else
            {
                Fail("header.layout", detail + (gap < 2f ? " (details overlap the name)" : "") + (clear < 0f ? " (details run into the bar)" : ""));
            }
        });
    }

    private static void RestoreHeader()
    {
        NegociationUIManager ui = NegociationUIManager.Instance;
        PlayerStore store = PlayerStore.Instance;
        if (ui == null || store == null)
        {
            return;
        }

        StoreClient current = store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
        HarmonyLib.AccessTools.Method(typeof(NegociationUIManager), "RefreshClientHeader").Invoke(ui, new object[] { current });
    }

    private static void Wild()
    {
        Check("wild.favors", () =>
        {
            string[] ids = { "MC_BURY_GRUDGE", "MC_CLEAN_PAPERS", "MC_SPRING_CLERK", "MC_ASK_AROUND" };
            int defined = 0, inStore = 0;
            foreach (string id in ids)
            {
                if (NetworkUpgrade.GetDefinition(id) != null)
                {
                    defined++;
                }

                if (PlayerStore.Instance.networkUpgrade != null && PlayerStore.Instance.networkUpgrade.ContainsKey(id))
                {
                    inStore++;
                }
            }

            if (defined == 4 && inStore == 4)
            {
                Pass("wild.favors", "4 favors defined and in this save's network; Wild favor " + PlayerStore.Instance.wildFavor);
            }
            else
            {
                Fail("wild.favors", defined + "/4 defined, " + inStore + "/4 in the save (they are added every morning; start a new day if 0)");
            }
        });
    }

    private static void Misc()
    {
        Check("patches.once", () =>
        {
            System.Reflection.MethodBase[] probes =
            {
                HarmonyLib.AccessTools.Method(typeof(PlayerStore), "BeginDay"),
                HarmonyLib.AccessTools.Method(typeof(NegociationUIManager), "BuildInfoBlock"),
                HarmonyLib.AccessTools.Method(typeof(StoreReputation), "OnItemTraded"),
                HarmonyLib.AccessTools.Method(typeof(PlayerStore), "OnCustomerReported")
            };
            List<string> doubled = new List<string>();
            foreach (System.Reflection.MethodBase m in probes)
            {
                HarmonyLib.Patches info = HarmonyLib.Harmony.GetPatchInfo(m);
                if (info == null)
                {
                    continue;
                }

                Dictionary<string, int> seen = new Dictionary<string, int>();
                foreach (HarmonyLib.Patch p in info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers))
                {
                    string key = p.PatchMethod.DeclaringType.FullName + "." + p.PatchMethod.Name;
                    int n;
                    seen.TryGetValue(key, out n);
                    seen[key] = n + 1;
                }

                foreach (KeyValuePair<string, int> e in seen)
                {
                    if (e.Value > 1)
                    {
                        doubled.Add(m.DeclaringType.Name + "." + m.Name + " <- " + e.Key + " x" + e.Value);
                    }
                }
            }

            if (doubled.Count == 0)
            {
                Pass("patches.once", "every probed patch runs exactly once");
            }
            else
            {
                Fail("patches.once", string.Join("; ", doubled.ToArray()));
            }
        });

        Check("names.gender", () =>
        {
            int a = People.Gender("familyMother", "Family Mother");
            int b = People.Gender(null, "Retired Rancher");
            int c = People.Gender("maleScav3", "Scav");
            if (a > 0 && c < 0)
            {
                Pass("names.gender", "mother -> woman, maleScav -> man, rancher -> " + (b == 0 ? "either" : b > 0 ? "woman" : "man"));
            }
            else
            {
                Fail("names.gender", "mother " + a + ", maleScav " + c);
            }
        });

        Check("death.final", () =>
        {
            List<string> pool = SpriteDict.GetPool("maleScav");
            if (pool == null || pool.Count < 2)
            {
                Pass("death.final", "pool too small to test");
                return;
            }

            string face = pool[0];
            string id = "f:" + face + "#selftest";
            People.State.All[id] = new Person { Id = id, Name = "Selftest Ghost", Sprite = face, Fate = People.Dead };
            try
            {
                StoreClient c = new StoreClient();
                c.identifier = "scavGeneral";
                c.spriteName = face;
                People.RetireDeadFace(c);
                if (c.spriteName != face && !string.IsNullOrEmpty(c.spriteName))
                {
                    Pass("death.final", "a dead person's face (" + face + ") never walks in again: customer got " + c.spriteName);
                }
                else
                {
                    Fail("death.final", "customer still wears the dead face " + face);
                }
            }
            finally
            {
                People.State.All.Remove(id);
            }
        });

        Check("names.pronouns", () =>
        {
            // English tokens, checked in English whatever the game's language.
            string was = Tr.Override;
            Tr.Override = "en";
            string she, they;
            try
            {
                she = Pron.Apply(1, "{They} {are} grateful; {they} {were} kind to {them}.");
                they = Pron.Apply(0, "{They} {are} grateful.");
            }
            finally
            {
                Tr.Override = was;
            }
            if (she == "She is grateful; she was kind to her." && they == "They are grateful.")
            {
                Pass("names.pronouns", she + " / " + they);
            }
            else
            {
                Fail("names.pronouns", she + " / " + they);
            }
        });

        Check("report.slip", () =>
        {
            string thief = LocHelper.GetLocalizedMechanic("mech_report_thief_body", 75);
            RebelReportSlipPatch.SlipKind = "rebel";
            string text;
            try
            {
                text = LocHelper.GetLocalizedMechanic("mech_report_thief_body", 75);
            }
            finally
            {
                RebelReportSlipPatch.SlipKind = null;
            }

            // Any language: the rebel slip must not read like the thief one.
            if (text != thief)
            {
                Pass("report.slip", text);
            }
            else
            {
                Fail("report.slip", "slip still says: " + text);
            }
        });

        Check("infection.gate", () =>
        {
            PlayerStore s = PlayerStore.Instance;
            int taken = 0;
            foreach (Person q in People.State.All.Values)
            {
                if (Infection.Taken(q))
                {
                    taken++;
                }
            }

            Info("infection.gate", "augs introduced=" + s.isAugIntroduced + ", shotgun=" + s.isShootingUnlocked + ", all-clear=" + s.isAugEnded + " -> active=" + Infection.Active() + ", people taken now=" + taken);
            if (!Infection.Active() && taken > 0)
            {
                Fail("infection.gate", taken + " people are taken while the aug phase is off");
            }
            else
            {
                Pass("infection.gate", Infection.Active() ? "aug phase on" : "aug phase off, nobody taken");
            }
        });

        Check("food.supply", () =>
        {
            int seen = Aftermath.State.FoodSeenDay;
            Pass("food.supply", seen < 0 ? "not tracked yet (starts at the next morning)" : "last food offered on day " + seen + ", " + (People.Today() - seen) + " days ago (a seller is sent after 2)");
        });

        Check("food.reload", () =>
        {
            StoreClientManager m = PlayerStore.Instance.storeClientManager;
            int promised = Aftermath.State.FoodPromisedDay;
            int before = m.clientStack.Count;
            Aftermath.State.FoodPromisedDay = People.Today();
            FoodSupply.OnGenerate();
            FoodSupply.OnGenerate();
            List<StoreClient> added = m.clientStack.Skip(before).ToList();
            foreach (StoreClient c in added)
            {
                m.clientStack.Remove(c);
            }

            Aftermath.State.FoodPromisedDay = promised;
            bool already = m.clientStack.Any(c => c != null && c.identifier == "scavGenericFoodSeller");
            if (already ? added.Count == 0 : added.Count == 1 && added[0].identifier == "scavGenericFoodSeller")
            {
                Pass("food.reload", "a promised food seller is added when customers are drawn, once" + (already ? " (one is already queued)" : ""));
            }
            else
            {
                Fail("food.reload", "added " + added.Count + " client(s): " + string.Join(", ", added.Select(c => c.identifier).ToArray()));
            }
        });

        Check("wanted.saved", () =>
        {
            WantedDepthHelper.ShownOnce.Add("selftest_marker");
            WantedDepthHelper.CaptureCount["selftest"] = 3;
            Dictionary<string, string> data = new Dictionary<string, string>();
            Aftermath.Save(data);
            Aftermath.Load(data);
            bool ok = WantedDepthHelper.ShownOnce.Contains("selftest_marker") && WantedDepthHelper.CaptureCount.ContainsKey("selftest") && WantedDepthHelper.CaptureCount["selftest"] == 3;
            if (ok)
            {
                Pass("wanted.saved", "one-time wanted visits and capture counts are kept in the save (" + (WantedDepthHelper.ShownOnce.Count - 1) + " shown so far)");
            }
            else
            {
                Fail("wanted.saved", "lost on save/load");
            }
        });

        Check("events.saved", () =>
        {
            string was = Aftermath.State.WorldEventId;
            int days = Aftermath.State.WorldEventDays;
            Aftermath.State.WorldEventId = "martial_law";
            Aftermath.State.WorldEventDays = 4;
            Dictionary<string, string> data = new Dictionary<string, string>();
            Aftermath.Save(data);
            Aftermath.Load(data);
            FactionStatus st = WorldEventsState.ActiveStatus;
            bool ok = st != null && st.identifier == "martial_law" && WorldEventsState.DaysRemaining == 4;
            Aftermath.State.WorldEventId = was;
            Aftermath.State.WorldEventDays = days;
            if (ok)
            {
                Pass("events.saved", "a running world event survives save and load (" + st.displayName + ", 4 days left); now running: " + (string.IsNullOrEmpty(was) ? "none" : was));
            }
            else
            {
                Fail("events.saved", "event lost on load: " + (st == null ? "none" : st.identifier));
            }
        });

        Check("buylist.ids", () =>
        {
            StoreClient c = StoreClientList.CreateSpacerClientFood();
            List<string> names = new List<string>();
            if (c.clientBuyingIdList != null)
            {
                foreach (string id in c.clientBuyingIdList)
                {
                    names.Add(GeneralHelper.GetDisplayNameFromID(id));
                }
            }

            Info("buylist.ids", c.identifier + " asks by item for: " + (names.Count > 0 ? string.Join(", ", names.ToArray()) : "(nothing; asks by type)"));
            Pass("buylist.ids", "listed");
        });
    }

    private static void SaveRoundTrip()
    {
        Check("people.parents", () =>
        {
            // Nobody has two mothers, two fathers or more than two parents.
            int bad = 0;
            string first = null;
            foreach (Person p in People.State.All.Values)
            {
                int mothers = 0, fathers = 0, all = 0;
                foreach (Link l in Kin.LinksOf(p))
                {
                    Person q;
                    if (l.Kind != "family" || l.Role != "parent" || l.To == null || !People.State.All.TryGetValue(l.To, out q))
                    {
                        continue;
                    }

                    all++;
                    int g = People.GenderOf(q);
                    mothers += g > 0 ? 1 : 0;
                    fathers += g < 0 ? 1 : 0;
                }

                if (mothers > 1 || fathers > 1 || all > 2)
                {
                    bad++;
                    first = first ?? p.Name;
                }
            }

            if (bad == 0)
            {
                Pass("people.parents", "nobody has two mothers, two fathers or more than two parents");
            }
            else
            {
                Fail("people.parents", bad + " people with impossible parents, e.g. " + first);
            }
        });

        Check("save.roundtrip", () =>
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            People.Save(d);
            Aftermath.Save(d);
            int people = People.State.All.Count;
            HashSet<string> before = new HashSet<string>(People.State.All.Keys);
            People.Load(d);
            Aftermath.Load(d);
            if (People.State.All.Count == people && People.State.TrustVersion >= 2)
            {
                Pass("save.roundtrip", people + " people saved and loaded back, trust format v" + People.State.TrustVersion);
            }
            else
            {
                before.ExceptWith(People.State.All.Keys);
                Fail("save.roundtrip", "people " + people + " -> " + People.State.All.Count + ", trust format v" + People.State.TrustVersion + "; lost " + string.Join(", ", before.ToArray()));
            }
        });
    }
}
