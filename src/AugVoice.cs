using System;
using System.Collections.Generic;

// Every aug talks like one (1.0.102). The game writes its own augs a script:
// stiff greetings, "this unit", "requesting", a budget read out like a
// readout, more of it the further gone they are (tier 1 to 4). The augs that
// walk in wearing someone else's dialogue (a taken neighbour, the game's own
// disguised event and display-case buyers, anyone another mod turns) had
// none of it: past the first few, the aug lines were simply gone. Now
// whoever made them, an aug slips into those same lines (the game's own text,
// so every language has them) when it starts talking, more of them the
// higher its tier; a taken person also gets someone in their life wrong, or says
// something no person would.
public static class AugVoice
{
    private static readonly Random Rng = ModRandom.New();

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> Spoken =
        new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();

    private static readonly string[] Mild = { "aug_dialog_tier1_0_b", "aug_dialog_tier1_1_b" };
    private static readonly string[] HintAny = { "aug_dialog_tier2_hint_req_b", "aug_dialog_tier2_hint_unit_b" };
    private static readonly string[] HintMed = { "aug_dialog_med_t2_0_b", "aug_dialog_med_t2_1_b", "aug_dialog_med_t2_2_b", "aug_dialog_med_t3o_0_b", "aug_dialog_med_t3o_2_b" };
    private static readonly string[] HintMat = { "aug_dialog_mat_t2_0_b", "aug_dialog_mat_t2_1_b", "aug_dialog_mat_t2_2_b", "aug_dialog_mat_t3o_0_b", "aug_dialog_mat_t3o_2_b" };
    private static readonly string[] StrongMed = { "aug_dialog_med_t3_0_b", "aug_dialog_med_t3_1_b", "aug_dialog_med_t3_2_b", "aug_dialog_med_t3_3_b" };
    private static readonly string[] StrongMat = { "aug_dialog_mat_t3_0_b", "aug_dialog_mat_t3_1_b", "aug_dialog_mat_t3_2_b", "aug_dialog_mat_t3_3_b" };
    private static readonly string[] Budget = { "aug_dialog_budget_sus_0", "aug_dialog_budget_sus_1", "aug_dialog_budget_sus_2" };
    private static readonly string[] Opener = { "aug_dialog_med_t4_0_a", "aug_dialog_mat_t4_1_a" };

    // Buying something the game's aug script doesn't cover, or not buying.
    private static readonly string[] StrongAny = Tr.L(new[] {
        "Acquisition is required. For a... friend.",
        "The network— my family. My family needs it.",
        "This unit will pay. I mean, I'll pay. Obviously."
    });

    private static readonly string[] Selling = Tr.L(new[] {
        "This unit— I mean, I have some things to sell.",
        "Initiating... sorry. Hi. Want to see what I've got?",
        "Offloading surplus inventory. My stuff, I mean.",
        "Exchange proposal: my goods, your credits. ...That came out strange."
    });

    private static readonly string[] SellingStrong = Tr.L(new[] {
        "This unit requires credits. For the network. For me, I mean.",
        "Liquidating assets. The network... my family needs the money."
    });

    public static void Apply(StoreClient c)
    {
        object seen;
        if (c == null || !c.isAug || c.mainDialogue == null || Spoken.TryGetValue(c, out seen))
        {
            return;
        }

        Spoken.Add(c, new object());
        // The game's own aug customers already speak their script.
        if (c.identifier == "aug_med" || c.identifier == "aug_material")
        {
            return;
        }

        List<string> said = Lines(c);
        Person p = People.Of(c);
        if (Infection.Taken(p))
        {
            said.Add(Infection.TellLine(p) ?? Infection.GenericTell());
        }

        if (said.Count > 0)
        {
            Talk.Insert(c, said);
        }
    }

    private static List<string> Lines(StoreClient c)
    {
        int tier = Math.Max(1, Math.Min(4, c.augTier));
        bool buying = c.IsClientBuying();
        List<string> tags = c.clientBuyingTagList ?? new List<string>();
        bool med = buying && tags.Contains("MEDICAL");
        bool mat = buying && (tags.Contains("MATERIAL") || tags.Contains("ENERGY_CELL"));
        int budget = buying && c.useClientBudget ? c.GetBudget() : -1;
        List<string> said = new List<string>();

        if (tier >= 4)
        {
            said.Add(Game(Opener));
        }

        if (tier == 1)
        {
            // Barely there, like the game's own first-stage augs, but there.
            said.Add(buying ? Game(Mild) : Own(Selling));
            return said;
        }

        said.Add(!buying ? Own(Selling) : med ? Game(HintMed) : mat ? Game(HintMat) : Game(HintAny));
        if (tier >= 3)
        {
            said.Add(!buying ? Own(SellingStrong) : med ? Game(StrongMed) : mat ? Game(StrongMat) : Own(StrongAny));
        }

        if (budget > 0 && (tier >= 3 || Rng.Next(100) < 50))
        {
            said.Add(LocHelper.GetLocalizedDialogue(Budget[Rng.Next(Budget.Length)], budget));
        }

        return said;
    }

    private static string Game(string[] keys)
    {
        return LocHelper.GetLocalizedDialogue(keys[Rng.Next(keys.Length)]);
    }

    private static string Own(string[] pool)
    {
        return pool[Rng.Next(pool.Length)];
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClient), "StartMainDialogue")]
public static class AugVoicePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(StoreClient __instance)
    {
        if (__instance != null && __instance.isAug && !__instance.isMainDialogueStarted)
        {
            ModSafety.Try("AugVoice", () => AugVoice.Apply(__instance));
        }
    }
}
