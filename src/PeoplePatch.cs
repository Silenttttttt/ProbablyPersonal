using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Newtonsoft.Json;

// People: every customer is a persistent individual.
//
// Vanilla has no notion of a person. A walk-in is a fresh copy of a template
// ("Lower Level Citizen") with a random portrait, and only a handful of
// hard-coded characters (Lou, Officer Lun, the Butcher...) remember being shot
// or arrested. This file gives each template a small roster of named people
// with a fixed face and one trait, tracks what the player did to each of them,
// and makes death and arrest stick:
//   - a dead person never comes back; an arrested one is gone for their
//     sentence and returns holding a grudge;
//   - killing or arresting a named faction figure costs real standing with
//     that faction, starts a vendetta (fewer of their people visit) and brings
//     a retaliation against the storefront.
public sealed class Person
{
    public string Id;
    public string Archetype;
    public string Name;
    public string Role;
    public string Sprite;
    public string Faction;
    public string Trait;
    public bool Unique;
    public bool Grudge;
    public string GrudgeWhy;
    public int Visits;
    public int Shot;
    public int GoodTrades;
    public int Fate;        // 0 alive, 1 dead, 2 jailed
    public int FateDay;
    public int ReleaseDay;
    public List<Link> Links = new List<Link>();
    public string BloodFor;
    public int Fury;          // how hard they took the death behind BloodFor: 1 work tie, 2 friend, 3 family; more if you robbed them first
    public bool Settled;
    public string FavorFor;
    public bool OffScreen;  // mentioned by someone, never walked in (yet)
    public int AugDay = -1; // day an aug took them over; -1 = still themselves
    public int EarsDay = -1; // day Wild's people told you they were taken (AugUpgrades, 1.0.91)
    public int AugBoostUntil;
    public double TrustXp;  // progress toward the next point of trust
    public int TrustDay = -1;
    public int TrustToday;  // points of trust earned on TrustDay
    public int FakeDebt;    // credits owed for fakes they sold you (FakeTrade)
    public int FakeCount;   // fakes of theirs you found out
    public bool FakeDenied; // denied it to your face: reportable as fraud
    public int CaughtLying; // times they caught a false label on what you sold them (CaughtLying, 1.0.67)
    public bool FakeAvoids; // won't come back about it: keeps away until it counts as a denial
    public string FakeWhat;
    public int FakeDueDay = -1; // day they are due back at the counter about the fake
    public int FakeMisses;      // came back and paid only part of it
    public string FromMod;      // a character another mod added (its mod id)
    public bool Needed;         // someone the game keeps sending (a board, a permit, a story beat): never killed off-screen (1.0.99)
    public int TabDebt;         // credits they owe on tab (Tab)
    public int TabDueDay = -1;  // day they are due back to settle it
    public int TabMisses;       // times they came back without paying
    public int Favoured;        // bargains in their favour (discounts, paid more)
    public int Squeezed;        // markups they swallowed, discounts squeezed out of them
    public int FirstDay = -1;   // day they first walked in (tracked since 1.0.26)
    public string FeudWith;     // the rival they asked you for a weapon against (Feuds)
    public int FeudAskDay = -1;
    public int ArmedDay = -1;   // day you sold them that weapon
    public int ConDay = -1;     // day their plea turned out to be a con (PleaTalk.Con)
    public int BloodDay = -1;   // day they come to the counter about a death you caused
    public int AugTruthDay = -1; // a taken person you shot whom nobody saw as an aug: day it comes out
    public int AugCharged;       // manslaughter statements given against you over them (withdrawn when it comes out)
    public bool AugMorgue;       // Security ruled the killing manslaughter; the autopsy will clear you (1.0.50)
    public bool AugDropped;      // their death already counted against the aug presence (1.0.62)
    public int MorgueCharge;     // the manslaughter charge over a person the autopsy hasn't reported on yet (1.0.71)
    public int AugSecCharge;     // Security's own manslaughter charge over them (dropped by the autopsy)
    public int MorgueDay = -1;   // a person Security couldn't rule on at the counter: the day the autopsy reports (no implants)
    public int MournUntil = -1; // after facing you about it, they don't come in to trade until this day
    public string ReckonStance; // what you said when they faced you: sorry, paid, refused, believed, caught, out, cowed, gun
    public bool ArmedGun;
    public int LastDay = -1;    // day they last walked in
    public string PleaWord;     // what they remember of your answer to a plea (PleaTalk.Recall)
    public int DealtContra;     // credits of contraband you sold them (SellOut)
    public int BoughtHot;       // credits of contraband or stolen goods you bought from them
    public int HeldUp;          // times you held them at gunpoint
    public int QuestionedDay = -1; // the arrest (FateDay) Security already questioned them over
    public string PleaWordFrom; // whose plea it was, when they only heard about it
    public bool PleaWordTold;   // already brought it up at the counter
    public string SentBy;       // who sent them here (Referrals, 1.1.0)
    public string SentWhy;
    public int SentDay = -1;
    public bool SentTold;       // whoever sent them has heard how it went
    public int Sent;            // how many people they have sent you
    public int NoSendUntil = -1; // you wronged someone they sent: they send nobody until this day
    public int AskedDay = -1;   // day they last asked to send someone
    public string SentNews;     // how it went for someone they sent, to bring up at the counter: good, bad
    public string SentNewsOf;
    public int Heard;           // what others told them about you, 3 to -3 (Gossip, 1.1.0)
    public string HeardFrom;
    public string HeardWhat;    // the deed (Gossip.Story), and who it happened to
    public string HeardOf;
    public bool Helped;         // you gave them something for nothing
    public int Owes;            // favours: above 0 they owe you, below 0 you owe them (Favours, 1.2.0)
    public int CollectDay = -1; // day they come about it
    public bool SignedFor;      // you signed their paper against an order
    public int ToldDay = -100;  // day somebody last told you what they say about you
    public bool ServedOrder;    // you served them when Security's order said not to
    public int AskedAbout = -100; // day you last asked them around (AskAround, 1.2.0)
    public int HeardGoodDay = -1; // last day a deal went well for them
    public bool HeardTold;      // brought it up at the counter
    public bool PlainClothes;   // turned out to work for Security (Bulletins, 1.1.0)
}

public sealed class FateEvent
{
    public int Day;
    public string Name;
    public string Role;
    public string Faction;
    public string Kind;     // "killed", "arrested", "wrongly reported", "released"
    public bool Figure;
}

public sealed class PeopleState
{
    public int TrustVersion;
    public Dictionary<string, Person> All = new Dictionary<string, Person>();
    public List<FateEvent> Ledger = new List<FateEvent>();
    public Dictionary<string, int> VendettaUntil = new Dictionary<string, int>();
    public Dictionary<string, int> RetaliationDay = new Dictionary<string, int>();
    public HashSet<string> KnownTies = new HashSet<string>();
    public HashSet<string> PendingTies = new HashSet<string>(); // learned from tomorrow morning's report
    public int KnownVersion;
    public int RoleVersion;
    public Dictionary<string, string> ModClients = new Dictionary<string, string>(); // customer type -> the mod that makes it (1.0.97)
    public string WreckBy;     // who wrecked the storefront last (Wreck, 1.0.99)
    public int WreckDay = -100;
    public int BloodDay = -100; // a shooting at the counter (ShopMarks, 1.0.104)
    public int XmasGiven = -1;  // what you gave Santa's drive (Holiday, 1.0.104)
    public int XmasFakes;
    public int XmasDay = -100;
}

public sealed class PersonTag
{
    public Person Who;
    public bool Announced;
}

public static class People
{
    public const int Alive = 0;
    public const int Dead = 1;
    public const int Jailed = 2;

    private const string SaveKey = "MoreConsequences.People";
    private const int RosterCap = 5;

    public static PeopleState State = new PeopleState();
    private static readonly ConditionalWeakTable<StoreClient, PersonTag> ByClient = new ConditionalWeakTable<StoreClient, PersonTag>();
    private static readonly Random Rng = ModRandom.New();

    private static readonly string[] FemaleNames =
    {
        "Mara", "Ines", "Yuki", "Selin", "Anya", "Leila", "Nadia", "Petra", "Sora", "Irina", "Hana", "Amara",
        "Noor", "Elke", "Mei", "Freya", "Lena", "Zara", "Rosa", "Ada", "Sunita", "Thandi", "Yara", "Vera",
        "Odette", "Kalinda", "Marisol", "Ngozi", "Tove", "Aiko", "Beatriz", "Daria", "Esme", "Fatou", "Greta", "Hollis",
        "Ilse", "Jovana", "Kemi", "Lucia", "Magda", "Nell", "Oona", "Priya", "Quinn", "Rhea", "Sabine", "Tamsin",
        "Ulla", "Valka", "Wren", "Ximena", "Yetunde", "Zofia", "Alba", "Brigid", "Celeste", "Dunya", "Edda", "Femi",
        "Gisela", "Hira", "Ivy", "Juno", "Keziah", "Lior", "Mina", "Nalani", "Orla", "Paz", "Ronja", "Signe"
    };

    private static readonly string[] MaleNames =
    {
        "Dov", "Tomas", "Bram", "Kofi", "Rui", "Oskar", "Jun", "Emeka", "Matteo", "Dario", "Luc", "Viktor",
        "Caio", "Tariq", "Joao", "Idris", "Paolo", "Henk", "Kenji", "Milan", "Gus", "Rafael", "Nils", "Chidi",
        "Anselm", "Bao", "Cosmin", "Desmond", "Eitan", "Faisal", "Goran", "Hamid", "Ivo", "Jasper", "Kwame", "Lazlo",
        "Marek", "Nando", "Obi", "Pim", "Quentin", "Radu", "Sefu", "Teodor", "Ulrich", "Vasco", "Wim", "Xavi",
        "Yusuf", "Zoltan", "Abel", "Bastian", "Cyrus", "Dmitri", "Elias", "Fergus", "Gideon", "Hector", "Ilya", "Jonah",
        "Kasimir", "Leif", "Mosi", "Nestor", "Orrin", "Piet", "Roald", "Silas", "Taro", "Uriel", "Vik", "Wendell"
    };

    // The game names every face "male..." or "female...".
    private static readonly string[] FemaleWords = { "female", "woman", "women", "girl", "mother", "mom", "lady", "wife", "sister", "daughter", "grandma", "granny", "widow", "aunt", "madam", "queen", "nun" };
    private static readonly string[] MaleWords = { "man", "men", "boy", "father", "dad", "husband", "brother", "son", "grandpa", "uncle", "king", "monk", "sir", "gentleman" };

    private static bool HasWord(string text, string[] words)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        string t = " " + System.Text.RegularExpressions.Regex.Replace(text, "([a-z])([A-Z])", "$1 $2").ToLowerInvariant().Replace('_', ' ') + " ";
        foreach (string w in words)
        {
            if (t.Contains(" " + w + " ") || t.Contains(" " + w + "s "))
            {
                return true;
            }
        }

