using System.Collections.Generic;

// The customers the mod brings back from the game's files (see
// RevivedCustomersPatch) were never translated: the game wrote their lines in
// English straight into the code. Each line goes through Tr.T when they are
// made, so they speak the player's language like everyone else.
//
// The Revolution recruiter ends "Here, take this. Read it when you have a
// quiet moment." and hands over nothing (the game never finished him): he
// closes the talk without promising a pamphlet.
public static class RevivedText
{
    // Every line they say, so tools/l10n.py lists them for translators.
    private static readonly string[] Lines =
    {
        Tr.T("Hello, I am back"),
        Tr.T("I am here to buy some equipments."),
        Tr.T("it's for my new job!"),
        Tr.T("You got a job?"),
        Tr.T("It's in security."),
        Tr.T("I need a flashlight"),
        Tr.T("and some kind of weapon."),
        Tr.T("If you don't have any,"),
        Tr.T("I'll find it somewhere else."),
        Tr.T("That's good."),
        Tr.T("Deal."),
        Tr.T("Wish me luck for my first day!"),
        Tr.T("Hello merchant."),
        Tr.T("We are looking for a suspect,"),
        Tr.T("who robbed the Upper Level Medbay storage earlier."),
        Tr.T("Have you seen anyone suspicious, selling meds?"),
        Tr.T("See you around!"),
        Tr.T("Security Officer"),
        Tr.T("Hello friend."),
        Tr.T("Does your landlord raise your rent every week?"),
        Tr.T("You know that the clinics here barely have the essential medicine."),
        Tr.T("While the Upper Levels are trying to extend their lifespan."),
        Tr.T("We break our backs just to survive, yet somehow, it is never enough."),
        Tr.T("This isn't bad luck. It's injustice."),
        Tr.T("The MegaCorps are milking us dry."),
        Tr.T("Station Command does nothing to help us."),
        Tr.T("And Security? They uphold the law, which mean protecting the status quo."),
        Tr.T("They have so much, yet they share so little."),
        Tr.T("But there are more of us than there are of them. "),
        Tr.T("Together, we could change things."),
        Tr.T("You snitched on me?"),
        Tr.T("You can't arrest me! I didn't do anything illegal!"),
        Tr.T("How about inciting a riot?"),
        Tr.T("You are coming with us!"),
        Tr.T("Revolutionary"),
        Tr.T("Hey man, do you have anything to take the edge off?"),
        Tr.T("<i>*SPASM*</i>"),
        Tr.T("Oxymore, Dream dust, anything."),
        Tr.T("I said I want to barter these for drugs"),
        Tr.T("Do you have some or not?!"),
        Tr.T("That's the stuff!"),
        Tr.T("Addict"),
        Tr.T("The true flower has bloom in the edge of the night."),
        Tr.T("???"),
        Tr.T("You got guns?"),
        Tr.T("I need them without serial numbers"),
        Tr.T("Sorry, Can't help you."),
        Tr.T("Militiaman"),
        Tr.T("I just cooked up a new batch."),
        Tr.T("You want some?"),
        Tr.T("Lower Levels Chemist"),
        Tr.T("<i>Greeting shopkeeper.</i>"),
        Tr.T("<i>We require more blood.</i>"),
        Tr.T("Cultist"),
        Tr.T("How much I can get for these?"),
        Tr.T("Lower Levels Citizen")
    };

    public const string RecruiterGift = "Here, take this. Read it when you have a quiet moment.";

    public static void Localize(StoreClient c)
    {
        if (c == null)
        {
            return;
        }

        c.displayName = Tr.T(c.displayName);
        foreach (Dialogue start in new[] { c.mainDialogue, c.acceptDealDialogue, c.allDoneDialogue, c.customOnArrestDialogue, c.placeRightItemWhenSellingToDialogue })
        {
            Walk(start);
        }
    }

    private static void Walk(Dialogue start)
    {
        Stack<Dialogue> todo = new Stack<Dialogue>();
        HashSet<Dialogue> seen = new HashSet<Dialogue>();
        if (start != null)
        {
            todo.Push(start);
        }

        while (todo.Count > 0 && seen.Count < 300)
        {
            Dialogue d = todo.Pop();
            if (d == null || !seen.Add(d))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(d.plainText))
            {
                string said = d.plainText == RecruiterGift ? Tr.T("That's all I came to say. Think about it.") : Tr.T(d.plainText);
                if (said != d.plainText)
                {
                    d.SetText(d.title, said);
                }
            }

            if (d.nextDialogue != null)
            {
                todo.Push(d.nextDialogue);
            }

            if (d.choices != null)
            {
                foreach (var choice in d.choices)
                {
                    if (choice.Item2 != null)
                    {
                        todo.Push(choice.Item2);
                    }
                }
            }
        }
    }
}

// Every way these customers are made (the mod's spawn, a debug queue).
[HarmonyLib.HarmonyPatch]
public static class RevivedTextPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach (string m in new[] { "CreateBilly2", "CreateBillySecOfficier", "CreateRevManifesto", "CreateAddictTrailer", "CreateTrailerCodewordClient", "CreateTrailerGunBuyer", "CreateTrailerChemist", "CreateTrailerCultist", "CreateTrailerGreytide" })
        {
            System.Reflection.MethodBase mb = HarmonyLib.AccessTools.Method(typeof(StoreClientListUnused), m);
            if (mb != null)
            {
                yield return mb;
            }
        }
    }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("RevivedText.Localize", () => RevivedText.Localize(__result));
    }
}
