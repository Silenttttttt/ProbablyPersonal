using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;

// The clerk. The game uses one face ("admin") for both the Appraiser Board
// member and the Trade Board official, so here she is one person with two
// jobs: she sells you a seat on the Appraiser Board, and every week she comes
// back for the business permit, or a "donation" instead of it.
//
//   Bribes        each week you pay her off, next week's ask grows (+20% per
//                 bribe taken, up to double). She gets comfortable.
//   Leverage      once she has taken two or more bribes from you, she is
//                 reportable: press the alarm while she is in the shop and
//                 Security takes her in for extortion. You are paid, your
//                 bribe debt is wiped, and her replacement charges 25% less
//                 for the permit.
//   Violence      she can be shot. Killing a station official costs you badly
//                 with Security and the Upper Levels, brings inspections, and
//                 her replacement charges 50% more and wants bigger bribes.
//   Absence       while she is dead or in holding, neither board sends anyone;
//                 a replacement (new name, new face) arrives after a while.

public sealed class ClerkState
{
    public int Generation;
    public int Fate;          // 0 here, 1 dead, 2 in holding
    public int ReturnDay;
    public int Bribes;
    public int BribeTotal;
    public int LastBribeDay = -1;
    public int PriceMode;     // 0 normal, 1 discounted (she was arrested), 2 hazard (she was killed)
    public int Visits;
    public string Face;       // the current clerk's face (replacements only)
    public int FaceGen = -1;  // which clerk that face belongs to
    public int Postponed;     // times you asked the Appraiser Board to come back later (joining)
    public int PromoPostponed; // same, for the current promotion
}

public static class Clerk
{
    private const string SaveKey = "MoreConsequences.Clerk";
    public static ClerkState State = new ClerkState();

    private static readonly string[] Names = { "Odette Marchetti", "Gideon Halloran", "Priya Szabo", "Lev Okafor", "Marguerite Lund" };

    public static string Name { get { return Names[State.Generation % Names.Length] + (State.Generation >= Names.Length ? " II" : ""); } }

    private static string PersonId { get { return "o:clerk:" + State.Generation; } }

    public static bool IsClerk(StoreClient c)
    {
        if (c == null || string.IsNullOrEmpty(c.identifier))
        {
            return false;
        }

        return c.identifier == "businessPermitOfficial" || c.identifier.StartsWith("appraisalBoard");
    }

    public static bool IsPermitVisit(StoreClient c)
    {
        return c != null && c.identifier == "businessPermitOfficial";
    }

    public static bool Corrupt { get { return State.Bribes >= 2; } }

    public static void Save(Dictionary<string, string> modData)
    {
        modData[SaveKey] = JsonConvert.SerializeObject(State);
    }