        return false;
    }

    // +1 a woman, -1 a man, 0 can't tell. The face decides first (the game
    // names faces "male..." / "female..."), then what the role says.
    // The game's portraits whose key doesn't say (cartel_handler is a man in
    // a yakuza suit; a coin toss named him Sabina). Checked by eye.
    private static readonly Dictionary<string, int> FaceGender = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        { "admin", 1 }, { "blackmailer", 1 }, { "retired_aquafarmer", 1 }, { "retired_chemist", 1 },
        { "cartel_handler", -1 }, { "case_enjoyer", -1 }, { "courrier", -1 }, { "inventor", -1 },
        { "merchant", -1 }, { "shadyMerchant", -1 }, { "waffle_enjoyer", -1 }
    };

    public static int Gender(string sprite, string role)
    {
        int known;
        if (!string.IsNullOrEmpty(sprite) && FaceGender.TryGetValue(sprite.EndsWith("_aug", StringComparison.Ordinal) ? sprite.Substring(0, sprite.Length - 4) : sprite, out known))
        {
            return known;
        }

        if (!string.IsNullOrEmpty(sprite))
        {
            if (sprite.StartsWith("female", StringComparison.OrdinalIgnoreCase) || HasWord(sprite, FemaleWords))
            {
                return 1;
            }

            if (sprite.StartsWith("male", StringComparison.OrdinalIgnoreCase) || HasWord(sprite, MaleWords))
            {
                return -1;
            }
        }

        if (HasWord(role, FemaleWords))
        {
            return 1;
        }

        return HasWord(role, MaleWords) ? -1 : 0;
    }

    private static string[] NamesFor(string sprite, string role = null)
    {
        int g = Gender(sprite, role);
        if (g > 0)
        {
            return FemaleNames;
        }

        if (g < 0)
        {
            return MaleNames;
        }

        return Rng.Next(2) == 0 ? FemaleNames : MaleNames;
    }

    // Same seed, same name: used to give a face a name that never changes.
    public static string StableFirst(bool female, uint seed)
    {
        string[] pool = female ? FemaleNames : MaleNames;
        return pool[(int)(seed % (uint)pool.Length)];
    }

    public static string StableLast(uint seed)
    {
        // Only the original 90 surnames: named officers keep their names
        // when the list grows.
        return LastNames[(int)((seed / 7u) % (uint)StableSurnames)];
    }

    public static string RandomName(bool female, string surname)
    {
        return FreshName(LeastUsed(female ? FemaleNames : MaleNames), surname);
    }

    private static string PickFirst(string sprite, string role = null)
    {
        return LeastUsed(NamesFor(sprite, role));
    }

    // A first name few people on the station already have, so the same name
    // doesn't keep walking in.
    private static string LeastUsed(string[] pool)
    {
        Dictionary<string, int> used = new Dictionary<string, int>();
        foreach (Person q in State.All.Values)
        {
            if (string.IsNullOrEmpty(q.Name))
            {
                continue;
            }

            int sp = q.Name.IndexOf(' ');
            string f = sp > 0 ? q.Name.Substring(0, sp) : q.Name;
            int n;
            used.TryGetValue(f, out n);
            used[f] = n + 1;
        }

        int best = int.MaxValue;
        List<string> picks = new List<string>();
        foreach (string f in pool)
        {
            int n;
            used.TryGetValue(f, out n);
            if (n < best)
            {
                best = n;
                picks.Clear();
            }

            if (n == best)
            {
                picks.Add(f);
            }
        }

        return picks[Rng.Next(picks.Count)];
    }

    private static bool NameTaken(string full)
    {
        foreach (Person q in State.All.Values)
        {
            if (q.Name == full)
            {
                return true;
            }
        }

        return false;
    }

    private const int StableSurnames = 90;

    // A surname nobody on the station has, so a shared surname means family
    // (or a marriage); the least used once they have all been taken.
    private static string UnusedSurname()
    {
        Dictionary<string, int> used = new Dictionary<string, int>();
        foreach (Person q in State.All.Values)
        {
            if (!string.IsNullOrEmpty(q.Name) && q.Name.IndexOf(' ') > 0)
            {
                string last = q.Name.Substring(q.Name.LastIndexOf(' ') + 1);
                int n;
                used.TryGetValue(last, out n);
                used[last] = n + 1;
            }
        }

        List<string> free = LastNames.Where(l => !used.ContainsKey(l)).ToList();
        if (free.Count > 0)
        {
            return free[Rng.Next(free.Count)];
        }

        int fewest = LastNames.Min(l => used[l]);
        List<string> least = LastNames.Where(l => used[l] == fewest).ToList();
        return least[Rng.Next(least.Count)];
    }

    // A full name nobody on the station has yet.
    private static string FreshName(string first, string surname)
    {
        string full = first + " " + (string.IsNullOrEmpty(surname) ? UnusedSurname() : surname);
        for (int i = 0; i < 30 && NameTaken(full); i++)
        {
            full = first + " " + (string.IsNullOrEmpty(surname) ? UnusedSurname() : surname);
            if (!string.IsNullOrEmpty(surname) && NameTaken(full))
            {
                first = LeastUsed(first != null && Array.IndexOf(FemaleNames, first) >= 0 ? FemaleNames : MaleNames);
                full = first + " " + surname;
            }
        }

        return full;
    }

    // Saves from before names were kept unique: two people with the exact
    // same name. The one the player has seen less gets a new first name.
    public static void FixDuplicateNames()
    {
        Dictionary<string, Person> seen = new Dictionary<string, Person>();
        foreach (Person p in new List<Person>(State.All.Values))
        {
            if (p.Unique || string.IsNullOrEmpty(p.Name) || p.Name.IndexOf(' ') < 0)
            {
                continue;
            }

            Person other;
            if (!seen.TryGetValue(p.Name, out other))
            {
                seen[p.Name] = p;
                continue;
            }

            Person rename = p.Visits <= other.Visits ? p : other;
            string surname = rename.Name.Substring(rename.Name.IndexOf(' ') + 1);
            bool female = !string.IsNullOrEmpty(rename.Sprite) ? rename.Sprite.StartsWith("female", StringComparison.OrdinalIgnoreCase) : Array.IndexOf(FemaleNames, rename.Name.Substring(0, rename.Name.IndexOf(' '))) >= 0;
            rename.Name = FreshName(LeastUsed(female ? FemaleNames : MaleNames), surname);
            seen[rename.Name] = rename;
            if (rename != p)
            {
                seen[p.Name] = p;
            }
        }
    }

    // Older saves named people before their face was known; fix a first name
    // that does not match the face, keeping the surname.
    private static void MatchNameToFace(Person p)
    {
        if (string.IsNullOrEmpty(p.Name) || p.Unique)
        {
            return;
        }

        int g = Gender(p.Sprite, p.Role);
        bool female = g > 0;
        bool male = g < 0;
        if (!female && !male)
        {
            return;
        }

        int space = p.Name.IndexOf(' ');
        string first = space > 0 ? p.Name.Substring(0, space) : p.Name;
        string[] wanted = female ? FemaleNames : MaleNames;
        if (Array.IndexOf(wanted, first) >= 0)
        {
            return;
        }

        string[] other = female ? MaleNames : FemaleNames;
        if (Array.IndexOf(other, first) < 0)
        {
            return;
        }

        p.Name = wanted[Rng.Next(wanted.Length)] + (space > 0 ? p.Name.Substring(space) : "");
    }

    private static readonly string[] LastNames =
    {
        "Voss", "Okafor", "Lindqvist", "Tanaka", "Moreau", "Haddad", "Petrov", "Santos", "Kim", "Baumann",
        "Nwosu", "Ferrari", "Novak", "Rahman", "Castillo", "Jensen", "Mbeki", "Ito", "Kowalski", "Duarte",
        "Aydin", "Sokolov", "Brandt", "Chen", "Oyelaran", "Marchetti", "Halloran", "Reyes", "Vance", "Koroma",
        "Lund", "Abara", "Ribeiro", "Szabo", "Qureshi", "Thorne", "Demir", "Achebe", "Varga", "Nakamura",
        "Adeyemi", "Bergstrom", "Cardoso", "Dragomir", "Esposito", "Falk", "Grigoryan", "Hollis", "Iwu", "Jovanovic",
        "Kaminski", "Laine", "Mensah", "Nakashima", "Olsen", "Pereira", "Quaye", "Rasmussen", "Salo", "Takeda",
        "Ulloa", "Vidal", "Wojcik", "Xu", "Yilmaz", "Zielinski", "Asante", "Brennan", "Coelho", "Dubois",
        "Ekwueme", "Fontaine", "Gallo", "Horvat", "Ibarra", "Juarez", "Kovac", "Lozano", "Maalouf", "Nyberg",
        "Obradovic", "Palmer", "Rinaldi", "Sato", "Toivonen", "Ueda", "Vega", "Whitlock", "Yamada", "Zayed",
        "Abbasi", "Achterberg", "Adair", "Agarwal", "Ahlberg", "Aksoy", "Alanis", "Albescu", "Aldana", "Almeida",
        "Alvarado", "Amadi", "Andersen", "Antal", "Arce", "Arslan", "Asher", "Auclair", "Azevedo", "Bakker",
        "Balogun", "Bandari", "Barros", "Bashir", "Batista", "Beaumont", "Bekele", "Belmonte", "Benedetti", "Berisha",
        "Bianchi", "Blanco", "Bodnar", "Borg", "Bosch", "Botha", "Brodsky", "Bruno", "Bui", "Cabrera",
        "Calloway", "Carvalho", "Cassidy", "Cerny", "Chakraborty", "Chavez", "Cho", "Ciobanu", "Colombo", "Conti",
        "Corbin", "Costa", "Cruz", "Csonka", "Dahl", "Dalca", "Danso", "Darko", "Delacroix", "Dias",
        "Diallo", "Dimitrov", "Dlamini", "Doyle", "Draper", "Dumitru", "Eastwood", "Eberhardt", "Eklund", "Elbaz",
        "Emeka", "Engel", "Eriksen", "Escobar", "Estrada", "Ezeh", "Farouk", "Fedorov", "Fernsby", "Finch",
        "Fischer", "Flores", "Foley", "Fonseca", "Frost", "Fujita", "Funes", "Gaspar", "Gebre", "Geller",
        "Giordano", "Godinho", "Gonzaga", "Gorski", "Greco", "Gruber", "Guerra", "Gutierrez", "Hagen", "Hakimi",
        "Halvorsen", "Hamid", "Hanssen", "Harker", "Hartmann", "Hayashi", "Hedlund", "Hernandez", "Hoang", "Holm",
        "Hossain", "Hughes", "Huynh", "Idowu", "Igwe", "Ilic", "Imani", "Ingram", "Iqbal", "Irving",
        "Ivanova", "Jaber", "Jaramillo", "Jelinek", "Jimenez", "Johansen", "Joshi", "Jung", "Kader", "Kalinin",
        "Kamara", "Kang", "Karimi", "Kaur", "Keller", "Kiplagat", "Klein", "Kocak", "Kozlov", "Kraus",
        "Kumar", "Kurt", "Lambert", "Larsen", "Lazar", "Leclerc", "Lehto", "Lindgren", "Lopes", "Lucero",
        "Lukic", "Machado", "Madsen", "Mahlangu", "Malik", "Mancini", "Marin", "Martel", "Matsuda", "Medina",
        "Meier", "Mendes", "Mercer", "Mikkelsen", "Mishra", "Molina", "Mondal", "Moretti", "Mori", "Murphy",
        "Nadeem", "Nagy", "Navarro", "Ndlovu", "Neumann", "Ng", "Nielsen", "Noor", "Nordin", "Nunes",
        "Obi", "Oduya", "Ogawa", "Okeke", "Oliveira", "Omondi", "Orlov", "Ortega", "Osei", "Ozturk",
        "Pace", "Pajari", "Park", "Pavlov", "Pellegrini", "Perez", "Pham", "Pinto", "Popescu", "Porter",
        "Pradhan", "Prieto", "Quinlan", "Quintero", "Radu", "Rajan", "Ramos", "Rana", "Rautio", "Reis",
        "Renner", "Rios", "Rocha", "Romano", "Rosen", "Rossi", "Ruiz", "Saari", "Sabo", "Saito",
        "Salazar", "Sandoval", "Sarkar", "Schmidt", "Serra", "Shah", "Silva", "Simic", "Singh", "Sorensen",
        "Soto", "Stanek", "Strand", "Suzuki", "Tabor", "Tahir", "Tamura", "Tavares", "Teixeira", "Thapa",
        "Tiwari", "Tolentino", "Torres", "Tran", "Tsang", "Udeh", "Uribe", "Usman", "Valdez", "Vasquez",
        "Vecchio", "Vieira", "Vogel", "Wada", "Walsh", "Weber", "Wiik", "Wolfe", "Yadav", "Yamamoto",
        "Yang", "Yoon", "Yusuf", "Zamora", "Zhou", "Zubiri"
    };

    // Each trait changes something the player can feel.
    //   sharp     reads chemical purity and always notices what they were sold
    //   gullible  cannot read purity and accepts hazardous-water labels
    //   flush     carries about 40% more money
    //   broke     carries about 40% less money
    //   connected what happens to them spreads: double reputation effect, and
    //             their people retaliate if they are killed or arrested
    //   loyal     every good trade counts twice toward their trust
    private static readonly string[] Traits = { "sharp", "gullible", "flush", "broke", "connected", "loyal" };

    // A grudge, and the first reason for it (what the People tab card shows).
    public static void Hate(Person p, string why)
    {
        if (p == null)
        {
            return;
        }

        p.Grudge = true;
        // A killing outweighs whatever they held against you before.
        bool weightier = why != null && why.StartsWith("you killed", StringComparison.Ordinal) && (p.GrudgeWhy == null || !p.GrudgeWhy.StartsWith("you killed", StringComparison.Ordinal));
        if ((string.IsNullOrEmpty(p.GrudgeWhy) || weightier) && !string.IsNullOrEmpty(why))
        {
            p.GrudgeWhy = why;
        }

        Referrals.OnWronged(p);
    }

    // Grudge reasons stay in English on the record (the code checks them:
    // "you killed ...", "gunpoint"). This shows one in the player's language:
    // as the card puts it ("you killed Ana"), or in their own words ("You
    // killed Ana."). Before 1.0.80 they showed in English in every language.
    public static string WhyText(string why, bool own)
    {
        if (string.IsNullOrEmpty(why))
        {
            return why;
        }

        foreach (string[] t in WhyTemplates())
        {
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(why, t[0]);
            if (m.Success)
            {
                object[] args = new object[m.Groups.Count - 1];
                for (int i = 1; i < m.Groups.Count; i++)
                {
                    args[i - 1] = m.Groups[i].Value;
                }

                return string.Format(own ? t[2] : t[1], args);
            }
        }

        // Older records kept a translated reason, or one this list doesn't know.
        string shown = Tr.T(why);
        if (!own)
        {
            return shown;
        }

        if (Tr.Language == "" || Tr.Language.StartsWith("en"))
        {
            shown = System.Text.RegularExpressions.Regex.Replace(why, @"\b(them|their|they)\b", mm => mm.Value == "them" ? "me" : mm.Value == "their" ? "my" : "I");
        }

        return Capital(shown) + ".";
    }

    private static IEnumerable<string[]> WhyTemplates()
    {
        yield return new[] { @"^you killed (.+), who owed them money$", Tr.T("you killed {0}, who owed them money"), Tr.T("You killed {0}, who owed me money.") };
        yield return new[] { @"^you killed (.+)$", Tr.T("you killed {0}"), Tr.T("You killed {0}.") };
        yield return new[] { @"^you had (.+) arrested$", Tr.T("you had {0} arrested"), Tr.T("You had {0} arrested.") };
        yield return new[] { @"^they blame you for what happened to (.+)$", Tr.T("they blame you for what happened to {0}"), Tr.T("I blame you for what happened to {0}.") };
        yield return new[] { @"^you pulled a gun on (.+) when \w+ came about (.+)$", Tr.T("you pulled a gun on {0} when they came about {1}"), Tr.T("You pulled a gun on {0} when they came about {1}.") };
        yield return new[] { @"^you threw (.+) out when \w+ came about (.+)$", Tr.T("you threw {0} out when they came about {1}"), Tr.T("You threw {0} out when they came about {1}.") };
        yield return new[] { @"^you pulled a gun on (.+)$", Tr.T("you pulled a gun on {0}"), Tr.T("You pulled a gun on {0}.") };
        yield return new[] { @"^the weapon that killed (.+) came from your shop$", Tr.T("the weapon that killed {0} came from your shop"), Tr.T("The weapon that killed {0} came from your shop.") };
        yield return new[] { @"^(.+) hurt them with a weapon from your shop$", Tr.T("{0} hurt them with a weapon from your shop"), Tr.T("{0} hurt me with a weapon from your shop.") };
        yield return new[] { @"^you sold them bad goods \((.+)\)$", Tr.T("you sold them bad goods ({0})"), Tr.T("You sold me bad goods ({0}).") };
        yield return new[] { "^you held them at gunpoint and took their money$", Tr.T("you held them at gunpoint and took their money"), Tr.T("You held me at gunpoint and took my money.") };
        yield return new[] { "^you held them at gunpoint and took their goods and money$", Tr.T("you held them at gunpoint and took their goods and money"), Tr.T("You held me at gunpoint and took my goods and money.") };
        yield return new[] { "^you held them at gunpoint and took their goods$", Tr.T("you held them at gunpoint and took their goods"), Tr.T("You held me at gunpoint and took my goods.") };
        yield return new[] { "^you held them at gunpoint and forced a better price out of them$", Tr.T("you held them at gunpoint and forced a better price out of them"), Tr.T("You held me at gunpoint and forced a better price out of me.") };
        yield return new[] { "^you held them at gunpoint and tried to rob them$", Tr.T("you held them at gunpoint and tried to rob them"), Tr.T("You held me at gunpoint and tried to rob me.") };
        yield return new[] { "^you held them at gunpoint and ran them out of the shop$", Tr.T("you held them at gunpoint and ran them out of the shop"), Tr.T("You held me at gunpoint and ran me out of the shop.") };
        yield return new[] { "^you pulled the shotgun over their debt$", Tr.T("you pulled the shotgun over their debt"), Tr.T("You pulled the shotgun over my debt.") };
        yield return new[] { "^you pulled the shotgun to collect their debt$", Tr.T("you pulled the shotgun to collect their debt"), Tr.T("You pulled the shotgun to collect my debt.") };
        yield return new[] { "^Wild's people collected their debt to you$", Tr.T("Wild's people collected their debt to you"), Tr.T("You sent Wild's people to collect my debt.") };
        yield return new[] { "^they skipped out on their tab and you cut them off$", Tr.T("they skipped out on their tab and you cut them off"), Tr.T("I missed my tab and you cut me off.") };
        yield return new[] { "^the fake medicine you sold them hurt their patients$", Tr.T("the fake medicine you sold them hurt their patients"), Tr.T("The fake medicine you sold me hurt my patients.") };
        yield return new[] { "^you owed them a favour and wouldn't pay$", Tr.T("you owed them a favour and wouldn't pay"), Tr.T("You owed me a favour and wouldn't pay.") };
        yield return new[] { "^you called Security on them$", Tr.T("you called Security on them"), Tr.T("You called Security on me.") };
        yield return new[] { "^you promised to help and gave them nothing$", Tr.T("you promised to help and gave them nothing"), Tr.T("You promised to help and gave me nothing.") };
        yield return new[] { @"^you told them ""Not my problem\."" when they needed help$", Tr.T("you told them \"Not my problem.\" when they needed help"), Tr.T("You told me \"Not my problem.\" when I needed help.") };
        yield return new[] { "^you named him to Security$", Tr.T("you named him to Security"), Tr.T("You named me to Security.") };
        yield return new[] { "^Wild's people leaned on them for you$", Tr.T("Wild's people leaned on them for you"), Tr.T("You sent Wild's people to lean on me.") };
        yield return new[] { "^Wild's people tried to scare them off$", Tr.T("Wild's people tried to scare them off"), Tr.T("You sent Wild's people to scare me off.") };
        yield return new[] { "^you sold Grandpa Cheng's last food$", Tr.T("you sold Grandpa Cheng's last food"), Tr.T("You sold Grandpa Cheng's last food.") };
        yield return new[] { "^you threw him out after he lost his stripes$", Tr.T("you threw him out after he lost his stripes"), Tr.T("You threw me out after I lost my stripes.") };
        yield return new[] { "^you pulled a shotgun on them for a name$", Tr.T("you pulled a shotgun on them for a name"), Tr.T("You pulled a shotgun on me for a name.") };
        yield return new[] { "^you took your stolen goods back at gunpoint$", Tr.T("you took your stolen goods back at gunpoint"), Tr.T("You took your stolen goods back at gunpoint.") };
        yield return new[] { "^you reported them to Security$", Tr.T("you reported them to Security"), Tr.T("You reported me to Security.") };
        yield return new[] { "^you lied to them about what they were buying$", Tr.T("you lied to them about what they were buying"), Tr.T("You lied to me about what I was buying.") };
        yield return new[] { "^you tried to blackmail them$", Tr.T("you tried to blackmail them"), Tr.T("You tried to blackmail me.") };
        yield return new[] { "^you called them an aug to their face$", Tr.T("you called them an aug to their face"), Tr.T("You called me an aug to my face.") };
        yield return new[] { "^you squeezed them at your counter one time too many$", Tr.T("you squeezed them at your counter one time too many"), Tr.T("You squeezed me at your counter one time too many.") };
        yield return new[] { "^you overcharged them$", Tr.T("you overcharged them"), Tr.T("You overcharged me.") };
        yield return new[] { "^your price made them walk out$", Tr.T("your price made them walk out"), Tr.T("Your price made me walk out.") };
        yield return new[] { "^you shot them$", Tr.T("you shot them"), Tr.T("You shot me.") };
        yield return new[] { "^you squeezed them on price$", Tr.T("you squeezed them on price"), Tr.T("You squeezed me on price.") };
    }

    public static int Today()
    {
        StoreStation station = StoreStation.Instance;
        return station != null ? station.dayCounter : 0;
    }

    // A visitor the mod sends on purpose (someone coming back about a debt)
    // is that one person, not whoever the roster would pick for the face.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, Person> Pins = new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, Person>();

    public static void Pin(StoreClient c, Person p)
    {
        Person old;
        if (c != null && p != null && !Pins.TryGetValue(c, out old))
        {
            Pins.Add(c, p);
        }
    }

    public static Person Of(StoreClient client)
    {
        if (client == null)
        {
            return null;
        }

        PersonTag tag;
        if (!ByClient.TryGetValue(client, out tag))
        {
            return null;
        }

        // State can be reloaded under a client that is already in the shop
        // (loading, the self-test): always answer with the live record.
        Person live;
        if (tag.Who != null && tag.Who.Id != null && State.All.TryGetValue(tag.Who.Id, out live) && !ReferenceEquals(live, tag.Who))
        {
            tag.Who = live;
        }

        return tag.Who;
    }

    public static Person Current()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null)
        {
            return null;
        }

        StoreClientInstance instance = store.currentClientInstance ?? store.lastVisitedClient;
        return instance != null ? Of(instance.GetClientBlueprint()) : null;
    }

    private static bool IsTracked(StoreClient c)
    {
        return c != null
            && !string.IsNullOrEmpty(c.identifier)
            && !c.identifier.StartsWith("md_")
            && !c.isSecurity
            && !c.isSentenceOfficer
            && c.hirelingData == null;
    }

    // Story characters who already have a real name keep it; everyone else
    // (including one-face types like the Upper Level Pharmacist) gets one.
    private static readonly HashSet<string> ProperNames = new HashSet<string>
    {
        "Georgio", "Sawyer", "Lou", "Joe", "Dale", "Eleanor", "Juan", "Odin", "Serpico", "Nellis", "Caulson",
        "Ashish", "Leroy", "James Bailey", "Arthur Lafleur", "Lafleur", "Grandpa Cheng", "Li Bei Wen", "John Smith",
        "The Butcher", "The Mentor", "The Landlord", "Lun", "Officer Lun", "Billy", "Mob Leader"
    };

    // The game's own keys for named story characters (as opposed to jobs like
    // "Spacer"). Read through the game's localization so it works in every
    // language.
    private static readonly string[] CharacterKeys =
    {
        "name_dr._jackson", "name_arthur_lafleur", "name_ashish", "name_eleanor", "name_georgio", "name_grandpa_cheng",
        "name_james_bailey", "name_joe", "name_joe_wild", "name_john_smith", "name_juan", "name_leroy", "name_li_bei_wen",
        "name_lou", "name_lun", "name_mob_leader", "name_nellis", "name_odin", "name_officer_lun", "name_sawyer",
        "name_serpico", "name_the_butcher", "name_the_landlord", "name_the_mentor", "name_mentor", "name_landlord"
    };

    private static HashSet<string> _characters;

    private static bool IsCharacterName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        if (_characters == null || _characters.Count <= ProperNames.Count)
        {
            HashSet<string> set = new HashSet<string>(ProperNames);
            foreach (string key in CharacterKeys)
            {
                try
                {
                    string local = LocHelper.GetLocalizedClientName(key);
                    if (!string.IsNullOrEmpty(local) && local != key)
                    {
                        set.Add(local.Trim());
                    }
                }
                catch (Exception)
                {
                }
            }

            _characters = set;
        }

        return _characters.Contains(name.Trim()) || name.StartsWith("Dr. ", StringComparison.Ordinal);
    }

    // The game's catch-all titles for someone with no job of their own.
    private static bool GenericTitle(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        foreach (string key in new[] { "name_lower_levels_citizen", "name_upper_level_citizen", "name_thief" })
        {
            string local = null;
            ModSafety.Try("People.GenericTitle", () => local = LocHelper.GetLocalizedClientName(key));
            if (name == local)
            {
                return true;
            }
        }

        return name == "Lower Level Citizen" || name == "Upper Level Citizen" || name == "Thief";
    }

    private static bool IsUnique(StoreClient c)
    {
        return KeyToken(c) != null || IsCharacterName(c.displayName) || ModCharacter(c);
    }

    // A one-face character another mod added is somebody in that mod's
    // story: they keep the name it gave them ("Admirer", "DeepSeek", "Vex")
    // and are one person across visits, like the game's own characters. Its
    // many-faced walk-ins, and anyone it only calls by a generic title, are
    // treated like the game's. Which mod made a customer: ModClients (1.0.97).
    private static bool ModCharacter(StoreClient c)
    {
        return ModOf(c) != null && SingleFace(c) && !string.IsNullOrEmpty(c.displayName) && !GenericTitle(c.displayName);
    }

    private static string ModOf(StoreClient c)
    {
        return ModClients.Of(c);
    }

    // Another mod's customer, or a face another mod supplies: theirs to
    // draw, so the mod never swaps it for one of its own picks (1.0.81).
    public static bool ForeignFace(StoreClient c)
    {
        return c != null && (ModClients.Of(c) != null
            || (!string.IsNullOrEmpty(c.spriteName) && (Faces.Supplied(c.spriteName) || Faces.ModArt(c.spriteName))));
    }

    private static bool SingleFace(StoreClient c)
    {
        return c.possibleSprites == null || c.possibleSprites.Count <= 1;
    }

    public static string[] TraitLabelPairs { get { return TraitLabels; } }
    private static readonly string[] TraitLabels = { "sharp", "Sharp-eyed", "gullible", "Trusting", "flush", "Well-off", "broke", "Broke", "connected", "Well-connected", "loyal", "Loyal" };

    public static string TraitLabel(string trait)
    {
        switch (trait)
        {
            case "sharp": return Tr.T("Sharp-eyed");
            case "gullible": return Tr.T("Trusting");
            case "flush": return Tr.T("Well-off");
            case "broke": return Tr.T("Broke");
            case "connected": return Tr.T("Well-connected");
            case "loyal": return Tr.T("Loyal");
            default: return trait;
        }
    }

    public static string TraitMeaning(string trait)
    {
        switch (trait)
        {
            case "sharp": return Tr.T("almost always spots fakes and expired goods");
            case "gullible": return Tr.T("almost never spots fakes or expired goods");
            case "flush": return Tr.T("carries more cash than most");
            case "broke": return Tr.T("carries little cash, happy to buy fakes cheap");
            case "connected": return Tr.T("what you do to them counts double");
            case "loyal": return Tr.T("warms up to you twice as fast");
            default: return "";
        }
    }

    // Tablet tags by what they mean, so their colour and which one gives way
    // first don't depend on the language they're shown in (1.0.79: these
    // were matched by their English words).
    public const char TagCame = 'c', TagNew = 'n', TagTrait = 't', TagBad = 'r', TagOwed = 'a';
    private static readonly Dictionary<string, char> TagKinds = new Dictionary<string, char>();

    public static string Tag(string text, char kind)
    {
        if (!string.IsNullOrEmpty(text))
        {
            TagKinds[text.Trim()] = kind;
        }

        return text;
    }

    public static char TagKind(string text)
    {
        char k;
        return text != null && TagKinds.TryGetValue(text.Trim(), out k) ? k : ' ';
    }

    // "Reportable" as it shows on its own and after " · " in a status.
    public static bool IsReportable(string piece)
    {
        string t = (piece ?? "").Trim();
        return t == "Reportable" || t == Tr.T("Reportable") || t == Tr.T(" · Reportable").Replace("·", "").Trim();
    }

    // The game spawns one named character under many client identifiers
    // (Georgio alone has about ten). These tokens fold them into one person,
    // so a death or an arrest holds across every one of their storylines.
    private static readonly string[] KeyTokens =
    {
        "georgio", "lafleur", "ashish", "caulson", "eleanor", "cheng", "bailey", "leroy", "nellis",
        "sawyer", "serpico", "butcher", "mobleader", "mob_leader", "appraisalboard", "appraiser", "juan", "odin", "jackson", "inventor"
    };

    // Debug: how every customer type in the game is treated (story character
    // keeping its name, or an ordinary person who gets one).
    public static string NameAudit()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (KeyValuePair<string, Func<StoreClient>> e in StoreClientListDict.storeClientDict)
        {
            StoreClient c = null;
            try
            {
                c = e.Value();
            }
            catch (Exception ex)
            {
                sb.AppendLine(e.Key + Tr.T("\t(create failed: ") + ex.GetType().Name + ")");
                continue;
            }

            if (c == null)
            {
                continue;
            }

            string why = KeyToken(c) != null ? "token:" + KeyToken(c) : IsCharacterName(c.displayName) ? "charname" : ModCharacter(c) ? "modchar" : "-";
            sb.AppendLine(e.Key + "\t" + c.identifier + "\t" + c.displayName + "\t" + (IsTracked(c) ? (IsUnique(c) ? "UNIQUE" : "named") : "untracked") + "\t" + why);
        }

        return sb.ToString();
    }

    // Debug: how many different faces (so people) each customer type can have.
    public static string FaceVariety(int samples)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (KeyValuePair<string, Func<StoreClient>> e in StoreClientListDict.storeClientDict)
        {
            HashSet<string> faces = new HashSet<string>();
            string role = null;
            bool tracked = true;
            for (int i = 0; i < samples; i++)
            {
                try
                {
                    StoreClient c = e.Value();
                    if (c == null)
                    {
                        break;
                    }

                    role = c.displayName;
                    tracked = IsTracked(c) && !IsUnique(c);
                    faces.Add(c.GetSprite());
                }
                catch (Exception)
                {
                    break;
                }
            }

            if (role != null && tracked)
            {
                sb.AppendLine(faces.Count + "\t" + e.Key + "\t" + role);
            }
        }

        return sb.ToString();
    }

    public static string KeyToken(StoreClient c)
    {
        return c == null ? null : TokenOf(c.identifier);
    }

    private static string TokenOf(string identifier)
    {
        if (string.IsNullOrEmpty(identifier))
        {
            return null;
        }

        string id = identifier.ToLowerInvariant();
        // Joe Wild's visits about someone else (wild_grandpa_cheng) are his:
        // he goes by his name, not theirs.
        if (id.StartsWith("wild_", StringComparison.Ordinal))
        {
            return null;
        }

        // A visit's id names whose visit it is first (sawyer_grandpa_cheng,
        // sawyerButcherOffer are Sawyer's), so the earliest token wins.
        string best = null;
        int at = int.MaxValue;
        foreach (string token in KeyTokens)
        {
            // The Inventor's storyline ids all start with "inventor"; the
            // ordinary "Lower Level Inventor" walk-in (lowerInventor) is
            // somebody else and gets a name of their own.
            int i = token == "inventor" ? (id.StartsWith(token, StringComparison.Ordinal) ? 0 : -1) : id.IndexOf(token, StringComparison.Ordinal);
            if (i >= 0 && i < at)
            {
                best = token;
                at = i;
            }
        }

        return best;
    }

    // 2 = key character or wanted figure, 1 = one-of-a-kind visitor, 0 = one of many.
    public static int Stature(StoreClient c, Person p)
    {
        if (c == null)
        {
            return 0;
        }

        if (!string.IsNullOrEmpty(c.wantedPosterId) || KeyToken(c) != null)
        {
            return 2;
        }

        return p != null && p.Unique ? 1 : 0;
    }

    public static string FactionOf(StoreClient c)
    {
        if (c == null)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(c.clientFaction))
        {
            return c.clientFaction;
        }

        string token = KeyToken(c);
        if (token == "appraisalboard" || token == "appraiser")
        {
            return "FACTION_UPPER_LEVEL";
        }

        return c.isSecurity ? StoreClient.FACTION_SECURITY : null;
    }

    // The game dresses Revolution members in their own outfits ("maleRev...",
    // "femaleRev..."). Whoever wears one is a sympathizer, whatever their
    // listed faction, and Security will take them in on your word.
    public static bool IsRebel(StoreClient c)
    {
        if (c == null || c.isSecurity)
        {
            return false;
        }

        if (c.clientFaction == "FACTION_REVOLUTION")
        {
            return true;
        }

        string sprite = c.spriteName ?? "";
        return sprite.StartsWith("maleRev", StringComparison.OrdinalIgnoreCase) || sprite.StartsWith("femaleRev", StringComparison.OrdinalIgnoreCase);
    }

    // The customer whose report the game must take as a correct one, and why.
    public static StoreClient ReportingRebel;
    public static string ReportingKind;

    public static string ReportKind(StoreClient c)
    {
        if (c == null || c.isWanted)
        {
            return null;
        }

        Person p = Of(c);
        return Clerk.IsClerk(c) ? (Clerk.Corrupt ? "clerk" : null)
            : Bulletins.IsChecker(p) ? "checker"
            : IsRebel(c) ? "rebel"
            : FakeTrade.Reportable(p) ? "fraud"
            : p != null && Bulletins.Breaking(c) && !c.IsSellingContraband() && !c.IsSellingStolen() ? "order"
            : null;
    }

    public static bool IsVendetta(string faction)
    {
        int until;
        return !string.IsNullOrEmpty(faction) && State.VendettaUntil.TryGetValue(faction, out until) && Today() <= until;
    }

    // Returns false when this client must not be queued (dead, in holding, or
    // staying away during a vendetta).
    // Give a story client a persistent name and a registry entry.
    // Someone the game's own progression needs: its story characters, the
    // clerk who runs both boards, and anyone it sends who can't be turned
    // away. The mod's off-screen deaths (corridor feuds, aug takeovers,
    // overdoses) never pick them: a feud killed the Appraiser Board member
    // and the board never came back to promote you.
    public static bool Protected(Person p)
    {
        return p != null && (p.Unique || p.Needed || (p.Id != null && p.Id.StartsWith("o:clerk:", StringComparison.Ordinal)));
    }

    public static Person Adopt(StoreClient c, string id, string name, string trait)
    {
        Person p;
        if (!State.All.TryGetValue(id, out p))
        {
            p = new Person { Id = id, Archetype = c.identifier, Faction = c.clientFaction, Trait = trait };
            State.All[id] = p;
        }

        p.Name = name;
        p.Role = c.displayName;
        p.Needed = true;
        if (!string.IsNullOrEmpty(c.spriteName))
        {
            p.Sprite = c.spriteName;
        }

        p.Visits++;
        p.LastDay = Today();
        if (p.FirstDay < 0)
        {
            p.FirstDay = p.LastDay;
        }
        PersonTag tag;
        if (!ByClient.TryGetValue(c, out tag))
        {
            ByClient.Add(c, new PersonTag { Who = p });
        }

        c.displayName = name;
        return p;
    }

    // A visitor written as a mother (or father) gets a face to match: the
    // game picks any face from the pool for them.
    private static void MatchFaceToRole(StoreClient c)
    {
        if (c == null || string.IsNullOrEmpty(c.identifier) || string.IsNullOrEmpty(c.spriteName) || ForeignFace(c))
        {
            return;
        }

        string id = c.identifier.ToLowerInvariant();
        bool mother = id.Contains("mother");
        bool father = id.Contains("father");
        string sp = c.spriteName;
        if (mother && sp.StartsWith("male", StringComparison.Ordinal))
        {
            c.spriteName = sp.StartsWith("maleScav") ? SpriteDict.GetRandomScavFemaleSpriteName()
                : sp.StartsWith("maleUpper") ? SpriteDict.GetRandomUpperFemaleSpriteName()
                : SpriteDict.GetRandomLowerFemaleSpriteName();
        }
        else if (father && sp.StartsWith("female", StringComparison.Ordinal))
        {
            c.spriteName = sp.StartsWith("femaleScav") ? SpriteDict.GetRandomScavSpriteName() : SpriteDict.GetRandomLowerLevelSpriteName();
        }
    }

    // Debug: why the last client was kept out (null when admitted).
    public static string LastRefusal;

    // Visitors the game booked for a set day: couriers bringing an order or
    // free samples, the retired specialists, story callbacks. They come
    // because something was arranged, so no grudge or rumour keeps them away.
    private static readonly HashSet<string> BookedIds = new HashSet<string>
    {
        "appraisalBoardIntro2", "foodieTouristReturning", "hypertech_smuggler", "machine_scrapper",
        "retired_aquafarmer", "retired_chemist", "retired_farmer", "retired_gunsmith", "retired_junker",
        "retired_junker_intro", "retired_rancher", "story_water_buyer", "storyWaterVendor", "wanted4Normal"
    };

    private static bool Booked(StoreClient c)
    {
        string id = c.identifier ?? "";
        return id.StartsWith("courrier", StringComparison.Ordinal) || BookedIds.Contains(id);
    }

    public static bool Admit(StoreClient c)
    {
        LastRefusal = null;
        ModSafety.Try("People.MatchFaceToRole", () => MatchFaceToRole(c));
        if (!Clerk.Admit(c))
        {
            LastRefusal = "if (!Clerk.Admit(c))";
            return false;
        }

        if (c != null && c.identifier == "foodThief" && Aftermath.State.FoodBankUntil >= Today())
        {
            LastRefusal = "food bank fed the corridor (FoodBankUntil)";
            return false;
        }

        // After a "Not my problem." people in need hear your shop doesn't do
        // charity, and half of them don't come asking for a week.
        if (c != null && Aftermath.IsPlea(c.identifier) && Aftermath.State.ColdUntil >= Today() && Rng.Next(100) < 50)
        {
            LastRefusal = "turned away a plea with \"Not my problem\" (ColdUntil)";
            return false;
        }

        if (!IsTracked(c))
        {
            return true;
        }

        // The clerk is set up when her client is built, but not every
        // Appraiser Board visit goes through that.
        PersonTag dressed;
        if (Clerk.IsClerk(c) && !ByClient.TryGetValue(c, out dressed))
        {
            Clerk.Dress(c);
        }

        PersonTag existing;
        if (ByClient.TryGetValue(c, out existing))
        {
            Person live = Of(c);
            return live == null || live.Fate == Alive;
        }

        int today = Today();
        // The game files anyone it marks wanted under a poster; with no poster
        // of their own it uses their type. The Revolution recruiter the mod
        // brings back is wanted that way (for "inciting a riot"), but he is
        // one of many recruiters, not a fugitive: he gets a name like anyone.
        bool wanted = !string.IsNullOrEmpty(c.wantedPosterId) && c.identifier != "revManifesto";
        Person person;

        if (IsUnique(c) || wanted)
        {
            // A story character's record is shared by every visit that shows
            // their name. Others in their story (Eleanor's Uncle, a bail
            // officer, a letter carrier) are people of their own.
            string token = KeyToken(c);
            // A wanted character can walk in disguised ("Lower Level
            // Citizen"): the game keeps who they really are in realName.
            string shown = c.isWanted && IsCharacterName(c.realName) ? c.realName : c.displayName;
            // Everyone at the counter has a name now; a wanted man gives his
            // own (the face on the poster gives him away just the same).
            if (c.isWanted && IsCharacterName(c.realName) && c.displayName != c.realName)
            {
                c.displayName = c.realName;
            }

            Person tokenRecord;
            bool isThem = token != null && (IsCharacterName(shown)
                || (State.All.TryGetValue("u:" + token, out tokenRecord) && tokenRecord.Name == shown));
            string id = "u:" + (isThem ? token : c.identifier);
            // One character can arrive as several client types (the Landlord
            // collects rent and also sells wholesale): keep a single record.
            if (!State.All.TryGetValue(id, out person) && !string.IsNullOrEmpty(shown) && IsCharacterName(shown))
            {
                person = State.All.Values.FirstOrDefault(q => q.Unique && q.Name == shown);
            }

            // Another mod's character: the same person across every customer
            // type their mod gives them (The Admirer is a new type each
            // visit), and their record back from an older version that filed
            // them as a walk-in.
            string fromMod = ModCharacter(c) ? ModOf(c) : null;
            if (person == null && fromMod != null)
            {
                person = State.All.Values.FirstOrDefault(q => q.Unique && (q.FromMod == fromMod || q.FromMod == "mod") && q.Name == shown);
                string face = c.spriteName;
                bool named = ModClients.NamedFace(face);
                foreach (Person filed in State.All.Values
                    .Where(q => !q.Unique && q.Role == shown && (q.Archetype == c.identifier || (named && q.Sprite == face))).ToList())
                {
                    person = Reclaim(filed, fromMod);
                }
            }

            // Repaired from a save by their portrait alone: now their mod is known.
            if (person != null && fromMod != null && person.FromMod == "mod")
            {
                person.FromMod = fromMod;
            }

            if (person == null)
            {
                person = new Person
                {
                    Id = id,
                    Archetype = c.identifier,
                    Name = shown,
                    Role = c.displayName,
                    Faction = FactionOf(c),
                    Unique = true,
                    Trait = "connected",
                    FromMod = fromMod
                };
                State.All[id] = person;
            }

            // Someone in a character's story the game only calls by a generic
            // title ("Lower Level Citizen": the customer Grandpa Cheng sends
            // you) is a person with a name like anyone else, kept across
            // visits. Older saves filed them under the title: renamed here.
            if (!wanted && !isThem && !c.isAug && GenericTitle(person.Name))
            {
                person.Role = person.Name;
                person.Name = FreshName(PickFirst(c.spriteName, c.displayName), null);
            }

            if (!wanted && !isThem && !string.IsNullOrEmpty(person.Name) && GenericTitle(c.displayName))
            {
                string title = c.displayName;
                c.realName = person.Name;
                c.displayName = person.Name;
                Names.Retitle(c.mainDialogue, title, person.Name);
            }

            // Their portrait as they look today (Eleanor changes clothes). A
            // few characters name a portrait the game doesn't have (Billy), so
            // the game drew a random face for them each visit: they keep one
            // face of their own instead.
            if (!string.IsNullOrEmpty(c.spriteName) && Faces.Exists(c.spriteName))
            {
                person.Sprite = c.spriteName;
            }
            else if (!string.IsNullOrEmpty(c.spriteName))
            {
                // Billy sleeps in the vents: a ragged Lower Levels face, never
                // a uniform (older saves gave him a mercenary's).
                string hint = c.spriteName;
                if (hint == "billy")
                {
                    hint = "maleScav0";
                    string had = string.IsNullOrEmpty(person.Sprite) ? "" : PoolOf(person.Sprite);
                    if (had != "maleScav" && had != "maleLower")
                    {
                        person.Sprite = null;
                    }
                }

                GiveOwnFace(person, hint);
                if (!string.IsNullOrEmpty(person.Sprite))
                {
                    c.spriteName = person.Sprite;
                }
            }

            if (!c.dismissable || Booked(c))
            {
                person.Needed = true;
            }

            // Vanilla owns the capture state of wanted characters.
            if (!wanted)
            {
                // The game still needs them (a promotion, a permit, a story
                // beat): whatever the mod's corridor did to them, the visit
                // happens. A named character the game sends was never really
                // dead; a job someone held goes to someone new.
                if (person.Fate == Dead && (!c.dismissable || Booked(c)))
                {
                    person = Successor(person, c, id, today);
                }

                if (person.Fate == Dead)
                {
                    LastRefusal = "if (person.Fate == Dead)";
                    return false;
                }

                if (person.Fate == Jailed)
                {
                    if (today < person.ReleaseDay)
                    {
                        LastRefusal = "if (today < person.ReleaseDay)";
                        return false;
                    }

                    Release(person, today);
                }
            }
        }
        else
        {
            // Visitors the game needs (rent, loans, inspections, story beats)
            // always come in; only optional walk-ins can be kept away.
            bool optional = c.dismissable && !Booked(c);
            if (optional && IsVendetta(c.clientFaction) && Rng.Next(100) < 35)
            {
                LastRefusal = "if (optional && IsVendetta(c.clientFaction) && Rng.Next(100) < 35)";
                return false;
            }

            if (optional && Street.KeepsAway(c))
            {
                LastRefusal = "Street.KeepsAway (known rat)";
                return false;
            }

            if (optional && Aftermath.TurnedAwayByDarkShop(c))
            {
                LastRefusal = "if (optional && Aftermath.TurnedAwayByDarkShop(c))";
                return false;
            }

            if (!ForeignFace(c))
            {
                WidenFaces(c);
            }

            DedupeFaces();

            // Some visitors come back as themselves: vanilla rebuilds them
            // from a past sale under the name they had then (a chemicals
            // customer coming back about what you sold them). That is the
            // same person, not a new one.
            Person pinned;
            Pins.TryGetValue(c, out pinned);
            Person back = pinned ?? (string.IsNullOrEmpty(c.displayName) ? null : State.All.Values.FirstOrDefault(q => !q.Unique && q.Name == c.displayName));
            if (back != null && back.Fate != Alive)
            {
                LastRefusal = "if (back != null && back.Fate != Alive)";
                return !optional;
            }

            if (back == null && !ForeignFace(c))
            {
                RetireDeadFace(c);
            }

            person = back ?? PickFromRoster(c, today);
            if (person == null)
            {
                LastRefusal = "if (person == null)";
                return !optional;
            }

            // Someone you killed one of theirs comes to face you, not to trade;
            // and for a while after that they don't come in at all.
            if (!Kin.Arrival(person, c) && (optional || pinned != null))
            {
                LastRefusal = "Kin.Arrival (wrecked the counter, or mourning)";
                return false;
            }

            if (optional && pinned == null && Gossip.KeepsAway(c, person))
            {
                LastRefusal = "Gossip.KeepsAway (their people avoid the shop)";
                return false;
            }

            ApplyIdentity(c, person);
            ModSafety.Try("Infection.OnAdmit", () => Infection.OnAdmit(c, person));
        }

        person.Visits++;
        person.LastDay = Today();
        if (person.FirstDay < 0)
        {
            person.FirstDay = person.LastDay;
        }
        ApplyMemory(c, person);
        Person speaker = person;
        ModSafety.Try("Street.OnArrive", () => Street.OnArrive(c, speaker));
        ModSafety.Try("Supplier.OnArrive", () => Supplier.OnArrive(c, speaker));
        if (!Kin.Reckoning(c))
        {
            ModSafety.Try("Talk.Add", () => Talk.Add(c, speaker));
        }
        ByClient.Add(c, new PersonTag { Who = person });
        return true;
    }

    private static bool FaceIsDead(string sprite)
    {
        string prefix = "f:" + sprite + "#";
        return State.All.Any(e => e.Key.StartsWith(prefix) && e.Value.Fate == Dead);
    }

    // Someone you killed is gone for good, face included: a customer drawn
    // with a dead person's face gets another face from the same pool
    // (same look and gender: maleScav9 -> another maleScav). If every face in
    // the pool is dead, the face stays and PickFromRoster sends someone else
    // who does the same job, or nobody.
    // maleLower12 -> maleLower: the numbered pool a face was drawn from.
    private static string PoolOf(string sprite)
    {
        return sprite.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
    }

    public static void RetireDeadFace(StoreClient c)
    {
        if (c == null || string.IsNullOrEmpty(c.spriteName) || !SingleFace(c) || !FaceIsDead(c.spriteName))
        {
            return;
        }

        string prefix = PoolOf(c.spriteName);
        if (prefix.Length == 0 || prefix == c.spriteName)
        {
            return;
        }

        List<string> pool;
        try
        {
            pool = SpriteDict.GetPool(prefix);
        }
        catch (Exception)
        {
            return;
        }

        List<string> alive = pool == null ? new List<string>() : pool.Where(f => !string.IsNullOrEmpty(f) && f != c.spriteName && !FaceIsDead(f)).ToList();
        if (alive.Count > 0)
        {
            c.spriteName = alive[Rng.Next(alive.Count)];
        }
    }

    // One face, one person. The game reuses art across jobs (the Supplier
    // and the Merchant share a face) and its walk-ins draw from shared
    // pools, so two named people could wear the same face. A new person
    // whose face is already someone's gets an unused one from the same pool
    // (or, if that pool is used up, the same kind of face elsewhere), and
    // duplicates in older saves are sorted out once per load: whoever is
    // unique or you know best keeps the face.
    private static bool _facesChecked;

    // Nearest first: when a pool has no unused face left, the person borrows
    // one from a pool of the same gender (other clothes, never uniforms).
    private static readonly string[] MaleFaces = { "maleLower", "maleUpper", "maleScav", "maleBM", "maleFarmer", "maleEng", "maleSci", "maleMed", "maleChef", "maleMerc", "maleRev" };
    private static readonly string[] FemaleFaces = { "femaleLower", "femaleUpper", "femaleScav", "scavFemale", "femaleBM", "femaleFarmer", "femaleEng", "femaleSci", "femaleMed", "femaleChef", "femaleMerc", "femaleRev" };

    // 1 for a woman, -1 for a man, 0 when neither name nor face says.
    public static int GenderOf(Person p)
    {
        if (p == null)
        {
            return 0;
        }

        int g = NameGender(p.Name);
        return g != 0 ? g : Gender(p.Sprite ?? "", null);
    }

    // 1 for a woman's first name, -1 for a man's, 0 when it doesn't say.
    public static int NameGender(string name)
    {
        string first = name != null && name.IndexOf(' ') > 0 ? name.Substring(0, name.IndexOf(' ')) : name;
        return first == null ? 0 : Array.IndexOf(FemaleNames, first) >= 0 ? 1 : Array.IndexOf(MaleNames, first) >= 0 ? -1 : 0;
    }

    // Work clothes that say what the job is: a borrowed face from these (a
    // scav in a medic's coat) reads as the wrong person. Only the customers
    // the game itself dresses this way get them. Scientists and medics both
    // wear the lab coat, so they can stand in for each other.
    private static string Trade(string pool)
    {
        foreach (string trade in new[] { "Eng", "Chef", "Farmer", "Merc" })
        {
            if (pool.EndsWith(trade, StringComparison.Ordinal)) return trade;
        }

        return pool.EndsWith("Sci", StringComparison.Ordinal) || pool.EndsWith("Med", StringComparison.Ordinal) ? "Coat" : null;
    }

    private static bool Uniform(string pool)
    {
        return Trade(pool) != null;
    }

    private static bool Upper(string pool)
    {
        return pool.EndsWith("Upper", StringComparison.Ordinal);
    }

    // Self-test: people wearing a job's uniform without the job.
    public static List<string> WrongUniforms()
    {
        return State.All.Values.Where(q => !q.Unique && !string.IsNullOrEmpty(q.Sprite) && !string.IsNullOrEmpty(q.Archetype)
            && Uniform(PoolOf(q.Sprite)) && !UniformJobs.Contains(q.Archetype)).Select(q => q.Name + " (" + q.Archetype + ", " + q.Sprite + ")").ToList();
    }

    // Self-test: people in clothes of the wrong class.
    public static List<string> WrongClass()
    {
        return State.All.Values.Where(WrongClothes).Select(q => q.Name + " (" + q.Archetype + ", " + q.Faction + ", " + q.Sprite + ")").ToList();
    }

    // Working people in Upper Levels clothes (but the game's own few), or an
    // Upper Levels chef or guard in working clothes.
    private static bool WrongClothes(Person q)
    {
        if (q.Unique || string.IsNullOrEmpty(q.Sprite) || !string.IsNullOrEmpty(q.FromMod))
        {
            return false;
        }

        string pool = PoolOf(q.Sprite);
        if (Upper(pool))
        {
            return q.Faction != "FACTION_UPPER_LEVEL" && q.Faction != "FACTION_TOURIST" && !UpperDressed.Contains(q.Archetype ?? "");
        }

        return q.Faction == "FACTION_UPPER_LEVEL" && UniformJobs.Contains(q.Archetype ?? "")
            && (pool.EndsWith("Lower", StringComparison.Ordinal) || pool.EndsWith("Scav", StringComparison.Ordinal) || pool.EndsWith("BM", StringComparison.Ordinal));
    }

    // The game picks an aug's class at random and says it only in their title.
    private static readonly HashSet<string> UpperDressed = new HashSet<string> { "lotteryWinnerMinor", "corporateBuyer", "aug_med", "aug_material" };

    private static readonly HashSet<string> UniformJobs = new HashSet<string>
    {
        "annoyedEngineer", "clinicNurse", "clinicVolunteer", "criminalBuyerMerc", "farmerMinor", "farmerSeedBuyer", "farmer_standard",
        "foreman", "lowLevelDoctor", "lowerInventor", "lowerLevelChemist", "lowerRepairman", "machinistProcurementOffer", "maintenanceWorker",
        "merc_gun_buyer", "merc_gun_seller", "mercenaryBuyer", "minorMerc", "morningULHitman", "nurseMinor", "nurseMinor2", "pharmacist",
        "privateChef", "privateSecurityContractor", "rareLowerLevelChemist", "retired_chemist", "retired_farmer", "retired_rancher",
        "retired_winemaker", "shadyFarmer", "shadyPharma", "spacerChef", "stationEngineer", "stationEngineerMinor", "trailerChemist", "ul_gun_seller"
    };

    public static readonly HashSet<string> CoatJobs = new HashSet<string>
    {
        "clinicNurse", "clinicVolunteer", "lowLevelDoctor", "lowerLevelChemist", "nurseMinor", "nurseMinor2", "pharmacist",
        "rareLowerLevelChemist", "shadyPharma", "trailerChemist"
    };

    // Whether someone dressed from one pool can borrow a face from another: a
    // uniform only from the same trade, plain clothes only from the same
    // class. A nurse once got an Upper Levels evening gown (1.0.112).
    private static bool Fits(string pool, string own)
    {
        string trade = Trade(own);
        return trade != null ? Trade(pool) == trade : !Uniform(pool) && Upper(pool) == Upper(own);
    }

    // The plain clothes of someone's own class, for when their trade's faces
    // have all been given out.
    private static string PlainHint(string sprite, string archetype, string faction)
    {
        string a = archetype ?? "";
        bool scav = a.IndexOf("scav", StringComparison.OrdinalIgnoreCase) >= 0 || a.IndexOf("miner", StringComparison.OrdinalIgnoreCase) >= 0;
        return (Gender(sprite, null) > 0 ? "female" : "male") + (scav ? "Scav0" : faction == "FACTION_UPPER_LEVEL" ? "Upper0" : "Lower0");
    }

    private static string FreeFace(string sprite, HashSet<string> taken, string name = null)
    {
        string prefix = PoolOf(sprite);
        if (prefix.Length == 0)
        {
            return null;
        }

        List<string> pools = new List<string> { prefix };
        int gender = Gender(sprite, null);
        int named = NameGender(name);
        // Someone who already has a name keeps a face that fits it.
        if (named != 0 && gender != 0 && named != gender)
        {
            pools.Clear();
        }

        if (named != 0)
        {
            gender = named;
        }

        pools.AddRange((gender > 0 ? FemaleFaces : gender < 0 ? MaleFaces : new string[0]).Where(f => Fits(f, prefix)));
        foreach (string pool in pools.Distinct())
        {
            // GetPool names "<pool>1" even for a pool with no faces at all.
            List<string> free = (SpriteDict.GetPool(pool) ?? new List<string>()).Where(f => !string.IsNullOrEmpty(f) && Faces.Exists(f) && !taken.Contains(HeadOf(f))).ToList();
            if (free.Count > 0)
            {
                return free[Rng.Next(free.Count)];
            }
        }

        return null;
    }

    // Different keys, same head: the game's augmented and merc portraits
    // reuse a plain one's head, it stores some heads again with only the hair
    // or skin recoloured, and this mod's extra faces put existing heads on
    // other bodies. Measured on the faces as the game draws them (head
    // outline and shading, allowing for a head moved onto another body);
    // each group counts as one face.
    private static readonly string[][] HeadTwins =
    {
        new[] { "augBMFemale1", "femaleBM2", "femaleMerc2" },
        new[] { "augBMFemale2", "femaleBM3", "femaleBM6" },
        new[] { "augBMFemale3", "femaleBM4" },
        new[] { "augBMMale1", "maleBM2" },
        new[] { "augBMMale2", "maleBM3" },
        new[] { "augBMMale3", "maleBM4", "maleBM7", "maleBM9", "maleMerc1" },
        new[] { "augLLFemale1", "femaleLower1" },
        new[] { "augLLFemale2", "femaleLower19", "femaleLower2" },
        new[] { "augLLFemale3", "femaleLower3", "femaleMed3" },
        new[] { "augLLMale1", "maleLower1", "maleSci3" },
        new[] { "augLLMale2", "maleLower2" },
        new[] { "augLLMale3", "maleEng7", "maleLower5" },
        new[] { "augULFemale1", "femaleMed4", "femaleUpper1", "femaleUpper14" },
        new[] { "augULFemale2", "femaleUpper2" },
        new[] { "augULFemale3", "femaleMed5", "femaleUpper20", "femaleUpper4" },
        new[] { "augULMale1", "maleMed7", "maleUpper1", "maleUpper10" },
        new[] { "augULMale2", "maleMed3", "maleUpper3" },
        new[] { "augULMale3", "maleUpper6" },
        new[] { "femaleEng3", "femaleLower18", "femaleLower5" },
        new[] { "femaleEng4", "femaleLower21", "femaleLower9" },
        new[] { "femaleEng5", "femaleLower8" },
        new[] { "femaleEng6", "femaleScav13", "femaleScav17" },
        new[] { "femaleEng7", "femaleScav10", "femaleScav19" },
        new[] { "femaleEng8", "femaleUpper26", "femaleUpper5" },
        new[] { "femaleFarmer1", "femaleFarmer3" },
        new[] { "femaleLower10", "femaleLower15", "femaleMed7", "femaleSci4" },
        new[] { "femaleLower11", "femaleLower20", "femaleMed6" },
        new[] { "femaleLower13", "femaleSci3" },
        new[] { "femaleLower14", "femaleLower16" },
        new[] { "femaleLower17", "femaleLower6", "femaleSci6" },
        new[] { "femaleLower4", "femaleSci5" },
        new[] { "femaleMed8", "femaleUpper13", "femaleUpper18" },
        new[] { "femaleRev5", "femaleRev9" },
        new[] { "femaleRev6", "femaleRev8" },
        new[] { "femaleScav1", "femaleScav15", "femaleScav2", "femaleScav20", "trailer_scav1" },
        new[] { "femaleScav11", "femaleScav16" },
        new[] { "femaleScav18", "femaleScav3" },
        new[] { "femaleSci10", "femaleUpper10", "femaleUpper24" },
        new[] { "femaleSci7", "femaleUpper11", "femaleUpper16", "femaleUpper25" },
        new[] { "femaleSci8", "femaleUpper12", "femaleUpper17" },
        new[] { "femaleSci9", "femaleUpper15", "femaleUpper21", "femaleUpper7" },
        new[] { "femaleUpper19", "femaleUpper3" },
        new[] { "femaleUpper22", "femaleUpper8" },
        new[] { "femaleUpper23", "femaleUpper9" },
        new[] { "maleBM5", "maleBM8" },
        new[] { "maleEng10", "maleScav6" },
        new[] { "maleEng8", "maleLower10" },
        new[] { "maleEng9", "maleLower6" },
        new[] { "maleFarmer2", "maleFarmer5" },
        new[] { "maleFarmer3", "maleFarmer6" },
        new[] { "maleLower11", "maleSci7" },
        new[] { "maleLower12", "maleLower9", "maleSci5" },
        new[] { "maleLower13", "maleLower7", "maleSci4" },
        new[] { "maleLower14", "maleLower8", "maleMed6" },
        new[] { "maleLower3", "maleSci8" },
        new[] { "maleMed4", "maleUpper13", "maleUpper16", "maleUpper8" },
        new[] { "maleMed5", "maleUpper9" },
        new[] { "maleMed8", "maleUpper14", "maleUpper4" },
        new[] { "maleScav1", "miner1" },
        new[] { "maleScav2", "miner2" },
        new[] { "maleSci10", "maleUpper11", "maleUpper15", "maleUpper5" },
        new[] { "maleSci6", "maleUpper12", "maleUpper7" },
        new[] { "maleSci9", "maleUpper2" }
    };

    private static Dictionary<string, string> _headOf;

    public static string HeadOf(string sprite)
    {
        if (_headOf == null)
        {
            _headOf = new Dictionary<string, string>();
            foreach (string[] g in HeadTwins)
            {
                foreach (string f in g)
                {
                    _headOf[f] = g[0];
                }
            }
        }

        string head;
        return sprite != null && _headOf.TryGetValue(sprite, out head) ? head : sprite;
    }

    private static HashSet<string> TakenFaces(bool livingOnly = false)
    {
        return new HashSet<string>(State.All.Values.Where(q => !string.IsNullOrEmpty(q.Sprite) && (!livingOnly || q.Fate != Dead)).Select(q => HeadOf(q.Sprite)));
    }

    // Nobody's face first; failing that, the face of someone dead (they never
    // walk in again) before sharing one with the living.
    private static string FreeOrDeadFace(string sprite, HashSet<string> taken, string name, HashSet<string> living = null)
    {
        // Clothes of their own class only, even a dead person's face. When
        // even those run out (a long run meets hundreds of people) two people
        // share a look rather than a scavenger turning up in an Upper Levels
        // gown with a laurel wreath (1.0.108).
        living = living ?? TakenFaces(true);
        return FreeFace(sprite, taken, name) ?? FreeFace(sprite, living, name);
    }

    // Older saves filed a disguised wanted character under the disguise
    // ("Lower Level Citizen"), apart from their real record. Only wanted
    // posters walk in disguised; fold those into the character (or name them,
    // if that's the only record).
    // The game's wanted posters and who is behind each.
    private static readonly string[] PosterNameKeys =
    {
        null, "name_james_bailey", "name_the_butcher", "name_arthur_lafleur", "name_odin", "name_lou",
        "name_li_bei_wen", "name_juan", "name_john_smith", "name_leroy"
    };

    private static string RealNameKey(string archetype)
    {
        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(archetype ?? "", @"^wanted(\d)");
        return m.Success ? PosterNameKeys[int.Parse(m.Groups[1].Value)] : null;
    }

    public static string DisguisedDebug()
    {
        return string.Join("; ", State.All.Values.Where(q => q.Unique && q.Id != null && q.Id.StartsWith("u:") && !IsCharacterName(q.Name) && RealNameKey(q.Archetype) != null)
            .Select(q => q.Id + "=" + q.Name + "->" + RealNameKey(q.Archetype)).ToArray());
    }

    private static void FixDisguisedCharacters()
    {
        foreach (Person p in State.All.Values.Where(q => q.Unique && q.Id != null && q.Id.StartsWith("u:") && !IsCharacterName(q.Name)).ToList())
        {
            string key = RealNameKey(p.Archetype);
            string real = key == null ? null : LocHelper.GetLocalizedClientName(key);
            if (string.IsNullOrEmpty(real) || real == key)
            {
                continue;
            }

            Person them = State.All.Values.FirstOrDefault(q => q != p && q.Unique && q.Name == real);
            if (them == null)
            {
                p.Name = real;
                continue;
            }

            Merge(p, them);
        }
    }

    // Folds a duplicate record into the real one: visits, standing, ties and
    // what you know of them.
    private static void Merge(Person p, Person them)
    {
        them.Visits += p.Visits;
        them.GoodTrades += p.GoodTrades;
        them.Shot += p.Shot;
        them.Grudge |= p.Grudge;
        them.GrudgeWhy = them.GrudgeWhy ?? p.GrudgeWhy;
        if (string.IsNullOrEmpty(them.Sprite))
        {
            them.Sprite = p.Sprite;
        }

        foreach (Link l in p.Links ?? new List<Link>())
        {
            if (l.To != them.Id && (them.Links ?? (them.Links = new List<Link>())).All(x => x.To != l.To))
            {
                them.Links.Add(l);
            }
        }

        foreach (Person q in State.All.Values)
        {
            foreach (Link l in q.Links ?? new List<Link>())
            {
                if (l.To == p.Id)
                {
                    l.To = them.Id;
                }
            }
        }

        foreach (string tie in State.KnownTies.Where(t => t.Split('|').Contains(p.Id)).ToList())
        {
            State.KnownTies.Remove(tie);
            string[] ends = tie.Split('|');
            string other = ends[0] == p.Id ? ends[1] : ends[0];
            State.KnownTies.Add(string.CompareOrdinal(other, them.Id) < 0 ? other + "|" + them.Id : them.Id + "|" + other);
        }

        State.All.Remove(p.Id);
    }

    // Older saves kept the clerk's Appraiser Board visits as a second person.
    private static void FixClerkDuplicates()
    {
        Person clerk = State.All.Values.Where(q => q.Id != null && q.Id.StartsWith("o:clerk:")).OrderBy(q => q.Id).FirstOrDefault();
        if (clerk == null)
        {
            return;
        }

        foreach (Person p in State.All.Values.Where(q => q.Id != null && q.Id.StartsWith("u:") && q.Archetype != null
            && (q.Archetype.StartsWith("appraisalBoard", StringComparison.Ordinal) || q.Archetype == "businessPermitOfficial")).ToList())
        {
            Merge(p, clerk);
        }
    }

    public static string FaceSupply()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (string[] side in new[] { MaleFaces, FemaleFaces })
        {
            HashSet<string> heads = new HashSet<string>();
            foreach (string pool in side)
            {
                foreach (string f in SpriteDict.GetPool(pool) ?? new List<string>())
                {
                    if (Faces.Exists(f)) heads.Add(HeadOf(f));
                }
            }

            int people = State.All.Values.Count(q => !q.Unique && !string.IsNullOrEmpty(q.Sprite) && heads.Contains(HeadOf(q.Sprite)));
            int alive = State.All.Values.Count(q => !q.Unique && q.Fate != Dead && !string.IsNullOrEmpty(q.Sprite) && heads.Contains(HeadOf(q.Sprite)));
            sb.Append(side == MaleFaces ? "male" : "female").Append(Tr.T(": heads ")).Append(heads.Count).Append(Tr.T(", people ")).Append(people).Append(Tr.T(" (alive ")).Append(alive).Append(") | ");
        }

        return sb.ToString();
    }

    public static void GiveOwnFace(Person p, string hint)
    {
        if (p == null || (!string.IsNullOrEmpty(p.Sprite) && Faces.Exists(p.Sprite)))
        {
            return;
        }

        HashSet<string> taken = TakenFaces();
        p.Sprite = FreeOrDeadFace(hint ?? "", taken, p.Name) ?? FreeOrDeadFace("maleLower0", taken, p.Name) ?? LeastWorn(hint, p.Name);
    }

    // Every face is taken: the one the fewest people wear.
    private static string LeastWorn(string hint, string name)
    {
        Dictionary<string, int> worn = new Dictionary<string, int>();
        foreach (Person q in State.All.Values.Where(x => !string.IsNullOrEmpty(x.Sprite)))
        {
            string h = HeadOf(q.Sprite);
            int n;
            worn.TryGetValue(h, out n);
            worn[h] = n + 1;
        }

        int named = NameGender(name);
        bool female = named != 0 ? named > 0 : Gender(hint ?? "", null) > 0;
        string best = null;
        int fewest = int.MaxValue;
        string own = PoolOf(hint ?? "");
        foreach (string pool in female ? FemaleFaces : MaleFaces)
        {
            if (!Fits(pool, own))
            {
                continue;
            }

            foreach (string f in SpriteDict.GetPool(pool) ?? new List<string>())
            {
                int n;
                worn.TryGetValue(HeadOf(f), out n);
                if (Faces.Exists(f) && n < fewest)
                {
                    best = f;
                    fewest = n;
                }
            }
        }

        return best;
    }

    // Debug: the once-per-load face check again.
    public static void RecheckFaces()
    {
        _facesChecked = false;
        DedupeFaces();
    }

    public static void DedupeFaces()
    {
        if (_facesChecked || State == null || SpriteDict.Instance == null)
        {
            return;
        }

        _facesChecked = true;
        HashSet<string> taken = TakenFaces();
        HashSet<string> living = TakenFaces(true);
        // A few of the game's clients name a portrait that doesn't exist (the
        // lottery representative's is the words "Trade Board Official"), so
        // the game drew a random face for them on every visit.
        foreach (Person p in State.All.Values.Where(q => !q.Unique && !string.IsNullOrEmpty(q.Sprite) && !Faces.Exists(q.Sprite)).ToList())
        {
            string face = FreeOrDeadFace(p.Sprite, taken, p.Name, living);
            if (face != null)
            {
                p.Sprite = face;
                taken.Add(HeadOf(face));
                living.Add(HeadOf(face));
            }
        }

        // Older versions lent anyone a job's uniform (a scav in a medic's coat)
        // once the faces of their own class ran out: give them their own class
        // back, sharing a face if they must.
        foreach (Person p in State.All.Values.Where(q => !q.Unique && !string.IsNullOrEmpty(q.Sprite) && !string.IsNullOrEmpty(q.Archetype)
            && Uniform(PoolOf(q.Sprite)) && !UniformJobs.Contains(q.Archetype)).ToList())
        {
            string hint = PlainHint(p.Sprite, p.Archetype, p.Faction);
            string face = FreeOrDeadFace(hint, taken, p.Name, living) ?? LeastWorn(hint, p.Name);
            if (face != null)
            {
                p.Sprite = face;
                taken.Add(HeadOf(face));
                living.Add(HeadOf(face));
            }
        }

        // Older versions lent working people Upper Levels faces when their own
        // ran out, and an Upper Levels chef or guard working clothes: give
        // them their own back, sharing a face if they must. Nurses, doctors
        // and chemists get a lab coat while there is one.
        foreach (Person p in State.All.Values.Where(WrongClothes).ToList())
        {
            string hint = PlainHint(p.Sprite, p.Archetype, p.Faction);
            string coat = hint.StartsWith("female", StringComparison.Ordinal) ? "femaleMed0" : "maleMed0";
            string face = (CoatJobs.Contains(p.Archetype ?? "") ? FreeOrDeadFace(coat, taken, p.Name, living) : null) ?? FreeOrDeadFace(hint, taken, p.Name, living) ?? LeastWorn(hint, p.Name);
            if (face != null)
            {
                p.Sprite = face;
                taken.Add(HeadOf(face));
                living.Add(HeadOf(face));
            }
        }

        foreach (IGrouping<string, Person> g in State.All.Values.Where(q => !string.IsNullOrEmpty(q.Sprite)).GroupBy(q => HeadOf(q.Sprite)).Where(g => g.Count() > 1).ToList())
        {
            foreach (Person p in g.OrderByDescending(q => q.Unique).ThenByDescending(q => q.Visits).ThenByDescending(q => q.GoodTrades).Skip(1))
            {
                if (p.Unique)
                {
                    continue;
                }

                string face = FreeOrDeadFace(p.Sprite, taken, p.Name, living);
                if (face != null)
                {
                    p.Sprite = face;
                    taken.Add(HeadOf(face));
                    living.Add(HeadOf(face));
                }
            }
        }
    }

    // A few common jobs draw from tiny face pools (every nurse, doctor,
    // pharmacist and chemist shares the game's 2+2 scientist faces; miners
    // are capped at 2), so with one person per face you kept meeting the
    // same one or two of them. They also draw from the closest related art:
    // medics for the lab-coat jobs, engineers for the inventor, every
    // scavenger face for miners.
    private static readonly string[] LabCoat = { "maleSci", "femaleSci", "maleMed", "femaleMed" };

    private static readonly Dictionary<string, string[]> WiderFaces = new Dictionary<string, string[]>
    {
        { "nurseMinor", LabCoat },
        { "nurseMinor2", LabCoat },
        { "clinicNurse", LabCoat },
        { "lowLevelDoctor", LabCoat },
        { "pharmacist", LabCoat },
        { "rareLowerLevelChemist", LabCoat },
        { "shadyPharma", LabCoat },
        { "lowerLevelChemist", LabCoat },
        { "lowerInventor", new[] { "femaleSci", "femaleEng" } },
        { "miner", new[] { "maleScav" } },
        { "minerMinor", new[] { "maleScav" } },
    };

    private static void WidenFaces(StoreClient c)
    {
        string[] pools;
        if (c == null || c.identifier == null || !WiderFaces.TryGetValue(c.identifier, out pools))
        {
            return;
        }

        List<string> all = new List<string>();
        foreach (string pool in pools)
        {
            all.AddRange(SpriteDict.GetPool(pool));
        }

        if (all.Count > 1)
        {
            c.spriteName = all[Rng.Next(all.Count)];
        }
    }

    private static Person PickFromRoster(StoreClient c, int today)
    {
        List<Person> available = new List<Person>();
        int total = 0;
        int killed = 0;
        // Same face, same person: a client whose face is already fixed is
        // filed under that face, so every role that face plays is one person.
        bool faceKeyed = SingleFace(c) && !string.IsNullOrEmpty(c.spriteName);
        string prefix = faceKeyed ? "f:" + c.spriteName + "#" : "g:" + c.identifier + "#";

        // The game reuses the same art for different jobs (one face is the
        // nurse, the pharmacist, the chemist and the inventor). A face is one
        // person per job: the same character split over several client types
        // keeps one job title (the Loan Shark, the couriers) and stays one
        // person, while a different job wearing recycled art is someone else.
        // A death still retires the face for every job.
        int ids = 0;
        bool faceDied = false;
        foreach (KeyValuePair<string, Person> entry in State.All)
        {
            if (!entry.Key.StartsWith(prefix))
            {
                continue;
            }

            Person p = entry.Value;
            ids++;
            if (faceKeyed && p.Fate == Dead)
            {
                faceDied = true;
            }

            if (faceKeyed && !string.IsNullOrEmpty(p.Role) && !string.IsNullOrEmpty(c.displayName) && p.Role != c.displayName)
            {
                continue;
            }

            total++;
            if (p.Fate == Dead)
            {
                killed++;
            }
            else if (p.Fate == Jailed && today >= p.ReleaseDay)
            {
                Release(p, today);
                available.Add(p);
            }
            else if (p.Fate == Alive)
            {
                available.Add(p);
            }
        }

        // Word gets around: once the player has killed two or more of a kind,
        // fewer of them risk the trip at all.
        if (killed >= 2 && Rng.Next(100) < Math.Min(60, 20 * killed))
        {
            return null;
        }

        while (State.All.ContainsKey(prefix + ids))
        {
            ids++;
        }

        bool single = SingleFace(c);
        bool room = total - killed < (single ? 1 : RosterCap);

        // Same face, same person, and death is final: a face whose person
        // died never walks in again (Admit gives the customer another face
        // from the same pool before it gets here).
        if (single && (killed > 0 || faceDied))
        {
            room = false;
        }

        // Someone a person you know sent: a new face, under the name you heard.
        Sending sent = !string.IsNullOrEmpty(c.spriteName) && State.All.Count > 0 ? Referrals.Match(c, Gender(c.spriteName, null)) : null;
        if (sent != null && HasFreeFace(c))
        {
            return Expected(c, prefix + ids, sent);
        }

        bool stranger = Referrals.StrangerMay();
        if (available.Count == 0)
        {
            if (room && (!faceKeyed || HasFreeFace(c)))
            {
                // Enough new faces for now: someone you know who does this
                // job, unless they've all been in since yesterday.
                List<Person> known = stranger ? null : State.All.Values
                    .Where(q => q.Archetype == c.identifier && q.Fate == Alive && !q.Unique && !q.OffScreen && !string.IsNullOrEmpty(q.Sprite) && q.LastDay < (Referrals.Crowded ? today : today - 1))
                    .ToList();
                if (known != null && known.Count > 0)
                {
                    return known[Rng.Next(known.Count)];
                }

                Referrals.Met();
                return CreatePerson(c, prefix + ids);
            }

            // This face is spoken for (its person died recently, or every
            // face they could wear is someone's): someone else who does the
            // same job comes instead, wearing their own face. Jobs with only
            // a couple of faces (miners) would otherwise stop coming at all.
            if (faceKeyed)
            {
                List<Person> sameJob = State.All.Values
                    .Where(q => q.Archetype == c.identifier && q.Fate == Alive && !q.Unique && !string.IsNullOrEmpty(q.Sprite) && q.Sprite != c.spriteName)
                    .ToList();
                if (sameJob.Count > 0)
                {
                    return NotToday(sameJob, today);
                }
            }

            // Nobody you know does this job: a shared look beats no customer.
            if (!room)
            {
                return null;
            }

            Referrals.Met();
            return CreatePerson(c, prefix + ids);
        }

        // A new face only while the station has faces nobody wears: past
        // that, someone you already know who does this job comes instead.
        if (room && stranger && Rng.Next(available.Count + 1) == 0 && HasFreeFace(c))
        {
            Referrals.Met();
            return CreatePerson(c, prefix + ids);
        }

        return NotToday(available, today);
    }

    // Is there a face nobody wears for one more of their kind?
    public static bool FaceLeft(Person like)
    {
        HashSet<string> taken = TakenFaces();
        return FreeFace(PlainHint("female", null, like.Faction), taken) != null && FreeFace(PlainHint("male", null, like.Faction), taken) != null;
    }

    // Any of them, but not someone who was already in today if it can be helped.
    private static Person NotToday(List<Person> people, int today)
    {
        List<Person> rested = people.Where(q => q.LastDay < today).ToList();
        List<Person> from = rested.Count > 0 ? rested : people;
        return from[Rng.Next(from.Count)];
    }

    private static Person Expected(StoreClient c, string id, Sending s)
    {
        try
        {
            Kin.Expected = State.All[s.To];
            Person p = CreatePerson(c, id);
            Referrals.Arrived(p, s);
            return p;
        }
        finally
        {
            Kin.Expected = null;
        }
    }

    // Counts only faces a new person would really be given (CreatePerson).
    // For a lab coat job only the coats count: a nurse you know comes back
    // before a new one turns up without the coat.
    private static bool HasFreeFace(StoreClient c)
    {
        string sprite = c.spriteName;
        if (string.IsNullOrEmpty(sprite))
        {
            return true;
        }

        HashSet<string> taken = TakenFaces();
        string trade = Trade(PoolOf(sprite));
        return !taken.Contains(HeadOf(sprite)) || FreeFace(sprite, taken) != null
            || (trade != null && trade != "Coat" && FreeFace(PlainHint(sprite, c.identifier, c.clientFaction), taken) != null);
    }

    private static Person CreatePerson(StoreClient c, string id)
    {
        string sprite = c.spriteName;
        if (string.IsNullOrEmpty(sprite) && c.possibleSprites != null && c.possibleSprites.Count > 0)
        {
            sprite = c.possibleSprites[Rng.Next(c.possibleSprites.Count)];
        }

        Person person = new Person
        {
            Id = id,
            Archetype = c.identifier,
            Name = FreshName(PickFirst(sprite, c.displayName), null),
            Role = c.displayName,
            Sprite = sprite,
            Faction = c.clientFaction,
            Trait = Traits[Rng.Next(Traits.Length)]
        };
        HashSet<string> taken = TakenFaces();
        // Only faces from a numbered pool (maleLower3) are swapped for a free
        // one: a portrait drawn for one character (cartel_handler) is theirs,
        // or the cartel's handler turned into a woman with someone's face.
        if (!string.IsNullOrEmpty(sprite) && !IsUnique(c) && !ForeignFace(c) && ((taken.Contains(HeadOf(sprite)) && PoolOf(sprite) != sprite) || !Faces.Exists(sprite)))
        {
            string face = FreeOrDeadFace(sprite, taken, person.Name)
                ?? (Uniform(PoolOf(sprite)) ? FreeOrDeadFace(PlainHint(sprite, c.identifier, c.clientFaction), taken, person.Name) : null);
            if (face != null)
            {
                person.Sprite = face;
                person.Name = FreshName(PickFirst(face, c.displayName), null);
                c.spriteName = face;
            }
        }

        State.All[id] = person;
        Kin.OnCreated(person);
        return person;
    }

    private static void ApplyIdentity(StoreClient c, Person p)
    {
        // Filed under a character's own portrait (f:cartel_handler#0) but
        // given another face by older versions: the portrait is theirs.
        string own = c.spriteName;
        if (!ForeignFace(c) && !string.IsNullOrEmpty(own) && PoolOf(own) == own && p.Sprite != own && p.Id != null
            && p.Id.StartsWith("f:" + own + "#", StringComparison.Ordinal) && Faces.Exists(own))
        {
            p.Sprite = own;
        }

        if (ForeignFace(c))
        {
            // Another mod drew this face: it stays, and it's theirs now.
            p.Sprite = c.spriteName;
        }
        else if (!string.IsNullOrEmpty(p.Sprite))
        {
            // A face that is gone (extra faces turned off, a portrait mod
            // removed) is swapped for the one the game just drew for them.
            if (Faces.Exists(p.Sprite) || string.IsNullOrEmpty(c.spriteName))
            {
                c.spriteName = p.Sprite;
            }
            else
            {
                p.Sprite = c.spriteName;
            }
        }

        MatchNameToFace(p);
        string generic = c.displayName;
        if (!string.IsNullOrEmpty(generic) && generic != p.Name)
        {
            p.Role = generic;
        }
        c.realName = p.Name;
        c.displayName = p.Name;

        // Many customers are built with their job baked in as the speaker of
        // every line ("Spacer: ..."); those lines are theirs, by name.
        if (!string.IsNullOrEmpty(generic) && generic != p.Name)
        {
            Names.Retitle(c.mainDialogue, generic, p.Name);
        }

        switch (p.Trait)
        {
            case "sharp":
                c.CanExposeChem = true;
                c.alwaysFeedback = true;
                c.refusesHazardousWaterLabel = true;
                break;
            case "gullible":
                c.CanExposeChem = false;
                c.refusesHazardousWaterLabel = false;
                break;
            case "flush":
                c.clientCash = (int)(c.clientCash * 1.4);
                break;
            case "broke":
                c.clientCash = (int)(c.clientCash * 0.6);
                break;
            case "connected":
                c.tradeReputationMultiplier *= 2.0;
                break;
        }
    }

    // Per-person trust: a wounded or wronged person deals coldly, a regular
    // warms up slowly (same saturating curve the archetype-level memory uses).
    private static void ApplyMemory(StoreClient c, Person p)
    {
        double multiplier = 1.0;
        if (p.Shot > 0 || p.Grudge)
        {
            multiplier = 0.5;
        }
        else if (p.GoodTrades > 0)
        {
            multiplier = 1.0 + 0.25 * p.GoodTrades / (p.GoodTrades + 6.0);
        }

        if (multiplier != 1.0)
        {
            c.sellTradeRepMultiplierOverride = multiplier;
            c.buyTradeRepMultiplierOverride = multiplier;
        }
    }

    public static StoreClient CurrentClient()
    {
        PlayerStore st = PlayerStore.Instance;
        return st != null && st.currentClientInstance != null ? st.currentClientInstance.GetClientBlueprint() : null;
    }

    // The tablet header's hover: who they are to you, in full.
    public static string Hover(StoreClient c)
    {
        Person p = Of(c);
        return p == null ? "" : PeopleNetwork.Brief(p);
    }

    public static string Standing(Person p)
    {
        if (p.Grudge)
        {
            return Tr.T("holds a grudge");
        }

        if (p.Shot > 0)
        {
            return Tr.T("you shot them once");
        }

        if (p.Visits == 0)
        {
            return p.GoodTrades > 0 ? Tr.T("has heard good things about you") : Tr.T("never met you");
        }

        if (p.GoodTrades >= 6)
        {
            return Tr.T("a regular who trusts you");
        }

        if (p.GoodTrades >= 2)
        {
            return Tr.T("has dealt with you before");
        }

        return p.Visits <= 1 ? Tr.T("new face") : Tr.T("seen around");
    }

    // Trust is earned by real business: how much changes hands and how good
    // it is. One cheap item barely moves it; a big sale of quality goods does.
    // At most two points a day, so a regular takes several good visits.
    public static void OnTrade(StoreClient c, bool playerSold, GameItem item, int value)
    {
        ModSafety.Try("Street.OnTrade", () => Street.OnTrade(c, playerSold, item));
        Person p = Of(c);
        value = Math.Abs(value);
        if (p == null || value == 0 || c == Gift.GiftTo)
        {
            return;
        }

        // The item's worth, not what a bargain made it cost: a markup earns no extra trust.
        value = Bargains.PreBargain(item, value);
        double xp = value / 140.0;
        if (item != null && (item.IsTag("HIGH_QUALITY") || item.IsTag("LUXURY_ITEM") || (item.identifier != null && (item.identifier.Contains("premium") || item.identifier.Contains("pure") || item.identifier.Contains("luxury")))))
        {
            xp *= 1.6;
        }

        if (!playerSold)
        {
            xp *= 0.5;
        }

        if (p.Trait == "loyal")
        {
            xp *= 1.4;
        }

        AddTrust(p, xp);
        ModSafety.Try("Referrals.OnTrustUp", () => { Gossip.OnTrustUp(p); Referrals.OnTrustUp(p); Favours.OnTrade(p); });
        ModSafety.Try("SellOut.OnTrade", () => SellOut.OnTrade(p, playerSold, item, value));
    }

    // Trust from business (or a bargain): at most 2 points gained a day;
    // a negative amount takes trust away.
    public static void AddTrust(Person p, double xp)
    {
        int today = Today();
        if (p.TrustDay != today)
        {
            p.TrustDay = today;
            p.TrustToday = 0;
        }

        if (xp < 0)
        {
            p.TrustXp += xp;
            while (p.TrustXp < 0 && p.GoodTrades > 0)
            {
                p.TrustXp += 1.0;
                p.GoodTrades--;
            }

            p.TrustXp = Math.Max(0, p.TrustXp);
            return;
        }

        p.TrustXp += xp;
        int before = p.GoodTrades;
        while (p.TrustXp >= 1.0 && p.TrustToday < 2)
        {
            p.TrustXp -= 1.0;
            p.TrustToday++;
            p.GoodTrades++;
        }

        if (p.TrustToday >= 2)
        {
            p.TrustXp = Math.Min(p.TrustXp, 0.99);
        }

        if (before < 2 && p.GoodTrades >= 2)
        {
            ModSafety.Try("Teach.trust", () => FieldManualHelper.Teach("trust", p.Name + Tr.T(" is starting to know you.")));
        }

        if (before < 6 && p.GoodTrades >= 6)
        {
            Kin.OnTrusted(p);
        }
    }

    // Called from ViolenceConsequencesPatch for every shot the player fires at
    // a customer. Returns nothing; applies the whole consequence itself.
    public static void OnShot(StoreClient c, bool survived)
    {
        if (c != null && c.isAug)
        {
            Infection.OnAugShot(c, Of(c), survived);
            return;
        }

        if (c == null)
        {
            return;
        }

        if (Clerk.OnShot(c, survived))
        {
            return;
        }

        Aftermath.PleaClosed(c);
        ModSafety.Try("Street.OnShot", () => Street.OnShot(c));
        Person p = Of(c);
        int today = Today();
        bool wanted = !string.IsNullOrEmpty(c.wantedPosterId);
        string faction = FactionOf(c);
        string label = p != null ? Describe(p) : c.displayName;

        if (c.isSecurity || c.isSentenceOfficer)
        {
            Aftermath.OnSecurityShot(c, survived);
            return;
        }

        if (survived)
        {
            if (p != null)
            {
                p.Shot++;
            }

            ModRep(faction, -2);
            Notice.Log(label + Pron.Fill(p, Tr.T(" took a bullet in your store and lived. {They} will not forget it.")), Notice.Bad);
            return;
        }

        if (p != null)
        {
            p.Fate = Dead;
            p.FateDay = today;
        }

        // The people close to them react after the news of the death itself.
        try
        {

        int stature = Stature(c, p);
        bool figure = stature == 2;
        Record(today, p, c, "killed", figure);

        if (wanted)
        {
            // Vanilla pays the bounty and handles Security's reaction. The
            // dead man's own side still answers for him.
            if (IsOutlawFaction(faction))
            {
                StartVendetta(faction, today, 10, true);
                Notice.Log(Tr.T("You shot ") + label + Tr.T(" dead. ") + Capital(FactionName(faction)) + Tr.T(" will want an answer for it."), Notice.Bad);
            }

            News.Add(Tr.T("Wanted fugitive shot dead"), label + Tr.T(" was shot dead in a corridor shop on the Lower Levels. Security confirmed the bounty has been paid. ") + (IsOutlawFaction(faction) ? FactionName(faction) + Tr.T(" has promised the shopkeeper will hear from them.") : Tr.T("No further comment was given.")), 4);

            return;
        }

        if (figure)
        {
            ModRep(faction, -20);
            ModRep(StoreClient.FACTION_SECURITY, IsOutlawFaction(faction) ? 6 : -6);
            StartVendetta(faction, today, 14, true);
            News.Add(label + Tr.T(" killed in shop"), label + Tr.T(" was shot dead at a shop counter on the Lower Levels. ") + Capital(FactionName(faction)) + Tr.T(" is said to be keeping its people away from the shop, and few expect the matter to end there."), 6);
            Notice.Post(Tr.T("You shot ") + label + Tr.T(" dead. ") + Capital(FactionName(faction)) + Tr.T(" knows it was you."),
                Tr.T("You shot ") + label + Tr.T(" dead at your counter. ") + Capital(FactionName(faction)) + Tr.T(" know it happened in your store: expect fewer of their people for two weeks, and expect them to answer it."),
                Notice.Bad);
            return;
        }

        if (stature == 1)
        {
            ModRep(faction, -8);
            StartVendetta(faction, today, 5, false);
            News.Add(Tr.T("Shooting at corridor shop"), label + Tr.T(" was shot dead while doing business at a Lower Levels shop. Neighbours say the shopkeeper fired first."), 3);
            Notice.Post(Tr.T("You shot ") + label + Tr.T(" dead. People noticed."), Tr.T("You shot ") + label + Tr.T(" dead at your counter. ") + Capital(FactionName(faction)) + Tr.T(" will keep away from the shop for a few days."), Notice.Bad);
            FactionKill(faction, label, today);
            return;
        }

        int hit = ViolenceHeatHelper.GetRecentIncidentCount() >= 3 ? -6 : -3;
        ModRep(faction, hit);
        if (ViolenceHeatHelper.GetRecentIncidentCount() >= 3)
        {
            News.Add(Tr.T("Third body this week"), Tr.T("Another customer has been shot dead in the same Lower Levels shop. Residents are asking how many more it takes before Security shuts the place."), 3);
            Aftermath.AddInspectionPressure(5);
        }
        if (p != null && p.Trait == "connected")
        {
            StartVendetta(faction, today, 5, true);
            Notice.Log(Tr.T("You shot ") + label + Pron.Fill(p, Tr.T(" dead, and {they} knew people. ")) + Capital(FactionName(faction)) + Tr.T(" will answer it."), Notice.Bad);
        }
        else
        {
            Notice.Log(Tr.T("You shot ") + label + Pron.Fill(p, Tr.T(" dead at your counter. {They} will not be back.")), Notice.Bad);
        }

        FactionKill(faction, label, today);
        }
        finally
        {
            if (p != null)
            {
                Kin.OnFate(p, "killed");
            }
        }
    }

    // Who they were matters as much as how many. On top of the usual costs:
    // an Upper Levels body brings Security's attention, the Revolution makes a
    // martyr and answers it (Security quietly approves), the Black Market's
    // people go quiet while Security is glad of it, a dead tourist brings
    // inspectors, and the Lower Levels corridor gets scared.
    private static void FactionKill(string faction, string label, int today)
    {
        switch (faction)
        {
            case "FACTION_UPPER_LEVEL":
                ModRep(faction, -4);
                Aftermath.AddInspectionPressure(8);
                News.Add(Tr.T("Upper Levels resident killed below"), label + Tr.T(" came down from the Upper Levels and did not go back up. Security has sent word it is \"taking an interest\" in the shop."), 4);
                Notice.Log(Tr.T("An Upper Levels death brings Security's attention: inspections will come sooner."), Notice.Bad);
                break;
            case "FACTION_REVOLUTION":
                ModRep(StoreClient.FACTION_SECURITY, 2);
                StartVendetta(faction, today, 7, Rng.Next(100) < 50);
                Notice.Log(Tr.T("The Revolution is calling ") + label + Tr.T(" a martyr. Security, quietly, is not sorry."), Notice.Bad);
                break;
            case "FACTION_BLACK_MARKET":
                ModRep(StoreClient.FACTION_SECURITY, 1);
                Notice.Log(Tr.T("Security doesn't mind one less Black Market runner. The Black Market minds."), Notice.Neutral);
                break;
            case "FACTION_TOURIST":
                ModRep("FACTION_UPPER_LEVEL", -2);
                Aftermath.AddInspectionPressure(6);
                Notice.Log(Tr.T("A dead visitor is bad for business on the whole station: inspectors will be by sooner."), Notice.Bad);
                break;
            case "FACTION_LOWER_LEVEL":
                ModRep(faction, -1);
                Notice.Log(Tr.T("The corridor is scared of your counter now. Some neighbours will shop elsewhere for a while."), Notice.Bad);
                break;
        }
    }

    public static void OnReported(StoreClient c)
    {
        if (c != null && c.reported && c.isAug)
        {
            Infection.OnAugReported(c, Of(c));
            return;
        }

        if (c == null || !c.reported)
        {
            return;
        }

        ModSafety.Try("Street.OnReported", () => Street.OnReported(c));
        if (Clerk.OnReported(c))
        {
            return;
        }

        Aftermath.PleaClosed(c);
        Person p = Of(c);
        if (p == null || !string.IsNullOrEmpty(c.wantedPosterId))
        {
            return;
        }

        if (ReportingKind == "checker")
        {
            Bulletins.OnCheckerTurnedIn(p);
            return;
        }

        int today = Today();
        bool rebel = IsRebel(c) && !c.isWanted;
        bool fraud = FakeTrade.Reportable(p);
        bool order = ReportingKind == "order";
        bool guilty = c.isWanted || rebel || fraud || order || c.IsSellingContraband() || c.IsSellingStolen();
        if (guilty && Bulletins.Breaking(c))
        {
            Bulletins.OnTurnedIn(p);
        }
        if (fraud)
        {
            FakeTrade.OnFraudReported(p);
        }
        if (rebel)
        {
            ModRep(StoreClient.FACTION_SECURITY, 3);
            ModRep("FACTION_REVOLUTION", -6);

            StartVendetta("FACTION_REVOLUTION", today, 5, true);
            News.Add(Tr.T("Revolution sympathizer detained"), Describe(p) + Tr.T(" was detained at a Lower Levels shop after the shopkeeper alerted Security. The Revolution has called the shopkeeper a collaborator."), 3);
            Notice.Post(Tr.T("Security took the tip. The Revolution knows."),
                Describe(p) + Tr.T(" was taken in as a Revolution sympathizer and will be held for a week or two. Security thinks better of you (+3). The Revolution does not (-6) and will keep away and answer it."),
                Notice.Neutral);
        }

        string label = Describe(p);

        p.Fate = Jailed;
        p.FateDay = today;
        Hate(p, "you reported them to Security");

        if (guilty)
        {
            Kin.OnFate(p, "arrested");
        }

        if (!guilty)
        {
            p.ReleaseDay = today + 2;
            Record(today, p, c, "wrongly reported", p.Unique);
            ModRep(p.Faction, -3);
            Notice.Log(label + Pron.Fill(p, Tr.T(" was taken in on your word and will be let go in a couple of days. {They} know{s} who called it in.")), Notice.Bad);
            return;
        }

        if (order)
        {
            p.ReleaseDay = today + 2 + Rng.Next(3);
            Record(today, p, c, "arrested", false);
            ModRep(p.Faction, -2);
            Notice.Log(string.Format(Tr.T("{0} was taken in over Security's order and will be out in about {1} days."), label, p.ReleaseDay - today), Notice.Neutral);
            return;
        }

        int stature = Stature(c, p);
        if (stature == 1)
        {
            p.ReleaseDay = today + 10 + Rng.Next(5);
            Record(today, p, c, "arrested", false);
            ModRep(p.Faction, -4);
            ModRep(StoreClient.FACTION_SECURITY, 2);
            News.Add(Tr.T("Arrest at corridor shop"), label + Tr.T(" was led out of a Lower Levels shop in restraints after the shopkeeper raised the alarm."), 2);
            Notice.Post(label + Tr.T(" is in holding for about ") + (p.ReleaseDay - today) + Tr.T(" days."), label + Tr.T(" was arrested on your report and will be held for about ") + (p.ReleaseDay - today) + Tr.T(" days."), Notice.Neutral);
            return;
        }

        if (stature == 2)
        {
            p.ReleaseDay = today + 14 + Rng.Next(8);
            News.Add(label + Tr.T(" arrested"), label + Tr.T(" was arrested at a shop counter on the Lower Levels after the shopkeeper pressed the alarm. Security expects to hold ") + Pron.Fill(p, "{them}") + Tr.T(" for ") + (p.ReleaseDay - today) + Tr.T(" days. ") + Capital(FactionName(p.Faction)) + Tr.T(" has not taken it well."), 5);
            Record(today, p, c, "arrested", true);
            ModRep(p.Faction, -10);
            ModRep(StoreClient.FACTION_SECURITY, 5);
            StartVendetta(p.Faction, today, 7, p.Trait == "connected");
            Notice.Post(label + Tr.T(" is in holding for about ") + (p.ReleaseDay - today) + Tr.T(" days."),
                label + Tr.T(" was arrested on your report and will be held for about ") + (p.ReleaseDay - today) + Tr.T(" days. ") + Capital(FactionName(p.Faction)) + Tr.T(" will keep their distance for a week."),
                Notice.Bad);
            return;
        }

        p.ReleaseDay = today + 7 + Rng.Next(6);
        Record(today, p, c, "arrested", false);
        if (!rebel)
        {
            Notice.Log(label + Tr.T(" was arrested on your report. ") + Pron.Fill(p, Tr.T("Expect {them} back in about ")) + (p.ReleaseDay - today) + Tr.T(" days, and not friendly."), Notice.Neutral);
        }
    }

    private static void Release(Person p, int today)
    {
        p.Fate = Alive;
        State.Ledger.Add(new FateEvent { Day = today, Name = p.Name, Role = p.Role, Faction = p.Faction, Kind = "released", Figure = p.Unique });
        Notice.Log(Describe(p) + Tr.T(" is out of holding and back on the station. They remember who put them there."), Notice.Bad);
        if (p.Unique)
        {
            News.Add(p.Name + Tr.T(" released"), p.Name + Tr.T(" walked out of Security holding this morning. ") + Pron.Fill(p, Tr.T("Asked about the shopkeeper who reported {them}, {they} declined to comment.")), 2);
        }
    }

    public static void Record(int today, Person p, StoreClient c, string kind, bool figure)
    {
        State.Ledger.Add(new FateEvent
        {
            Day = today,
            Name = p != null ? p.Name : c.displayName,
            Role = p != null ? p.Role : c.displayName,
            Faction = c.clientFaction,
            Kind = kind,
            Figure = figure
        });

        if (State.Ledger.Count > 200)
        {
            State.Ledger.RemoveRange(0, State.Ledger.Count - 200);
        }
    }

    public static void StartVendetta(string faction, int today, int days, bool retaliate)
    {
        if (string.IsNullOrEmpty(faction) || faction == StoreClient.FACTION_SECURITY)
        {
            return;
        }

        int until;
        State.VendettaUntil.TryGetValue(faction, out until);
        State.VendettaUntil[faction] = Math.Max(until, today + days);

        if (retaliate && !State.RetaliationDay.ContainsKey(faction))
        {
            State.RetaliationDay[faction] = today + 1 + Rng.Next(3);
        }
    }

    // Runs once each morning: carries out any retaliation that has come due.
    public static void OnDayStart(PlayerStore store)
    {
        if (store == null)
        {
            return;
        }

        int today = Today();
        List<string> due = new List<string>();
        foreach (KeyValuePair<string, int> entry in State.RetaliationDay)
        {
            if (today >= entry.Value)
            {
                due.Add(entry.Key);
            }
        }

        foreach (string faction in due)
        {
            State.RetaliationDay.Remove(faction);
            if (Aftermath.PowerOn() && Rng.Next(100) < 50)
            {
                Notice.Log(FactionName(faction) + Tr.T(" sent people to wreck the storefront overnight. The lights and the door camera were on, and they left it. Paying the power bill saved you this time."), Notice.Good);
                continue;
            }

            store.isVandalized = true;
            store.daySinceLastVandalism = 0;
            Wreck.Record("killed:" + faction);
            OrderChain.Happened("wrecked");
            News.Add(Tr.T("Shop wrecked overnight"), Tr.T("A Lower Levels shop was smashed up overnight. Nobody is saying who did it, but everyone on the corridor knows why: ") + FactionName(faction) + Tr.T(" lost one of their own there."), 3);
            Notice.Log(Capital(FactionName(faction)) + Tr.T(" answered for their own overnight: the shutter is dented, the sign smashed and the front sprayed over. Fewer customers stop until it's cleaned, and the Janitorial Service charges more for it.") + (Aftermath.PowerOn() ? "" : Tr.T(" The shop was dark; a paid power service keeps the lights and door camera on.")), Notice.Bad);
        }
    }

    public static bool HasRecentFate(string faction, int withinDays)
    {
        int today = Today();
        foreach (FateEvent e in State.Ledger)
        {
            if (e.Faction == faction && e.Kind != "released" && today - e.Day <= withinDays)
            {
                return true;
            }
        }

        return false;
    }

    private static void ModRep(string faction, int amount)
    {
        if (!string.IsNullOrEmpty(faction) && amount != 0)
        {
            Rep.Mod(faction, amount, false);
        }
    }

    private static bool IsOutlawFaction(string faction)
    {
        return faction == StoreClient.FACTION_CRIME || faction == "FACTION_REVOLUTION";
    }

    public static string FactionName(string faction)
    {
        switch (faction)
        {
            case "FACTION_LOWER_LEVEL": return Tr.T("the Lower Levels");
            case "FACTION_UPPER_LEVEL": return Tr.T("the Upper Levels");
            case "FACTION_MIDDLE": return Tr.T("the Mid Levels");
            case "FACTION_SECURITY": return Tr.T("Security");
            case "FACTION_BLACK_MARKET": return Tr.T("the Black Market");
            case "FACTION_REVOLUTION": return Tr.T("the Revolution");
            case "FACTION_TOURIST": return Tr.T("the tourists");
            default: return Tr.T("their people");
        }
    }

    public static string Describe(Person p)
    {
        return p.Unique || p.Name == p.Role ? p.Name : p.Name + " (" + p.Role + ")";
    }

    // Shown once when a person's conversation starts, so the player can learn
    // who is at the counter.
    public static void AnnounceCurrent()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.currentClientInstance == null)
        {
            return;
        }

        StoreClient c = store.currentClientInstance.GetClientBlueprint();
        PersonTag tag;
        if (c == null || !ByClient.TryGetValue(c, out tag) || tag.Announced || tag.Who.Unique)
        {
            return;
        }

        if (Clerk.IsClerk(c))
        {
            tag.Announced = true;
            Notice.Toast(Clerk.Announce());
            return;
        }

        tag.Announced = true;
        Person p = tag.Who;
        string meaning = TraitMeaning(p.Trait);
        Notice.Toast(p.Name + ", " + p.Role + ". " + TraitLabel(p.Trait) + (meaning.Length > 0 ? ": " + meaning : "") + ". " + Capital(Standing(p)) + "." + Kin.Summary(p));
        ModSafety.Try("PleaTalk.Recall", () => PleaTalk.Recall(p));
    }

    // "Lower Levels" for "Lower Levels reputation -2" and labels (FactionName
    // says "the Lower Levels"; the article can't be cut off in other languages).
    public static string RepName(string faction)
    {
        switch (faction)
        {
            case "FACTION_LOWER_LEVEL": return Tr.T("Lower Levels");
            case "FACTION_UPPER_LEVEL": return Tr.T("Upper Levels");
            case "FACTION_MIDDLE": return Tr.T("Mid Levels");
            case "FACTION_SECURITY": return Tr.T("Security");
            case "FACTION_BLACK_MARKET": return Tr.T("Black Market");
            case "FACTION_REVOLUTION": return Tr.T("Revolution");
            case "FACTION_TOURIST": return Tr.T("Tourists");
            default: return Capital(FactionName(faction));
        }
    }

    public static string Capital(string text)
    {
        return string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0]) + text.Substring(1);
    }

    // Second line of the trade window: profession and status.
    public static string Subtitle(StoreClient c)
    {
        Person p = Of(c);
        if (p == null)
        {
            // Story and one-off visitors: at least say who they are with.
            if (c == null || (string.IsNullOrEmpty(c.clientFaction) && Names.RoleOf(c) == null))
            {
                return null;
            }

            string own = string.IsNullOrEmpty(c.clientFaction) ? null : RepName(c.clientFaction);

            string role = Names.RoleOf(c);
            if (!string.IsNullOrEmpty(role))
            {
                return string.IsNullOrEmpty(own) ? role : role + " · " + own;
            }

            return string.IsNullOrEmpty(own) ? null : own;
        }

        List<string> parts = new List<string>();
        if (!p.Unique && !string.IsNullOrEmpty(p.Role))
        {
            parts.Add(p.Role);
        }

        string faction = string.IsNullOrEmpty(p.Faction) ? null : RepName(p.Faction);
        if (!string.IsNullOrEmpty(p.Faction) && !string.IsNullOrEmpty(faction))
        {
            parts.Add(faction);
        }
        else if (!p.Unique)
        {
            parts.Add(Tr.T("Independent"));
        }

        if (p.Faction == "FACTION_REVOLUTION" && parts.Count > 0)
        {
            Tag(parts[parts.Count - 1], TagBad);
        }

        if (IsRebel(c) && p.Faction != "FACTION_REVOLUTION")
        {
            parts.Add(Tag(Tr.T("Revolution sympathizer"), TagBad));
        }

        if (Clerk.IsClerk(c))
        {
            Tag(Tr.T("Reportable"), TagBad);
            Tag(Tr.T(" · Reportable").Replace("·", "").Trim(), TagBad);
            parts.Add(Clerk.Status());
            return string.Join(" · ", parts.ToArray());
        }

        if (BillyStory.IsBilly(c))
        {
            parts.Add(BillyStory.Status());
        }

        if (!p.Unique)
        {
            parts.Add(Tag(TraitLabel(p.Trait), TagTrait));
        }

        // Debts first, one "Reportable" for all of them. When someone owes you,
        // that matters more than how well you know them, and leaving the
        // standing out keeps the line from wrapping into the section bar.
        bool reportable = false;
        int debts = 0;
        string[] statuses = { FakeTrade.Status(p), Tab.Status(p) };
        for (int si = 0; si < statuses.Length; si++)
        {
            string status = statuses[si];
            if (status == null)
            {
                continue;
            }

            foreach (string piece in status.Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (IsReportable(piece))
                {
                    reportable = true;
                }
                else
                {
                    // A fake, or a tab they ran out on, is held against them; an open tab is money owed.
                    bool dodged = si == 1 && piece.StartsWith(Tr.T("Dodged a ").Trim(), StringComparison.Ordinal);
                    parts.Add(Tag(piece, si == 0 || dodged ? TagBad : TagOwed));
                    debts++;
                }
            }
        }

        if (reportable)
        {
            parts.Add(Tag(Tr.T("Reportable"), TagBad));
        }

        if (debts == 0)
        {
            parts.Add(Tag(Capital(Standing(p)), p.Grudge ? TagBad : p.Visits <= 1 && !(p.Shot > 0) && p.GoodTrades < 2 ? TagNew : ' '));
        }

        return string.Join(" · ", parts.ToArray());
    }

    public static void Save(Dictionary<string, string> modData)
    {
        modData[SaveKey] = JsonConvert.SerializeObject(State);
    }

    public static void Load(Dictionary<string, string> modData)
    {
        State = new PeopleState();
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            PeopleState restored = JsonConvert.DeserializeObject<PeopleState>(json);
            if (restored != null)
            {
                State = restored;
            }
        }

        _facesChecked = false;
        ModSafety.Try("People.FixDuplicateNames", FixDuplicateNames);
        ModSafety.Try("People.MigrateTrust", MigrateTrust);
        ModSafety.Try("Kin.BackfillKnown", Kin.BackfillKnown);
        ModSafety.Try("Kin.BackfillRoles", Kin.BackfillRoles);
        ModSafety.Try("People.FixDisguisedCharacters", FixDisguisedCharacters);
        ModSafety.Try("People.FixClerkDuplicates", FixClerkDuplicates);
        ModSafety.Try("People.RestoreCharacters", RestoreCharacters);
        ModSafety.Try("People.MergeCharacters", MergeCharacters);
        ModSafety.Try("People.MergeReturning", MergeReturning);
    }

    // Saves from before returning visitors were recognised: a chemicals
    // customer coming back as "Sefu Okafor" was filed as a new person whose
    // job was "Sefu Okafor". Fold that record into the real Sefu Okafor.
    private static void MergeReturning()
    {
        Dictionary<string, Person> byName = new Dictionary<string, Person>();
        foreach (Person q in State.All.Values)
        {
            if (!q.Unique && !string.IsNullOrEmpty(q.Name) && !byName.ContainsKey(q.Name))
            {
                byName[q.Name] = q;
            }
        }

        foreach (Person ghost in State.All.Values.ToList())
        {
            Person real;
            if (ghost.Unique || string.IsNullOrEmpty(ghost.Role) || !byName.TryGetValue(ghost.Role, out real) || ReferenceEquals(real, ghost))
            {
                continue;
            }

            real.Visits += ghost.Visits;
            real.TrustXp += ghost.TrustXp;
            real.GoodTrades += ghost.GoodTrades;
            while (real.TrustXp >= 1.0)
            {
                real.TrustXp -= 1.0;
                real.GoodTrades++;
            }

            foreach (Person other in State.All.Values)
            {
                if (other.Links != null)
                {
                    other.Links.RemoveAll(l => l.To == ghost.Id);
                }
            }

            State.All.Remove(ghost.Id);
        }

        // The same bug could also rename the real person: their own name
        // ended up as their job and a made-up one as their name. Give the
        // name back, and take the job from others of the same kind.
        foreach (Person q in State.All.Values)
        {
            if (q.Unique || q.Role == q.Name || !IsGeneratedName(q.Role) || State.All.Values.Any(o => o.Name == q.Role))
            {
                continue;
            }

            string job = State.All.Values
                .Where(o => o != q && o.Archetype == q.Archetype && !string.IsNullOrEmpty(o.Role) && o.Role != o.Name && !IsGeneratedName(o.Role))
                .GroupBy(o => o.Role)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .FirstOrDefault();
            q.Name = q.Role;
            q.Role = job ?? q.Role;
        }
    }

    // A person's name for a story line: their record's, or the client's own
    // name when it is one; never a job title like "Sick Child Caretaker".
    public static string NameOrNull(StoreClient c, Person p)
    {
        if (p != null && !string.IsNullOrEmpty(p.Name))
        {
            return p.Name;
        }

        string n = c != null ? c.displayName : null;
        return IsRealName(n) ? n : null;
    }

    public static bool IsRealName(string n)
    {
        return IsGeneratedName(n) || IsCharacterName(n);
    }

    public static bool IsGeneratedName(string s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return false;
        }

        string[] parts = s.Split(' ');
        return parts.Length == 2 && (Array.IndexOf(FemaleNames, parts[0]) >= 0 || Array.IndexOf(MaleNames, parts[0]) >= 0) && Array.IndexOf(LastNames, parts[1]) >= 0;
    }

    // Older saves could hold one story character twice (one record per client
    // type). Fold the copies into the record with the most history.
    private static void MergeCharacters()
    {
        List<IGrouping<string, Person>> groups = State.All.Values
            .Where(q => q.Unique && !string.IsNullOrEmpty(q.Name) && IsCharacterName(q.Name))
            .GroupBy(q => q.Name)
            .Where(g => g.Count() > 1)
            .ToList();
        foreach (IGrouping<string, Person> g in groups)
        {
            List<Person> copies = g.OrderByDescending(q => q.Visits).ThenBy(q => q.Id).ToList();
            Person keep = copies[0];
            foreach (Person dup in copies.Skip(1))
            {
                keep.Visits += dup.Visits;
                keep.Shot += dup.Shot;
                keep.GoodTrades = Math.Max(keep.GoodTrades, dup.GoodTrades);
                keep.TrustXp = Math.Max(keep.TrustXp, dup.TrustXp);
                keep.Grudge = keep.Grudge || dup.Grudge;
                keep.GrudgeWhy = keep.GrudgeWhy ?? dup.GrudgeWhy;
                if (keep.Fate == Alive && dup.Fate != Alive)
                {
                    keep.Fate = dup.Fate;
                    keep.FateDay = dup.FateDay;
                    keep.ReleaseDay = dup.ReleaseDay;
                }

                foreach (Person other in State.All.Values)
                {
                    if (other.Links == null)
                    {
                        continue;
                    }

                    foreach (Link l in other.Links)
                    {
                        if (l.To == dup.Id)
                        {
                            l.To = keep.Id;
                        }
                    }

                    other.Links.RemoveAll(l => l.To == other.Id);
                }

                if (dup.Links != null)
                {
                    if (keep.Links == null)
                    {
                        keep.Links = new List<Link>();
                    }

                    foreach (Link l in dup.Links)
                    {
                        if (l.To != keep.Id && !keep.Links.Any(k => k.To == l.To))
                        {
                            keep.Links.Add(l);
                        }
                    }
                }

                State.All.Remove(dup.Id);
            }
        }
    }

    // A mod's character an older version filed as a walk-in, with a made-up
    // name and the mod's name for them as their job: their own name again,
    // and one record (merged into the one they have now, if any).
    private static Person Reclaim(Person p, string mod)
    {
        string uid = "u:" + p.Archetype;
        Person into;
        if (!State.All.TryGetValue(uid, out into))
        {
            into = State.All.Values.FirstOrDefault(q => q != p && q.Unique && (q.FromMod == mod || q.FromMod == "mod" || mod == "mod" && !string.IsNullOrEmpty(q.FromMod)) && q.Name == p.Role);
        }

        // The ties an older version made up for them (a cousin, a rival)
        // go: their story is their mod's.
        State.All.Remove(p.Id);
        Untie(p);
        if (into != null)
        {
            into.Visits += p.Visits;
            into.GoodTrades += p.GoodTrades;
            return into;
        }

        p.Id = uid;
        p.Name = p.Role;
        p.Unique = true;
        p.FromMod = mod;
        State.All[uid] = p;
        return p;
    }

    private static void Untie(Person p)
    {
        p.Links = new List<Link>();
        foreach (Person q in State.All.Values.ToList())
        {
            if (q.Links != null && q.Links.RemoveAll(l => l.To == p.Id) > 0
                && q.OffScreen && q.Links.Count == 0 && q.Id != null && !q.Id.StartsWith("o:cast:", StringComparison.Ordinal))
            {
                // Someone made up only to be in their life.
                State.All.Remove(q.Id);
            }
        }
    }

    private static Person Successor(Person dead, StoreClient c, string id, int today)
    {
        if (IsCharacterName(dead.Name))
        {
            dead.Fate = Alive;
            dead.FateDay = 0;
            Notice.Log(string.Format(Tr.T("{0} is back on the corridor. The talk of {1} death was wrong."), dead.Name, Pron.Fill(dead, "{their}")), Notice.Neutral);
            return dead;
        }

        string newId = id + "~" + today;
        Person next;
        if (!State.All.TryGetValue(newId, out next))
        {
            next = new Person
            {
                Id = newId,
                Archetype = dead.Archetype,
                Name = FreshName(PickFirst(c.spriteName, c.displayName), null),
                Role = dead.Role,
                Faction = dead.Faction,
                Unique = true,
                Needed = true,
                Trait = dead.Trait
            };
            State.All[newId] = next;
            Notice.Log(string.Format(Tr.T("{0} has a new face since {1} died: {2}."), Capital(dead.Role ?? c.displayName), dead.Name, next.Name), Notice.Neutral);
        }

        // Later visits find the successor under the type's own key.
        string was = dead.Id;
        State.All.Remove(was);
        dead.Id = was + "~dead" + dead.FateDay;
        State.All[dead.Id] = dead;
        foreach (Person q in State.All.Values)
        {
            foreach (Link l in q.Links ?? new List<Link>())
            {
                if (l.To == was)
                {
                    l.To = dead.Id;
                }
            }
        }

        State.All.Remove(newId);
        next.Id = id;
        State.All[id] = next;
        return next;
    }

    // Saves from before story characters were recognised by the game's keys:
    // a character (Dr. Jackson) filed as an ordinary person with a made-up
    // name and the character's name as their job. Give them their name back.
    private static void RestoreCharacters()
    {
        // Another mod's character filed as a walk-in by an older version
        // (Vex got a random name): their own name and one record again.
        foreach (Person p in State.All.Values.ToList())
        {
            string mod = p.Unique ? null : ModClients.OfRecord(p, State.All.Values);
            if (mod != null && !string.IsNullOrEmpty(p.Role) && !GenericTitle(p.Role))
            {
                Reclaim(p, mod);
            }
        }

        foreach (Person p in State.All.Values.Where(q => Kin.Theirs(q) && q.Links != null && q.Links.Count > 0).ToList())
        {
            Untie(p);
        }

        foreach (Person p in State.All.Values)
        {
            // Another mod's characters are named by that mod.
            if (!string.IsNullOrEmpty(p.FromMod))
            {
                continue;
            }

            if (!p.Unique && IsCharacterName(p.Role))
            {
                p.Name = p.Role;
                p.Unique = true;
                continue;
            }

            // Filed as one-of-a-kind by an older version although only a job
            // (before 1.0.14 every "Lower Level Inventor" walk-in was kept as a story character).
            string arch = (p.Archetype ?? "").ToLowerInvariant();
            if (p.Unique && p.Name == p.Role && !IsCharacterName(p.Name) && arch.IndexOf("wanted", StringComparison.Ordinal) < 0 && TokenOf(arch) == null)
            {
                p.Unique = false;
            }

            // Old records that never got a real name ("Scavenger").
            if (!p.Unique && !string.IsNullOrEmpty(p.Name) && (p.Name == p.Role || p.Name.IndexOf(' ') < 0) && !IsCharacterName(p.Name))
            {
                p.Name = FreshName(PickFirst(p.Sprite, p.Role), null);
            }
        }
    }

    // Saves from before trust was earned by value: every item sold counted,
    // so one visit could make a "regular". Bring those back to what their
    // visits could have earned (gifts and family word kept a little room).
    private static void MigrateTrust()
    {
        if (State.TrustVersion >= 2)
        {
            return;
        }

        State.TrustVersion = 2;
        foreach (Person p in State.All.Values)
        {
            int cap = p.Visits * 2 + 2;
            if (p.Visits < 3)
            {
                cap = Math.Min(cap, 5);
            }

            if (p.GoodTrades > cap)
            {
                p.GoodTrades = cap;
            }
        }
    }

    public static void Reset()
    {
        State = new PeopleState();
    }
}

