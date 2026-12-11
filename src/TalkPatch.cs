using System;
using System.Collections.Generic;
using System.Linq;

// What people say when they walk in, picked from what is actually true for
// them right now: their history with you, the people in their life (and what
// you did to them), what is happening on the station, their temperament and
// their faction. One line (sometimes two) is spoken right after their usual
// greeting. Story characters keep their own scripts; taken augs get their
// own tells (InfectionPatch.cs).
//
// Placeholders: {me} their first name, {kin} the other person's first name,
// {rel} what that person is to them, {fac} their faction, {news} a headline.
public static class Talk
{
    private static readonly Random Rng = ModRandom.New();

    private sealed class Option
    {
        public int Weight;
        public string[] Pool;
        public Dictionary<string, string> Vars;
    }

    // ----- history with you ----------------------------------------------

    private static readonly string[] Grudge =
    {
        "Let's keep this short. I haven't forgotten.",
        "I'm only here because nobody else has what I need.",
        "Don't smile at me. Just trade.",
        "I told myself I'd never come back here. Yet here we are.",
        "Count everything twice. I will.",
        "You and I both know how the last time went.",
        "I'll take my business elsewhere the day there's an elsewhere.",
        "Funny how you need customers and I need supplies. Nothing more than that.",
        "My friends asked why I'd come to you of all people. Good question.",
        "Don't try anything clever with me again."
    };

    private static readonly string[] WasShot =
    {
        "Still got the scar from your counter. Thought you'd like to know.",
        "Hands where I can see them this time, yeah?",
        "Last time I was here, I left bleeding. Let's not repeat that.",
        "The clinic patched me up. Cost me more than anything you sell.",
        "I flinch every time that door chimes now. Thanks for that.",
        "I keep coming back. Maybe I'm stupid. Maybe you're just the closest.",
        "You ever think about the people you shoot? I think about you."
    };

    // A regular buyer who came with more to spend (Supplier.OnArrive).
    private static readonly string[] RegularBuyer =
    {
        "Brought more than usual. You've never cheated me.",
        "Got paid this week. Thought I'd spend it somewhere I like.",
        "I skip the other counters now. Don't tell them.",
        "Saved up for this visit. Show me the good stuff.",
        "I always bring a bit extra when I'm coming here."
    };

    private static readonly string[] Trusted =
    {
        "There's my favourite shopkeeper.",
        "Told three people about you this week. Don't make me a liar.",
        "You're the only honest counter on this deck. Don't let it go to your head.",
        "Saved you some gossip, if you want it later.",
        "I don't even check your prices anymore. Probably a mistake.",
        "My {rel} says hello, by the way. Wants to meet the famous shopkeeper.",
        "Usual business, usual faces. That's how I like it.",
        "If anyone gives you trouble, you tell me.",
        "Feels good to walk in somewhere and not watch my back.",
        "Brought my good mood today. Don't ruin it."
    };

    private static readonly string[] Returning =
    {
        "Back again. Don't get used to it.",
        "Same counter, same face. You haven't moved an inch.",
        "Thought I'd see what's new. Nothing ever is.",
        "Remember me? No? Doesn't matter.",
        "Business has been slow. Yours?",
        "You've rearranged the shelves. Or I'm going blind.",
        "This place still smells of solder and bad coffee.",
        "Last time went fine. Let's keep it that way.",
        "You were the cheapest last time. Still?"
    };

    private static readonly string[] FirstVisit =
    {
        "Never been in here before. Someone said you're fair.",
        "New place for me. Don't make me regret it.",
        "Found you by accident. Took the wrong corridor.",
        "So this is the shop people keep mentioning.",
        "First time here. Is it always this quiet?",
        "A friend pointed me your way. We'll see if they owe me a drink.",
        "Didn't know there was a shop down this corridor.",
        "I'm told you don't ask too many questions."
    };

    // ----- people in their life --------------------------------------------

    private static readonly string[] KinKilledByYou =
    {
        "You killed {kin}. I came anyway. That should tell you how desperate things are.",
        "{kin} was my {rel}. I want you to remember that while you count my change.",
        "Every time I see this counter I see {kin} on the floor.",
        "I'm not here for {kin}. Not today. Today I just need supplies.",
        "They buried {kin} with nothing. You know that? Nothing.",
        "Don't say you're sorry about {kin}. You don't get to say that."
    };

    private static readonly string[] KinJailedByYou =
    {
        "{kin} is still in a cell because of you. Just so we're clear.",
        "I visit {kin} on Tuesdays. Through glass. You did that.",
        "My {rel} says the holding cells are freezing. Thought you should know.",
        "{kin} gets out soon. I'd stay behind the counter if I were you."
    };

