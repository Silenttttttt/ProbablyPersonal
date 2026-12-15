using System;

// Georgio's letter from Serpico (SerpicoStoryline.CreateGeorgioLetter): he
// offers to drop food at the Dumping Ground for 150 credits, or free as a
// favour to a friend of the Lower Levels (40 standing). A Georgio who trusts
// you (a regular who trusts you, 6 trust) does it as your friend too, and the
// favour spends some of that trust.
[HarmonyLib.HarmonyPatch(typeof(SerpicoStoryline), "CreateGeorgioLetter")]
public static class GeorgioFavorPatch
{
    public const int Trusted = 6;
    public const int Cost = 2;

    private static readonly System.Reflection.MethodInfo Deliver = HarmonyLib.AccessTools.Method(typeof(SerpicoStoryline), "DeliverGeorgioFood");

    public static bool Prepare() { return ModPatches.Open && Deliver != null; }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("GeorgioFavorPatch.Postfix", () => Add(__result));
    }

    private static void Add(StoreClient c)
    {
        if (c == null || c.mainDialogue == null)
        {
            return;
        }

        // Who he is to you is only settled once he's at the counter: ask then.
        Func<Person> georgio = () => People.Of(c);

        // The line that carries the choices (pay, favour, decline).
        Dialogue d = c.mainDialogue;
        int guard = 0;
        while (d != null && (d.choices == null || d.choices.Count == 0) && guard++ < 20)
        {
            d = d.nextDialogue;
        }

        if (d == null || d.choices == null || d.choices.Count == 0)
        {
            return;
        }

        string name = c.displayName;
        Dialogue ask = new Dialogue().SetText("PLAYER", Tr.T("[Ask Georgio as a friend]"));
        d.AddChoice(DirectoryMaster.Item("$", true), "no choice", "", ask, () =>
        {
            ask.NextDialogue().SetText(name, Tr.T("For you? Georgio does not take money from friends. The crate is on Georgio."))
                .SetEndAction(() =>
                {
                    ModSafety.Try("GeorgioFavorPatch.Deliver", () =>
                    {
                        Deliver.Invoke(null, null);
                        Person p = georgio();
                        if (p != null)
                        {
                            People.AddTrust(p, -Cost);
                        }
                    });
                    DialogUIManager.Instance.CurrentClientLeave();
                });
        }, () =>
        {
            Person p = georgio();
            return p != null && p.GoodTrades >= Trusted;
        });

        // Before "decline", which the game adds last.
        int last = d.choices.Count - 1;
        if (last >= 1)
        {
            var mine = d.choices[last];
            d.choices.RemoveAt(last);
            d.choices.Insert(last - 1, mine);
        }
    }
}