// Short toast on screen, full text in the Nightly Report, so nothing the mod
// says is lost when the banner fades.
public static class Notice
{
    public const string Bad = "d9534f";
    public const string Good = "5cb85c";
    public const string Neutral = "c8a24a";

    // Set while the self-test runs: nothing it does reaches the player.
    public static bool Muted;

    // A customer's own words go in their speech bubble (and the recorder):
    // said at once during the trade, or as their next line when a
    // conversation is running. A toast only when nobody is at the counter.
    public static void Say(string who, string line)
    {
        if (Muted || string.IsNullOrEmpty(line))
        {
            return;
        }

        DialogUIManager ui = DialogUIManager.Instance;
        PlayerStore store = PlayerStore.Instance;
        if (ui != null && store != null && store.currentClientInstance != null && ui.currentDialog == null)
        {
            ui.PlayClientSingleText(line);
            ui.UpdateDialogHistory("<color=#eb4034>" + store.currentClientInstance.GetClientBlueprint().displayName + ":</color> " + line);
            return;
        }

        // Mid-conversation: it becomes their next line.
        if (ui != null && store != null && store.currentClientInstance != null && ui.currentDialog != null && !ui.IsChoice())
        {
            Dialogue next = new Dialogue();
            next.SetText(store.currentClientInstance.GetClientBlueprint().displayName, line);
            next.nextDialogue = ui.currentDialog.nextDialogue;
            ui.currentDialog.nextDialogue = next;
            return;
        }

        Toast(who + ": \"" + line + "\"");
    }