    private static readonly string[] KinDead =
    {
        "We lost {kin}. Still setting a plate for {them} out of habit.",
        "Haven't been sleeping since {kin} passed.",
        "{kin} used to shop here, you know. Before.",
        "I'm carrying {kin}'s debts now on top of mine. Life down here."
    };

    private static readonly string[] KinJailed =
    {
        "{kin} is in holding. I'm trying to put together enough for a lawyer.",
        "Security picked up my {rel}, {kin}. Nobody will tell me what for.",
        "I'm saving every credit for {kin}'s release fee."
    };

    private static readonly string[] KinTaken =
    {
        "My {rel}, {kin}... {they're} not right lately. Don't sleep. Don't eat. Just smile.",
        "Something's wrong with {kin}. {They} look{s} at me like {they're} measuring me.",
        "{kin} came home with new eyes. Says {they're} the same. {They're} not the same.",
        "If {kin} comes in here, look closely. Please. Tell me I'm imagining it.",
        "{kin} keeps saying I'd feel better if I let {them} 'help me'. I don't know what that means."
    };

    private static readonly string[] Partner =
    {
        "{kin} and I are trying to save for a cabin with an actual door.",
        "Shopping for {kin} today. They have expensive taste for someone this broke.",
        "If {kin} asks, I was never here and I didn't buy anything fun.",
        "{kin} says I spend too much here. {kin} is right.",
        "Anniversary coming up. What do you get someone on this station?"
    };

    private static readonly string[] Ex =
    {
        "If {kin} comes in, I wasn't here.",
        "Ran into {kin} on the stairs. Still hurts.",
        "{kin} kept the good blanket when we split. Petty, but I remember.",
        "Don't take {kin}'s side. Everyone takes {kin}'s side."
    };

    private static readonly string[] Family =
    {
        "My {rel} {kin} keeps asking about you. Says you're alright.",
        "Buying for {kin} as well. Family, you know.",
        "{kin} is sick again. Same cough as last winter.",
        "{kin} found work at the docks. First good news in months.",
        "Got to get back before {kin} worries.",
        "{kin} told me to haggle harder. So. I'm haggling."
    };

    private static readonly string[] Friend =
    {
        "{kin} said hi. Or something ruder that meant hi.",
        "Me and {kin} are playing cards tonight. Need snacks to lose properly.",
        "{kin} owes me a favour. I owe {kin} three.",
        "Haven't seen {kin} in a while. If {they} come{s} in, tell {them} to call me."
    };

    private static readonly string[] Rival =
    {
        "If you sell anything to {kin}, charge {them} double. For me.",
        "{kin} has been telling lies about me on the stairs again.",
        "Heard {kin} shops here too. Your standards are slipping.",
        "{kin} and I don't share a corridor anymore. Better that way."
    };

    private static readonly string[] Owes =
    {
        "I owe {kin} money. If {they} ask{s}, you haven't seen me spend any.",
        "{kin} wants {their} credits back by Friday. Ha.",
        "Every time I buy something I hear {kin} doing the maths."
    };

    private static readonly string[] Owed =
    {
        "{kin} still hasn't paid me back. Story of my life.",
        "If {kin} comes in flashing money, it's mine.",
        "Lent {kin} a hundred. Saw {them} at the noodle bar the same night."
    };

    private static readonly string[] Favor =
    {
        "Since {kin} is gone, the corridor's quieter. Not saying thank you. Just saying.",
        "I heard what happened to {kin}. I won't pretend to be sad.",
        "Life's easier without {kin} around. Funny how that works."
    };

    // ----- the station ----------------------------------------------------

    private static readonly string[] Vendetta =
    {
        "Your name's not popular with {fac} right now. I came anyway. Quietly.",
        "If anyone from {fac} asks, I was never here.",
        "People are talking about you on my deck. Not nicely.",
        "I had to take the long way round so nobody saw me come in."
    };

    private static readonly string[] Pressure =
    {
        "Security's sniffing around this corridor a lot lately.",
        "Saw an inspector two doors down. Hide anything you don't want found.",
        "Every checkpoint's doubled. Someone's in trouble, and it's not me.",
        "They searched my bag twice on the way here."
    };

    private static readonly string[] NewsTalk =
    {
        "You see the paper? \"{news}\". Everyone's talking about it.",
        "\"{news}\". Unbelievable, right?",
        "My whole block is arguing about \"{news}\".",
        "Did you hear? {news}. The station gets stranger every week."
    };

