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
// {rel} what that person is to them, {fac} their faction.
public static class Talk
{
    private static readonly Random Rng = ModRandom.New();

    private sealed class Option
    {
        public bool Aside;
        public int Weight;
        public string[] Pool;
        public Dictionary<string, string> Vars;
    }

    // ----- history with you ----------------------------------------------

    private static readonly string[] Grudge =
    Tr.L(new[] {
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
    });

    private static readonly string[] WasShot =
    Tr.L(new[] {
        "Still got the scar from your counter. Thought you'd like to know.",
        "Hands where I can see them this time, yeah?",
        "Last time I was here, I left bleeding. Let's not repeat that.",
        "The clinic patched me up. Cost me more than anything you sell.",
        "I flinch every time that door chimes now. Thanks for that.",
        "I keep coming back. Maybe I'm stupid. Maybe you're just the closest.",
        "You ever think about the people you shoot? I think about you."
    });

    // Someone who caught a false label on what you sold them (CaughtLying).
    private static readonly string[] Lied =
    Tr.L(new[] {
        "I'm testing everything you sell me now. Don't take it personally.",
        "Last time the label lied. Let's see what this one says.",
        "I brought my own test strips. You know why.",
        "You sold me tap water with a nice sticker on it. I haven't forgotten."
    });

    // Someone you overcharged, or squeezed on their own goods.
    private static readonly string[] Squeezed =
    Tr.L(new[] {
        "Same prices as last time? Or are you feeling greedy again?",
        "I checked what you charged me last time. I know what that stuff's worth.",
        "Let's keep it honest today. I still remember the last deal.",
        "You squeezed me last time. I'm only here because the next shop's worse."
    });

    // Someone you gave a good price.
    private static readonly string[] Favoured =
    Tr.L(new[] {
        "You gave me a good price last time. I haven't forgotten.",
        "I told my people you were fair with me. Don't prove me wrong.",
        "Came back because you treated me right last time.",
        "Last time you went easy on me. Least I can do is buy here again."
    });

    // A regular buyer who came with more to spend (Supplier.OnArrive).
    private static readonly string[] RegularBuyer =
    Tr.L(new[] {
        "Brought more than usual. You've never cheated me.",
        "Got paid this week. Thought I'd spend it somewhere I like.",
        "I skip the other counters now. Don't tell them.",
        "Saved up for this visit. Show me the good stuff.",
        "I always bring a bit extra when I'm coming here."
    });

    private static readonly string[] Trusted =
    {
        Tr.T("There's my favourite shopkeeper."),
        Tr.T("Told three people about you this week. Don't make me a liar."),
        Tr.T("You're the only honest counter on this deck. Don't let it go to your head."),
        Tr.T("Saved you some gossip, if you want it later."),
        Tr.T("I don't even check your prices anymore. Probably a mistake."),
        Tr.T("My {rel} says hello, by the way. Wants to meet the famous shopkeeper."),
        Tr.T("Usual business, usual faces. That's how I like it."),
        Tr.T("If anyone gives you trouble, you tell me."),
        Tr.T("Feels good to walk in somewhere and not watch my back."),
        Tr.T("Brought my good mood today. Don't ruin it.")
    };

    private static readonly string[] Returning =
    Tr.L(new[] {
        "Back again. Don't get used to it.",
        "Same counter, same face. You haven't moved an inch.",
        "Thought I'd see what's new. Nothing ever is.",
        "Remember me? No? Doesn't matter.",
        "Business has been slow. Yours?",
        "You've rearranged the shelves. Or I'm going blind.",
        "This place still smells of solder and bad coffee.",
        "Last time went fine. Let's keep it that way.",
        "You were the cheapest last time. Still?"
    });

    private static readonly string[] FirstVisit =
    Tr.L(new[] {
        "Never been in here before. Someone said you're fair.",
        "New place for me. Don't make me regret it.",
        "Found you by accident. Took the wrong corridor.",
        "So this is the shop people keep mentioning.",
        "First time here. Is it always this quiet?",
        "A friend pointed me your way. We'll see if they owe me a drink.",
        "Didn't know there was a shop down this corridor.",
        "I'm told you don't ask too many questions."
    });

    // ----- people in their life --------------------------------------------

    private static readonly string[] KinKilledByYou =
    {
        Tr.T("You killed {kin}. I came anyway. That should tell you how desperate things are."),
        Tr.T("{kin} was my {rel}. I want you to remember that while you count my change."),
        Tr.T("Every time I see this counter I see {kin} on the floor."),
        Tr.T("I'm not here for {kin}. Not today. Today I just need supplies."),
        Tr.T("They buried {kin} with nothing. You know that? Nothing."),
        Tr.T("Don't say you're sorry about {kin}. You don't get to say that.")
    };

    private static readonly string[] KinJailedByYou =
    {
        Tr.T("{kin} is still in a cell because of you. Just so we're clear."),
        Tr.T("I visit {kin} on Tuesdays. Through glass. You did that."),
        Tr.T("My {rel} says the holding cells are freezing. Thought you should know."),
        Tr.T("{kin} gets out soon. I'd stay behind the counter if I were you.")
    };

    private static readonly string[] KinDead =
    {
        Tr.T("We lost {kin}. Still setting a plate for {them} out of habit."),
        Tr.T("Haven't been sleeping since {kin} passed."),
        Tr.T("{kin} used to shop here, you know. Before."),
        Tr.T("I'm carrying {kin}'s debts now on top of mine. Life down here.")
    };