    public static void Toast(string text)
    {
        if (Muted)
        {
            return;
        }

        StoreUIManager ui = StoreUIManager.Instance;
        if (ui != null && !string.IsNullOrEmpty(text))
        {
            ui.Notify(text, "default");
        }
    }

    // The same line twice in one day's report is never news.
    private static readonly HashSet<string> LoggedToday = new HashSet<string>();
    private static int _loggedDay = -1;

    public static void Log(string text, string hex)
    {
        if (Muted)
        {
            return;
        }

        PlayerStore store = PlayerStore.Instance;
        if (store == null || string.IsNullOrEmpty(text))
        {
            return;
        }

        int today = People.Today();
        if (today != _loggedDay)
        {
            _loggedDay = today;
            LoggedToday.Clear();
        }

        if (LoggedToday.Add(text))
        {
            store.AddNightLog(text, hex);
        }
    }

    public static void Post(string toast, string log, string hex)
    {
        Toast(toast);
        Log(log, hex);
    }

    // First sentence only, for banners built from long vanilla descriptions.
    public static string Shorten(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        int cut = text.IndexOf(". ");
        int colon = text.IndexOf(": ");
        if (colon > 0 && colon < 40)
        {
            return text.Substring(0, colon) + ".";
        }

        return cut > 0 && cut < 110 ? text.Substring(0, cut + 1) : (text.Length > 110 ? text.Substring(0, 107) + "..." : text);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "AddClient")]