    private static readonly string[] AugFear =
    {
        "People keep saying their neighbours aren't themselves anymore. You hear that too?",
        "My block put a lock on the stairwell. Nobody says why. Everybody knows why.",
        "I check people's eyes now. Did you check mine?",
        "They say it moves through families. I stopped visiting mine.",
        "Somebody's cousin came home wrong last week. Smiling. Always smiling."
    };

    // ----- temperament ----------------------------------------------------

    private static readonly string[] Sharp =
    {
        "Before you start: I know what everything here is worth.",
        "I've been reading the market reports. Don't bother bluffing.",
        "Your scales are off by a hair. Just so you know I noticed.",
        "I compare prices across six shops. You're number four."
    };

    private static readonly string[] Gullible =
    {
        "A man on the stairs sold me a lucky charm. Works great so far!",
        "I trust you. You've got an honest face. I think.",
        "Is it true the Upper Levels have real sunlight? Someone told me.",
        "My friend says everything here is a bargain. Is that right?"
    };

    private static readonly string[] Flush =
    {
        "Had a good week. Don't let me spend it all at once.",
        "Money's not a problem today. Taste might be.",
        "Got paid. Feeling generous. Briefly."
    };

    private static readonly string[] Broke =
    {
        "I'll be honest, I'm counting every credit today.",
        "Rent took almost everything. Show me cheap.",
        "Do you take promises? No? Worth asking.",
        "I've been eating nutrifruit three meals a day. Don't judge."
    };

    private static readonly string[] Connected =
    {
        "I know people. Treat me well, and so will they.",
        "Somebody up the chain owes me. Might be useful to you someday.",
        "I hear things before the papers print them."
    };

    private static readonly string[] Loyal =
    {
        "I don't shop around. Once I like a place, that's it.",
        "Been coming to this corridor for years. Not changing now.",
        "You treat me right, I keep coming. Simple."
    };

    // ----- faction and the rest -------------------------------------------

    private static readonly Dictionary<string, string[]> FactionTalk = new Dictionary<string, string[]>
    {
        { "FACTION_LOWER_LEVEL", new[]
            {
                "Water pressure's down again on my deck.",
                "Third power cut this week. We're used to it.",
                "My neighbour grows mushrooms in his shower. Better than the market sells.",
                "Kids are playing in the vents again. Someone's going to get stuck.",
                "Ration lines were round the block this morning.",
                "They raised the air tax. Air. Tax.",
                "Somebody painted over the Security posters again."
            } },
        { "FACTION_UPPER_LEVEL", new[]
            {
                "The lifts down here are revolting. How do you live with it?",
                "I don't usually come this far down. Don't tell anyone.",
                "My assistant normally handles this sort of errand.",
                "Charming little place. Very... authentic.",
                "The gala is next week. I need something nobody else has."
            } },
        { "FACTION_BLACK_MARKET", new[]
            {
                "Business is business. Don't ask, don't tell.",
                "Prices are climbing on the dark side. Thought you'd want to know.",
                "Somebody's been undercutting us. If it's you, stop.",
                "Security took a cut of everything this week. Greedy.",
                "Keep your eyes open. There's a new crew on the docks."
            } },
        { "FACTION_REVOLUTION", new[]
            {
                "The day's coming. When it does, remember whose side you were on.",
                "Read the walls on your way home. We left a message.",
                "They can't jail all of us.",
                "Every credit you make, the Upper Levels take two.",
                "Meeting's moved. If you know, you know."
            } },
        { "FACTION_TOURIST", new[]
            {
                "My guidebook said this level was 'gritty but authentic'. It undersold it.",
                "Is it safe to walk back to the lift alone? Asking for me.",
                "Everyone back home will be so jealous. Or worried.",
                "Do you take off-station credits? I have so many of them.",
                "Our tour guide left us at the noodle bar an hour ago.",
                "I want something that screams 'I survived the Lower Levels'.",
                "The air down here has a... flavour. Is that normal?",
                "Can I take a picture of your shop? For my feed.",
                "The ship leaves in two days. I want to see everything.",
                "Someone tried to sell me a 'genuine station rat'. I almost bought it."
            } },
        { "FACTION_SECURITY", new[]
            {
                "Routine visit. Probably.",
                "Long shift. Don't make it longer.",
                "We're watching this corridor. For your safety.",
                "My sergeant would love an excuse. Don't give him one."
            } }
    };