    private static readonly string[] KinJailed =
    {
        Tr.T("{kin} is in holding. I'm trying to put together enough for a lawyer."),
        Tr.T("Security picked up my {rel}, {kin}. Nobody will tell me what for."),
        Tr.T("I'm saving every credit for {kin}'s release fee.")
    };

    private static readonly string[] KinTaken =
    {
        Tr.T("My {rel}, {kin}... {they're} not right lately. Don't sleep. Don't eat. Just smile."),
        Tr.T("Something's wrong with {kin}. {They} look{s} at me like {they're} measuring me."),
        Tr.T("{kin} came home with new eyes. Says {they're} the same. {They're} not the same."),
        Tr.T("If {kin} comes in here, look closely. Please. Tell me I'm imagining it."),
        Tr.T("{kin} keeps saying I'd feel better if I let {them} 'help me'. I don't know what that means.")
    };

    private static readonly string[] Partner =
    {
        Tr.T("{kin} and I are trying to save for a cabin with an actual door."),
        Tr.T("Shopping for {kin} today. They have expensive taste for someone this broke."),
        Tr.T("If {kin} asks, I was never here and I didn't buy anything fun."),
        Tr.T("{kin} says I spend too much here. {kin} is right."),
        Tr.T("Anniversary coming up. What do you get someone on this station?")
    };

    private static readonly string[] Ex =
    {
        Tr.T("If {kin} comes in, I wasn't here."),
        Tr.T("Ran into {kin} on the stairs. Still hurts."),
        Tr.T("{kin} kept the good blanket when we split. Petty, but I remember."),
        Tr.T("Don't take {kin}'s side. Everyone takes {kin}'s side.")
    };

    private static readonly string[] Family =
    {
        Tr.T("My {rel} {kin} keeps asking about you. Says you're alright."),
        Tr.T("Buying for {kin} as well. Family, you know."),
        Tr.T("{kin} is sick again. Same cough as last winter."),
        Tr.T("{kin} found work at the docks. First good news in months."),
        Tr.T("Got to get back before {kin} worries."),
        Tr.T("{kin} told me to haggle harder. So. I'm haggling.")
    };

    private static readonly string[] Friend =
    {
        Tr.T("{kin} said hi. Or something ruder that meant hi."),
        Tr.T("Me and {kin} are playing cards tonight. Need snacks to lose properly."),
        Tr.T("{kin} owes me a favour. I owe {kin} three."),
        Tr.T("Haven't seen {kin} in a while. If {they} come{s} in, tell {them} to call me.")
    };

    private static readonly string[] Rival =
    {
        Tr.T("If you sell anything to {kin}, charge {them} double. For me."),
        Tr.T("{kin} has been telling lies about me on the stairs again."),
        Tr.T("Heard {kin} shops here too. Your standards are slipping."),
        Tr.T("{kin} and I don't share a corridor anymore. Better that way.")
    };

    private static readonly string[] Owes =
    {
        Tr.T("I owe {kin} money. If {they} ask{s}, you haven't seen me spend any."),
        Tr.T("{kin} wants {their} credits back by Friday. Ha."),
        Tr.T("Every time I buy something I hear {kin} doing the maths.")
    };

    private static readonly string[] Owed =
    {
        Tr.T("{kin} still hasn't paid me back. Story of my life."),
        Tr.T("If {kin} comes in flashing money, it's mine."),
        Tr.T("Lent {kin} a hundred. Saw {them} at the noodle bar the same night.")
    };

    private static readonly string[] Favor =
    {
        Tr.T("Since {kin} is gone, the corridor's quieter. Not saying thank you. Just saying."),
        Tr.T("I heard what happened to {kin}. I won't pretend to be sad."),
        Tr.T("Life's easier without {kin} around. Funny how that works.")
    };

    // ----- the station ----------------------------------------------------

    private static readonly string[] Vendetta =
    {
        Tr.T("Your name's not popular with {fac} right now. I came anyway. Quietly."),
        Tr.T("If anyone from {fac} asks, I was never here."),
        Tr.T("People are talking about you on my deck. Not nicely."),
        Tr.T("I had to take the long way round so nobody saw me come in.")
    };

    private static readonly string[] Pressure =
    Tr.L(new[] {
        "Security's sniffing around this corridor a lot lately.",
        "Saw an inspector two doors down. Hide anything you don't want found.",
        "Every checkpoint's doubled. Someone's in trouble, and it's not me.",
        "They searched my bag twice on the way here."
    });

