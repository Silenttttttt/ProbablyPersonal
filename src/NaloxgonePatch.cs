using System;
using System.Collections.Generic;
using Newtonsoft.Json;

// The clinic volunteer's Naloxgone, with consequences.
//
// Vanilla: during an Oxymore wave a clinic volunteer may leave free Naloxgone
// injectors at your counter; each one you hand out (at 0 credits) is +1 Lower
// Levels reputation, and that is all. Here:
//   - whoever you give one to remembers it (trust, like a good trade)
//   - every injector you handed out is out there for two weeks: when someone
//     you sold drugs or pills to overdoses, a handed-out injector may be
//     there to bring them back (they live, and the neighbours know whose
//     injector it was)
//   - while the Oxymore wave is on, the addicts you sell to are more likely
//     to overdose
public sealed class NaloxState
{
    public List<int> GivenDays = new List<int>();
    public int Saved;
}

public static class Naloxgone
{
    public const string ItemId = "pure_white_injector";
    public const int Lasts = 14;
    private const string SaveKey = "MoreConsequences.Naloxgone";
    private static readonly Random Rng = ModRandom.New();

    public static NaloxState State = new NaloxState();

    public static void Save(Dictionary<string, string> modData)
    {
        modData[SaveKey] = JsonConvert.SerializeObject(State);
    }

    public static void Load(Dictionary<string, string> modData)
    {
        State = new NaloxState();
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            NaloxState restored = JsonConvert.DeserializeObject<NaloxState>(json);
            if (restored != null)
            {
                State = restored;
            }
        }
    }

    public static void Reset()
    {
        State = new NaloxState();
    }

    public static bool IsFree(GameItem item)
    {
        return item != null && item.identifier == ItemId && item.IsConditionActive("freeFree");
    }

    // How many handed-out injectors are still out there.
    public static int Out()
    {
        int today = People.Today();
        State.GivenDays.RemoveAll(d => today - d > Lasts);
        return State.GivenDays.Count;
    }

    public static bool WaveOn()
    {
        return MoreEvents.Active("oxymoreWave");
    }

    // Extra overdose chance for the addicts you sell to while the wave is on.
    public static int WaveRisk()
    {
        return WaveOn() ? 10 : 0;
    }

    // An overdose about to kill someone: a handed-out injector may be there.
    public static bool TryRescue()
    {
        if (Out() <= 0 || Rng.Next(100) >= 60)
        {
            return false;
        }

        State.GivenDays.RemoveAt(0);
        State.Saved++;
        return true;
    }

    public static void OnSold(GameItem item, StoreClient c)
    {
        int n = 0;
        if (IsFree(item))
        {
            n++;
        }

        foreach (GameItem child in item.FindAllChildItems())
        {
            if (IsFree(child))
            {
                n++;
            }
        }

        if (n == 0)
        {
            return;
        }

        int today = People.Today();
        for (int i = 0; i < n; i++)
        {
            State.GivenDays.Add(today);
        }

        Person p = People.Of(c);
        if (p != null)
        {
            People.AddTrust(p, 1.0);
            Notice.Log(p.Name + Tr.T(" took the Naloxgone. If someone near them overdoses in the next two weeks, it may be there in time."), Notice.Good);
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "PerformOnSoldCheck")]
public static class NaloxgoneSoldPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem item, StoreClient currentClient)
    {
        if (item != null)
        {
            ModSafety.Try("NaloxgoneSoldPatch", () => Naloxgone.OnSold(item, currentClient));
        }
    }
}
