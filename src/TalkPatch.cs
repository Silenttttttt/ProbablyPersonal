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

    // Someone you overcharged, or squeezed on their own goods.
    private static readonly string[] Squeezed =
    {
        "Same prices as last time? Or are you feeling greedy again?",
        "I checked what you charged me last time. I know what that stuff's worth.",
        "Let's keep it honest today. I still remember the last deal.",
        "You squeezed me last time. I'm only here because the next shop's worse."
    };

    // Someone you gave a good price.
    private static readonly string[] Favoured =
    {
        "You gave me a good price last time. I haven't forgotten.",
        "I told my people you were fair with me. Don't prove me wrong.",
        "Came back because you treated me right last time.",
        "Last time you went easy on me. Least I can do is buy here again."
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

    // What people say about the news. Nobody reads a headline out loud: they
    // pass on what they heard, and most of the mod's stories happened at
    // your counter, so they know who they're talking to. Keyed by the
    // headline (the mod's own stories) or the world event id.
    private static readonly Dictionary<string, string[]> NewsTalk = new Dictionary<string, string[]>
    {
        { "Shopkeeper pulls a shotgun over a debt", new[] {
            "Heard you pulled the shotgun on someone over a tab. Half the corridor says good for you. The other half's counting what they owe.",
            "People are saying you'll point a gun at a debtor now. I always pay, just so you know." } },
        { "Fugitive turned in at shop counter", new[] {
            "Heard you handed a fugitive to Security right at this counter. Some call it civic duty. Some call it something else.",
            "My whole block's arguing about you turning that fugitive in. I'm staying out of it." } },
        { "Fraud arrest on the Lower Levels", new[] {
            "That forger got picked up. Heard it was you who pressed charges. Good. Fakes make everyone look bad.",
            "One less fake-seller on the deck, and I hear that's your doing." } },
        { "Corridor shop's quiet kindness", new[] {
            "Someone's been telling everyone a shopkeeper helped them out when they were broke. Sounded like you.",
            "Heard a story about a shop that gave somebody what they needed on credit, and they came back and paid. Doesn't happen much down here." } },
        { "Aug put down at corridor shop", new[] {
            "They say an aug walked in here wearing someone's face, and you shot it. The family thanked you. Can you imagine being thanked for that?",
            "That aug you shot... the family says it hadn't been him for days. I keep looking at my neighbours now." } },
        { "Residents report relatives \"not themselves\"", new[] {
            "People keep saying their relatives come home wrong. Smiling too much. I don't sleep well anymore.",
            "Everyone's got a cousin who's \"not themselves\" lately. It's not funny anymore." } },
        { "Officer shot on duty", new[] {
            "An officer got shot at your counter, they say. Security's been in a mood ever since.",
            "Heard a Security officer took a bullet in here. Expect a lot more uniforms." } },
        { "Officer killed in shop", new[] {
            "An officer died at your counter. Somebody painted thanks on the wall on Deck 3. Security scrubbed it off twice.",
            "Security lost one of theirs in your shop. They're going to make the whole corridor pay for it." } },
        { "Patients sickened at Lower Levels clinic", new[] {
            "The clinic made people sick. Bad supplies from some corridor shop, they're saying. Check your stock, will you?",
            "Heard patients got worse at the clinic, not better. Somebody sold them bad goods." } },
        { "Overdose on Deck 4", new[] {
            "Someone on Deck 4 took too much of something. Bought it at a shop, they say. Heartbroken, poor thing.",
            "There was a funeral on Deck 4. Pills from a corridor shop. Nobody's saying which." } },
        { "Neighbours pull together", new[] {
            "Deck 4 looked after one of their own this week. A shop sent supplies, I heard. Nice to hear something good.",
            "Somebody was in a bad way and the whole block nursed them through it. That's the corridor at its best." } },
        { "Break-in on Deck 4", new[] {
            "Someone broke down a door on Deck 4 to get at an ex. Tools came from a shop the day before, they say.",
            "Heard about the break-in? Love makes people stupid. And somebody sold them the crowbar." } },
        { "Radioactive barrels found in shop", new[] {
            "Security found corporate waste in your shop, they say. Glowing barrels, right where people buy food.",
            "Is it true about the barrels Security dug out of your back room? I'm keeping my distance from it." } },
        { "Board official wounded in shop", new[] {
            "Heard you shot the Trade Board woman. She lived. She'll remember, too.",
            "Heard the Board official got shot doing her rounds in here. Nobody's crying about it, but nobody's saying it out loud either." } },
        { "Trade Board official killed", new[] {
            "The Board official's dead. Shot at your counter, they say. They're sending someone new, and she'll be worse.",
            "So you finally shot the Trade Board woman. Half the shopkeepers on the deck are pretending to be sad." } },
        { "Trade Board official arrested for extortion", new[] {
            "The Board woman got arrested for shaking down shops. Heard you reported her. That took nerve.",
            "Heard you reported the Board official for all those \"donations\". About time." } },
        { "Shouting match turns into brawl on Deck 4", new[] {
            "There was a fight on Deck 4. Someone's ex, someone's new partner. Both in the clinic now.",
            "Deck 4 had a brawl over a breakup. Everyone was watching. Nobody stepped in." } },
        { "Addict checks into clinic", new[] {
            "Someone paid for an addict's clinic bed. A shopkeeper, they say. Was that you?",
            "Heard an addict from around here is clean and in the clinic. Somebody paid the fee for them." } },
        { "Wanted fugitive shot dead", new[] {
            "A wanted face got shot dead at your counter. Bounty paid. Their friends weren't happy.",
            "They say a fugitive died in here. Security's pleased. Their crew isn't." } },
        { "Shooting at corridor shop", new[] {
            "Somebody got shot in your shop. Neighbours say you fired first. I'm just telling you what they say.",
            "Heard about the shooting in here? People are nervous to walk up to your counter." } },
        { "Third body this week", new[] {
            "Three bodies in your shop in a week, people are saying. My mother told me not to come here.",
            "They're counting the dead in here. I came anyway. Don't make me regret it." } },
        { "Revolution sympathizer detained", new[] {
            "Security took a Revolution kid from your counter. The Revolution's calling you a collaborator.",
            "Heard you called Security on a Revolution sympathizer. That kind of thing gets remembered." } },
        { "Arrest at corridor shop", new[] {
            "Somebody got led out of your shop in cuffs. You raised the alarm, they say.",
            "Saw Security marching someone out of here. People are watching what they say at your counter now." } },
        { "Shop wrecked overnight", new[] {
            "Your shop got smashed up overnight. Everyone knows why. Nobody's saying.",
            "Heard your front got wrecked last night. Somebody's crew settling a score." } },
        { "Scene at corridor shop", new[] {
            "Someone tore your counter apart over a dead relative. Nobody called Security. Says a lot.",
            "Heard about the scene in here? Grief does that to people." } },
        { "Corridor feud quietly ends", new[] {
            "That feud with the crews just stopped. No shots, nothing. Somebody paid somebody.",
            "The crews have gone quiet about you. Wild's work, I'd bet." } },
        { "Extortion charges against Trade Board official dropped", new[] {
            "The Board woman's out. Witnesses changed their minds. Funny how that happens.",
            "They let the Trade Board official go. Procedural matter, Security says. Sure." } },
        { "martial_law", new[] {
            "Martial law. I got stopped three times on the way here.",
            "Soldiers on every deck. Keep your head down and your receipts handy." } },
        { "security_crackdown", new[] {
            "Security's cracking down. They took my neighbour's whole stash and half his furniture.",
            "With this crackdown, I wouldn't keep anything interesting on the shelves." } },
        { "security_checkpoint", new[] {
            "There's a new checkpoint on the lift. They went through my whole bag.",
            "Took me twice as long to get here. Checkpoints everywhere." } },
        { "security_budget_cut", new[] {
            "Security's broke, I hear. Fewer patrols. Thieves are celebrating.",
            "With the budget cut there's barely a uniform on the deck. Lock your door at night." } },
        { "security_budget_increase", new[] {
            "Security got more money. New uniforms, new guns, same attitude.",
            "Bigger Security budget. That means more patrols, and more questions." } },
        { "reduced_patrol", new[] {
            "Patrols are thin this week. Good for some business, bad for others.",
            "Hardly saw a patrol on the way. People are getting bold." } },
        { "extra_patrol", new[] {
            "Patrols everywhere. You can't sneeze without an officer asking what you ate.",
            "Extra patrols this week. Careful what you sell." } },
        { "surveillance_upgrade", new[] {
            "New cameras on every corner. Smile.",
            "They put cameras in the lift. Watch what you say, the walls have eyes now." } },
        { "emergency_lockdown", new[] {
            "The lockdown nearly kept me home. Half the decks are sealed.",
            "Lockdown. I had to talk my way past two doors to get here." } },
        { "tactical_deployment", new[] {
            "Armored teams on the lower decks. Someone's in serious trouble.",
            "Did you see the tactical teams? Rifles and everything. Nobody's saying what for." } },
    };

    private static readonly string[] AugFear =
    {
        "People keep saying their neighbours aren't themselves anymore. You hear that too?",
        "My block put a lock on the stairwell. Nobody says why. Everybody knows why.",
        "I check people's eyes for aug tells now. Did you check mine?",
        "They say the augs spread through families. I stopped visiting mine.",
        "A neighbour's cousin got taken over by an aug last week. Still smiles at everyone like nothing happened."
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
            case "sorry": return One("You said you were sorry about " + k + ". I'm still deciding if I believe it.", "I remember you said sorry. I remember " + k + " more.");
            case "paid": return One("You paid for " + k + "'s burial. I still see " + k + " when I look at you.", "Your money bought " + k + " a stone. It didn't buy you anything.");
            case "refused": return One("I threw your money back once. Don't offer it again.", "I'm only here because nobody else has what I need. " + k + " would hate this.");
            case "believed": return One("I asked around about " + k + ". Nobody's told me you lied. Yet.", "If " + k + " really drew first... I don't know. Just sell me what I need.");
            case "caught": return One("You lied to my face about " + k + ". Let's keep this short.", "Liar. Ring it up and I'll go.");
            case "out": return One("You threw me out over " + k + ". I came back. Think about that.", "Last time you told me to get out. I'm still here.");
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
            Insert(c, cold);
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
            options.RemoveAll(o => Topic(o.Pool) == Topic(pick.Pool));
            Said(pick.Pool);
            said.Add(Fill(pick.Pool[Rng.Next(pick.Pool.Length)], pick.Vars));
        }

        Insert(c, said);
    }

    private static readonly string[] HeardKilling =
    {
        "Heard {kin} didn't walk out of here. I'll be quick.",
        "So this is the counter where {kin} got shot. Lovely.",
        "People are saying a customer died right where I'm standing.",
        "I nearly didn't come. After what happened to {kin}.",
        "Is that what I think it is on the floor? Never mind. Don't tell me."
    };

    private static readonly string[] HeardRobbery =
    {
        "Word is you held up {kin} with that shotgun. I've got nothing worth taking.",
        "I heard what you did to {kin}. Keep your hands where I can see them.",
        "People say you rob customers now. I'll keep this short.",
        "{kin} told half the corridor about you and that gun.",
        "Saw the paper. A shopkeeper robbing customers. Didn't think it'd be you."
    };

    private static readonly string[] HeardDisarmed =
    {
        "Heard Security took your shotgun. Can't say I'm sorry.",
        "No gun behind the counter these days, I hear. Good.",
        "They say Security's holding your shotgun. Feels safer in here already."
    };

    private static readonly string[] HeardWrecked =
    {
        "Someone really went to town on your storefront.",
        "Nice paint job on the shutter. Who did you upset?",
        "Your front's a mess. People are saying you had it coming."
    };

    private static readonly string[] GrudgeEnds = { "I haven't forgotten.", "Don't think I've let it go.", "So don't expect a smile.", "Remember that when you name your price.", "I'm only here because I have to be." };

    private static string GrudgeLine(Person p)
    {
        string why = p.GrudgeWhy;
        if (string.IsNullOrEmpty(why))
        {
            return Fill(Grudge[Rng.Next(Grudge.Length)], new Dictionary<string, string> { { "me", First(p.Name) }, { "fac", People.FactionName(p.Faction) }, { "rel", "family" } });
        }

        // "you held them at gunpoint" -> "You held me at gunpoint."
        string said = System.Text.RegularExpressions.Regex.Replace(why, @"\b(them|their|they)\b", m => m.Value == "them" ? "me" : m.Value == "their" ? "my" : "I");
        return People.Capital(said) + ". " + GrudgeEnds[Rng.Next(GrudgeEnds.Length)];
    }

    private static void Insert(StoreClient c, List<string> said)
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

        Action end = after.endAction;
        float delay = after.endActionDelay;
        after.endAction = null;
        foreach (string line in said)
        {
            Dialogue d = new Dialogue();
            d.SetText(c.displayName, line);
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
            case "family": return "relative";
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

    // What's been talked about today: a topic someone already brought up
    // isn't raised again by the next customer (two in a row about cousins
    // taken by augs). Aug fear and the "not themselves" story are one topic.
    private static readonly HashSet<object> SaidToday = new HashSet<object>();
    private static int _saidDay = -1;
    private static readonly object AugTopic = new object();

    private static object Topic(string[] pool)
    {
        string[] residents;
        if (pool == AugFear || (NewsTalk.TryGetValue("Residents report relatives \"not themselves\"", out residents) && pool == residents))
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

        SaidToday.Add(Topic(pool));
    }

    private static void Add(List<Option> list, int weight, string[] pool, Dictionary<string, string> vars)
    {
        if (_saidDay == People.Today() && SaidToday.Contains(Topic(pool)))
        {
            return;
        }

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
            Add(o, 20, HeardWrecked, me);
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
            if (NewsTalk.TryGetValue(h.Key ?? h.Title ?? "", out said))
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