    // What people say about the news. Nobody reads a headline out loud: they
    // pass on what they heard, and most of the mod's stories happened at
    // your counter, so they know who they're talking to. Keyed by the
    // headline (the mod's own stories) or the world event id.
    private static readonly Dictionary<string, string[]> NewsTalk = new Dictionary<string, string[]>
    {
        { "Shopkeeper pulls a shotgun over a debt", Tr.L(new[] {
            "Heard you pulled the shotgun on someone over a tab. Half the corridor says good for you. The other half's counting what they owe.",
            "People are saying you'll point a gun at a debtor now. I always pay, just so you know." }) },
        { "Fugitive turned in at shop counter", Tr.L(new[] {
            "Heard you handed a fugitive to Security right at this counter. Some call it civic duty. Some call it something else.",
            "My whole block's arguing about you turning that fugitive in. I'm staying out of it." }) },
        { "Fraud arrest on the Lower Levels", Tr.L(new[] {
            "That forger got picked up. Heard it was you who pressed charges. Good. Fakes make everyone look bad.",
            "One less fake-seller on the deck, and I hear that's your doing." }) },
        { "Corridor shop's quiet kindness", Tr.L(new[] {
            "Someone's been telling everyone a shopkeeper helped them out when they were broke. Sounded like you.",
            "Heard a story about a shop that gave somebody what they needed on credit, and they came back and paid. Doesn't happen much down here." }) },
        { "Aug put down at corridor shop", Tr.L(new[] {
            "They say an aug walked in here wearing someone's face, and you shot it. The family thanked you. Can you imagine being thanked for that?",
            "That aug you shot... the family says it hadn't been him for days. I keep looking at my neighbours now." }) },
        { "Neighbours \"not themselves\"", Tr.L(new[] {
            "Did you see the paper? Relatives who smile wrong. I laughed, then I thought about my uncle.",
            "Security wants shops to scan everyone now. Are you going to scan me?" }) },
        { "Aug sightings climb", Tr.L(new[] {
            "The paper says more augs every week. And that shops letting them walk make it worse. No pressure.",
            "More aug sightings, they say. I've started counting the people I trust. It's a short list." }) },
        { "Aug sightings double", Tr.L(new[] {
            "Security's lost count of them, the paper says. That's the part that scares me.",
            "Twice as many augs as last month. Whoever's letting them walk, I hope they sleep badly." }) },
        { "Stairwells locked against augs", Tr.L(new[] {
            "Our stairwell's bolted at night now. My neighbour's own son had to sleep in the corridor.",
            "Families turning away family. That's where we are." }) },
        { "Augs walk the corridors", Tr.L(new[] {
            "Patrols doubled and they're still losing. I keep thinking about what happens when the augs stop hiding.",
            "The paper says critical. Down here we just say it's bad." }) },
        { "Station on the brink", Tr.L(new[] {
            "Days, they say. The station could fall in days. And we're still here buying groceries.",
            "If they stop pretending, it's over. Everyone knows it." }) },
        { "The augs are nearly in control", Tr.L(new[] {
            "Security's talking about sealing the decks. Sealing them with who inside?",
            "Nearly in control. That's the headline. I keep reading it like it'll change." }) },
        { "Fewer aug sightings", Tr.L(new[] {
            "Fewer augs this week, the paper says. Shops scanning, people being careful. Maybe it works.",
            "Quieter on my block lately. Nobody's celebrating yet." }) },
        { "Residents report relatives \"not themselves\"", Tr.L(new[] {
            "People keep saying their relatives come home wrong. Smiling too much. I don't sleep well anymore.",
            "Everyone's got a cousin who's \"not themselves\" lately. It's not funny anymore." }) },
        { "Officer shot on duty", Tr.L(new[] {
            "An officer got shot at your counter, they say. Security's been in a mood ever since.",
            "Heard a Security officer took a bullet in here. Expect a lot more uniforms." }) },
        { "Officer killed in shop", Tr.L(new[] {
            "An officer died at your counter. Somebody painted thanks on the wall on Deck 3. Security scrubbed it off twice.",
            "Security lost one of theirs in your shop. They're going to make the whole corridor pay for it." }) },
        { "Patients sickened at Lower Levels clinic", Tr.L(new[] {
            "The clinic made people sick. Bad supplies from some corridor shop, they're saying. Check your stock, will you?",
            "Heard patients got worse at the clinic, not better. Somebody sold them bad goods." }) },
        { "Overdose on Deck 4", Tr.L(new[] {
            "Someone on Deck 4 took too much of something. Bought it at a shop, they say. Heartbroken, poor thing.",
            "There was a funeral on Deck 4. Pills from a corridor shop. Nobody's saying which." }) },
        { "Neighbours pull together", Tr.L(new[] {
            "Deck 4 looked after one of their own this week. A shop sent supplies, I heard. Nice to hear something good.",
            "Somebody was in a bad way and the whole block nursed them through it. That's the corridor at its best." }) },
        { "Break-in on Deck 4", Tr.L(new[] {
            "Someone broke down a door on Deck 4 to get at an ex. Tools came from a shop the day before, they say.",
            "Heard about the break-in? Love makes people stupid. And somebody sold them the crowbar." }) },
        { "Radioactive barrels found in shop", Tr.L(new[] {
            "Security found corporate waste in your shop, they say. Glowing barrels, right where people buy food.",
            "Is it true about the barrels Security dug out of your back room? I'm keeping my distance from it." }) },
        { "Board official wounded in shop", Tr.L(new[] {
            "Heard you shot the Trade Board woman. She lived. She'll remember, too.",
            "Heard the Board official got shot doing her rounds in here. Nobody's crying about it, but nobody's saying it out loud either." }) },
        { "Trade Board official killed", Tr.L(new[] {
            "The Board official's dead. Shot at your counter, they say. They're sending someone new, and she'll be worse.",
            "So you finally shot the Trade Board woman. Half the shopkeepers on the deck are pretending to be sad." }) },
        { "Trade Board official arrested for extortion", Tr.L(new[] {
            "The Board woman got arrested for shaking down shops. Heard you reported her. That took nerve.",
            "Heard you reported the Board official for all those \"donations\". About time." }) },
        { "Shouting match turns into brawl on Deck 4", Tr.L(new[] {
            "There was a fight on Deck 4. Someone's ex, someone's new partner. Both in the clinic now.",
            "Deck 4 had a brawl over a breakup. Everyone was watching. Nobody stepped in." }) },
        { "Addict checks into clinic", Tr.L(new[] {
            "Someone paid for an addict's clinic bed. A shopkeeper, they say. Was that you?",
            "Heard an addict from around here is clean and in the clinic. Somebody paid the fee for them." }) },
        { "Wanted fugitive shot dead", Tr.L(new[] {
            "A wanted face got shot dead at your counter. Bounty paid. Their friends weren't happy.",
            "They say a fugitive died in here. Security's pleased. Their crew isn't." }) },
        { "Shooting at corridor shop", Tr.L(new[] {
            "Somebody got shot in your shop. Neighbours say you fired first. I'm just telling you what they say.",
            "Heard about the shooting in here? People are nervous to walk up to your counter." }) },
        { "Third body this week", Tr.L(new[] {
            "Three bodies in your shop in a week, people are saying. My mother told me not to come here.",
            "They're counting the dead in here. I came anyway. Don't make me regret it." }) },
        { "Revolution sympathizer detained", Tr.L(new[] {
            "Security took a Revolution kid from your counter. The Revolution's calling you a collaborator.",
            "Heard you called Security on a Revolution sympathizer. That kind of thing gets remembered." }) },
        { "Arrest at corridor shop", Tr.L(new[] {
            "Somebody got led out of your shop in cuffs. You raised the alarm, they say.",
            "Saw Security marching someone out of here. People are watching what they say at your counter now." }) },
        { "Shop wrecked overnight", Tr.L(new[] {
            "Your shop got smashed up overnight. Everyone knows why. Nobody's saying.",
            "Heard your front got wrecked last night. Somebody's crew settling a score." }) },
        { "Scene at corridor shop", Tr.L(new[] {
            "Someone tore your counter apart over a dead relative. Nobody called Security. Says a lot.",
            "Heard about the scene in here? Grief does that to people." }) },
        { "Corridor feud quietly ends", Tr.L(new[] {
            "That feud with the crews just stopped. No shots, nothing. Somebody paid somebody.",
            "The crews have gone quiet about you. Wild's work, I'd bet." }) },
        { "Extortion charges against Trade Board official dropped", Tr.L(new[] {
            "The Board woman's out. Witnesses changed their minds. Funny how that happens.",
            "They let the Trade Board official go. Procedural matter, Security says. Sure." }) },
        { "martial_law", new[] {
            Tr.T("Martial law. I got stopped three times on the way here."),
            Tr.T("Soldiers on every deck. Keep your head down and your receipts handy.") } },
        { "security_crackdown", new[] {
            Tr.T("Security's cracking down. They took my neighbour's whole stash and half his furniture."),
            Tr.T("With this crackdown, I wouldn't keep anything interesting on the shelves.") } },
        { "security_checkpoint", new[] {
            Tr.T("There's a new checkpoint on the lift. They went through my whole bag."),
            Tr.T("Took me twice as long to get here. Checkpoints everywhere.") } },
        { "security_budget_cut", new[] {
            Tr.T("Security's broke, I hear. Fewer patrols. Thieves are celebrating."),
            Tr.T("With the budget cut there's barely a uniform on the deck. Lock your door at night.") } },
        { "security_budget_increase", new[] {
            Tr.T("Security got more money. New uniforms, new guns, same attitude."),
            Tr.T("Bigger Security budget. That means more patrols, and more questions.") } },
        { "reduced_patrol", new[] {
            Tr.T("Patrols are thin this week. Good for some business, bad for others."),
            Tr.T("Hardly saw a patrol on the way. People are getting bold.") } },
        { "extra_patrol", new[] {
            Tr.T("Patrols everywhere. You can't sneeze without an officer asking what you ate."),
            Tr.T("Extra patrols this week. Careful what you sell.") } },
        { "surveillance_upgrade", new[] {
            Tr.T("New cameras on every corner. Smile."),
            Tr.T("They put cameras in the lift. Watch what you say, the walls have eyes now.") } },
        { "emergency_lockdown", new[] {
            Tr.T("The lockdown nearly kept me home. Half the decks are sealed."),
            Tr.T("Lockdown. I had to talk my way past two doors to get here.") } },
        { "tactical_deployment", new[] {
            Tr.T("Armored teams on the lower decks. Someone's in serious trouble."),
            Tr.T("Did you see the tactical teams? Rifles and everything. Nobody's saying what for.") } },
    };

