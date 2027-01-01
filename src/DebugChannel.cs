using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;

// Testing channel, off unless switched on. It uses only the game's own mod
// data folder (ModHelper's sanctioned file helpers), so the mod needs no
// extra permissions:
//
//   <game data>/ModData/<mod>/debug.on      present = channel on
//   <game data>/ModData/<mod>/cmd.txt       "<id>\n<command>"
//   <game data>/ModData/<mod>/out.txt       "<id>\n<result>"
//   <game data>/ModData/<mod>/shot_<name>.png  screenshots
//
// Commands run on the game's main thread. Delete debug.on to switch it off.
public static class DebugChannel
{
    public const string ModId = "local.silent.moreconsequences";
    private static GameObject _host;

    public static void Start()
    {
        if (_host != null)
        {
            return;
        }

        // Players never have debug.on: no host, nothing polled.
        try
        {
            if (!ModHelper.ModDataFileExists(ModId, "debug.on"))
            {
                return;
            }
        }
        catch
        {
            return;
        }

        _host = new GameObject("MoreConsequencesDebug");
        UnityEngine.Object.DontDestroyOnLoad(_host);
        _host.AddComponent<DebugChannelPump>();
    }

    public static void Stop()
    {
        if (_host != null)
        {
            UnityEngine.Object.Destroy(_host);
            _host = null;
        }
    }

    // True once a save is loaded. Reads the game's own singleton field: the
    // Instance getter would try to build a store in the main menu and throw.
    public static bool Loaded()
    {
        return HarmonyLib.AccessTools.Field(typeof(PlayerStore), "instance").GetValue(null) != null;
    }

    public static string Run(string command, DebugChannelPump pump)
    {
        string[] parts = command.Split(new[] { ' ' }, 2);
        string verb = parts[0].Trim().ToLowerInvariant();
        string rest = parts.Length > 1 ? parts[1].Trim() : "";
        bool menuSafe = verb == "ping" || verb == "ui" || verb == "click" || verb == "screenshot" || verb == "loadsave";
        if (!menuSafe && !Loaded())
        {
            return "no save loaded (scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + ")";
        }

        switch (verb)
        {
            case "locinfo":
                // What the water buyers compare: the names the game stored once vs the names it shows now.
                return "system " + Application.systemLanguage + ", locale " + (UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale != null ? UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale.Identifier.Code : "none")
                    + ", stored HQ '" + WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY + "' base '" + WaterFeatureHelper.BASE_WATER_DISPLAY + "', now HQ '" + WaterFeatureHelper.WATER_DISPLAY_LOCALIZED[1] + "' base '" + WaterFeatureHelper.WATER_DISPLAY_LOCALIZED[2] + "'";
            case "waterstale":
                // Recreates the stale state seen when the game starts in another language: stored water names in Spanish.
                WaterFeatureHelper.PURE_WATER_DISPLAY = "Agua pura"; WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY = "Aguaclara"; WaterFeatureHelper.BASE_WATER_DISPLAY = "Aguabase";
                WaterFeatureHelper.WATER_DISPLAY[0] = "Agua pura"; WaterFeatureHelper.WATER_DISPLAY[1] = "Aguaclara"; WaterFeatureHelper.WATER_DISPLAY[2] = "Aguabase";
                return "stored water names set to Spanish";
            case "mem":
            {
                // Object counts and memory, to spot a leak by sampling over time.
                Func<Type, int> n = t => Resources.FindObjectsOfTypeAll(t).Length;
                return "frame " + Time.frameCount + ", fps " + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0")
                    + ", Texture2D " + n(typeof(Texture2D)) + ", RenderTexture " + n(typeof(RenderTexture)) + ", Sprite " + n(typeof(Sprite))
                    + ", Mesh " + n(typeof(Mesh)) + ", Material " + n(typeof(Material)) + ", GameObject " + n(typeof(GameObject))
                    + ", texture MB " + (Texture.currentTextureMemory / 1048576) + ", unity MB " + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576)
                    + ", gfx MB " + (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576) + ", mono MB " + (GC.GetTotalMemory(false) / 1048576);
            }
            case "ping":
                return "pong, frame " + Time.frameCount + ", scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + ", store " + (Loaded() ? "day " + StoreStation.Instance.dayCounter : "not loaded");
            case "selftest":
                return SelfTest.Run();
            case "cheng":
            {
                // cheng: Grandpa Cheng's story; cheng <stage>: jump to it (due today)
                int cs;
                if (rest.StartsWith("{")) { ChengStory.S = Newtonsoft.Json.JsonConvert.DeserializeObject<ChengState>(rest); }
                return int.TryParse(rest, out cs) ? ChengStory.SetStage(cs) : ChengStory.Debug();
            }
            case "shift":
            {
                // shift: the night shift's state; night {json}: set it
                if (rest.StartsWith("{")) { NightShift.St = Newtonsoft.Json.JsonConvert.DeserializeObject<NightShiftState>(rest); }
                if (rest == "ties") { CastTies.Apply(); }
                if (rest == "task" || rest == "leak" || rest == "file") { NightShift.Queue(rest); }
                return NightShift.Debug();
            }
            case "billy":
            {
                // billy: story state; billy <stage>: jump to a stage (due today)
                int st;
                if (rest.StartsWith("{")) { BillyStory.S = Newtonsoft.Json.JsonConvert.DeserializeObject<BillyState>(rest); return BillyStory.Debug(); }
                return rest.StartsWith("tick") ? BillyStory.Tick(rest.Length > 5 ? rest.Substring(5) : "") : int.TryParse(rest, out st) ? BillyStory.SetStage(st) : BillyStory.Debug();
            }
            case "speed":
            {
                // speed <n>: run the game clock n times faster (animations,
                // typing text, timers) for quick testing; speed 1 is normal.
                float n;
                if (float.TryParse(rest, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out n))
                {
                    Time.timeScale = Mathf.Clamp(n, 0.1f, 20f);
                }

                return "time scale " + Time.timeScale;
            }
            case "state":
                return State();
            case "dialog":
                return DialogNow();
            case "typewriter":
                EmporiumOption.Instance.enableTypewriterEffect = rest == "on"; // in memory only
                return "typewriter " + rest + ", dialogue speed " + EmporiumOption.Instance.dialogSpeed + ", auto advance " + EmporiumOption.Instance.autoNextDialog;
            case "linetimes":
                // linetimes [game|mod]: how long each line at the counter was on screen, in game seconds, since the last call.
                return LineTimes(rest);
            case "ui":
                return ListUi(rest);
            case "click":
                return Click(rest);
            case "loadsave":
            {
                // loadsave <title>: press Load Latest on the save card with
                // exactly this title (and only the test save may be named).
                if (rest != "Rat Wrangler" && rest != "Criador de Ratos" && rest != "쥐 사육사" && rest != "养鼠人")
                {
                    return "refused: only the test save (Rat Wrangler) can be loaded from here";
                }

                foreach (GameObject g in Clickables())
                {
                    if (g.name != "LoadLatest" || g.transform.parent == null)
                    {
                        continue;
                    }

                    Transform title = g.transform.parent.Find("Title");
                    TMPro.TMP_Text t = title != null ? title.GetComponent<TMPro.TMP_Text>() : null;
                    string body = TextOf(g.transform.parent.gameObject);
                    if (t != null && t.text == rest && (body.Contains("Day 4") || body.Contains("Dia 4") || System.Text.RegularExpressions.Regex.IsMatch(body, @"(^|\s|第)4\d(일차|天)")))
                    {
                        return Click(PathOf(g.transform) == null ? "" : "#" + Clickables().IndexOf(g));
                    }
                }

                return "no save card titled " + rest;
            }
            case "queue":
                return Queue(rest);
            case "peek":
            {
                // peek <creator>: build that client off-screen and print its lines and answers.
                Func<StoreClient> mk;
                if (!Creators.TryGetValue(rest, out mk))
                {
                    return "unknown";
                }

                StoreClient c = mk();
                StringBuilder sb = new StringBuilder();
                int guard = 0;
                for (Dialogue d = c.mainDialogue; d != null && guard++ < 30; d = d.nextDialogue)
                {
                    sb.AppendLine(d.title + ": " + d.plainText);
                    if (d.choices != null && d.choices.Count > 0)
                    {
                        foreach (var ch in d.choices)
                        {
                            Dialogue a = ch.Item2;
                            sb.AppendLine("  > " + (a != null ? a.plainText : "?") + " => " + (a != null && a.nextDialogue != null ? a.nextDialogue.plainText : ""));
                        }

                        break;
                    }
                }

                return sb.ToString();
            }
            case "open":
                StoreShutterButton.Instance.OnClick();
                return "shutter clicked; " + PlayerStore.Instance.storeState;
            case "aim":
                new Shotgun().OnClick();
                return "aiming: " + StoreUIManager.Instance.isShootingMode;
            case "fire":
                if (!StoreUIManager.Instance.CanShoot())
                {
                    return "can't shoot now";
                }