    public static void Load(Dictionary<string, string> modData)
    {
        State = new ClerkState();
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            ClerkState restored = JsonConvert.DeserializeObject<ClerkState>(json);
            if (restored != null)
            {
                State = restored;
            }
        }
    }

    public static void Reset()
    {
        State = new ClerkState();
    }

    // Gate for the client queue: nobody from either board while she is gone.
    public static bool Admit(StoreClient c)
    {
        if (!IsClerk(c))
        {
            return true;
        }

        int today = People.Today();
        // Her record died off the counter (older versions let a corridor feud
        // kill her): both boards stopped coming for good. A replacement now.
        Person rec;
        if (State.Fate == 0 && People.State.All.TryGetValue(PersonId, out rec) && rec.Fate != People.Alive)
        {
            State.Fate = rec.Fate == People.Dead ? 1 : 2;
            State.ReturnDay = today;
        }

        if (State.Fate != 0)
        {
            if (today < State.ReturnDay)
            {
                return false;
            }

            State.Fate = 0;
            State.Generation++;
            State.Bribes = 0;
            State.LastBribeDay = -1;
            State.Visits = 0;
            ResetBribeDebt();
            Notice.Log(Tr.T("The Trade Board has a new official on your corridor: ") + Name + Tr.T(". Same uniform, same desk, a new face behind it."), Notice.Neutral);
        }

        State.Visits++;
        return true;
    }

    // Name, shootable, and reportable once she is on the take.
    public static void Dress(StoreClient c)
    {
        // The first clerk wears the game's own "admin" face. Each replacement
        // is a different woman, so she gets her own face (fixed per clerk).
        if (State.Generation > 0 && State.FaceGen == State.Generation && !string.IsNullOrEmpty(State.Face))
        {
            c.spriteName = State.Face;
        }
        else if (State.Generation > 0)
        {
            HashSet<string> taken = new HashSet<string>();
            foreach (Person q in People.State.All.Values)
            {
                if (!string.IsNullOrEmpty(q.Sprite))
                {
                    taken.Add(q.Sprite);
                }
            }

            List<string> all = SpriteDict.GetPool("femaleUpper");
            List<string> pool = all == null ? null : all.FindAll(f => !taken.Contains(f));
            if (pool == null || pool.Count == 0)
            {
                pool = all;
            }

            if (pool != null && pool.Count > 0)
            {
                c.spriteName = pool[(State.Generation * 7) % pool.Count];
                State.Face = c.spriteName;
                State.FaceGen = State.Generation;
            }
        }

        People.Adopt(c, PersonId, Name, "official");
        // The shotgun also refuses anyone who can't be dismissed (the permit
        // visit) unless forced: clearing nonShootable alone was not enough.
        c.nonShootable = false;
        c.forceShootable = true;
        if (Corrupt)
        {
            c.arrestable = true;
            c.nonDismissableArrestable = true;
        }
    }

    // Her record in People follows her: the clerk handles her own shooting
    // and arrest, so the registry has to be told.
    private static void MarkPerson(int fate, string how)
    {
        ModSafety.Try("Clerk.MarkPerson", () =>
        {
            Person p;
            if (!People.State.All.TryGetValue(PersonId, out p) || p.Fate != People.Alive)
            {
                return;
            }

            p.Fate = fate;
            p.FateDay = People.Today();
            Kin.OnFate(p, how);
        });
    }

    public static string Status()
    {
        if (State.Bribes == 0)
        {
            return State.Visits <= 1 ? Tr.T("Sits on both the Appraiser and Trade Boards") : Tr.T("Has never taken a bribe from you");
        }

        return string.Format(State.Bribes == 1 ? Tr.T("Has taken {0} bribe ({1}₵)") : Tr.T("Has taken {0} bribes ({1}₵)"), State.Bribes, State.BribeTotal) + (Corrupt ? Tr.T(" · Reportable") : "");
    }

    public static string Announce()
    {
        if (State.Bribes == 0)
        {
            return Name + Tr.T(" works for both the Appraiser Board and the Trade Board. She can be bribed instead of buying the permit, and each bribe makes her greedier.");
        }

        return Name + Tr.T(" has taken ") + State.Bribes + Tr.T(" bribe(s) from you, ") + State.BribeTotal + Tr.T("₵ in all.") + (Corrupt ? Tr.T(" That is enough to make an extortion report stick: press the alarm and Security takes her in.") : Tr.T(" One more and an extortion report would stick."));
    }

    public static void OnBribe(int value)
    {
        int today = People.Today();
        State.BribeTotal += Math.Max(0, value);
        if (State.LastBribeDay != today)
        {
            State.LastBribeDay = today;
            State.Bribes++;
            Notice.Log(Name + Tr.T(" took your \"donation\" for the week. Next week she will ask for more") + (State.Bribes == 2 ? Tr.T(", but you now have enough on her to report her for extortion.") : "."), Notice.Neutral);
        }
    }

    public static int BribeMultiplierPercent()
    {
        int pct = 100 + 20 * Math.Min(State.Bribes, 5);
        if (State.PriceMode == 2)
        {
            pct = pct * 3 / 2;
        }

        return pct;
    }

    public static int PermitMultiplierPercent()
    {
        return State.PriceMode == 1 ? 75 : (State.PriceMode == 2 ? 150 : 100);
    }

    public static void ResetBribeDebt()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store != null && store.storeClientData != null)
        {
            store.storeClientData.businessPermitBribeAmount = 0;
        }
    }

    private static void ModRep(string faction, int amount)
    {
        Rep.Mod(faction, amount, false);
    }

    // Returns true when the clerk handled it (People must not).
    public static bool OnShot(StoreClient c, bool survived)
    {
        if (!IsClerk(c))
        {
            return false;
        }

        string name = Name;
        if (survived)
        {
            ModRep(StoreClient.FACTION_SECURITY, -8);
            ModRep("FACTION_UPPER_LEVEL", -5);
            State.Bribes += 2;
            Aftermath.AddInspectionPressure(7);
            News.Add(Tr.T("Board official wounded in shop"), name + Tr.T(" of the Trade Board was shot and wounded at a Lower Levels counter. She is expected to return to work, and to remember."), 3);
            Notice.Post(name + Tr.T(" survived. She will make you pay for it."), name + Tr.T(" was shot in your store and lived. Security and the Upper Levels think less of you, inspections come sooner for a week, and her weekly price has gone up."), Notice.Bad);
            return true;
        }

        int today = People.Today();
        State.Fate = 1;
        MarkPerson(People.Dead, "killed");
        State.ReturnDay = today + 14;
        State.PriceMode = 2;
        ResetBribeDebt();
        ModRep(StoreClient.FACTION_SECURITY, -15);
        ModRep("FACTION_UPPER_LEVEL", -10);
        ViolenceHeatHelper.RecordIncident();
        Aftermath.AddInspectionPressure(14);
        News.Add(Tr.T("Trade Board official killed"), name + Tr.T(", who sat on both the Trade Board and the Appraiser Board, was shot dead at a Lower Levels shop during a routine permit visit. The Board has promised a replacement, \"and a review of fees in hazardous districts\"."), 7);
        Notice.Post(name + Tr.T(" is dead. The Boards will not forget."),
            name + Tr.T(" is dead. Nobody from the Trade Board or the Appraiser Board will come by for two weeks; then a replacement arrives, charging 50% more for the permit and wanting bigger bribes. Security and the Upper Levels think much less of you, and inspections come much sooner for two weeks."),
            Notice.Bad);
        return true;
    }

    public static bool OnReported(StoreClient c)
    {
        if (!IsClerk(c) || !c.reported)
        {
            return false;
        }

        if (!Corrupt)
        {
            Notice.Log(Tr.T("You reported ") + Name + Tr.T(", but she has not taken enough from you for an extortion charge to stick. Pay her off at least twice first."), Notice.Bad);
            return true;
        }

        int today = People.Today();
        string name = Name;
        int total = State.BribeTotal;
        State.Fate = 2;
        MarkPerson(People.Jailed, "arrested");
        State.ReturnDay = today + 10;
        State.PriceMode = 1;
        ResetBribeDebt();
        ModRep(StoreClient.FACTION_SECURITY, 6);
        ModRep("FACTION_UPPER_LEVEL", -3);
        PlayerStore store = PlayerStore.Instance;
        if (store != null)
        {
            store.ModCash(100, true);
        }

        News.Add(Tr.T("Trade Board official arrested for extortion"), name + Tr.T(" was arrested at a Lower Levels shop after the shopkeeper reported months of \"donations\". Investigators say ") + total + Tr.T(" credits changed hands. The Board promised its next official would be \"beyond reproach\", and cheaper."), 5);
        Notice.Post(name + Tr.T(" was arrested for extortion. Security paid you 100₵."),
            name + Tr.T(" was taken in for extortion. Security paid you 100₵ and thinks better of you; your bribe debt is wiped. The Boards will send a replacement in about 10 days, and the permit will cost 25% less from now on."),
            Notice.Good);
        return true;
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientList), "CreateBusinessPermit")]
public static class ClerkPermitDressPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("ClerkPermitDressPatch.Postfix", () => Clerk.Dress(__result));
    }
}