    // Keys are English headlines; a story's title may be in the player's
    // language (it was translated when it was printed).
    private static bool TryNewsTalk(string title, out string[] said)
    {
        if (NewsTalk.TryGetValue(title, out said))
        {
            return true;
        }

        foreach (KeyValuePair<string, string[]> e in NewsTalk)
        {
            if (Tr.T(e.Key) == title)
            {
                said = e.Value;
                return true;
            }
        }

        return false;
    }

    private static readonly string[] AugRumour =
    Tr.L(new[] {
        "My neighbour says her brother came back from the docks different. Probably nothing. Probably.",
        "You hear the aug stories? I thought it was just talk, but people keep telling them.",
        "Security put up scanner notices on our deck. Nobody reads them. Maybe they should.",
        "Someone on my block forgot his own daughter's name. Says he's just tired."
    });

    private static readonly string[] AugPanic =
    Tr.L(new[] {
        "Half my block is gone. Not dead. Gone. They still walk around with the same faces.",
        "Security's doubling patrols and it doesn't matter. They're everywhere. Are you even checking anymore?",
        "If they stop hiding, it's over. That's what everyone says. Nobody says when.",
        "I don't open my door after dark. Neither should you. Scan everyone, please.",
        "My sister came by yesterday. I didn't let her in. I don't know if that makes me smart or a monster."
    });