[HarmonyLib.HarmonyPriority(HarmonyLib.Priority.First)]
public static class PeopleAdmitPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(StoreClient storeClient)
    {
        return ModSafety.TryGet("PeopleAdmitPatch.Prefix", () => People.Admit(storeClient), true);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class PeopleTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(StoreClient storeClient, bool isPlayerSold, GameItem gameItem, int value)
    {
        ModSafety.Try("PeopleTradePatch.Prefix", () => People.OnTrade(storeClient, isPlayerSold, gameItem, value));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "OnCustomerReported")]
public static class PeopleReportPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(PlayerStore __instance, out StoreClient __state)
    {
        __state = null;
        try
        {
            if (__instance != null && __instance.currentClientInstance != null)
            {
                __state = __instance.currentClientInstance.GetClientBlueprint();
                if (__state != null && __state.reported)
                {
                    // A second report call for the same customer: already handled.
                    __state = null;
                    return;
                }

                People.ReportingKind = People.ReportKind(__state);
                People.ReportingRebel = People.ReportingKind != null ? __state : null;
            }
        }
        catch (Exception)
        {
            __state = null;
        }
    }

    public static void Postfix(StoreClient __state)
    {
        People.ReportingRebel = null;
        ModSafety.Try("PeopleReportPatch.Postfix", () => People.OnReported(__state));
        ModSafety.Try("PeopleReportPatch.Answer", () => SecurityAnswer.Say(__state));
        People.ReportingKind = null;
    }
}