    private static readonly string[] Ambient =
    {
        "Cold in here. Or is that just me?",
        "That light's been flickering since I walked in.",
        "My feet are killing me. Long walk down.",
        "Anything good come in this week?",
        "Smells like rain. Not that we'd know.",
        "Some days this station feels like it's holding its breath.",
        "Heard the docks are hiring. Heard that before.",
        "Saw a rat the size of a cat on the way here. Named it.",
        "I dreamt about the surface again. Grass. Never seen it.",
        "Quick one today. I've got somewhere to be.",
        "Whole corridor's buzzing about something. Nobody tells me anything.",
        "Coffee machine on my deck exploded. Third one this year.",
        "Lift stopped between floors for an hour. Good morning, right?",
        "You ever close up early? You should. Live a little."
    };

    // ----- choosing -------------------------------------------------------

    public static void Add(StoreClient c, Person p)
    {
        if (c == null || p == null || p.Unique || Infection.Taken(p) || c.mainDialogue == null)
        {
            return;
        }

        if (Rng.Next(100) >= 80)
        {
            return;
        }

        List<Option> options = Gather(p, c);
        if (options.Count == 0)
        {
            return;
        }

        int lines = Rng.Next(100) < 25 ? 2 : 1;
        List<string> said = new List<string>();
        for (int i = 0; i < lines && options.Count > 0; i++)
        {
            Option pick = Pick(options);
            options.Remove(pick);
            said.Add(Fill(pick.Pool[Rng.Next(pick.Pool.Length)], pick.Vars));
        }

        Insert(c, said);
    }

    private static void Insert(StoreClient c, List<string> said)
    {
        Dialogue first = c.mainDialogue;
        if (first.choices != null && first.choices.Count > 0)
        {
            return;
        }

        // Right after their greeting, before the business.
        Dialogue after = first;
        foreach (string line in said)
        {
            Dialogue d = new Dialogue();
            d.SetText(c.displayName, line);
            d.nextDialogue = after.nextDialogue;
            after.nextDialogue = d;
            after = d;
        }
    }

    private static Option Pick(List<Option> options)
    {
        int total = 0;
        foreach (Option o in options)
        {
            total += o.Weight;
        }

        int roll = Rng.Next(Math.Max(1, total));
        foreach (Option o in options)
        {
            roll -= o.Weight;
            if (roll < 0)
            {
                return o;
            }
        }

        return options[options.Count - 1];
    }

    private static string GenderOf(string name)
    {
        Person p = string.IsNullOrEmpty(name) ? null : People.State.All.Values.FirstOrDefault(q => q.Name == name);
        return p != null ? People.Gender(p.Sprite, p.Role).ToString() : "0";
    }

    private static string First(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "them";
        }