    private static readonly string[] AugFear =
    Tr.L(new[] {
        "People keep saying their neighbours aren't themselves anymore. You hear that too?",
        "My block put a lock on the stairwell. Nobody says why. Everybody knows why.",
        "I check people's eyes for aug tells now. Did you check mine?",
        "They say the augs spread through families. I stopped visiting mine.",
        "A neighbour's cousin got taken over by an aug last week. Still smiles at everyone like nothing happened."
    });

    // ----- temperament ----------------------------------------------------

    private static readonly string[] Sharp =
    Tr.L(new[] {
        "Before you start: I know what everything here is worth.",
        "I've been reading the market reports. Don't bother bluffing.",
        "Your scales are off by a hair. Just so you know I noticed.",
        "I compare prices across six shops. You're number four."
    });

    private static readonly string[] Gullible =
    Tr.L(new[] {
        "A man on the stairs sold me a lucky charm. Works great so far!",
        "I trust you. You've got an honest face. I think.",
        "Is it true the Upper Levels have real sunlight? Someone told me.",
        "My friend says everything here is a bargain. Is that right?"
    });

    private static readonly string[] Flush =
    Tr.L(new[] {
        "Had a good week. Don't let me spend it all at once.",
        "Money's not a problem today. Taste might be.",
        "Got paid. Feeling generous. Briefly."
    });

    private static readonly string[] Broke =
    Tr.L(new[] {
        "I'll be honest, I'm counting every credit today.",
        "Rent took almost everything. Show me cheap.",
        "Do you take promises? No? Worth asking.",
        "I've been eating nutrifruit three meals a day. Don't judge."
    });

    private static readonly string[] Connected =
    Tr.L(new[] {
        "I know people. Treat me well, and so will they.",
        "Somebody up the chain owes me. Might be useful to you someday.",
        "I hear things before the papers print them."
    });

    private static readonly string[] Loyal =
    Tr.L(new[] {
        "I don't shop around. Once I like a place, that's it.",
        "Been coming to this corridor for years. Not changing now.",
        "You treat me right, I keep coming. Simple."
    });

    // ----- faction and the rest -------------------------------------------

    private static readonly Dictionary<string, string[]> FactionTalk = new Dictionary<string, string[]>
    {
        { "FACTION_LOWER_LEVEL", new[]
            {
                Tr.T("Water pressure's down again on my deck."),
                Tr.T("Third power cut this week. We're used to it."),
                Tr.T("My neighbour grows mushrooms in his shower. Better than the market sells."),
                Tr.T("Kids are playing in the vents again. Someone's going to get stuck."),
                Tr.T("Ration lines were round the block this morning."),
                Tr.T("They raised the air tax. Air. Tax."),
                Tr.T("Somebody painted over the Security posters again.")
            } },
        { "FACTION_UPPER_LEVEL", new[]
            {
                Tr.T("The lifts down here are revolting. How do you live with it?"),
                Tr.T("I don't usually come this far down. Don't tell anyone."),
                Tr.T("My assistant normally handles this sort of errand."),
                Tr.T("Charming little place. Very... authentic."),
                Tr.T("The gala is next week. I need something nobody else has.")
            } },
        { "FACTION_BLACK_MARKET", new[]
            {
                Tr.T("Business is business. Don't ask, don't tell."),
                Tr.T("Prices are climbing on the dark side. Thought you'd want to know."),
                Tr.T("Somebody's been undercutting us. If it's you, stop."),
                Tr.T("Security took a cut of everything this week. Greedy."),
                Tr.T("Keep your eyes open. There's a new crew on the docks.")
            } },
        { "FACTION_REVOLUTION", new[]
            {
                Tr.T("The day's coming. When it does, remember whose side you were on."),
                Tr.T("Read the walls on your way home. We left a message."),
                Tr.T("They can't jail all of us."),
                Tr.T("Every credit you make, the Upper Levels take two."),
                Tr.T("Meeting's moved. If you know, you know.")
            } },
        { "FACTION_TOURIST", new[]
            {
                Tr.T("My guidebook said this level was 'gritty but authentic'. It undersold it."),
                Tr.T("Is it safe to walk back to the lift alone? Asking for me."),
                Tr.T("Everyone back home will be so jealous. Or worried."),
                Tr.T("Do you take off-station credits? I have so many of them."),
                Tr.T("Our tour guide left us at the noodle bar an hour ago."),
                Tr.T("I want something that screams 'I survived the Lower Levels'."),
                Tr.T("The air down here has a... flavour. Is that normal?"),
                Tr.T("Can I take a picture of your shop? For my feed."),
                Tr.T("The ship leaves in two days. I want to see everything."),
                Tr.T("Someone tried to sell me a 'genuine station rat'. I almost bought it.")
            } },
        { "FACTION_SECURITY", new[]
            {
                Tr.T("Routine visit. Probably."),
                Tr.T("Long shift. Don't make it longer."),
                Tr.T("We're watching this corridor. For your safety."),
                Tr.T("My sergeant would love an excuse. Don't give him one.")
            } }
    };