[HarmonyLib.HarmonyPatch]
public static class ClerkBoardDressPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static IEnumerable<MethodBase> TargetMethods()
    {
        yield return HarmonyLib.AccessTools.Method(typeof(StoreClientListStory), "CreateStoryAppraisalBoard");
        yield return HarmonyLib.AccessTools.Method(typeof(StoreClientListStory), "CreateStoryAppraisalBoard2");
        yield return HarmonyLib.AccessTools.Method(typeof(StoreClientListAppraisal), "CreatePromotionOffer");
    }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("ClerkBoardDressPatch.Postfix", () => Clerk.Dress(__result));
    }
}

// The bribe callback is a compiler-generated lambda inside CreateBusinessPermit.
// The bribe is paid through the permit official's onItemBought callback.
// Wrap it where the game creates her (no reflection on compiler-generated
// types, which the mod scanner refuses).
[HarmonyLib.HarmonyPatch(typeof(StoreClientList), "CreateBusinessPermit")]
public static class ClerkBribePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        if (__result == null || __result.onItemBought == null)
        {
            return;
        }

        Action<GameItem, int> original = __result.onItemBought;
        __result.onItemBought = (item, value) =>
        {
            original(item, value);
            ModSafety.Try("ClerkBribePatch.Paid", () => Clerk.OnBribe(value));
        };
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientList), "GetBribeAmount")]
public static class ClerkGreedPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref int __result)
    {
        int pct = 100;
        ModSafety.Try("ClerkGreedPatch.Postfix", () => pct = Clerk.BribeMultiplierPercent());
        __result = __result * pct / 100;
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "GetBusinessPermitPrice")]
public static class ClerkPermitPricePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref int __result)
    {
        int pct = 100;
        ModSafety.Try("ClerkPermitPricePatch.Postfix", () => pct = Clerk.PermitMultiplierPercent());
        __result = __result * pct / 100;
    }
}