        int space = name.IndexOf(' ');
        return space > 0 ? name.Substring(0, space) : name;
    }

    private static string Fill(string line, Dictionary<string, string> vars)
    {
        foreach (KeyValuePair<string, string> v in vars)
        {
            line = line.Replace("{" + v.Key + "}", v.Value);
        }

        // Pronouns for the person called {kin}.
        string kg;
        int g;
        if (vars != null && vars.TryGetValue("kinG", out kg) && int.TryParse(kg, out g))
        {
            line = line.Replace("{they're}", g > 0 ? "she's" : g < 0 ? "he's" : "they're").Replace("{They're}", g > 0 ? "She's" : g < 0 ? "He's" : "They're");
            line = Pron.Apply(g, line);
        }
        else
        {
            line = Pron.Apply(0, line.Replace("{they're}", "they're").Replace("{They're}", "They're"));
        }

        return line;
    }

    private static string RelWord(string kind)
    {
        switch (kind)
        {
            case "family": return "family";
            case "partner": return "partner";
            case "ex": return "ex";
            case "friend": return "friend";
            case "crew": return "crewmate";
            case "rival": return "rival";
            case "follows": return "boss";
            case "leads": return "people";
            default: return "acquaintance";
        }
    }

    private static void Add(List<Option> list, int weight, string[] pool, Dictionary<string, string> vars)
    {
        list.Add(new Option { Weight = weight, Pool = pool, Vars = vars });
    }

    private static List<Option> Gather(Person p, StoreClient c)
    {
        List<Option> o = new List<Option>();
        Dictionary<string, string> me = new Dictionary<string, string>
        {
            { "me", First(p.Name) },
            { "fac", People.FactionName(p.Faction) },
            { "rel", "family" }
        };

        // Thieves and the black market talk about where you stand with them.
        int streetBand = Street.Cred >= 30 && !p.Grudge ? 1 : Street.Cred <= -30 ? -1 : 0;
        string[] street = Street.IsCriminal(c) ? Street.Lines(streetBand) : null;
        if (street != null)
        {
            Add(o, 60, street, me);
        }

        // History with you.
        if (p.Grudge)
        {
            Add(o, 40, Grudge, me);
        }

        if (p.Shot > 0)
        {
            Add(o, 40, WasShot, me);
        }

        if (!p.Grudge && p.GoodTrades >= 6)
        {
            Add(o, 30, Trusted, me);
            if (Supplier.BringsMore(c, p))
            {
                Add(o, 45, RegularBuyer, me);
            }
        }
        else if (p.Visits >= 2)
        {
            Add(o, 12, Returning, me);
        }
        else
        {
            Add(o, 14, FirstVisit, me);
        }

        // People in their life.
        if (!string.IsNullOrEmpty(p.BloodFor))
        {
            Add(o, 60, KinKilledByYou, new Dictionary<string, string> { { "kin", First(p.BloodFor) }, { "kinG", GenderOf(p.BloodFor) }, { "rel", "family" } });
        }

        if (!string.IsNullOrEmpty(p.FavorFor))
        {
            Add(o, 25, Favor, new Dictionary<string, string> { { "kin", First(p.FavorFor) }, { "kinG", GenderOf(p.FavorFor) } });
        }

        if (p.Links != null)
        {
            foreach (Link link in p.Links)
            {
                Person q;
                if (!People.State.All.TryGetValue(link.To, out q))
                {
                    continue;
                }

                Dictionary<string, string> v = new Dictionary<string, string>
                {
                    { "kin", First(q.Name) },
                    { "kinG", People.Gender(q.Sprite, q.Role).ToString() },
                    { "rel", RelWord(link.Kind) },
                    { "me", First(p.Name) },
                    { "fac", People.FactionName(p.Faction) }
                };

                bool close = link.Kind == "family" || link.Kind == "partner" || link.Kind == "friend" || link.Kind == "crew";
                if (q.Fate == People.Dead)
                {
                    if (close && string.IsNullOrEmpty(p.BloodFor))
                    {
                        Add(o, 18, KinDead, v);
                    }

                    continue;
                }

                if (q.Fate == People.Jailed)
                {
                    Add(o, close ? 25 : 8, close && p.Grudge ? KinJailedByYou : KinJailed, v);
                    continue;
                }

                if (Infection.Taken(q) && close)
                {
                    Add(o, 35, KinTaken, v);
                    continue;
                }

                switch (link.Kind)
                {
                    case "partner": Add(o, 12, Partner, v); break;
                    case "ex": Add(o, 10, Ex, v); break;
                    case "family": Add(o, 12, Family, v); break;
                    case "friend":
                    case "crew": Add(o, 9, Friend, v); break;
                    case "rival": Add(o, 9, Rival, v); break;
                    case "owes": Add(o, 8, Owes, v); break;
                    case "owed": Add(o, 8, Owed, v); break;
                }

                if (link.Kind == "partner" || link.Kind == "family")
                {
                    // Lets "Trusted" lines mention a real person.
                    me["rel"] = RelWord(link.Kind);
                }
            }
        }

        // The station.
        if (People.IsVendetta(p.Faction))
        {
            Add(o, 25, Vendetta, me);
        }

        int today = People.Today();
        if (today <= Aftermath.State.PressureUntil || today <= Aftermath.State.LunSpiteUntil)
        {
            Add(o, 12, Pressure, me);
        }

        List<Headline> news = News.Current();
        Headline world = WorldEventsState.CurrentHeadline();
        if (world != null)
        {
            news.Insert(0, world);
        }

        if (news.Count > 0)
        {
            Headline h = news[Rng.Next(news.Count)];
            Add(o, 12, NewsTalk, new Dictionary<string, string> { { "news", h.Title } });
        }

        int taken = 0;
        foreach (Person q in People.State.All.Values)
        {
            if (Infection.Taken(q))
            {
                taken++;
            }
        }

        if (taken >= 2)
        {
            Add(o, 8 + 2 * Math.Min(taken, 10), AugFear, me);
        }

        // Temperament.
        switch (p.Trait)
        {
            case "sharp": Add(o, 8, Sharp, me); break;
            case "gullible": Add(o, 8, Gullible, me); break;
            case "flush": Add(o, 8, Flush, me); break;
            case "broke": Add(o, 8, Broke, me); break;
            case "connected": Add(o, 8, Connected, me); break;
            case "loyal": Add(o, 8, Loyal, me); break;
        }

        string[] fac;
        if (!string.IsNullOrEmpty(p.Faction) && FactionTalk.TryGetValue(p.Faction, out fac))
        {
            Add(o, 10, fac, me);
        }

        Add(o, 10, Ambient, me);
        return o;
    }
}