    private static readonly string[] Ambient =
    Tr.L(new[] {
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
    });

    // ----- choosing -------------------------------------------------------

    // Someone you killed one of theirs, back to trade: what you said when they
    // faced you is what they bring up.
    private static string One(params string[] lines)
    {
        return lines[Rng.Next(lines.Length)];
    }

    private static string ReckonLine(Person p)
    {
        if (string.IsNullOrEmpty(p.BloodFor) || string.IsNullOrEmpty(p.ReckonStance))
        {
            return null;
        }

        string k = First(p.BloodFor);
        switch (p.ReckonStance)
        {
            case "sorry": return One(Tr.T("You said you were sorry about ") + k + Tr.T(". I'm still deciding if I believe it."), Tr.T("I remember you said sorry. I remember ") + k + Tr.T(" more."));
            case "paid": return One(Tr.T("You paid for ") + k + Tr.T("'s burial. I still see ") + k + Tr.T(" when I look at you."), Tr.T("Your money bought ") + k + Tr.T(" a stone. It didn't buy you anything."));
            case "refused": return One(Tr.T("I threw your money back once. Don't offer it again."), Tr.T("I'm only here because nobody else has what I need. ") + k + Tr.T(" would hate this."));
            case "believed": return One(Tr.T("I asked around about ") + k + Tr.T(". Nobody's told me you lied. Yet."), Tr.T("If ") + k + Tr.T(" really drew first... I don't know. Just sell me what I need."));
            case "caught": return One(Tr.T("You lied to my face about ") + k + Tr.T(". Let's keep this short."), Tr.T("Liar. Ring it up and I'll go."));
            case "cowed": return One(string.Format(Tr.T("Last time you pointed a shotgun at me over {0}. Just sell me what I need."), k), Tr.T("I said I'd let it go. I lied to you, the way you lie to everyone."));
            case "gun": return One(string.Format(Tr.T("You pulled a gun on me over {0}. I'm still standing."), k), Tr.T("Shotgun's under the counter, I know. Ring it up."));
            case "out": return One(Tr.T("You threw me out over ") + k + Tr.T(". I came back. Think about that."), Tr.T("Last time you told me to get out. I'm still here."));
            default: return null;
        }
    }

    public static void Add(StoreClient c, Person p)
    {
        if (c == null || p == null || p.Unique || Infection.Taken(p) || c.mainDialogue == null)
        {
            return;
        }

        // Someone with a grudge always lets you know, and says why when it's
        // something you did to them.
        if (p.Grudge)
        {
            List<string> cold = new List<string> { ReckonLine(p) ?? GrudgeLine(p) };
            Insert(c, cold, false, null);
            return;
        }

        // Someone sent them, or someone they sent told them how it went.
        string word = Referrals.Opener(p) ?? Gossip.Opener(p);
        if (word != null)
        {
            Insert(c, new List<string> { word }, false, null);
            return;
        }

        // The lottery representative is at work, selling tickets: no family
        // errands or small talk about shopping.
        if (Rng.Next(100) >= 80 || c.identifier == "lotteryRep" || (c.identifier != null && c.identifier.StartsWith("billy", StringComparison.Ordinal)))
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
        bool aside = false;
        for (int i = 0; i < lines && options.Count > 0; i++)
        {
            Option pick = Pick(options);
            options.Remove(pick);
            options.RemoveAll(o => Topic(o.Pool) == Topic(pick.Pool));
            Said(pick.Pool);
            said.Add(Fill(pick.Pool[Rng.Next(pick.Pool.Length)], pick.Vars));
            aside |= i == 0 && pick.Aside;
        }

        Insert(c, said, aside, null);
    }

    // Debug: what this person might bring up, with weights.
    public static string DebugOptions(Person p, StoreClient c)
    {
        List<Option> o = Gather(p, c);
        int total = o.Sum(x => x.Weight);
        return string.Join("\n", o.Select(x => x.Weight + "/" + total + "  " + (x.Pool.Length > 0 ? x.Pool[0] : "")).ToArray());
    }

    private static readonly string[] HeardKilling =
    {
        Tr.T("Heard {kin} didn't walk out of here. I'll be quick."),
        Tr.T("So this is the counter where {kin} got shot. Lovely."),
        Tr.T("People are saying a customer died right where I'm standing."),
        Tr.T("I nearly didn't come. After what happened to {kin}."),
        Tr.T("Is that what I think it is on the floor? Never mind. Don't tell me.")
    };

    private static readonly string[] HeardRobbery =
    {
        Tr.T("Word is you held up {kin} with that shotgun. I've got nothing worth taking."),
        Tr.T("I heard what you did to {kin}. Keep your hands where I can see them."),
        Tr.T("People say you rob customers now. I'll keep this short."),
        Tr.T("{kin} told half the corridor about you and that gun."),
        Tr.T("Saw the paper. A shopkeeper robbing customers. Didn't think it'd be you.")
    };

    private static readonly string[] HeardDisarmed =
    Tr.L(new[] {
        "Heard Security took your shotgun. Can't say I'm sorry.",
        "No gun behind the counter these days, I hear. Good.",
        "They say Security's holding your shotgun. Feels safer in here already."
    });