// Below -40 with Security they stop answering the call button (the game's
// "alarm ignored" penalty), and the button just did nothing. Say so.
[HarmonyLib.HarmonyPatch(typeof(StoreSecButton), "OnClick")]
public static class SecurityIgnoredClickPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("SecurityIgnoredClickPatch", () =>
        {
            if (PlayerStore.Instance != null && PlayerStore.Instance.IsClientPresent() && StoreReputation.IsPerkUnlocked("SEC_ALARM_IGNORED"))
            {
                Notice.Toast(Tr.T("Dispatch doesn't pick up. Your standing with Security (") + StoreReputation.GetSecReputation() + Tr.T(") is too low for them to come when you call."));
            }
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreSecButton), "GetTooltip")]
public static class SecurityIgnoredTooltipPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref string __result)
    {
        try
        {
            if (PlayerStore.Instance != null && PlayerStore.Instance.IsClientPresent() && StoreReputation.IsPerkUnlocked("SEC_ALARM_IGNORED"))
            {
                __result = Tr.T("Security ignores your calls (reputation too low)");
            }
            else if (PlayerStore.Instance != null && PlayerStore.Instance.IsClientPresent() && StoreSecButton.Instance != null && StoreSecButton.Instance.IsClientArrestable())
            {
                StoreClient c = People.CurrentClient();
                if (c != null && !c.reported && Bulletins.Breaking(c))
                {
                    __result += "\n" + Tr.T("They want what Security's order forbids: a report will hold.");
                }
            }
        }
        catch (System.Exception)
        {
        }
    }
}