                StoreUIManager.Instance.Shoot();
                return "fired";
            case "citetest":
            {
                // citetest: three offences on the file, then the night's citation.
                SecData sec = PlayerStore.Instance.secData;
                int cash = PlayerStore.Instance.playerCash;
                int before = sec.GetTotalCrimeValue();
                sec.CommitCrime("FRAUD", 60);
                sec.CommitCrime("ENDANGERMENT", 90);
                sec.CommitCrime("FRAUD", 40);
                int mid = sec.GetTotalCrimeValue();
                Citations.OnDayStart();
                return "file " + before + " -> " + mid + " -> " + sec.GetTotalCrimeValue() + ", cash " + cash + " -> " + PlayerStore.Instance.playerCash;
            }
            case "mislabel":
            {
                // mislabel [item id]: a bottle of water labelled High Quality, put on your side of the counter.
                // mislabel base|rust: filled with that water, labelled High Quality.
                GameItem g = ItemSpawner.Spawn("bottled_water");
                if (g != null && rest.Trim() == "rust")
                {
                    WaterHelper.FillWithRustWater(g);
                }
                else if (g != null)
                {
                    WaterHelper.FillWithBaseWater(g);
                }

                ItemFeature f = g != null ? g.FindItemFeatureByCategory("CATEGORY_WATER_PURITY") : null;
                if (f == null)
                {
                    return "no water purity feature on " + rest;
                }

                f.fakeCondition = ItemConditionList.conditionWaterPurity[1];
                f.SetExposed(false);
                WaterFeatureHelper.OnWaterLabelUpdated(f, 1);
                PlayerStore.Instance.AddDirectSellingItemToTable(g, true);
                StoreClient at = PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
                string why = at == null ? "nobody at the counter" : "can expose " + at.CanClientExposeAnyFeature(g) + ", this feature " + at.CanClientExposeThisFeature(f) + ", capacity set " + (at.canClientExposeFeature != null) + ", cheaper " + f.IsRealFeatureCheaper() + ", exposable " + f.isExposable + ", exposed " + f.IsExposed();
                if (at != null)
                {
                    at.OnItemPlaced(g);
                }

                return why + "; " + g.identifier + ": real " + f.GetBaseRealDisplay() + ", label " + f.GetBaseFakeDisplay() + ", match " + f.IsFeatureMatch() + ", exposes " + f.WillClientExposeFeature();
            }
            case "morguenow":
            {
                // morguenow: every pending autopsy reports tomorrow morning.
                int n = 0;
                foreach (Person q in People.State.All.Values)
                {
                    if (MorgueHold.IsPending(q))
                    {
                        if (q.AugMorgue && q.AugTruthDay >= 0) q.AugTruthDay = People.Today() + 1;
                        if (q.MorgueDay >= 0) q.MorgueDay = People.Today() + 1;
                        n++;
                    }
                }

                return n + " autopsies report tomorrow; confiscation record kills " + string.Join(",", Confiscation.State.Kills) + ", times taken " + Confiscation.State.TimesTaken;
            }
            case "bulletin":
                return Bulletins.Debug(rest);
            case "summary":
            {
                // summary [tab]: open the game's run summary on that tab; summary close
                if (rest == "close")
                {
                    RunSummaryUI.Close();
                    return "closed";
                }

                bool ok = RunSummaryUI.Open("debug", true, () => { }, () => { });
                int tab;
                if (ok && int.TryParse(rest, out tab))
                {
                    HarmonyLib.AccessTools.Method(typeof(RunSummaryUI), "SelectPage").Invoke(null, new object[] { tab });
                }

                return ok ? "run summary open" : "run summary can't open";
            }
            case "take":
            {
                // take <name>: that person was taken over three days ago and comes in next.
                bool scanned = rest.EndsWith(" scanned");
                string who = scanned ? rest.Substring(0, rest.Length - 8) : rest;
                Person p = People.State.All.Values.FirstOrDefault(q => q.Name != null && q.Name.StartsWith(who, StringComparison.OrdinalIgnoreCase) && q.Fate == People.Alive && !q.Unique);
                if (p == null)
                {
                    return "nobody alive named " + rest;
                }

                p.AugDay = People.Today() - 3;
                StoreClient b = FakeTrade.Bring(p, true);
                if (b != null && scanned)
                {
                    b.isAugScanned = true;
                }

                return p.Name + " is taken" + (b != null ? ", coming in next (aug " + b.isAug + ", ours " + Infection.IsOurs(b) + ")" : ", could not bring them") + "; active " + Infection.Active() + ", scanner " + Infection.OwnsScanner();
            }
            case "scanners":
            {
                List<GameItem> owned = EmporiumEntry.Instance.GetAllOwnedItems();
                List<GameItem> all = new List<GameItem>();
                GraphUtils.CollectAllChildrenType(EmporiumEntry.Instance.invElement, all);
                GraphUtils.CollectAllChildrenType(EmporiumEntry.Instance.backInvinvElement, all);
                return "owned items " + owned.Count + ", owned scanners " + owned.Count(i => i.IsTag("AUG_SCANNER_TAG")) + ", scanners anywhere in inv/back " + all.Count(i => i.identifier == "aug_scanner") + " (tagged " + all.Count(i => i.IsTag("AUG_SCANNER_TAG")) + ")";
            }
            case "rightclick":
                return "right click would " + (GunpointNoBackOutPatch.CanBackOut() ? "lower the gun" : "be ignored");
            case "brokennote":
            {
                GameItem n = DirectoryMaster.Item("tutorial_page", true);
                IntelHelper.InitTutorialPage(n, "fieldmanual_street_title", "fieldmanual_street_body", "fieldmanual_street_signature");
                n.name = "fieldmanual_street_title";
                PlayerStore.Instance.AddDirectSellingItemToTable(n, true, false, false, 0);
                return "planted a raw-key note";
            }
            case "repairnotes":
            {
                int n = FieldManualRepairPatch.Repair();
                string titles = string.Join(" | ", EmporiumEntry.Instance.GetAllOwnedItems().Where(i => i.identifier == "tutorial_page").Select(i => i.GetTagReadonly("TUTORIAL_PAGE_TITLE").GetString()).ToArray());
                return "repaired " + n + "; notes: " + titles;
            }
            case "line":
            case "sortline":
            {
                StoreClientManager mgr = PlayerStore.Instance.storeClientManager;
                Func<string> show = () => string.Join(" | ", mgr.clientStack.Select(c => c.identifier + ":" + c.clientIntent + (QueueOrder.Movable(c) ? "" : "*")).ToArray());
                string before = show();
                if (verb == "line")
                {
                    return before + "   (* = keeps its place)";
                }

                QueueOrder.Sort(mgr);
                return "before: " + before + "\nafter:  " + show();
            }
            case "printtest":
            {
                GameItem printed = ItemFeatureHelper.SetShabby(DirectoryMaster.Item("small_bottled_water", false));
                GameItem old = DirectoryMaster.Item("small_bottled_water", true);
                old.AddItemFeature(ItemFeatureList.ShabbyFeature());
                PlayerStore.Instance.AddDirectSellingItemToTable(old, true, false, false, 0);
                bool before = ItemFeatureHelper.IsShabby(old);
                int fixedN = PrintedBottleRepairPatch.Repair();
                return "printed bottle shabby: " + ItemFeatureHelper.IsShabby(printed) + "; planted old shabby bottle: " + before + " -> repaired " + fixedN + ", still shabby: " + ItemFeatureHelper.IsShabby(old);
            }
            case "jail":
            {
                // jail <grudge 0|1> <name>: put a living person in holding for 4 days.
                string[] a = rest.Split(new[] { ' ' }, 2);
                Person jp = People.State.All.Values.FirstOrDefault(q => q.Fate != People.Dead && q.Name != null && q.Name.StartsWith(a[1], StringComparison.OrdinalIgnoreCase));
                if (jp == null) return "nobody";
                jp.Fate = People.Jailed;
                jp.ReleaseDay = People.Today() + 4;
                jp.Grudge = a[0] == "1";
                return jp.Name + " jailed, grudge " + jp.Grudge;
            }
            case "addface":
            {
                // addface <creator>: act like a mod that adds a new face to the
                // game's own portrait list, and queue that customer wearing it.
                Func<StoreClient> mk2;
                if (!Creators.TryGetValue(rest.Trim(), out mk2))
                {
                    return "unknown creator";
                }

                const string key = "pp_modded_face1";
                if (!SpriteDict.Instance.spriteDictionary.ContainsKey(key))
                {
                    UnityEngine.Texture2D t = new UnityEngine.Texture2D(64, 64);
                    SpriteDict.Instance.spriteDictionary[key] = UnityEngine.Sprite.Create(t, new UnityEngine.Rect(0, 0, 64, 64), new UnityEngine.Vector2(0.5f, 0.5f));
                }

                StoreClient ac = mk2();
                ac.spriteName = key;
                PlayerStore.Instance.storeClientManager.AddNextClient(ac);
                return "queued " + ac.displayName + ", face " + ac.spriteName + ", mod art " + Faces.ModArt(key) + ", foreign " + People.ForeignFace(ac);
            }
            case "withface":
            {
                // withface <creator> <mcf number>: queue that customer wearing
                // one of the mod's portraits (e.g. withface doctor 0134).
                string[] a = rest.Split(' ');
                Func<StoreClient> mk3;
                if (a.Length < 2 || !Creators.TryGetValue(a[0], out mk3))
                {
                    return "usage: withface <creator> <mcf number>";
                }

                string fk;
                if (!Faces.KeyOf.TryGetValue(a[1], out fk))
                {
                    return "no portrait mcf." + a[1];
                }

                StoreClient wc = mk3();
                wc.spriteName = fk;
                wc.possibleSprites = null;
                PlayerStore.Instance.storeClientManager.AddNextClient(wc);
                return "queued " + wc.displayName + " wearing " + fk + " (mcf." + a[1] + ")";
            }
            case "peoplesim":
            {
                string[] a = rest.Split(' ');
                int d, n;
                return SelfTest.PeopleSim(a.Length > 0 && int.TryParse(a[0], out d) ? d : 100, a.Length > 1 && int.TryParse(a[1], out n) ? n : 8, a.Length < 3 || a[2] != "cruel");
            }
            case "ordersim":
                return SelfTest.OrderSim(100);
            case "ask":
                return AskAround.Debug(rest);
            case "collect":
            {
                string[] ca = rest.Split('|');
                Person cp = People.State.All.Values.FirstOrDefault(q => q.Name == ca[0]);
                if (cp == null) return "nobody called " + ca[0];
                PlayerStore.Instance.storeClientManager.AddNextClient(Favours.Collect(cp, ca.Length > 1 ? ca[1] : null));
                return cp.Name + " comes to collect";
            }
            case "officer":
                PlayerStore.Instance.storeClientManager.AddNextClient(OrderVisits.Officer());
                return "officer queued";
            case "paper":
            {
                Person sp = People.State.All.Values.FirstOrDefault(q => q.Name == rest);
                if (sp == null) return "nobody called " + rest;
                PlayerStore.Instance.storeClientManager.AddNextClient(OrderVisits.Paper(sp));
                return "paper from " + sp.Name;
            }
            case "gossip":
                return Gossip.Debug(rest);
            case "openperson":
            {
                Person op = People.State.All.Values.FirstOrDefault(q => q.Name == rest);
                if (op != null) PeopleNetwork.Open(op.Id);
                return op != null ? "opened " + op.Name : "nobody called " + rest;
            }
            case "word":
                return Referrals.Debug(rest);
            case "facesim":
            {
                int walkins;
                return SelfTest.FaceSim(int.TryParse(rest.Trim(), out walkins) ? walkins : 300);
            }
            case "showface":
            {
                // showface <mcf number> [aug]: put one of the mod's portraits on
                // whoever is at the counter, as the game's own debug panel does.
                string[] a = rest.Split(' ');
                string fk;
                if (!Faces.KeyOf.TryGetValue(a[0], out fk))
                {
                    return "no portrait mcf." + a[0];
                }

                if (a.Length > 1 && a[1] == "aug")
                {
                    fk = Faces.AugKey(fk) ?? fk + " (no taken version)";
                }

                UnityEngine.Sprite sp = SpriteDict.Instance.GetSprite(fk);
                if (sp == null || StoreUIManager.Instance == null || StoreUIManager.Instance.clientGameObject == null)
                {
                    return "nothing to show " + fk + " on";
                }

                StoreUIManager.Instance.clientGameObject.image.sprite = sp;
                return "showing " + fk;
            }
            case "modart":
            {
                // modart: every portrait the mod would treat as another mod's art.
                List<string> keys = SpriteDict.Instance.spriteDictionary.Keys.Where(Faces.ModArt).ToList();
                return keys.Count + " of " + SpriteDict.Instance.spriteDictionary.Count + ": " + string.Join(", ", keys.Take(40).ToArray());
            }
            case "fakeface":
            {
                // fakeface <creator> [mod]: act like a character mod: supply a
                // portrait the game doesn't have, give it to that customer (as
                // that mod's own character with "mod") and queue them.
                string[] a = rest.Split(' ');
                Func<StoreClient> mk;
                if (!Creators.TryGetValue(a[0], out mk))
                {
                    return "unknown creator";
                }

                FakePortraitPatch.Key = "pp_test_portrait";
                StoreClient fc = mk();
                fc.spriteName = FakePortraitPatch.Key;
                fc.possibleSprites = null;
                if (a.Length > 1 && a[1] == "mod")
                {
                    fc.sourceModId = "test.other.mod";
                }

                PlayerStore.Instance.storeClientManager.AddNextClient(fc);
                return "queued " + fc.displayName + " (" + fc.identifier + "), face now " + fc.spriteName + ", supplied " + Faces.Supplied(FakePortraitPatch.Key);
            }
            case "worldevent":
                return WorldEventsState.DebugStart(rest);
            case "grudgetext":
            {
                // grudgetext: every grudge reason on record, as the card and the person put it.
                return string.Join("\n", People.State.All.Values.Where(q => !string.IsNullOrEmpty(q.GrudgeWhy)).Select(q => q.GrudgeWhy).Distinct().Take(25).Select(w => w + "  =>  " + People.WhyText(w, false) + "  /  " + People.WhyText(w, true)).ToArray());
            }
            case "modsettings":
            {
                // modsettings: open this mod's settings window (as Mods -> settings does) and list the section names.
                LoadedMod mod = ModLoader.Mods.Find(m => m.Manifest.ID == Wild.ModId);
                float at;
                GameObject win = GameObject.Find("custom_window_mod_config:" + Wild.ModId);
                if (win != null && float.TryParse(rest, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out at))
                {
                    // modsettings <0-1>: scroll the open window, 1 is the top.
                    win.GetComponentInChildren<UnityEngine.UI.ScrollRect>().verticalNormalizedPosition = at;
                    return "scrolled to " + at;
                }

                ModConfigWindow.Open(mod);
                return "sections: " + string.Join(" | ", ModConfig.For(Wild.ModId).Sections.ToArray());
            }
            case "typing":
                return "typing " + StoreUIManager.Instance.IsTyping() + ", search flag " + SearchTyping.On + ", selected " + (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject != null ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.name : "none");
            case "bubbles":
                // bubbles <n>: act as if the dialogue box had only n choice bubbles (0 = real).
                int.TryParse(rest, out PleaTalk.ForceMax);
                return "choice bubbles: " + PleaTalk.MaxChoices() + " (forced " + PleaTalk.ForceMax + ")";
            case "cash":
            {
                // cash <n>: set the till to n credits.
                int n;
                if (int.TryParse(rest, out n))
                {
                    PlayerStore.Instance.ModCash(n - PlayerStore.Instance.playerCash);
                }

                return "cash " + PlayerStore.Instance.playerCash;
            }
            case "rep":
                return string.Join(", ", PlayerStore.Instance.storeReputations.Select(r => r.factionId.Replace("FACTION_", "") + " " + r.GetReputationExact().ToString("0.#")).ToArray());
            case "crime":
                if (!string.IsNullOrEmpty(rest)) Report.ForceChance = int.Parse(rest);
                return "crime total " + PlayerStore.Instance.secData.crimeAmount.Sum() + ", waiting " + Report.WaitingCount() + ", force " + Report.ForceChance;
            case "sellcontra":
            {
                StoreClient cur = PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
                if (cur == null) return "nobody at the counter";
                GameItem it = DirectoryMaster.Item("bottled_water", true);
                ContrabandHelper.InitContrabandItem(it);
                int before = PlayerStore.Instance.secData.crimeAmount.Sum();
                PlayerStore.Instance.secData.CheckSoldContraband(it, cur);
                return "sold contraband to " + cur.displayName + " (aug " + cur.isAug + "): crime " + before + " -> " + PlayerStore.Instance.secData.crimeAmount.Sum() + ", waiting " + Report.WaitingCount();
            }
            case "witnesses":
                return Witnesses.Debug();
            case "fixertest":
            {
                // fixertest: Fixers 3 on, 700 of Operating without a License, and
                // the person at the counter as the witness to two crimes.
                foreach (string id in new[] { "WILD_FIXER", "WILD_FIXER2", "WILD_FIXER3" })
                {
                    NetworkUpgrade u;
                    if (PlayerStore.Instance.networkUpgrade.TryGetValue(id, out u) && !u.IsUnlocked()) u.Unlock();
                }

                StoreService fx = StoreService.GetWildFixerService();
                if (fx != null) fx.isUsing = true;
                SecData sec = PlayerStore.Instance.secData;
                sec.CommitCrime("OPERATING_WITHOUT_LICENSE", 700);
                StoreClient wc = PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
                Person wp = People.Of(wc);
                if (wp != null)
                {
                    sec.CommitCrime("MANSLAUGHTER", 300);
                    sec.CommitCrime("FENCING", 200);
                    Witnesses.Add(wp, "MANSLAUGHTER", 300);
                    Witnesses.Add(wp, "FENCING", 200);
                }

                return "tier " + NetworkUpgrade.GetWildFixerTier() + ", service " + (fx != null && fx.isUsing) + ", witness " + (wp != null ? wp.Name : "none") + "; " + string.Join(", ", sec.crimeTypes.Select((t, i) => t + " " + sec.crimeAmount[i]).Where(x => !x.EndsWith(" 0")).ToArray());
            }
            case "crimes":
            {
                SecData sec = PlayerStore.Instance.secData;
                return "total " + sec.GetTotalCrimeValue() + ": " + string.Join(", ", sec.crimeTypes.Select((t, i) => t + " " + sec.crimeAmount[i]).Where(x => !x.EndsWith(" 0")).ToArray()) + "\n" + Witnesses.Debug();
            }
            case "fixer":
            {
                int before = PlayerStore.Instance.secData.GetTotalCrimeValue();
                PlayerStore.Instance.secData.OnFixerUsed();
                return "record " + before + " -> " + PlayerStore.Instance.secData.GetTotalCrimeValue() + "; " + Witnesses.Debug();
            }
            case "breakin":
                return BreakIn.Debug(rest);
            case "sellout":
                return SellOut.Debug(rest);
            case "barterval":
            {
                StoreClient cur = PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
                if (cur == null) return "nobody at the counter";
                var sb = new System.Text.StringBuilder("start " + cur.wholesaleDiscount + "%");
                foreach (string v in rest.Split(','))
                {
                    Barter.Credit(cur, int.Parse(v));
                    sb.Append(" | +" + v + " -> " + cur.wholesaleDiscount + "%");
                }

                return sb.ToString();
            }
            case "sentencewarn":
            {
                // sentencewarn: forget the band already warned about and warn again.
                Confiscation.State.SentenceBand = 0;
                int before = PlayerStore.Instance.nightLogs.Count;
                Gunpoint.SentenceWarning();
                return "band " + Confiscation.State.SentenceBand + " | " + string.Join(" / ", PlayerStore.Instance.nightLogs.Skip(before).ToArray());
            }
            case "wreck":
            {
                // wreck butcher | wreck <FACTION_ID>: the storefront wrecked by that cause.
                PlayerStore st = PlayerStore.Instance;
                st.isVandalized = true;
                st.daySinceLastVandalism = 0;
                if (rest == "butcher")
                {
                    st.storeClientData.isButcherVandalismDone = true;
                    st.storeClientData.butcherVandalismMorningDay = People.Today();
                }
                else
                {
                    Wreck.Record("faction:" + rest);
                }

                string w;
                return "wrecked; cause " + Wreck.Cause(out w) + " (" + w + ")";
            }
            case "record":
            {
                // record: open the Security record and print what it shows.
                RecordUIManager.Instance.OpenUI();
                RecordUIManager r = RecordUIManager.Instance;
                return r.suspectedCrimeTMP.text + "\nofficer " + r.officerNameTMP.text + " | sentence " + r.projectSentanceTMP.text + " | file total " + PlayerStore.Instance.secData.GetTotalCrimeValue();
            }
            case "reportui":
            {
                // reportui: the Nightly Report's lines: size, and whether they scroll.
                StartOfDayUIManager m = StartOfDayUIManager.Instance;
                RectTransform content = m.contentGroupObject.GetComponent<RectTransform>();
                UnityEngine.UI.ScrollRect sr = content.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                List<string> sizes = new List<string>();
                foreach (TMPro.TextMeshProUGUI t in m.contentGroupObject.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)) sizes.Add(t.fontSize.ToString("0.#") + (t.enableAutoSizing ? "a" : "") + "[" + t.fontSizeMin + "-" + t.fontSizeMax + "]");
                return "lines " + sizes.Count + " sizes " + string.Join(",", sizes.ToArray()) + " | content h " + content.rect.height.ToString("0") + " w " + content.rect.width.ToString("0")
                    + (sr != null ? " | viewport h " + sr.viewport.rect.height.ToString("0") + " w " + sr.viewport.rect.width.ToString("0") + " pos " + sr.verticalNormalizedPosition.ToString("0.00") : " | no scroll") + " | parent " + content.parent.name + " < " + content.parent.parent.name + " | prefab " + m.startOfDayTMPPrefab.GetComponent<TMPro.TextMeshProUGUI>().fontSize + "[" + m.startOfDayTMPPrefab.GetComponent<TMPro.TextMeshProUGUI>().fontSizeMax + "] auto " + m.startOfDayTMPPrefab.GetComponent<TMPro.TextMeshProUGUI>().enableAutoSizing + " | attractiveness " + AdvCalendarUIManager.Instance.storeAttractivenessTMP.fontSize;
            }
            case "modof":
            {
                // modof: which mod the mod thinks made a game-built customer (should be none).
                StoreClient u = StoreClientUniqueList.CreateEleanorUncle();
                return u.identifier + " '" + u.displayName + "' sprite " + u.spriteName + " faces " + (u.possibleSprites == null ? -1 : u.possibleSprites.Count) + " -> " + (ModClients.Of(u) ?? "game") + " | " + ModClients.Trace();
            }
            case "srctag":
            {
                StoreClient cur = PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
                if (cur == null) return "nobody at the counter";
                string keep = cur.sourceModId;
                cur.sourceModId = rest == "other" ? "someone.else" : "local.silent.moreconsequences";
                ModSourceHelper.RecordClientSource(cur);
                cur.sourceModId = keep;
                return "recorded for " + cur.sourceModId + "; check recorder";
            }
            case "reportchance":
            {
                StoreClient courier = StoreClientListSupplier.CreateCourrierChem();
                GameItem chem = DirectoryMaster.Item(string.IsNullOrEmpty(rest) ? "chem_precursor" : rest, true);
                return "courier " + courier.identifier + " (" + courier.clientFaction + ") chance " + Report.Chance(courier, chem) + "; item " + (chem != null ? chem.identifier : "null");
            }
            case "bm":
                return BlackmailStory.DebugCmd(rest);
            case "printerwin":
            {
                GameItem pr = DebugItems.Give("bottle_printer");
                if (pr == null) return "no printer";
                GameItem fil = DebugItems.Give("printer_plastic");
                GameGridInventory bx = FilamentBox.Box(pr);
                if (bx != null && fil != null) GraphUtils.TryAcceptAll(bx, fil);
                pr.contentWindow.SetTitle(pr.GetDisplayName(true));
                pr.contentWindow.Show();
                return "opened; box " + (bx != null ? bx.childItems.Count : -1) + ", total " + BottleFilament.Total(pr);
            }
            case "spoolfit":
            {
                GameItem pr = DirectoryMaster.Item("bottle_printer", true);
                GameItem sp = MaterialCompactorHelper.CreateCompactedFull("filament_spool");
                GameGridInventory bx = FilamentBox.Box(pr);
                bool before = bx != null && GraphUtils.CanAccept(bx, sp);
                GeneralHelper.SetItemOwned(sp, true);
                GameItem pl = DirectoryMaster.Item("printer_plastic", true);
                return "spool units " + BottleFilament.UnitsIn(sp) + ", shape " + sp.shape.width + "x" + sp.shape.height + ", fits box unowned " + before + ", owned " + (bx != null && GraphUtils.CanAccept(bx, sp))
                    + "; plastic shape " + pl.shape.width + "x" + pl.shape.height + ", fits " + (bx != null && GraphUtils.CanAccept(bx, pl));
            }
            case "bribe":
                if (!string.IsNullOrEmpty(rest)) PlayerStore.Instance.storeClientData.businessPermitBribeAmount = int.Parse(rest);
                return "bribe owed " + PlayerStore.Instance.storeClientData.businessPermitBribeAmount + ", state " + PlayerStore.Instance.storeClientData.businessPermitOfficialState + ", clerk bribes " + Clerk.State.Bribes + ", crime " + PlayerStore.Instance.secData.crimeAmount.Sum();
            case "exchangetest":
            {
                for (int i = 0; i < 3; i++) { try { GraphUtils.TryAcceptAll(EmporiumEntry.Instance.trashcanInvElement, DirectoryMaster.Item("water_filter", true)); } catch (Exception) { } }
                bool before = PlayerStore.Instance.exchangeManager.isExchangeUnlocked;
                if (rest == "unlock") PlayerStore.Instance.exchangeManager.isExchangeUnlocked = true;
                string r = "unlocked " + before + "->" + PlayerStore.Instance.exchangeManager.isExchangeUnlocked + ", distrusted " + StoreReputation.IsPerkUnlocked("BM_DISTRUSTED") + ", blocked " + ExchangeWarning.Blocked() + ", trash items " + EmporiumEntry.Instance.trashcanInvElement.childItems.Count + ", would trade " + ExchangeWarning.TrashHasTrade();
                ExchangeWarning.OnShutterClosed();
                return r;
            }
            case "bottletest2":
                return BottleFilamentDebug.Run2();
            case "bottletest":
                return BottleFilamentDebug.Run();
            case "loc":
                return ModHelper.GetLocalized(ModId, rest);
            case "sellchem":
                return rest + " batches: " + string.Join(" ", Enumerable.Range(0, 8).Select(i => ((int)Math.Round(ChemicalProductHelper.GetPurity(DirectoryMaster.Item(rest, false)))).ToString()).ToArray());
            case "marks":
            {
                // marks <ll|bm|rev|sec|any|blood|clear>: what the shop's walls show.
                PlayerStore ps = PlayerStore.Instance;
                if (rest == "blood")
                {
                    ShopMarks.Shot();
                }
                else if (rest == "clean")
                {
                    StoreService j = StoreService.GetJanitorialService();
                    j.isUsing = true;
                    ps.HandleJanitorial();
                }
                else if (rest == "clear")
                {
                    ps.isVandalized = false;
                    People.State.BloodDay = -100;
                }
                else if (rest.Length > 0)
                {
                    ps.isVandalized = true;
                    string f = rest == "ll" ? StoreClient.FACTION_LOWER : rest == "bm" ? StoreClient.FACTION_CRIME : rest == "rev" ? "FACTION_REVOLUTION" : rest == "sec" ? StoreClient.FACTION_SECURITY : "FACTION_NONE";
                    Wreck.Record("faction:" + f);
                }

                ShopMarks.Refresh();
                return "wall " + ShopMarks.Showing(ShopMarks.WallSlot)?.Id + ", counter " + ShopMarks.Showing(ShopMarks.CounterSlot)?.Id + ", notice " + ShopMarks.Showing(ShopMarks.NoticeSlot)?.Id + ", evidence " + Confiscation.Investigation();
            }
            case "xmasdonate":
            {
                // xmasdonate <value> [fake]: Santa's drive finishes with that much given, optionally a mislabelled bottle among it.
                string[] a = rest.Split(' ');
                XmasHelper.OnSantaArrived();
                if (a.Length > 1 && a[1] == "fake")
                {
                    GameItem g = ItemSpawner.Spawn("bottled_water");
                    WaterHelper.FillWithRustWater(g);
                    ItemFeature f = g.FindItemFeatureByCategory("CATEGORY_WATER_PURITY");
                    f.fakeCondition = ItemConditionList.conditionWaterPurity[1];
                    f.SetExposed(false);
                    XmasHelper.TakeDonation(g);
                }

                XmasHelper.OnSantaDonationsFinished(int.Parse(a[0]));
                return "given " + People.State.XmasGiven + ", fakes " + People.State.XmasFakes + ", day " + People.State.XmasDay + "; LL rep " + StoreReputation.GetLLReputation();
            }
            case "tabsui":
            {
                Transform g = AdvCalendarUIManager.Instance.statusButton.transform.parent;
                RectTransform gr = (RectTransform)g;
                string r = g.name + " rect " + gr.rect + " pos " + gr.anchoredPosition + " comps " + string.Join(",", g.GetComponents<Component>().Select(x => x.GetType().Name).ToArray());
                UnityEngine.UI.HorizontalLayoutGroup h = g.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                if (h != null) r += " | spacing " + h.spacing + " ctrlW " + h.childControlWidth + " expW " + h.childForceExpandWidth + " pad " + h.padding;
                foreach (Transform c in g)
                {
                    RectTransform cr = (RectTransform)c;
                    UnityEngine.UI.LayoutElement le = c.GetComponent<UnityEngine.UI.LayoutElement>();
                    r += " | " + c.name + (c.gameObject.activeSelf ? "" : "(off)") + " " + cr.anchoredPosition + " " + cr.rect.size + (le != null ? " le " + le.preferredWidth + "/" + le.minWidth : "");
                }

                return r;
            }
            case "xmasdeco":
                return "unlocked " + StoreDecorationHelper.UnlockTheme(StoreDecorationHelper.THEME_XMAS);
            case "holidaytalk":
            {
                Person hp = People.State.All.Values.FirstOrDefault(q => q.Fate == People.Alive && q.Faction == StoreClient.FACTION_LOWER && !q.Unique);
                return string.Join(" | ", Holiday.Talk(hp).Select(kv => kv.Key + ": " + kv.Value[0]).ToArray()) + " (season " + XmasHelper.IsSeason() + ")";
            }
            case "breachtest":
            {
                // breachtest: an untested bottle sold to a Security officer under the water order.
                Bulletins.Debug("water_tested");
                GameItem w = ItemSpawner.Spawn("bottled_water");
                WaterHelper.FillWithBaseWater(w);
                Bulletins.OnSold(w, StoreClientListSecurity.CreateSecurityOfficer());
                return Bulletins.Debug(null);
            }
            case "aquascan":
            {
                // aquascan: a fresh bottle on the counter, before and after an AquaScan reading.
                GameItem w = ItemSpawner.Spawn("bottled_water");
                WaterHelper.FillWithBaseWater(w);
                PlayerStore.Instance.AddDirectSellingItemToTable(w, true);
                string before = Bulletins.DebugWater(w);
                WaterHelper.SetLastScanResult(w);
                return "before: " + before + " || after: " + Bulletins.DebugWater(w);
            }
            case "slips":
            {
                // slips: every slip the store holds, with where it is.
                EmporiumEntry e = EmporiumEntry.Instance;
                return string.Join(" | ", e.GetAllItems().Where(g => g != null && g.identifier == "slip").Select(g =>
                    (e.frontInvinvElement.childItems.Contains(g) ? "counter" : "elsewhere") + ": " + (g.IsTag("SLIP_TITLE") ? g.GetTagReadonly("SLIP_TITLE").GetString() : "?") + " / "
                    + (g.IsTag("SLIP_BODY") ? g.GetTagReadonly("SLIP_BODY").GetString().Replace("\n", " ").Substring(0, Math.Min(90, g.GetTagReadonly("SLIP_BODY").GetString().Length)) : "")).ToArray());
            }
            case "oldslips":
            {
                // oldslips: yesterday's bulletin left in the inventory, and yesterday's joined papers on the counter; then the morning clean-up.
                int y = People.Today() - 1;
                string bul = Tr.T("By order of Station Security, for today only:") + "\n\n" + Tr.T("All water sold must be tested today.") + "\n\n" + Tr.T("Breaches go on your file.");
                GameItem a = ModHelper.SpawnItem("slip");
                a.ModifyTag("SLIP_TITLE", x => x.Enable().SetString(Tr.T("Security bulletin")), false);
                a.ModifyTag("SLIP_BODY", x => x.Enable().SetString(Slip.DayLabel(y) + "\n\n" + bul), false);
                GraphUtils.TryAcceptAll(EmporiumEntry.Instance.invElement, a);
                GameItem b = ModHelper.SpawnItem("slip");
                b.ModifyTag("SLIP_TITLE", x => x.Enable().SetString(Tr.T("Today's papers")), false);
                b.ModifyTag("SLIP_BODY", x => x.Enable().SetString(Slip.DayLabel(y) + "\n\n" + Tr.T("Security bulletin").ToUpperInvariant() + "\n" + bul + "\n\nDEBT RECOVERED\nSecurity recovered 40₵ from Someone. Added to your account."), false);
                PlayerStore.Instance.AddDirectSellingItemToTable(b, true);
                string before = Run("slips", null);
                int gone = Slip.RemoveOld(Tr.T("Security bulletin"), Tr.T("By order of Station Security, for today only:"));
                return "before: " + before + " || removed/trimmed " + gone + " || after: " + Run("slips", null);
            }
            case "gamever":
                return string.Join(", ", ModLoader.Mods.Where(m => m.Manifest.ID == ModId).SelectMany(m => m.Manifest.GameVersions).Select(ModGameVersion.Describe).ToArray()) + "; warning " + ModLoader.Mods.Where(m => m.Manifest.ID == ModId).Select(m => ModGameVersion.NeedsWarning(m.Manifest.GameVersions)).FirstOrDefault();
            case "aid":
                return string.Join(" | ", Aftermath.State.Aid.Select(kv => kv.Key + ": given " + kv.Value.Given + ", paid " + kv.Value.Paid + ", extra " + kv.Value.Extra + ", acted " + kv.Value.Acted + ", full price " + kv.Value.FullPrice()).ToArray());
            case "savenow":
                return AutosaveHelper.BeginManualSave() ?? "saving";
            case "purity":
                return string.Join(", ", EmporiumEntry.Instance.frontInvinvElement.childItems.Where(i => i != null).Select(i => i.identifier + " " + (int)Math.Round(ChemicalProductHelper.GetPurity(i))).ToArray()) + " | " + SellerBatches.Describe();
            case "gameloc":
                return string.Join(" | ", rest.Split(' ').Select(k => k + "=" + LocHelper.GetLocalizedDialogue(k)).ToArray());
            case "teach":
                FieldManualHelper.Teach(rest, "debug: " + rest);
                return "taught " + rest;
            case "canshoot":
                return "shotgun: " + (new Shotgun().CanPickup() ? "yes" : "no") + " (" + (PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint().identifier : "nobody") + ")";
            case "people":
                return PeopleDump(rest);
            case "night":
                return NightLog();
            case "report":
                PlayerStore.Instance.OnCustomerReported();
                return "reported; " + State();
            case "sectip":
                return StoreSecButton.Instance.GetTooltip();
            case "secslip":
            {
                // secslip: open the last report slip left on the counter.
                GameItem last = EmporiumEntry.Instance.frontInvinvElement.childItems.LastOrDefault(i => i != null && i.identifier == "sec_slip");
                if (last == null) return "no report slip";
                PaperUIManager.Instance.OpenCard("sec_slip", last);
                return "opened";
            }
            case "dismiss":
                PlayerStore.Instance.DismissCurrentClient(true);
                return "dismissed";
            case "advance":
            {
                int times = 1;
                int.TryParse(rest, out times);
                for (int i = 0; i < Math.Max(1, times); i++)
                {
                    DialogUIManager.Instance.OnAdvancePressed();
                }

                return DialogNow();
            }
            case "choose":
                DialogUIManager.Instance.SelectChoice(int.Parse(rest));
                return DialogNow();
            case "choices":
            {
                Dialogue d = DialogUIManager.Instance.GetCurrentDialog();
                StringBuilder sb = new StringBuilder();
                for (Dialogue cur = d; cur != null; cur = cur.nextDialogue)
                {
                    if (cur.choices != null && cur.choices.Count > 0)
                    {
                        for (int i = 0; i < cur.choices.Count; i++)
                        {
                            GameItem it = cur.choices[i].Item1;
                            sb.AppendLine(i + ": " + (it != null ? it.GetDisplayName() : "?") + (cur.choices[i].Item2 != null ? " -> " + cur.choices[i].Item2.plainText : ""));
                        }

                        break;
                    }
                }

                return sb.Length == 0 ? "no choices ahead" : sb.ToString();
            }
            case "recorder":
            {
                int n = 25;
                int.TryParse(rest, out n);
                string[] lines = PlayerStore.Instance.dialogHistory.ToArray();
                return string.Join("\n", lines.Skip(Math.Max(0, lines.Length - n)).ToArray());
            }
            case "mainmenu":
            {
                // mainmenu: leave to the main menu the way the escape menu does.
                EscapeUIManager esc = UnityEngine.Object.FindObjectOfType<EscapeUIManager>(true);
                if (esc == null)
                {
                    return "no escape menu";
                }

                esc.OnMainMenu();
                return "leaving to the main menu";
            }
            case "screenshot":
                pump.PendingShot = string.IsNullOrEmpty(rest) ? "now" : rest;
                return "capturing shot_" + (string.IsNullOrEmpty(rest) ? "now" : rest) + ".png at the end of this frame";
            default:
                string traded = DebugTrade.Run(verb, rest);
                if (traded != null)
                {
                    return traded;
                }

                return DebugTrade.Help + "\ncommands: ping | selftest | speed <n> | state | dialog | advance [n] | choices | choose <i> | recorder [n] | ui [filter] | click <text or /path> | queue <" + string.Join("|", Creators.Keys.ToArray()) + "> | people [name] | night | screenshot <name>";
        }
    }

    private static string State()
    {
        PlayerStore s = PlayerStore.Instance;
        if (s == null)
        {
            return "no game loaded";
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("day " + (StoreStation.Instance != null ? StoreStation.Instance.dayCounter : -1) + ", cash " + s.playerCash + ", wild favor " + s.wildFavor + ", people " + People.State.All.Count + ", aug presence " + s.augPresence);
        StoreClient cur = s.currentClientInstance != null ? s.currentClientInstance.GetClientBlueprint() : null;
        if (cur != null)
        {
            Person p = People.Of(cur);
            sb.AppendLine("at the counter: " + cur.displayName + " (" + cur.identifier + ", " + cur.clientIntent + (cur.isAug ? ", AUG" + (Infection.IsOurs(cur) ? " from the infection" : "") : "") + ")" + (p != null ? " = " + People.Describe(p) + ", " + People.Standing(p) + ", trust " + p.GoodTrades : ""));
        }

        if (s.storeClientManager != null && s.storeClientManager.clientStack != null)
        {
            sb.AppendLine("queue (" + s.storeClientManager.clientStack.Count + "):");
            foreach (StoreClient c in s.storeClientManager.clientStack)
            {
                if (c != null)
                {
                    sb.AppendLine("  " + c.displayName + " (" + c.identifier + ")");
                }
            }
        }

        return sb.ToString();
    }

    private static readonly List<string> Times = new List<string>();
    private static bool _timing;

    private static string LineTimes(string rest)
    {
        if (rest == "game" || rest == "mod")
        {
            ReadingTime.DebugOff = rest == "game";
        }

        _timing = true;
        string all = string.Join("\n", Times.ToArray());
        Times.Clear();
        return "timing (" + (ReadingTime.DebugOff ? "game" : "mod") + ")\n" + all;
    }

    private static string _line;
    private static float _since;

    public static void TimeLine()
    {
        if (!_timing)
        {
            return;
        }

        DialogUIManager ui = DialogUIManager.Instance;
        TextBubble b = ui == null ? null : new[] { ui.clientBubble, ui.playerBubble, ui.secBubble }.FirstOrDefault(x => x != null && x.gameObject.activeInHierarchy);
        string now = b != null ? b.textfield.text : null;
        if (now == _line)
        {
            return;
        }

        if (!string.IsNullOrEmpty(_line))
        {
            Times.Add((Time.time - _since).ToString("0.0") + "s " + _line.Length + " letters: " + _line);
        }

        _line = now;
        _since = Time.time;
    }

    private static string DialogNow()
    {
        Dialogue d = DialogUIManager.Instance != null ? DialogUIManager.Instance.GetCurrentDialog() : null;
        if (d == null)
        {
            return "no dialog";
        }

        StringBuilder sb = new StringBuilder();
        int n = 0;
        for (Dialogue cur = d; cur != null && n < 40; cur = cur.nextDialogue, n++)
        {
            sb.AppendLine(cur.title + ": " + cur.plainText + (cur.choices != null && cur.choices.Count > 0 ? "  [" + cur.choices.Count + " choices]" : ""));
        }

        return sb.ToString();
    }

    // Ordinary customers, for the simulations.
    public static readonly string[] WalkIns =
    { "foodseller", "medseller", "spacer", "farmer", "thief", "rebel", "infodealer", "miner", "lover", "hungry", "augmed", "augmat",
            "surplusdealer", "doctor", "waterbuyer", "thirsty", "stamp", "blackmarket", "inventor", "iceminer", "nurse", "nurse2", "clinicnurse", "ulchef" };

    private static readonly Dictionary<string, Func<StoreClient>> Creators = new Dictionary<string, Func<StoreClient>>
    {
        { "officer", StoreClientListSecurity.CreateSecurityOfficer },
        { "board", StoreClientListStory.CreateStoryAppraisalBoard },
        { "board2", StoreClientListStory.CreateStoryAppraisalBoard2 },
        { "promo", StoreClientListAppraisal.CreatePromotionOffer },
        { "volunteer", StoreClientListEvent.CreateClinicVolunteerClient },
        { "manifesto", StoreClientListUnused.CreateRevManifesto },
        { "foodseller", StoreClientListSupplier.CreateScavFoodSeller },
        { "wanted3", StoreClientListWanted.CreateWanted3 },
        { "medseller", StoreClientListSupplier.CreateScavMedSeller },
        { "spacer", StoreClientList.CreateSpacerClientFood },
        { "farmer", StoreClientList.CreateFarmerClientStandard },
        { "thief", StoreClientList.CreateThief },
        { "rebel", StoreClientListRev.CreateRevolutionaryBuyer },
        { "sickchild", StoreClientListTier.CreateSickChildCaretaker },
        { "infodealer", StoreClientListInformation.CreateShadyCustomer },
        { "miner", StoreClientList.CreateMiner },
        { "chemist", StoreClientList.CreateLowerLevelChemist },
        { "pharmacist", StoreClientList.CreateRareLowerLevelChemist },
        { "lover", StoreClientListMinor.CreateLover },
        { "addict", StoreClientListTierSubstance.CreateDesperateAddict },
        { "hungry", StoreClientListTier.CreateHungrySpacer },
        { "augmed", () => StoreClientList.CreateAugMed() },
        { "augmat", () => StoreClientList.CreateAugMaterial() },
        { "santa", StoreClientUniqueList.CreateGeorgioSanta },
        { "secbuyer", StoreClientList.CreateSecRequisitionOfficer },
        { "surplusdealer", StoreClientListSurplus.CreateSubstanceSurplusClient },
        { "augdoctor", () => { StoreClient d = StoreClientListTier.CreateLowLevelDoctor(); AugHelper.MakeDisguisedAug(d, 3); return d; } },
        { "augseller", () => { StoreClient d = StoreClientListSupplier.CreateScavMedSeller(); AugHelper.MakeDisguisedAug(d, 2); return d; } },
        { "doctor", StoreClientListTier.CreateLowLevelDoctor },
        { "nurse", StoreClientListMinor.CreateNurse1 },
        { "nurse2", StoreClientListMinor.CreateNurse2 },
        { "clinicnurse", StoreClientListTier.CreateClinicNurse },
        { "ulchef", StoreClientListTier.CreateUpperPrivateChef },
        { "chengref", StoreClientUniqueList.GrandpaChengReferral },
        { "waterbuyer", StoreClientListEvent.CreateGenericWaterBuyer },
        { "modchar", () =>
            {
                // Another mod's character that doesn't tag its clients (like Gunsmith's Vex).
                StoreClient c = new StoreClient();
                c.identifier = "testmod.vex";
                c.displayName = "Vex";
                c.spriteName = "maleLower3";
                StoreClientFactionSetup.InitLowerLevelCitizen(c);
                c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
                c.mainDialogue.SetText(c.displayName, "Just passing through.");
                c.AddBasicDialog();
                c.CompleteClientCreation();
                return c;
            } },
        { "cartelintro", StoreClientListCartel.CreateCartelIntro },
        { "cartelweekly", StoreClientListCartel.CreateCartelHandlerWeekly },
        { "cartelcheckin", StoreClientListCartel.CreateCartelHandlerCheckin },
        { "dealer", StoreClientListCartel.CreateDealer },
        { "thirsty", StoreClientListTier.CreateThirstySpacer },
        { "wounded", StoreClientListMinor.CreateWounded },
        { "stamp", StoreClientList.CreateStampSeller },
        { "foodbank", StoreClientList.CreateFoodBankBuyer },
        { "blackmarket", StoreClientList.CreateCriminalBuyerThief },
        { "inventor", StoreClientListTier.CreateLowerInventor },
        { "billy", () => BillyStory.Own(StoreClientListUnused.CreateBilly1) },
        { "billystory", BillyStory.Make },
        { "sarge", StoreClientListStory.CreateOffDutyOfficerBeer },
        { "leroy", StoreClientListWanted.CreateWanted9 },
        { "docks", () => NightShift.Queue("docks") },
        { "leroyreturn", () => NightShift.Queue("leroyreturn") },
        { "leroycadet", () => NightShift.Queue("leroycadet") },
        { "daughter", BillyStory.Daughter },
        { "chengstory", ChengStory.Make },
        { "nellis", StoreClientUniqueList.Nellis2 },
        { "serpicoend", () => SerpicoStoryline.DebugConclusion(3) },
        { "iceminer", StoreClientListEvent.CreateIceMiner },
        { "pharmacourier", StoreClientListSupplier.CreateCourrierPharmaFree },
        { "greytide", StoreClientListUnused.CreateTrailerGreytide },
        { "permit", StoreClientList.CreateBusinessPermit },
        { "lottery", StoreClientList.CreateLotteryRep },
        { "blackmailer", StoreClientListSpec.CreateBlackmailer },
        { "blackmailintro", StoreClientListSpec.CreateBlackmailerIntro },
        { "bminformant", BlackmailStory.Informant },
        { "bmbrother", BlackmailStory.BrotherVisit },
        { "georgioletter", () => { foreach (Person g in People.State.All.Values) { if (g.Name != null && g.Name.StartsWith("Georgio")) g.GoodTrades = 8; } return SerpicoStoryline.DebugGeorgioLetter(); } },
        { "baileyfollowup", WantedDepthHelper.CreateBaileyFollowUp },
        { "juan", StoreClientListWanted.CreateWanted7 },
        { "gunofficer", Confiscation.ReturnOfficer }
    };

    internal static StoreClient Make(string what)
    {
        return Creators[what]();
    }

    private static string Queue(string what)
    {
        Func<StoreClient> make;
        if (what.StartsWith("as "))
        {
            // queue as <name>: bring that known person back to the front of the line.
            string name = what.Substring(3).Trim();
            Person p = People.State.All.Values.FirstOrDefault(q => q.Name != null && q.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase) && q.Fate == People.Alive);
            StoreClient b = FakeTrade.Bring(p, true);
            return b == null ? "can't bring '" + name + "'" : (PlayerStore.Instance.storeClientManager.clientStack.Contains(b) ? "queued next: " : "kept out: ") + b.displayName + " (" + b.identifier + ")";
        }

        if (!Creators.TryGetValue(what, out make))
        {
            return "unknown; one of: " + string.Join(", ", Creators.Keys.ToArray());
        }

        StoreClient c = make();
        PlayerStore.Instance.storeClientManager.AddNextClient(c);
        bool inQueue = PlayerStore.Instance.storeClientManager.clientStack.Contains(c);
        return (inQueue ? "queued next: " : "kept out: ") + c.displayName + " (" + c.identifier + ")" + (inQueue ? "" : ", because " + (People.LastRefusal ?? "the game refused it"));
    }

    private static string PeopleDump(string name)
    {
        IEnumerable<Person> all = People.State.All.Values;
        if (!string.IsNullOrEmpty(name))
        {
            all = all.Where(p => p.Name != null && p.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        StringBuilder sb = new StringBuilder();
        foreach (Person p in all.Take(80))
        {
            sb.AppendLine(People.Describe(p) + " | " + p.Sprite + " | visits " + p.Visits + " trust " + p.GoodTrades + " (" + Math.Round(p.TrustXp, 2) + ") | " + People.Standing(p) + " | fate " + p.Fate + (p.AugDay >= 0 ? " | TAKEN day " + p.AugDay : "") + (p.FakeCount > 0 ? " | fakes " + p.FakeCount + " owes " + p.FakeDebt + (p.FakeDenied ? " DENIED" : "") : "") + (p.TabDebt > 0 ? " | tab " + p.TabDebt + " due " + p.TabDueDay + " misses " + p.TabMisses : "") + (p.ConDay >= 0 ? " | conned day " + p.ConDay : "") + (p.Grudge ? " | GRUDGE" : "") + (!string.IsNullOrEmpty(p.PleaWord) ? " | plea " + p.PleaWord : "") + " | links " + (p.Links != null ? p.Links.Count : 0));
            if (p.Links != null && p.Links.Count > 0 && p.Links.Count < 12)
            {
                sb.AppendLine("   ties: " + string.Join(", ", p.Links.Where(l => l != null && l.To != null && People.State.All.ContainsKey(l.To)).Select(l =>
                {
                    Person q = People.State.All[l.To];
                    string key = Kin.TieKey(p.Id, q.Id);
                    return (Kin.RoleName(l, q) ?? l.Kind) + " " + q.Name + (Kin.Known(p, q) ? " (known)" : People.State.PendingTies.Contains(key) ? " (tomorrow)" : " (unknown)");
                }).ToArray()));
            }
        }

        return sb.Length == 0 ? "nobody" : sb.ToString();
    }

    private static string NightLog()
    {
        PlayerStore s = PlayerStore.Instance;
        return s == null || s.nightLogs == null ? "no game loaded" : string.Join("\n", s.nightLogs.ToArray());
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            p = t.name + "/" + p;
        }

        return "/" + p;
    }

    private static string TextOf(GameObject go)
    {
        StringBuilder sb = new StringBuilder();
        foreach (TMPro.TMP_Text t in go.GetComponentsInChildren<TMPro.TMP_Text>(false))
        {
            if (!string.IsNullOrEmpty(t.text))
            {
                sb.Append(t.text.Replace("\n", " ")).Append(' ');
            }
        }

        return sb.ToString().Trim();
    }

    private static List<GameObject> Clickables()
    {
        List<GameObject> found = new List<GameObject>();
        foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
        {
            if (mb is IPointerClickHandler && mb.isActiveAndEnabled && !found.Contains(mb.gameObject))
            {
                found.Add(mb.gameObject);
            }
        }

        return found;
    }

    private static string ListUi(string filter)
    {
        StringBuilder sb = new StringBuilder();
        List<GameObject> all = Clickables();
        for (int i = 0; i < all.Count; i++)
        {
            GameObject go = all[i];
            string text = TextOf(go);
            string path = PathOf(go.transform);
            if (filter.Length > 0 && path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            sb.AppendLine("#" + i + " " + path + "  \"" + (text.Length > 120 ? text.Substring(0, 120) + "..." : text) + "\"");
        }

        return sb.Length == 0 ? "nothing clickable matches" : sb.ToString();
    }

    private static string Click(string what)
    {
        List<GameObject> all = Clickables();
        GameObject target;
        int index;
        if (what.StartsWith("#") && int.TryParse(what.Substring(1), out index))
        {
            target = index >= 0 && index < all.Count ? all[index] : null;
        }
        else if (what.StartsWith("/"))
        {
            target = all.FirstOrDefault(g => PathOf(g.transform) == what);
        }
        else
        {
            // Exact text first, then the most specific element containing it.
            target = all.FirstOrDefault(g => string.Equals(TextOf(g), what, StringComparison.OrdinalIgnoreCase))
                ?? all.Where(g => TextOf(g).IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(g => TextOf(g).Length).FirstOrDefault();
        }
        if (target == null)
        {
            return "nothing clickable matches '" + what + "'";
        }

        PointerEventData data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
        return "clicked " + PathOf(target.transform) + " \"" + TextOf(target) + "\"";
    }
}

public class DebugChannelPump : MonoBehaviour
{
    private float _next;
    private string _lastId;
    public string PendingShot;

    // Reads the finished frame off the screen and saves it in the data folder.
    private IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
        tex.Apply();
        byte[] png = tex.EncodeToPNG();
        Destroy(tex);
        ModHelper.WriteModDataFileBytes(DebugChannel.ModId, "shot_" + name + ".png", png);
    }

    private void Update()
    {
        DebugChannel.TimeLine();
        if (PendingShot != null)
        {
            string shot = PendingShot;
            PendingShot = null;
            StartCoroutine(Shot(shot));
        }

        if (Time.unscaledTime < _next)
        {
            return;
        }

        _next = Time.unscaledTime + 0.4f;
        try
        {
            if (!ModHelper.ModDataFileExists(DebugChannel.ModId, "debug.on") || !ModHelper.ModDataFileExists(DebugChannel.ModId, "cmd.txt"))
            {
                return;
            }

            string raw = ModHelper.ReadModDataFileText(DebugChannel.ModId, "cmd.txt");
            if (string.IsNullOrEmpty(raw))
            {
                return;
            }

            int nl = raw.IndexOf('\n');
            string id = nl > 0 ? raw.Substring(0, nl).Trim() : raw.Trim();
            if (id == _lastId)
            {
                return;
            }

            _lastId = id;
            string command = nl > 0 ? raw.Substring(nl + 1).Trim() : "ping";
            string result;
            try
            {
                result = DebugChannel.Run(command, this);
            }
            catch (Exception e)
            {
                Exception inner = e;
                while (inner.InnerException != null)
                {
                    inner = inner.InnerException;
                }

                result = "ERROR " + inner.GetType().Name + ": " + inner.Message + "\n" + inner.StackTrace;
            }

            ModHelper.WriteModDataFileText(DebugChannel.ModId, "out.txt", id + "\n" + result);
        }
        catch (Exception)
        {
        }
    }
}

// Debug only (fakeface): answers for one made-up portrait name the way a
// character mod would, with its own picture.
[HarmonyLib.HarmonyPatch(typeof(SpriteDict), "GetSprite")]
public static class FakePortraitPatch
{
    public static string Key;
    private static UnityEngine.Sprite _made;

    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(string key, ref UnityEngine.Sprite __result)
    {
        if (Key == null || key != Key)
        {
            return true;
        }

        if (_made == null)
        {
            UnityEngine.Texture2D t = new UnityEngine.Texture2D(64, 64);
            _made = UnityEngine.Sprite.Create(t, new UnityEngine.Rect(0, 0, 64, 64), new UnityEngine.Vector2(0.5f, 0.5f));
        }

        __result = _made;
        return false;
    }
}