    // Security building a case on you: the corridor notices before you do.
    private static readonly string[] HeardInvestigation =
    Tr.L(new[] {
        "Security's been asking around the corridor about you.",
        "An officer asked me what you sell here. I said I didn't know.",
        "Word is there's a file on you at Security. A thick one."
    });

    private static readonly string[] HeardCaseClosing =
    Tr.L(new[] {
        "Security's been to every stall on this level asking about you. I'd keep a bag packed.",
        "Someone saw your name on an officer's tablet. Just saying.",
        "People say Security's about to come for you. I came anyway."
    });

    private static readonly string[] HeardWrecked =
    Tr.L(new[] {
        "Someone really went to town on your storefront.",
        "Nice paint job on the shutter. Who did you upset?",
        "Your front's a mess. People are saying you had it coming."
    });

    private static readonly string[] GrudgeEnds = Tr.L(new[] { "I haven't forgotten.", "Don't think I've let it go.", "So don't expect a smile.", "Remember that when you name your price.", "I'm only here because I have to be." });

    private static string GrudgeLine(Person p)
    {
        string why = p.GrudgeWhy;
        if (string.IsNullOrEmpty(why))
        {
            return Fill(Grudge[Rng.Next(Grudge.Length)], new Dictionary<string, string> { { "me", First(p.Name) }, { "fac", People.FactionName(p.Faction) }, { "rel", "family" } });
        }

        // "you held them at gunpoint" -> "You held me at gunpoint."
        return People.WhyText(why, true) + " " + GrudgeEnds[Rng.Next(GrudgeEnds.Length)];
    }

    // Said on the way in after their pitch, about something else (the news,
    // people they know, the station): it opens with a word that turns to it
    // ("One more thing."), so it doesn't read as part of what they came for.
    private static readonly string[] Leads = Tr.L(new[] {
        "One more thing.",
        "Oh, and before I forget.",
        "Anyway.",
        "Something else, while I'm here."
    });

    // About you, how they feel coming in: no lead, it's what they open with.
    private static HashSet<string[]> _direct;

    private static bool Direct(string[] pool)
    {
        if (_direct == null)
        {
            _direct = new HashSet<string[]> { Grudge, WasShot, Lied, Squeezed, Favoured, Trusted, RegularBuyer, Returning, FirstVisit, Loyal, Gullible, Sharp, Broke, Flush, Vendetta, KinKilledByYou };
        }

        return _direct.Contains(pool);
    }

    // A line of the mod's for this customer, after everything they came in
    // saying and before any answers, never between two of their own lines.
    public static void Aside(StoreClient c, string line, string title = null)
    {
        if (c != null && c.mainDialogue != null && !string.IsNullOrEmpty(line))
        {
            Insert(c, new List<string> { line }, true, title);
        }
    }

    public static void Insert(StoreClient c, List<string> said)
    {
        Insert(c, said, false, null);
    }