// How Security answers your call depends on how they see you.
public static class SecurityAnswer
{
    private static readonly Random Rng = ModRandom.New();

    public static void Say(StoreClient c)
    {
        if (c == null || !c.reported)
        {
            return;
        }

        int rep = StoreReputation.GetSecReputation();
        bool record = Confiscation.State != null && (Confiscation.State.Kills.Count > 0 || Confiscation.State.Robberies.Count > 0) && Confiscation.Investigation() > 0;
        string[] lines = rep >= 40
            ? new[] { Tr.T("Dispatch: \"On our way. Good to hear from you, shopkeeper.\""), Tr.T("Dispatch: \"Units en route. Thanks for keeping your corridor clean.\""), Tr.T("Dispatch: \"We know your shop. Two minutes.\"") }
            : rep <= -30 || record
                ? new[] { Tr.T("Dispatch: \"You? Calling us? ...Fine. Someone will come when someone comes.\""), Tr.T("Dispatch: \"Noted. Funny, your name's on our board too.\""), Tr.T("Dispatch: \"We'll send someone. Don't touch anything, and don't shoot anyone.\"") }
                : About(c) ?? new[] { Tr.T("Dispatch: \"Copy. Unit on its way.\""), Tr.T("Dispatch: \"Hold them there. Officers incoming.\""), Tr.T("Dispatch: \"Report logged. Stay behind the counter.\"") };
        Notice.Toast(lines[Rng.Next(lines.Length)]);
    }