    public static void Insert(StoreClient c, List<string> said, bool aside, string title)
    {
        Dialogue first = c.mainDialogue;
        if (first.choices != null && first.choices.Count > 0)
        {
            return;
        }

        // After everything they came in saying, before any answers: put in
        // after the greeting, it cut into their own pitch ("Nutrifruit,
        // interested? / [gossip] / Picked them myself"). Whatever their last
        // line did when it finished (open the trade) now happens after ours.
        Dialogue after = first;
        int guard = 0;
        while (after.nextDialogue != null && (after.nextDialogue.choices == null || after.nextDialogue.choices.Count == 0) && guard++ < 40)
        {
            after = after.nextDialogue;
        }

        int theirs = 1;
        for (Dialogue x = first; x != after && x != null && theirs < 40; x = x.nextDialogue)
        {
            theirs++;
        }

        if (aside && theirs >= 2 && said.Count > 0)
        {
            said[0] = Leads[Rng.Next(Leads.Length)] + " " + said[0];
        }

        Action end = after.endAction;
        float delay = after.endActionDelay;
        after.endAction = null;
        foreach (string line in said)
        {
            Dialogue d = new Dialogue();
            d.SetText(title ?? c.displayName, line);
            d.nextDialogue = after.nextDialogue;
            after.nextDialogue = d;
            after = d;
        }

        after.endAction = end;
        after.endActionDelay = delay;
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
            case "family": return Tr.T("relative");
            case "partner": return Tr.T("partner");
            case "ex": return Tr.T("ex");
            case "friend": return Tr.T("friend");
            case "crew": return Tr.T("crewmate");
            case "rival": return Tr.T("rival");
            case "follows": return Tr.T("boss");
            case "leads": return Tr.T("people");
            default: return Tr.T("acquaintance");
        }
    }

    // What's been talked about today: a topic someone already brought up
    // isn't raised again by the next customer (two in a row about cousins
    // taken by augs). Aug fear and the "not themselves" story are one topic.
    private static readonly Dictionary<object, int> SaidToday = new Dictionary<object, int>();
    private static int _saidDay = -1;
    private static readonly object AugTopic = new object();

    private static object Topic(string[] pool)
    {
        string[] residents;
        if (pool == AugFear || pool == AugRumour || pool == AugPanic || (NewsTalk.TryGetValue("Residents report relatives \"not themselves\"", out residents) && pool == residents))
        {
            return AugTopic;
        }

        return pool;
    }

    private static void Said(string[] pool)
    {
        if (_saidDay != People.Today())
        {
            _saidDay = People.Today();
            SaidToday.Clear();
        }

        object t = Topic(pool);
        int n;
        SaidToday.TryGetValue(t, out n);
        SaidToday[t] = n + 1;
    }

    // How often a topic can come up in a day: once, except the augs, which
    // people talk about more the further they spread (up to four times).
    private static int Cap(object topic)
    {
        if (topic != AugTopic)
        {
            return 1;
        }

        PlayerStore store = PlayerStore.Instance;
        int presence = store != null ? store.augPresence : 0;
        return 1 + Math.Min(3, presence / 25);
    }

    private static void Add(List<Option> list, int weight, string[] pool, Dictionary<string, string> vars)
    {
        int n;
        if (_saidDay == People.Today() && SaidToday.TryGetValue(Topic(pool), out n) && n >= Cap(Topic(pool)))
        {
            return;
        }

        list.Add(new Option { Weight = weight, Pool = pool, Vars = vars, Aside = !Direct(pool) });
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

        // The holidays, and what you gave to Santa's drive (Holiday.cs).
        foreach (KeyValuePair<int, string[]> h in Holiday.Talk(p))
        {
            Add(o, h.Key, h.Value, me);
        }

        // Thieves and the black market talk about where you stand with them.
        int streetBand = Street.Cred >= 30 && !p.Grudge ? 1 : Street.Cred <= -30 ? -1 : 0;
        string[] street = Street.IsCriminal(c) ? Street.Lines(streetBand) : null;
        if (street != null)
        {
            Add(o, 60, street, me);
            if (o.Count > 0 && o[o.Count - 1].Pool == street)
            {
                o[o.Count - 1].Aside = false;
            }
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

        if (p.CaughtLying > 0)
        {
            Add(o, 35, Lied, me);
        }

        // Bargains they remember (BargainPatch).
        if (p.Squeezed > 0)
        {
            Add(o, 35, Squeezed, me);
        }
        else if (p.Favoured > 0 && !p.Grudge)
        {
            Add(o, 25, Favoured, me);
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

        // What the corridor says you've been doing.
        int now = People.Today();
        GunpointState rec = Confiscation.State;
        if (rec != null && rec.Kills.Any(d => now - d <= 6) && !string.Equals(rec.LastKilled, p.Name))
        {
            Add(o, 35, HeardKilling, new Dictionary<string, string> { { "kin", rec.LastKilled ?? "someone" } });
        }

        if (rec != null && rec.Robberies.Any(d => now - d <= 6) && !string.IsNullOrEmpty(rec.LastVictim) && rec.LastVictim != p.Name)
        {
            Add(o, 35, HeardRobbery, new Dictionary<string, string> { { "kin", rec.LastVictim } });
        }

        if (rec != null && rec.Confiscated)
        {
            Add(o, 20, HeardDisarmed, me);
        }

        if (PlayerStore.Instance != null && PlayerStore.Instance.isVandalized)
        {
            // Who wrecked it decides what they say: the Butcher getting back at
            // you is not the same as a faction you angered.
            string who;
            string cause = Wreck.Cause(out who);
            if (cause == "revenge")
            {
                bool crooked = Street.IsCriminal(c) || p.Faction == "FACTION_BLACK_MARKET";
                Add(o, 30, crooked ? Wreck.RevengeCrooked : Wreck.RevengeOrdinary, new Dictionary<string, string> { { "who", who } });
            }
            else if (cause == "faction")
            {
                Add(o, 25, p.Faction == who ? Wreck.FactionOwn : Wreck.FactionOther, new Dictionary<string, string> { { "fac", People.FactionName(who) } });
            }
            else
            {
                Add(o, 20, HeardWrecked, me);
            }
        }

        SecData sec = PlayerStore.Instance != null ? PlayerStore.Instance.secData : null;
        if (sec != null && sec.GetTotalCrimeValue() >= 100 && sec.evidenceLevel >= 50)
        {
            Add(o, sec.evidenceLevel >= 90 ? 30 : 15, sec.evidenceLevel >= 90 ? HeardCaseClosing : HeardInvestigation, me);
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
                    { "rel", Kin.RoleName(link, q) ?? RelWord(link.Kind) },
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
                    me["rel"] = Kin.RoleName(link, q) ?? RelWord(link.Kind);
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
            string[] said;
            if (TryNewsTalk(h.Key ?? h.Title ?? "", out said))
            {
                Add(o, 12, said, me);
            }
        }

        int taken = 0;
        foreach (Person q in People.State.All.Values)
        {
            if (Infection.Taken(q))
            {
                taken++;
            }
        }

        // The augs come up more the further they've spread (the game's aug
        // presence), from rumours to fear to panic, and more often when
        // people the player knows have been taken.
        PlayerStore st = PlayerStore.Instance;
        int presence = st != null ? st.augPresence : 0;
        if (presence >= 80)
        {
            Add(o, 10 + presence / 4 + 2 * Math.Min(taken, 10), AugPanic, me);
        }
        else if (presence >= 50 || taken >= 2)
        {
            Add(o, 8 + presence / 5 + 2 * Math.Min(taken, 10), AugFear, me);
        }
        else if (presence >= 20)
        {
            Add(o, 6 + presence / 5, AugRumour, me);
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