    // What they say when it matters who you're reporting.
    private static string[] About(StoreClient c)
    {
        switch (People.ReportingKind)
        {
            case "checker":
                return new[] { Tr.T("Dispatch: \"...Hold on. That one's ours. We'll send someone anyway.\"") };
            case "order":
                return new[] { Tr.T("Dispatch: \"With the order up? Hold them there.\""), Tr.T("Dispatch: \"Someone didn't read the order. Unit on its way.\"") };
            case "rebel":
                return Bulletins.State.Rule == "no_arms" && Bulletins.Breaking(c)
                    ? new[] { Tr.T("Dispatch: \"The Revolution shopping for guns, with the order up? Hold them there.\"") }
                    : new[] { Tr.T("Dispatch: \"Revolution? Keep them talking. Two units on their way.\""), Tr.T("Dispatch: \"One of theirs, at your counter? Don't let them leave.\"") };
            default:
                return null;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class PeopleDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("PeopleDayPatch.Postfix", () => People.OnDayStart(__instance));
    }
}

// Speech bubbles and the recorder show the person's name instead of the
// template's role name.
[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "DisplayLine")]
public static class PeopleDialogueNamePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(Dialogue line)
    {
        ModSafety.Try("PeopleDialogueNamePatch.Prefix", () =>
        {
            if (line == null || string.IsNullOrEmpty(line.title))
            {
                return;
            }

            Person p = People.Current();
            if (p != null && !p.Unique && line.title == p.Role)
            {
                line.title = p.Name;
            }

            People.AnnounceCurrent();
            PlayerStore st = PlayerStore.Instance;
            if (st != null && st.currentClientInstance != null)
            {
                FakeTrade.OnSpeaks(st.currentClientInstance.GetClientBlueprint());
                FoodSupply.OnAtCounter(st.currentClientInstance.GetClientBlueprint());
            }
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "RefreshClientHeader")]
public static class PeopleHeaderPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, NegotiationTabletFrame ___frame)
    {
        ModSafety.Try("PeopleHeaderPatch.Postfix", () =>
        {
            if (storeClient == null || ___frame == null || ___frame.clientSubtitle == null)
            {
                return;
            }

            // What a seller wants in return is shown as a row in the tablet
            // itself (BuyListPatch), not here: a third header line did not fit.
            string line = People.Subtitle(storeClient);
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            TMPro.TextMeshProUGUI sub = ___frame.clientSubtitle;
            string existing = sub.text ?? "";
            bool vanillaShown = sub.gameObject.activeSelf;

            // Keep only the game's own part (the "Attracted By" line), and only
            // when the game itself is showing it. A zero-width marker ends our
            // block so a second refresh never stacks it twice.
            const string Marker = "​";
            int cut = existing.IndexOf(Marker, StringComparison.Ordinal);
            string vanilla = cut >= 0 ? existing.Substring(cut + 1) : existing;
            vanilla = vanilla.Trim('\n');
            if (vanilla.StartsWith("<size=85%>"))
            {
                vanilla = "";
            }
            if (!vanillaShown)
            {
                vanilla = "";
            }

            // The game's own "Attracted By: ..." line becomes one short tag
            // next to the others, so the header stays at three lines.
            if (vanilla.Length > 0 && !string.IsNullOrEmpty(line) && line.Split(new[] { " · " }, StringSplitOptions.None).Length >= 2)
            {
                string prefix = LocHelper.GetLocalizedUI("nego_ui_attracted_by") ?? "";
                string reason = vanilla;
                if (prefix.Length > 0 && reason.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    reason = reason.Substring(prefix.Length);
                }

                reason = reason.Trim().TrimStart(':').Trim();
                if (reason.Length > 0)
                {
                    line += " · " + People.Tag(string.Format(Tr.T("Came for {0}"), char.ToLowerInvariant(reason[0]) + reason.Substring(1)), People.TagCame);
                    vanilla = "";
                }
            }

            // Another mod lays out this header (Better Cashier keeps the name
            // at its own size and the details on one short line, and re-applies
            // that every few frames): leave the name and the rects to it, and
            // keep the details to that one line.
            bool foreign = HeaderOwnedElsewhere();
            if (foreign && vanilla.Length > 0)
            {
                line += " · " + vanilla;
                vanilla = "";
            }

            string tail = Marker + (vanilla.Length > 0 ? "\n<size=85%><color=#5E5A52>" + vanilla + "</color></size>" : "");

            // Too many tags for the room above the section bar: drop the least
            // telling ones before shrinking the text.
            List<string> parts = line.Split(new[] { " · " }, StringSplitOptions.None).ToList();
            while (true)
            {
                sub.text = Styled(string.Join(" · ", parts.ToArray())) + tail;
                int drop = parts.Count > 3 ? Expendable(parts) : -1;
                if ((foreign ? OneLine(sub, drop < 0) : Layout(___frame, sub, drop < 0)) || drop < 0)
                {
                    break;
                }

                parts.RemoveAt(drop);
            }

            // Hovering the name or the line shows everything about them;
            // clicking opens their page in People.
            foreach (TMPro.TextMeshProUGUI t in new[] { ___frame.clientName, sub })
            {
                if (t != null && t.GetComponent<TabletTooltipTrigger>() == null)
                {
                    TabletUI.AddTooltip(t.gameObject, () =>
                    {
                        string text = "";
                        ModSafety.Try("People.Hover", () => text = People.Hover(People.CurrentClient()));
                        return text;
                    });
                    t.gameObject.AddComponent<PeopleHeaderClick>();
                }
            }
        });
    }

    // A bigger name, then the details directly under it, all fitted above the
    // section bar. Measured from the bar itself, so extra lines push the name
    // up instead of spilling over it. The base size is fixed, so repeated
    // refreshes do not compound.
    // Which tag to give up first: why they came, then "New face", then their
    // trait; what they hold against you (grudges, wanted, fakes) goes last.
    private static int Expendable(List<string> parts)
    {
        Func<string, int> worth = t =>
        {
            string l = t.ToLowerInvariant();
            switch (People.TagKind(t))
            {
                case People.TagCame: return 0;
                case People.TagNew: return 1;
                case People.TagTrait: return 2;
                case People.TagBad: case People.TagOwed: return 9;
            }

            if (l.StartsWith("came for")) return 0;
            if (l.Contains("new face") || l.Contains("stranger")) return 1;
            if (TraitTag(t)) return 2;
            if (l.Contains("grudge") || l.Contains("wanted") || l.Contains("fake") || l.Contains("reportable") || l.Contains("revolution")) return 9;
            return 5;
        };

        int best = -1;
        for (int i = parts.Count - 1; i >= 2; i--)
        {
            if (best < 0 || worth(parts[i]) < worth(parts[best]))
            {
                best = i;
            }
        }

        return best;
    }

    private static bool TraitTag(string t)
    {
        for (int i = 0; i < People.TraitLabelPairs.Length; i += 2)
        {
            if (People.TraitLabelPairs[i + 1] == t || People.TraitLabel(People.TraitLabelPairs[i]) == t)
            {
                return true;
            }
        }

        return false;
    }

    private static bool? _foreignHeader;

    // Whether another mod also patches the header layout.
    internal static bool HeaderOwnedElsewhere()
    {
        if (_foreignHeader == null)
        {
            bool found = false;
            ModSafety.Try("People.ForeignHeader", () =>
            {
                HarmonyLib.Patches info = HarmonyLib.Harmony.GetPatchInfo(HarmonyLib.AccessTools.Method(typeof(NegociationUIManager), "RefreshClientHeader"));
                found = info != null && info.Postfixes.Concat(info.Prefixes).Any(x => x.owner != ModPatches.Owner);
            });
            _foreignHeader = found;
        }

        return _foreignHeader.Value;
    }

    // The details on the one line another mod's header leaves them, in the
    // width it gives: false when they don't fit and shrinking wasn't allowed.
    private static bool OneLine(TMPro.TextMeshProUGUI sub, bool shrink)
    {
        sub.gameObject.SetActive(true);
        if (sub.text.IndexOf('\n') >= 0)
        {
            sub.text = sub.text.Replace("\n", "  ");
        }

        float w = sub.rectTransform.rect.width;
        if (w < 50f)
        {
            return true;
        }

        sub.enableAutoSizing = false;
        sub.enableWordWrapping = false;
        // Overflow, not Ellipsis: the line is a little taller than the 22
        // the other mod gives it, and Ellipsis drops a line that doesn't fit
        // its height, leaving nothing. Its width is fitted below.
        sub.overflowMode = TMPro.TextOverflowModes.Overflow;
        sub.margin = UnityEngine.Vector4.zero;
        sub.fontSize = 15f;
        float wide = sub.GetPreferredValues(sub.text, 100000f, 0f).x;
        if (wide <= w)
        {
            return true;
        }

        if (!shrink && 15f * w / wide < 12f)
        {
            return false;
        }

        sub.fontSize = Math.Max(11f, 15f * w / wide);
        return true;
    }

    // Returns false when the details don't fit at full size and shrinking
    // wasn't allowed (the caller then drops a tag and tries again).
    private static bool Layout(NegotiationTabletFrame frame, TMPro.TextMeshProUGUI sub, bool shrink)
    {
        TMPro.TextMeshProUGUI name = frame.clientName;
        if (name == null || frame.sectionHeader == null)
        {
            return true;
        }

        // A fixed base, the game's own name size (22): reading it off the
        // text worked until another mod set it first (Better Cashier: 36,
        // which another 40% pushed the details under the section bar).
        float nameBase = 22f;
        name.enableAutoSizing = false;
        name.fontSize = nameBase * 1.4f;
        name.fontStyle = TMPro.FontStyles.Bold;
        float nameH = nameBase * 1.4f * 1.3f;
        // One line, shrunk if a long name doesn't fit: wrapping put a second
        // line of the name over the details.
        float nameW = 530f;
        name.enableWordWrapping = false;
        name.overflowMode = TMPro.TextOverflowModes.Ellipsis;
        Action fitName = () =>
        {
            float wide = name.GetPreferredValues(name.text, 100000f, 0f).x;
            if (wide > nameW && wide > 0f)
            {
                name.fontSize = Math.Max(nameBase * 0.8f, name.fontSize * nameW / wide);
                nameH = name.fontSize * 1.3f;
            }
        };
        fitName();

        // Where the section bar starts, measured in the name's parent (the
        // units the game itself lays the name out in).
        UnityEngine.Vector3[] corners = new UnityEngine.Vector3[4];
        frame.sectionHeader.rectTransform.GetWorldCorners(corners);
        UnityEngine.Vector3 barTop = corners[1];
        float bottom = FromTop(name.rectTransform, barTop) - 12f;
        if (bottom < 100f || bottom > 260f)
        {
            bottom = 128f;
        }

        sub.enableAutoSizing = false;
        sub.enableWordWrapping = true;
        sub.overflowMode = TMPro.TextOverflowModes.Overflow;
        sub.alignment = TMPro.TextAlignmentOptions.Top;
        sub.margin = UnityEngine.Vector4.zero;
        sub.fontSize = nameBase * 0.8f;
        // The Chinese and Korean fonts leave much more space between lines,
        // which pushed the second one onto the section bar.
        string lang = Tr.Language ?? "";
        sub.lineSpacing = lang.StartsWith("zh", StringComparison.Ordinal) || lang.StartsWith("ko", StringComparison.Ordinal) ? -30f : 0f;
        // Measure at the width the details will really get: the tablet can be
        // shown smaller, and text measured wider than it renders wraps into
        // more lines than planned and runs under the section bar.
        float Width = 500f;
        WildNetworkUI.SetRect(name.rectTransform, 48f, 70f, nameW, nameH);
        UnityEngine.RectTransform measureParent = sub.rectTransform.parent as UnityEngine.RectTransform;
        if (measureParent != null)
        {
            UnityEngine.Vector3[] mc = new UnityEngine.Vector3[4];
            name.rectTransform.GetWorldCorners(mc);
            float realW = measureParent.InverseTransformPoint(mc[3]).x - measureParent.InverseTransformPoint(mc[0]).x;
            if (realW > 50f)
            {
                Width = Math.Min(Width, realW);
            }
        }

        float subH = sub.GetPreferredValues(sub.text, Width, 0f).y;

        // The name never goes above this (the game's own top is 70; higher
        // than about 58 and the tablet's top frame cuts the letters off).
        const float TopLimit = 58f;
        const float Gap = 7f;
        float room = bottom - TopLimit - nameH - Gap;
        if (subH > room)
        {
            // Tight: a slightly smaller name leaves the details more room.
            if (name.fontSize > nameBase * 1.2f)
            {
                name.fontSize = nameBase * 1.2f;
                nameH = nameBase * 1.2f * 1.3f;
            }

            fitName();
            WildNetworkUI.SetRect(name.rectTransform, 48f, 70f, nameW, nameH);
            room = bottom - TopLimit - nameH - Gap;
        }
        if (!shrink)
        {
            // A little smaller is fine; a tag row that wraps is what ran under
            // the section bar, even when the measured room said it fit (the
            // tablet can be drawn narrower than measured), so that drops a tag.
            if (subH > room && room > 20f && sub.fontSize * room / subH >= nameBase * 0.72f)
            {
                sub.fontSize = sub.fontSize * room / subH;
                subH = sub.GetPreferredValues(sub.text, Width, 0f).y;
            }

            float oneRow = sub.GetPreferredValues(sub.text, 100000f, 0f).y;
            float atWidth = sub.GetPreferredValues(sub.text, Width * 0.9f, 0f).y;
            if (subH > room + 1f || atWidth > oneRow + 2f)
            {
                return false;
            }
        }

        if (subH > room && room > 20f)
        {
            sub.fontSize = Math.Max(nameBase * 0.6f, sub.fontSize * room / subH);
            subH = Math.Min(room, sub.GetPreferredValues(sub.text, Width, 0f).y);
        }

        float nameTop = Math.Max(TopLimit, Math.Min(70f, bottom - subH - Gap - nameH));
        float subTop = nameTop + nameH + Gap;
        WildNetworkUI.SetRect(name.rectTransform, 48f, nameTop, nameW, nameH);

        // Put the details right under the name, in the subtitle's own parent.
        UnityEngine.Vector3[] nc = new UnityEngine.Vector3[4];
        name.rectTransform.GetWorldCorners(nc);
        UnityEngine.RectTransform subParent = sub.rectTransform.parent as UnityEngine.RectTransform;
        if (subParent == null)
        {
            return true;
        }

        UnityEngine.Vector3 left = subParent.InverseTransformPoint(nc[0]);
        UnityEngine.Vector3 right = subParent.InverseTransformPoint(nc[3]);
        float x = left.x - subParent.rect.xMin;
        float w = right.x - left.x;
        float y = subParent.rect.yMax - left.y + Gap;
        float pad = (w - Width) * 0.5f;
        WildNetworkUI.SetRect(sub.rectTransform, x + Math.Max(0f, pad), y, Math.Min(w, Width), Math.Max(subH, bottom - subTop));
        sub.gameObject.SetActive(true);
        return true;
    }

    // Distance from the top edge of rect's parent down to a world point, in
    // the parent's units (what WildNetworkUI.SetRect's y means).
    private static float FromTop(UnityEngine.RectTransform rect, UnityEngine.Vector3 world)
    {
        UnityEngine.RectTransform parent = rect.parent as UnityEngine.RectTransform;
        if (parent == null)
        {
            return 130f;
        }

        UnityEngine.Vector3 local = parent.InverseTransformPoint(world);
        return parent.rect.yMax - local.y;
    }

    // Line 1: what they do (bold) and who they belong to. Line 2: what
    // matters about them, each tag coloured by meaning.
    private static string Styled(string line)
    {
        string[] parts = line.Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return line;
        }

        string head = "<size=112%><b><color=#2B2F3A>" + parts[0] + "</color></b>";
        if (parts.Length > 1)
        {
            head += "  <color=#7A5A2A><b>" + parts[1] + "</b></color>";
        }
        head += "</size>";

        if (parts.Length <= 2)
        {
            return head;
        }

        List<string> tags = new List<string>();
        for (int i = 2; i < parts.Length; i++)
        {
            string t = parts[i];
            string lower = t.ToLowerInvariant();
            string color = "#2F6B5E";
            char kind = People.TagKind(t);
            if (kind == People.TagBad)
            {
                color = "#A23B2A";
            }
            else if (kind == People.TagOwed)
            {
                color = "#8A6A1E";
            }
            else if (kind == People.TagNew)
            {
                color = "#5E5A52";
            }
            else if (kind != ' ')
            {
                // A trait or an ordinary standing: the default colour.
            }
            else if (lower.Contains("revolution") || lower.Contains("grudge") || lower.Contains("wanted") || lower.Contains("hostile") || lower.Contains("corrupt") || lower.Contains("lost") || lower.Contains("bitter"))
            {
                color = "#A23B2A";
            }
            else if (lower.Contains("fake") || lower.Contains("reportable") || lower.Contains("dodged"))
            {
                color = "#A23B2A";
            }
            else if (lower.Contains("on tab"))
            {
                color = "#8A6A1E";
            }
            else if (lower.Contains("new face") || lower.Contains("stranger"))
            {
                color = "#5E5A52";
            }
            tags.Add("<color=" + color + "><b>" + t + "</b></color>");
        }

        return head + "\n" + string.Join("  ·  ", tags.ToArray());
    }
}

// Banners stay up long enough to read: three seconds plus reading time, up to
// eleven seconds.
[HarmonyLib.HarmonyPatch(typeof(ReputationUIManager), "Notify")]
public static class NoticeDurationPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ReputationUIManager __instance, string message)
    {
        ModSafety.Try("NoticeDurationPatch.Postfix", () =>
        {
            if (__instance == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            float wanted = Math.Min(11f, 3f + message.Length / 16f);
            if (__instance.notifierTimer < wanted)
            {
                __instance.notifierTimer = wanted;
            }
        });
    }
}

// While a sympathizer is being reported, the game's own verdict counts them as
// guilty (it accepts contraband sellers), so the report goes through as correct.
[HarmonyLib.HarmonyPatch(typeof(StoreClient), "IsSellingContraband")]
public static class RebelReportVerdictPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __instance, ref bool __result)
    {
        if (!__result && __instance != null && __instance == People.ReportingRebel)
        {
            __result = true;
        }
    }
}

// The game also queues some customers at the front of the line; they get the
// same identity, memory and talk as everyone else.
[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "AddNextClient")]
[HarmonyLib.HarmonyPriority(HarmonyLib.Priority.First)]
public static class PeopleAdmitNextPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(StoreClient storeClient)
    {
        return ModSafety.TryGet("PeopleAdmitNextPatch.Prefix", () => People.Admit(storeClient), true);
    }

    public static void Postfix(StoreClient storeClient)
    {
        ModSafety.Try("PeopleAdmitNextPatch.Postfix", () =>
        {
            Aftermath.OnAdmitted(storeClient);
            Barter.OnAdmitted(storeClient);
            Feuds.OnAdmitted(storeClient);
            Gossip.OnAdmitted(storeClient);
            Referrals.OnAdmitted(storeClient);
            Bulletins.OnAdmitted(storeClient);
            GrudgePrice.OnAdmitted(storeClient);
        });
    }
}

// Turning in a Revolution sympathizer (or a corrupt clerk) goes through the
// game's "correct report" path, whose slip says a thief or contraband seller
// was caught. Say what actually happened instead.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "CreateStolenReportReward")]
public static class RebelReportSlipPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static string SlipKind;

    public static void Postfix(StoreClient storeClient, ref Action __result)
    {
        if (__result == null || storeClient == null || storeClient != People.ReportingRebel)
        {
            return;
        }

        string kind = People.ReportingKind;
        if (kind == "order" || kind == "checker")
        {
            __result = OrderSlip(kind == "checker", Bulletins.State.TurnedIn == 0);
            return;
        }

        Action original = __result;
        __result = () =>
        {
            SlipKind = kind;
            try
            {
                original();
            }
            finally
            {
                SlipKind = null;
            }
        };
    }

    // Reported over the order: nobody was caught with anything, so the pay is
    // small, and only the first of each order earns it.
    private static Action OrderSlip(bool checker, bool first)
    {
        int pay = checker || !first ? 0 : StartingPerkContent.HandleReportRewardModelCitizen(StartingPerkContent.HandleReportRewardConvict(50));
        return () => ModSafety.Try("RebelReportSlipPatch.OrderSlip", () =>
        {
            if (pay > 0)
            {
                PlayerStore.Instance.ModCash(pay, true);
            }

            if (checker || first)
            {
                Rep.Mod(StoreClient.FACTION_SECURITY, checker ? 2 : 1);
            }

            string title = LocHelper.GetLocalizedMechanic("mech_report_title");
            string body = checker ? Tr.T("The customer you reported was an officer in plain clothes, checking on the order. Security thanks you for keeping to it.")
                : first ? pay + Tr.T(" Credits has been added to your account. Security has taken in a customer trying to get round its order thanks to your assistance.")
                : Tr.T("Security has taken in another customer trying to get round its order. Only the first one is paid for.");
            GameItem slip = DirectoryMaster.Item("sec_slip", true);
            slip.ModifyTag("title", (TagState t) => { t.Enable().SetString(title); }, false);
            slip.ModifyTag("body", (TagState t) => { t.Enable().SetString(body); }, false);
            PlayerStore.Instance.AddDirectSellingItemToTable(slip, isOwend: true);
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(LocHelper), "GetLocalizedMechanic")]
public static class RebelReportSlipTextPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(string key, object[] arguments, ref string __result)
    {
        if (RebelReportSlipPatch.SlipKind == null || (key != "mech_report_thief_body" && key != "mech_report_contraband_body"))
        {
            return;
        }

        object amount = arguments != null && arguments.Length > 0 ? arguments[0] : "some";
        __result = RebelReportSlipPatch.SlipKind == "clerk"
            ? amount + Tr.T(" Credits has been added to your account. Internal Affairs has detained a corrupt official thanks to your assistance.")
            : RebelReportSlipPatch.SlipKind == "fraud"
                ? amount + Tr.T(" Credits has been added to your account. Security has detained a fraudster selling forged goods thanks to your assistance.")
                : amount + Tr.T(" Credits has been added to your account. Security has detained a Revolution sympathizer thanks to your assistance.");
    }
}

// A wholesale purchase never reaches the game's per-item trade hook (the
// items are moved into your stock before the loop that reports them), so it
// earned no trust at all. Credit what was actually paid.
[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "OnWholesaleClick")]
public static class PeopleWholesalePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(out int __state)
    {
        __state = PlayerStore.Instance != null ? PlayerStore.Instance.playerCash : int.MinValue;
    }

    public static void Postfix(int __state)
    {
        ModSafety.Try("PeopleWholesalePatch.Postfix", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null || __state == int.MinValue || store.currentClientInstance == null)
            {
                return;
            }

            int paid = __state - store.playerCash;
            if (paid > 0)
            {
                People.OnTrade(store.currentClientInstance.GetClientBlueprint(), false, null, paid);
            }
        });
    }
}

// Clicking the customer's name on the tablet opens their page in People.
public class PeopleHeaderClick : UnityEngine.MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
{
    public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
    {
        ModSafety.Try("PeopleHeaderClick", () =>
        {
            Person p = People.Of(People.CurrentClient());
            if (p != null)
            {
                PeopleNetwork.Open(p.Id);
            }
        });
    }
}
