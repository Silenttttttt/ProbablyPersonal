# Probably Personal

A mod for **Probably Stolen** (Questing Goose Studio) that makes the people at your counter remember you, and makes what you do to them matter days later.

![Probably Personal](docs/preview.png)

**Get it:** [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3854113311) · [latest release (zip)](https://github.com/Silenttttttt/ProbablyPersonal/releases/latest)

**What's new:** see the [changelog](CHANGELOG.md).

**Free to use, change and share.** The code is MIT licensed, so anyone can use it, change it, ship it in their own mod, or build on it. That includes the game's developers. See [License](#license).

**Bugs, problems or ideas?** Tell me in the [Steam Workshop comments](https://steamcommunity.com/sharedfiles/filedetails/?id=3854113311) or [open an issue](https://github.com/Silenttttttt/ProbablyPersonal/issues). Bug reports, balance problems and features you think would be nice are all welcome.

**Made with AI.** This mod was designed and tested by its author, [Silent](https://steamcommunity.com/id/S1L3nTt/), and written with the help of an AI coding assistant (Claude, by Anthropic).

| | |
|---|---|
| ![Everyone you've met and the ties you've learned](docs/images/people-web.png) | ![The family of someone you killed comes to face you](docs/images/reckoning.png) |
| ![Hold a customer at gunpoint](docs/images/holdup.png) | ![New answers for people in need](docs/images/plea.png) |
| ![The morning report: what your choices led to](docs/images/morning-report.png) | ![The newspaper prints what happened in your shop](docs/images/newspaper.png) |

## Everything in the mod

This is the complete list. Every system, every new character and every kind of new dialogue is here, with the real numbers from the code.

### People and memory
- **Every walk-in is a named person.** Each ordinary customer type gets its own small cast of up to 5 people. Each has a fixed face, a name that fits the face's gender and pool, a job, a faction and one trait. The same face is the same person every time it walks in, whatever job they come in for that day.
- **Six traits change how a person deals with you:**
  - **Sharp-eyed:** reads chemical purity, always gives feedback and refuses hazardous-water labels.
  - **Trusting:** can't read purity and accepts hazardous-water labels.
  - **Well-off:** carries about 40% more money.
  - **Broke:** carries about 40% less money.
  - **Well-connected:** reputation from trading with them counts double, and their people retaliate if something happens to them. Story characters and wanted people are well-connected, except the Blackmailer (sharp-eyed).
  - **Loyal:** trust grows faster.
- **The trade tablet shows who you're dealing with.** Under the name you see:
  - their job and faction, and their trait
  - any fake they owe you for (in red, with "Reportable" once they've denied it) or a tab (in amber)
  - where you stand: "new face", "seen around", "has dealt with you before", "a regular who trusts you", "you shot them once" or "holds a grudge"

  A short banner also introduces each person as they reach the counter.
- **Trust is earned by real business.** Bigger sales and quality or luxury goods count more. You can earn at most 2 trust a day, and it takes about 6 to become a trusted regular. People you've shot, or who hold a grudge, give you half the usual reputation from trades.
- **Death is permanent.** Someone you kill never comes back, and neither does their face: no one else ever walks in wearing it.
- **Arrests take people away for a while.** Ordinary people are held 7–12 days and faction figures 14–21 days. They come back holding a grudge.
- **Killing a customer type thins it out.** Once you've killed 2 or more people of one customer type, 40–60% of that type stop coming.
- **Story characters keep one record across all their visits.** A death or arrest counts in every storyline they appear in.
- **Customer types remember the shop.** For types you haven't met by name, each shooting cuts the reputation you get from trading with them by 25%, down to a floor of 10%. Repeat business raises it slowly, up to +20%.
- **Faces fit the role.** Visitors written as a mother or father get a matching face.
- **Readable notices.** Banners stay up 3–11 seconds depending on length, and every one is also written to the Nightly Report.

### New characters
- **A cast of named regulars.** Around 130 people to meet over a run, one per face, each with a name, face, trait and memory of you.
- **People from their lives.** Relatives, partners, exes, friends, crew and rivals you only heard about in conversation can walk in as themselves.
- **People send people.** New faces come at a pace: a crowd in the first ten days, then about one a day until around day 90 (a live setting). Many come because someone you know sent them: a regular's family, the friend of someone you helped. How you treat them gets back to whoever sent them. Regulars also ask before sending someone, and you can say no.
- **Family who come to settle a death.** Kin of someone you killed come back for it (see Relationships).
- **People who come back:**
  - People you gave to for free return to repay you.
  - A seller whose fake you found comes back to pay up or deny it.
  - A regular comes back to settle their tab.
  - A scavenger is sent with food when nobody has brought you any.
- **Taken people.** Someone an aug has taken over returns still wearing their own face, and gets stronger every week.
- **The Trade Board clerk.** One named woman sits on both the Trade Board and the Appraiser Board. A replacement is a different woman with her own face.
- **Named Security officers.** The same face is the same officer every time.
- **Wanted-poster follow-ups:**
  - A Revolution contact who tips you off about Arthur Lafleur and comes back after his capture.
  - A real Security officer who warns you about the fake inspector Leroy and follows up afterwards.
  - A Lower Levels neighbour who comes by after James Bailey is caught.
  - A hardened Juan after repeated captures.
- **Tourists from off-station.** Mostly Upper-style travellers and some backpackers in scav gear. They have names, the tourist faction, small talk and memory. They never wear the face of someone who lives here.
- **Cut characters brought back as rare visitors:**
  - A Revolutionary handing out a manifesto.
  - An addict.
  - A stranger who only speaks in a codeword ("???").
  - A militiaman.
  - A Lower Levels chemist.
  - A cultist.
  - A Greytide citizen.

### Character stories
Story characters the game left unfinished, or never connected, play out in order, and what you do carries forward. Each one has its own switch in Settings (Character stories), so it can be turned off if another mod tells that story its own way; if another mod already sends Billy's or Grandpa Cheng's visits, the mod's version stands down by itself.
- **Billy.** An old pipe-fitter the Upper Levels sold with the maintenance contract, sleeping in the Deck 4 vents. He has his own portrait (ragged, then cleaned up in a Security vest). His story:
  - **Hungry:** 2–3 days running he asks for food, and remembers whether you fed him, said sorry or told him to get a job.
  - **The reference:** Security's night shift wants a reference from a licence holder. Vouch for him (he gets the job, your name is on him), pay 20₵ for a clean shirt (a coin flip), or refuse.
  - **No job:** fed often enough, a scav crew takes him on and he brings you a share of his first haul; if nobody feeds him, he is found dead in a vent shaft.
  - **The job:** he spends his first paycheck with you, then comes back selling stolen Medbay supplies as "a bonus from work".
  - **The officer:** Security asks who's been selling meds. Name him, cover for him, or point them at his sergeant. Each answer has its own ending, and his daughter in the Upper Levels comes down to meet you, or to ask whether anyone knew him.
- **The night shift.** Sergeant Dale Mercer is the off-duty officer who drops by for snacks and beer: twenty-two years in Security, his pay cut, the "other income" the shift finds. Leroy, the fake inspector, is his son, who stole the spare uniform from his locker; out of holding he asks you for the reference his father wouldn't write (vouch and he returns as a cadet who tips you off before inspections for a month, refuse and he joins the Revolution). Where you send Serpico's notebook changes the station: a task force (inspections sooner for three weeks), the Revolution (officers suspended, a sweep of the Lower Levels) or the Black Market (inspections ease off). However Mercer loses his stripes, he comes by once from the docks.
- **Grandpa Cheng.** An old shopkeeper in The Sector who sells below cost so orphans can eat, from about day 8: his water purifier, Sawyer asking you to look out for him, his illness, and his last food, left to you for the food bank. Each item is tracked (donated, sold or left on the shelf), Sawyer comes back about it (his crew guards your shop, or he wants to know why you sold it) and Cheng's regulars come to your counter once his shutter is down.
- **The Blackmailer** (the Questionable Past start). In the game you pay her every seventh day or refuse and lose 30 standing with five factions; she can't be shot.
  - **Pay**, or **ask for two days** (she comes back for 25% more). After 10 payments she leaves the station.
  - **Buy your file** after 3 payments: five weeks' worth, and she leaves.
  - **An informant** comes by after your second payment. 80₵: her name, Ilse Vantorre, a records clerk who walked out of Precinct 6 with its case files; saying it to her face halves the price. 140₵: also that her dead man's switch is a bluff (her brother has no copies; the only chip is in her coat). Call her bluff and she leaves for good.
  - **Shoot her:** she is wanted, so Security logs a capture and pays the bounty. Not knowing about the chip, it stays in her coat, Security bags it and your file leaks from the evidence room: 15 with each faction instead of 30. Knowing, you take it first and nothing leaks.
  - **Report her:** as in the game, unless you know her name (half of it sticks) or the chip (nothing does, and Security +5).
  - **Her brother Tomas** comes by a week after she's dead or jailed: say sorry, give 50₵ for the funeral or her lawyer, or tell him she had it coming.
- **Everyone has someone.** Every person you meet has at least one tie, and the story characters know each other as the game's lines say: Cheng fed Sawyer as a boy, Joe Wild sent Caulson your way, Georgio carried Serpico's letter, Odin and Lafleur are comrades, Eleanor's mother is the jailed hydroponics magnate, Chief Engineer Nellis was Billy's foreman. Those the story drives to the Revolution (Leroy, Serpico, Eleanor) end up in Odin's cell.
- **Georgio helps a friend.** When Georgio brings Serpico's letter and he trusts you, you can ask him to feed Serpico as a friend instead of paying 150₵ or calling in a Lower Levels favour. It costs some of his trust.

### Relationships and kin
- **People know each other.** New people often arrive already tied to someone on the station: family, a partner, an ex, a friend, crew, a rival, someone they owe money to, or someone who owes them. Family and partners have a real relation (sister, father, son, cousin, wife, boyfriend, ex-husband…), married couples often share a surname, and new people who aren't related get a surname of their own.
- **People settle things between themselves.** Someone with a rival, or someone owed money, sometimes asks you for a weapon and says who it's for. Sell them one and over the next nights they may go after that person: a beating, or a killing that makes the paper. The killer is usually caught and held for two to four weeks, the victim's people turn on the killer, and some of them find out the weapon came from your shop. Feuds also flare now and then without your help.
- **The people of someone you killed come for you.** Within a few days the relative or friend who knows who did it walks up to your counter. When the dead man followed a faction figure (the Butcher's crew, for instance), the figure sends people to wreck your storefront.
- **What happens to one person reaches the people tied to them:**
  - Kill or arrest someone and their family, partner, friends and crew turn cold. Friends and crew react about half the time after an arrest.
  - Their rivals, and the people who owed them money, think better of you.
  - Whoever was owed money by them blames you for losing it.
- **Relatives of someone you killed come to settle it.** 35% of the time they wreck the counter, costing 60–159₵, and the paper reports it. Otherwise they still trade, coldly, "on their terms".
- **Good will spreads too.** When someone starts trusting you, or you give a lot to someone in need, the people close to them warm to you.
- **A People tab on the calendar,** next to Calendar, Nightly Report and Status. On the left, everyone you've met, with filters (tied to someone, regulars, grudges, people who owe you, the dead and jailed) and a search by name or job; the dead have a red cross, those in holding bars. Below them, people you've only heard of, shown as "?". In the middle, the web around whoever you pick, lines coloured by kind; click a face to follow their ties. Hover any face for what you know about them. Only ties you've been told about show: the walk-in banner named it, news reached you (a death, a gift, corridor talk) or the Information Dealer mentioned it.
- **Lives change without you.** Each morning the report may carry corridor talk: two people get together, split up, fall out, make up, or settle a debt.
- **Grudges show.** Someone holding a grudge opens with it and says why ("You held me at gunpoint and took my goods and money. I haven't forgotten."), pays 15% less for what you sell and asks 15% more for what they sell you. The People tab card says why they hold it.
- **People talk about you.** Regulars and people with a grudge tell family, friends and coworkers what you did, with names: you held Cyrus at gunpoint, you helped Nadia for nothing. The black market and the Upper Levels judge the same story differently. Whoever believes it spends more or less, checks your goods closer, and is less or more likely to report you. Family is believed most, sharp people judge for themselves, a rival's bad word helps you, and someone who trusts you won't turn on hearsay. It fades as it travels, and good dealings undo it.
- **Ask around.** An Ask button beside the sale for anyone who knows you: what people are saying about you, whether they'd talk to someone for you (it can end a grudge), who has something to sell, what Security is up to.
- **Favours go both ways.** People you helped owe you one: they'll speak for you, tell Security you broke no order, or warn you of the next. People who did you a favour come to collect, and tell everyone if you refuse.
- **Talk leads to things.** A few days of people keeping away, or everyone wanting to see the shop; friends falling out over you; someone you sold contraband to telling the wrong person.
- **Word gets around.** Walk-ins bring up what they've heard: a recent killing at your counter, who you robbed, Security holding your shotgun, a wrecked storefront. Ties you only read about in the morning report appear in the People tab the next morning.

### Shootings and violence
- **Shooting costs depend on who you shot:**
  - A survivor costs 2 reputation with their faction and remembers it.
  - An ordinary person costs 3, or 6 once there have been 3 or more recent shootings. The third body also makes the paper and brings inspections sooner.
  - A one-of-a-kind visitor costs 8, and their faction stays away for 5 days.
  - A faction figure costs 20 with their faction and moves your Security standing by 6 either way. Their faction stays away for 14 days, and a retaliation follows.
- **Vendettas and retaliation.** During a vendetta, 35% of that faction's optional walk-ins stay away. A retaliation wrecks your storefront overnight 1–3 days later. With your power service paid, the lights and door camera call off half of these attacks.
- **Violence "heat" brings inspections sooner.** Each shooting in the last 10 days moves inspections 1 day earlier, up to 4 days. A shooting stays recent for 15 days during a harsh station event and 6 days during a lenient one.
- **Shooting Security is costly.** You lose 6 Security reputation if the officer lives and 12 if they die. The Revolution and the Black Market approve. Inspections come sooner for 1–2 weeks.
- **Who you kill matters on top of that:**
  - Upper Levels: −4 more with them, and inspections come sooner (8 days of pressure).
  - Revolution: they call it martyrdom and start a week-long vendetta (half the time with a retaliation); Security quietly approves (+2).
  - Black Market: Security doesn't mind (+1).
  - A tourist: the Upper Levels don't like it (−2), and inspections come sooner.
  - Lower Levels: the corridor is scared of your counter (−1).
- **Holding a customer at gunpoint.** Raise the shotgun at an ordinary customer and they react in character (scared, proud, defiant), then you choose: **"Hand it over."** takes their cash if they came to buy or talk, their goods if they came to sell, and both if they do both (hard cases refuse and threaten back); **"Better prices. Now."** (only when they're trading) makes them trade at a threatened discount; **"Get out."** sends them running; **"Pay what you owe."** comes first for anyone who owes you (a tab or a fake): most pay, broke ones pay what they have, hard cases call your bluff; **[Pull the trigger]** shoots. Obvious augs get the same menu in their own stiff voice. While they talk, a click moves the conversation on instead of firing. Once the gun is up there's no backing out with a right click: you pick an answer, and after "Better prices" the gun can't come back up at that person. One-of-a-kind characters (the Landlord, Odin, Eleanor...) keep the game's own reaction. The lottery representative is an ordinary vendor and can be shot. Every choice leaves a grudge (at most −4 with their faction), their people hear, and the morning report puts it all in one line: what you took and who heard.
- **What they do about it, once they've left:** Lower Levels and tourists may report you (Armed robbery goes on your Security file); Security always does, and it counts double; the Upper Levels report it and send a lawyer (inspections sooner); the Black Market and wanted criminals never go to Security, they send friends to wreck your storefront or spread the word; Revolution sympathizers tell their cell, which may keep its people away from your counter.
- **Difficulty scales the consequences:** Cozy ×0.6, Normal ×1, Hard ×1.25, Challenge ×1.5 (Custom follows its reputation-loss setting) on crime filed, how long Security keeps the shotgun, grudge prices, Fear, blood money and the odds of reports, wrecks, revenge and forgiveness. Reputation already scales through the game.
- **Your Security record warns you.** The game sentences you by your record when Security arrests you: a fine, prison, or execution past 1500. The morning report now says when your record reaches prison or execution territory, and calling Security when they ignore you (reputation −40 or worse) says so.
- **Security can take the shotgun.** After a non-aug kill the officer weighs your record: other recent killings, gunpoint robberies, reports against you, the running investigation and your standing with them. A bad record and they confiscate it on the spot. An officer brings it back once the investigation on you is under 20% and the wait is over: 3 days, 3 more for each recent killing, 1 for each robbery, 2 more each time it has been taken. The officer's lines vary and remember what you've done.
- **An officer brings it back.** When the investigation cools off, or the autopsy finds the customer you shot was an aug, an officer comes to the counter with the shotgun. One who never makes it (you closed early) comes the next morning; only after three missed mornings is it left at the shutter. The confiscation notice says the autopsy can bring it back.
- **Fear keeps customers away.** Recent killings and robberies at your counter, and a wrecked storefront, lower your store attractiveness (a dark red "Fear" piece on the meter), fading over a week.
- **Wanted fugitives keep the game's bounty.** Killing an outlaw still leaves their faction with a vendetta against you.

### Reporting and Security
- **Reporting the wrong person backfires.** They're let go in 2 days, their faction loses 3 reputation, and they hold a grudge and know who called it in.
- **Revolution sympathizers.** Anyone wearing Revolution clothes counts as one. Reporting one gives +3 with Security and −6 with the Revolution, starts a Revolution vendetta, and the reward slip says what really happened.
- **Reporting fraud.** A counterfeit seller who denied the fake or avoided you can be reported. Security holds them and recovers your money, and the arrest makes the paper.
- **Named officers with memories.** About 75% of the time an officer comments on your counter: recent killings, good or wasted tips, or remembering you.
- **Partial informant warning.** With the informant perk you still get the final "inspection imminent" warning, though not the 3-day and 2-day ones.
- **Crimes have witnesses, and Wild's fixer works on them.** Shoot a person at the counter and the next customer to walk in sees the body: they are Security's witness for it. A buyer who reports your contraband is the witness for that. The fixer still takes the game's 15–25% plus a flat 50–400 a night off whatever nobody saw, but what a witness saw stays until the witness is dealt with. Each night it leans on one witness per tier: they may withdraw their statements (most of those crimes come off, and they don't forget who sent the visitor), or refuse and tell Security, which puts witness intimidation on your file. One visit, one answer for everything they saw.
- **People you broke the law with can give you up.** Sell someone contraband, buy contraband or stolen goods from them, or hold them at gunpoint, and if they end up in Security holding (your report, a feud, anything) they are questioned the next morning. A grudge or no reason to protect you: likely (about 40–65%). A regular who trusts you: about 12%, a loyal one about 4%. What they tell goes on your file; the ones who keep quiet trust you a little more.
- **Who broke in?** The morning after a burglary a corridor fixer offers to find a witness for 50₵. When the witness comes in, ask them (they tell if they like you), pay them or put the shotgun on them for a name. When the thief comes in: ask for it back, threaten Security (and press the alarm if they call your bluff: they're arrested and you get its value back), take it back at gunpoint, or throw them out.
- **Messengers can be answered.** The neighbour who tells you about James Bailey's flat, the Revolution contact about Lafleur and the officer about the fake VIP inspector each get a few answers, with a small standing change, and then they leave.

### The Trade Board clerk
- **Her bribes grow.** She comes weekly for the business permit or a "donation". Each bribe you pay raises next week's ask by 20%, up to double.
- **You can report her for extortion.** Once she has taken 2 or more bribes, reporting her pays 100₵ and +6 Security and wipes your bribe debt. Her replacement charges 25% less.
- **She can be shot on any visit,** including the permit visit, and her People record follows what happened to her.
- **Or just threatened.** With the shotgun up she has her own answers: on the permit visit, **"Wipe what I owe. Now."** clears the bribe she's owed, and **"Get out. You never came here."** sends her away with the permit still unpaid (as if you'd refused it). Once she's walked out she reports the threat (on your file, Upper Levels −4, Security −3), unless she has taken two or more of your bribes: then she can't go near Security without that coming out, and stays quiet.
- **Shooting her is costly.** It costs 15 Security and 10 Upper Levels reputation and brings two weeks of extra inspections, and her replacement charges 50% more. Neither board sends anyone while she's dead or jailed.

### Pleas, gifts and aftermath
- **New choices for people who come with a need.** The sick child's caretaker, the wounded man, the desperate lover, the addict, the hungry family and similar visitors get up to five answers (fewer when the dialogue box has fewer bubbles: "Tell me more" goes first):
  - **"I'll see what I can do. (−20%)"** is a promise: what they came for is 20% off for that visit. It's only offered when there's no real offer below (at cost, the clinic, a bed, talking them down). Keep it (at least about a third of what they need) for +2 Lower Levels and their trust; a token is −1 and costs trust; nothing at all is −3 (−5 if they're well-connected), a grudge, and the people close to them think less of you. They bring it up next visit.
  - **"I'm sorry. I don't have anything for you." / "I'm sorry. I can't help you today."** is an honest no, and it's always offered: they leave. With nothing they'd take in stock it costs nothing, and whatever happens to them isn't blamed on you; with stock it halves the blame.
  - **"Not my problem."** They leave. Their faction hears it (−2, −4 if well-connected, −1 if well-off), they hold a grudge and their people hear. Help given afterwards earns half. The black market respects a straight no (+1). The upside: word gets around that your shop doesn't do charity, and half the people in need don't come asking for a week.
  - **"Tell me more"** tells you their story and who they're tied to.
  - **Plea-specific answers:** pay the clinic queue (80₵, +1 Security), pay for a detox bed (45% chance they use it: +3; if not, 30% chance of a 30₵ refund), talk the lover down (55% chance it works), or call Security on the wounded man (his people turn on you).
  - **"At cost for you":** hungry and thirsty spacers and the sick of the Lower Levels can be offered food, water or medicine at 40% off for that visit (+1 if they buy).
- **Outcomes come the next morning, graded by how much you actually helped.**
  - A sick child can die, hold on, recover, or be saved along with two other children.
  - The wounded man can bleed out, get home, or have his crew drop its grudge against you.
  - An addict can overdose (more doses mean higher risk), resell what you gave, or check into a clinic.
  - A shopkeeper you armed can fight off robbers, or shoot a customer by mistake.
  - A hungry family can get a day's relief, get through the month, or tell the whole corridor.
- **Turning people away has costs.** Refused visitors can die and make the news, and a refused addict may rob your till of 40–99₵.
- **What you sell the lover matters.** A weapon can end in a murder-suicide traced to your shop, unless you talked them down. Pills can mean an overdose. Tools can mean a break-in that Security traces back to you.
- **"Give for free" button,** only for visitors with a real need. The gift ignores their budget, earns you nothing and counts as help. It adds +1, +3 or +5 faction reputation (depending on how much of the need it covers) plus trust, and tells their family. A few days later they often come back and repay 1.2–2.2× what you gave, and leave a slip on the counter saying so. Sometimes they add a reputation bonus or call in a favour that clears your inspection pressure.
- **Generosity is noticed.** Paying a seller 1.2× the going rate or more, or selling at 0.8× value or less, gives +1 or +2 faction reputation, up to 3 per visit.
- **Bad goods come back on you.** Expired or fake medicine sold to doctors or clinic staff can sicken patients and get your shop named. Other buyers may find out later (sharp-eyed ones always do) and hold a grudge.
- **Officer Lun's "pain meds".** Selling them to him delays inspections for 10 days. Refusing brings them sooner for 7 days.
- **Corporate waste barrels.** The neighbours complain daily and inspections come sooner. After 3 days there's a 15% chance per barrel (up to 90%) that Security traces them, with a 120₵ fine per barrel.
- **The power bill matters.** With the power service off, 30% of Upper, Mid level and tourist walk-ins pass by.

### Counterfeits
- **Who notices a fake depends on the person.** Sharp-eyed buyers notice 90% of the time, trusting ones 5%, everyone else 35%. People the mod doesn't track notice as in the base game. This applies to counterfeits and bad injectors only: dirty water and other bad conditions are always noticed, as in the base game.
- **Some buyers want fakes.** Black Market and broke buyers shrug at one, pay a street price for a known fake and cost you no reputation:
  - stamps: 40% of face value
  - cigarettes: 80₵
  - counterfeit injectors: 100₵
  - expired injectors: 110₵
- **Fakes are traced to their seller.** Every item you buy remembers who sold it. Trusted or loyal sellers warn you about their own fakes. First-time cheats sometimes show a nervous tell.
- **A seller whose fake you uncover owes you the difference.** Not all of them come back: 30% keep away (10% of loyal or trusting sellers, 45% of broke ones). The rest come back within 1–3 days, and whether they pay or deny it depends on who they are:
  - loyal: 90% pay
  - ordinary: 55%
  - broke: 35%, and only half
  - Black Market: 30%
  - lower again if you've shot them or they hold a grudge

  Paying earns a little trust back. Someone who denies it, or avoids your shop for 3 days, can be reported for fraud.

### Credit (tab)
- **"On their tab".** A regular you've traded well with at least once, who holds no grudge and owes you nothing, gets a third button when they're short on cash. They take the goods and owe you the rest, due in 2–4 days. Shortfalls under 10₵ aren't worth a tab. One tab at a time: they must clear it before buying on credit again. Whether they take a tab is decided once per visit: asking again doesn't change their answer.
- **Credit limits.** Each person can owe you only so much: 40₵ plus 12₵ per good trade (counting up to 15), so 40–220₵. Well-off people get 1.5× that, loyal ones 1.25×, broke ones half and the Black Market ¾. Nobody goes over 250₵. If the shortfall is bigger, the tablet says so and there's no tab button.
- **Credit is a real risk.** When they come back:
  - The chance they clear it all is 55% by default, 75% if loyal, 70% if well-off and 30% if broke. It drops 15 for the Black Market and 30 if you've shot them, and drops 10 if they were already late. Big debts are harder to clear (up to −15), and trust adds up to +10. It never goes above 85% or below 5%.
  - Some who can't pay it all hand over 30–70% first (70% of broke people do, 45% of others). That counts as their one extension.
  - Otherwise they get one extension. Missing again ("What tab?"), or not showing up for 6 days past due, means they're dodging it: they lose trust and get a grudge, but the debt stays theirs.
  - Every payment leaves a slip on the counter.
- **Collecting a dodged debt.** The tablet marks them "Dodged a … tab · Reportable". Three ways to get your money:
  - **Report them** like a fraudster: Security recovers the full amount.
  - **Raise the shotgun** while they're at the counter: most empty their pockets (broke ones hand over 50–100%), some call your bluff (35% of the Black Market, 20% of sharp ones). They hold a grudge, Lower Levels reputation −2, and it makes the paper. Works on anyone who owes you money, tab or fake.
  - **Wild's "Collect Debts" favor** (200): his people visit everyone who's late or dodging and collect; Wild keeps 30%. Each of them holds a grudge, and up to −3 Lower Levels reputation.
  - Loyal people sometimes add a small tip "for trusting me".
  - A tab dies with its debtor.

### Augs
- **Augs take over real people.** When the game makes a customer an aug, the person behind them is "taken". They come back wearing their own face with the green aug implant by the ear (the same tell the game uses), and get stronger every week.
- **It spreads every morning:**
  - 20% to family and partners
  - 12% to friends and crew
  - 4% to other contacts
  - 3% to a random stranger

  It spreads twice as fast for 3 days after you let one walk out. Taken people who are dead or in holding don't spread it, and story characters are never taken. Only people who have been to your shop at least once can be taken, at most one new person a day (two right after you let one walk out), and it stops spreading while 8 are already out there.
- **The taken come to your shop.** Each day up to two taken people who haven't been in since they were taken (or for a week) join the line, so you can find them.
- **Putting one down counts at once.** Shooting a hidden takeover lowers aug presence right away, not when the morgue reports days later.
- **The paper warns you.** When aug presence passes 50, 70, 85 and 95 the paper runs the story and a notice says where it stands (and that the run ends at 100 on difficulties where it does).
- **Tells and rumours.** A taken person says small, wrong things about their own life, such as a relative who "doesn't sleep anymore". That's your hint they may be an aug. The information dealer and Wild also pass on "acting strange" rumours, which are mostly true and sometimes paranoia. The paper notices as the outbreak grows.
- **Shooting an aug: does the family believe it?**
  - **The game's own augs** are visibly augmented, so everyone can see what it was. The family grieves and doesn't blame you.
  - **Hidden takeovers** look like the person and only give themselves away through their tells. The longer someone has been taken, the more the people around them noticed too: 50% on the first day, +8% a day, up to 90%. Otherwise, to them you shot an innocent, and they blame you.
  - If you ever get the game's Aug Scanner, a scan proves it outright.
  - A reported aug is held for 21 days.
- **A field scan proves nothing on its own.** While takeovers walk the station, Security's scan at the counter can't tell a person from a hidden aug, so after any shooting the officer says so and rules it manslaughter for now (they may take the shotgun). Two to five days later the morgue reports: implants, and the charge is dropped, the standing you lost comes back, the aug bounty is paid and the shotgun returned; none, and the charge stands. If you scanned them first, or own an Aug Scanner, Security is certain on the spot. The game's visibly augmented augs are recognised at once, as before.
- **Robbing an aug first doesn't pay.** An aug at gunpoint never gives up more than 60–100% of what its bounty would be, and there's no bounty after a robbery.
- **Caught lies are personal.** A regular who catches a false label (water below its label, rust, staleness) trusts you less and remembers it, instead of the whole faction losing reputation. Twice, or by someone sharp or already angry, they hold a grudge and tell people, and then the faction loses it.
- **Security citations.** A nightly slip lists what went on your Security file; three or more offences in a day and you're fined on the spot (the fine comes off the file).
- **Security bulletins.** When something happens (a failed harvest, a water plant breakdown, a blackout, a hold-up in your own shop), Security answers a day or two later with an order for one to three days that says why (no chems to the Lower Levels, test all water, weapons only to Security, rationing...). Keep it: standing, and a favour owed (one breach let go). Break it: whoever it shuts out pays 25% extra, trusts you more and may send people, but it can get back to Security, depending on who they are to you. What it forbids is marked on the counter before you sell it. One of the strangers may be Security in plain clothes. Good standing means a day's warning and longer quiet; bad standing means more orders and dearer breaches. How often is a live setting, down to never. While an order is up, an officer may ask for your word, sell you an exception or take a name, and someone from the corridor may ask you to sign against it.
- **Orders set off events.** When an order ends it usually leaves an event in the paper and the calendar that moves prices, one of two for each order: a weapons order that held means quiet nights and cheap guns, one that was broken sends the trade to the docks at higher prices. The more you broke it, the likelier the bad one. That event can bring the next order: guns at the docks, so a Black Market curfew; fighting over the curfew, so no weapons. 46 causes and 16 events, with their own switch. Seven events the game has but never starts (riots, a workers' strike, a gang war, a raid on the Black Market, a raid on the Upper Levels, medical aid, a food drive) can follow too.
- **Your Run and People pages in the run summary.** The run in numbers (trust, grudges, killings, hold-ups, reports, pleas, fines, aug presence) with the moments that stood out, and the names behind them.
- **Security waits for the morgue.** A kill still waiting on its autopsy doesn't speed up the investigation or bring the sentence officer, and a kill the autopsy cleared comes off the record Security weighs before taking the shotgun.
- **Security comes for augs.** Calling them on an aug at the counter works: they usually catch it (half a kill's drop in aug presence, no bounty, a 40₵ call-out fee); about one in four gets away first. The mentor's warning says so too.
- **Smaller penalty for the mod's augs.** Letting one of them walk out raises aug presence by half the usual amount.

### News and gossip
- **The mod's own stories go in the newspaper's free slots,** beside the game's events. That covers killings, arrests, fraud, plea outcomes, waste fines, aug rumours and world events. Each story prints in one morning's paper only, and again only if it develops.
- **Customers talk about what's true for them.** After their usual greeting a customer may add a line about:
  - their history with you: a grudge, being shot, trusting you, a first visit
  - their kin: killed by you, jailed, taken, dead, a partner, a rival, money owed either way
  - vendettas, inspection pressure, the day's headlines and the aug scare
  - their trait and their faction
- **The information dealer's briefing.** After business, the dealer adds to the Nightly Report:
  - planned attacks on your shop and vendettas
  - who's about to be released
  - pending waste traces and the armed lover
  - kin ties and aug rumours
  - your inspection status

### World events
- **Ten station-wide events:** martial law, crackdown, checkpoint, budget cut, budget increase, reduced patrols, extra patrols, surveillance upgrade, emergency lockdown and tactical deployment. On any day without one there's a 7% chance an event starts. Each has its own length, with a 5–9 day gap between events, and each is announced and logged.
- **Events change the station:**
  - They move inspections earlier or later by up to 4 days.
  - They change how long a shooting counts as heat.
  - They change which rare customers appear and the mood of what customers say.
- **Watch intel.** Finding the revived "Neural Watch" intel report makes harsh events 2.5× more likely for 14 days.

### Bargains
- **People remember how you bargained with them.** The game's bargain panel settles faction reputation; the person keeps their own memory of it.
- **A discount for a buyer, or paying a seller more,** builds their trust like extra business, and they mention it next time.
- **A markup they swallowed, or a discount squeezed out of a seller,** costs their trust. A big one (50%+), the third time, or anyone sharp-eyed holds a grudge. Half of those who walk out over your price hold one too.
- **Blackmail or a false aug accusation** leaves a grudge. Shaking down a wanted fugitive also costs you street standing.
- **Trust counts what an item is worth,** not what a bargain made it cost, so a markup never earns extra trust.

### Street standing
- **Fence or rat.** Thieves, the black market and wanted people track how you treat them. Buying from them, buying stolen goods and selling to criminal buyers raises your standing (+1 each, at most +3 a day). Reporting someone lowers it (-4, or -12 for a thief, black-market trader or anyone selling stolen goods or contraband); turning in a wanted fugitive -15, shooting one -6, shooting a thief -5. It drifts 1 point toward neutral every other day.
- **Fence (30+):** thieves' items show a "Friends' price" (-10%), criminal buyers bring 25% more money, and they mention it.
- **Rat (-30 or lower):** a "Risk premium" (+10%) on thieves' items, criminal buyers bring 20% less, and they let you know. At -40, 4 in 10 thieves and criminal buyers stay away. At -50, about 1 night in 8 someone glues your shutter lock (a 20–60₵ locksmith, never more than you have) or paints RAT on it.
- **Fugitives have crews.** A wanted fugitive arrives with one or two walk-ins from their faction as crew. Turning them in makes the crew react like kin, puts it in the papers, and reveals a disguised fugitive's real name.

### Wanted characters
- **Arthur Lafleur** gets a tip-off visit before his capture, a follow-up after it, a "still at large" reminder every 14 days if you ignore him, and the arrest lines he was missing.
- **Juan** gets new arrest lines and a one-time "hardened" visit after repeated captures.
- **Leroy (the fake inspector)** gets a tip-off from a real officer and a follow-up after capture.
- **James Bailey** gets a follow-up after capture.

### Supplies and food bank
- **Fallback sellers for what your shop runs on.** For food, medical supplies, materials and household goods: if you've sold that kind of goods in the last 5 days (or, for food, keep animals in cages) and no seller of it has reached your counter for 2 days, word gets round and a scavenger brings some that day. Trades you don't deal in never trigger it. Starts from day 4.
- **The food bank feeds the corridor.** Selling food to the food bank keeps food thieves away for 5 days, and the morning report says so.

### Wild's network
- **A new Favors tab on Wild's screen.** Favors cost Favor first, then credits, and have cooldowns:
  - **Make It Go Away (400):** ends all vendettas and planned attacks.
  - **Clean Papers (300):** clears extra inspection pressure.
  - **Spring the Clerk (350):** frees the jailed clerk. She owes you, but Security −3.
  - **Ask Around (120):** a briefing on who's angry, jailed or planning something.
  - **Collect Debts (200):** collects every late or dodged tab and unpaid fake; Wild keeps 30%.
  - **Get the Gun Back (450):** a confiscated shotgun comes back now; the investigation stays where it is.
  - **Smooth Things Over (250):** the 3 regulars with grudges who visit most drop them. Family of someone you killed won't.
  - **Calm the Corridor (300):** Fear from shootings and robberies stops keeping customers away (a wrecked storefront still does).

  If there's nothing to fix, Wild refunds the price as Favor. The new favors have their own icons.
- **Water upgrades.** The Water Merchant card gets a second row for amount, next to the game's two lines for quality: Roof Tank (250, +2 L a day), Booster Pump (400, +2 L) and Wider Main (600, +3 L, and low-pressure days are never below average).
- **Wild dislikes snitches.** Reporting Lower Levels or Revolution customers costs up to 80 Favor. Turning in a counterfeiter or a tab dodger costs 20.
- **Fair Favor.** Reputation the mod hands out pays 10 Favor per point instead of the game's 40, so kindness doesn't print Favor.

### Suppliers
- **Owning a machine guarantees the better supplier,** instead of the game's reputation coin-flip between the seller and the thief:
  - food: hydroponic farm or auto-butcher
  - medicine: chem finisher or desequencer
  - materials: furnace or blender
- **Household and luxury suppliers.** Having 3 or more household items on display does the same for household goods. Having 3 or more luxury items makes a luxury seller (cut from the game) start visiting.
- **Trusted sellers bring better goods.** Each item a seller brings is sometimes the best of a few picks from the same kind of goods: 15% of items (best of 2) from someone who has dealt with you before (2+ good trades), 30% from a regular (6+), 45% (best of 3) from a long-time supplier (12+). A supplier also keeps an extra find back for you on 1 visit in 4. Better goods cost more, so this widens what you can buy. Nothing extra from anyone with a grudge or whom you've shot.
- **Regular buyers bring more money.** Buyers bring 10% more budget once they've dealt with you before (2+ good trades), 20% as regulars (6+) and 30% as long-time customers (12+). Over budget the game only takes what they have left, so this is real extra income. Nothing extra from anyone with a grudge or whom you've shot.

### Barter and the trade tablet
- **Sellers who want something say so,** even when they opened by selling. A wholesale seller who wants something knocks 3–8% more off for every 20₵ of matching goods you sell them, up to 30%. Cheap pieces add up (three 8₵ seeds or two beers make a step), so a single cheap item doesn't buy a discount on a whole order. Broke sellers give more, well-off and sharp ones less, and those holding a grudge about half.
- **Some buyers only want one thing.** About 15% of ordinary walk-ins (30% of broke ones) buy a single item and are done, and pay more for it the better they stand with you: +35% from a stranger, up to +55% from a friendly regular, down to +15% if they or their faction dislike you (within their budget, which is 1.5 times the usual). Anything else you put out for them is greyed out ("One item only") so the wrong item can't be sold by accident. Never anyone with 350₵ or more to spend, pleas, Security, story characters, clearance buyers, Variety buyers, or anyone buying for an institution (the food bank, Security requisitions, charities). The tablet shows "Limit: One item". Once they have it they say goodbye and leave.
- **A seller who wants something can pay for it:** they have the money for the pieces their per-item discount counts.
- **Requests for specific items** (such as Basewater) are listed on the tablet, the way category requests already were.
- **Wholesale buys count toward trust.**
- **Wholesale buys everything.** When a seller brings more than the counter holds, the game keeps the rest on stock pages and the button bought one page per press. One press now buys it all, as long as you can pay; what finds no room on your side or in your inventory stays on theirs, already yours.
- **Sellers ask once.** A seller whose own line already asks for what they want (“And do you have alcohol or cigarettes?”) has it replaced by the mod's offer instead of asking twice.
- **A full counter never eats a seller's goods.** (Since the December update the game pages a seller's overflow onto stock pages itself; the mod then leaves the counter alone and only grows it where the game would still lose goods: barter, and turning to a stock page when your own things fill the counter.) In the base game, whatever a seller brings that doesn't fit on the front counter is deleted, so things you left there cost you part of their offer. Now the counter grows upward, a row at a time, until everything fits. Nothing you left there moves. Once the top row is empty again, it shrinks back to normal.

### Intel and water tap
- **The intel slip lists what the event does.** An informant's slip used to say only "Water Supply Crisis in 3 days, lasts for 3 days". It now also lists the price changes while it lasts (e.g. +50% Water, +40% Water Purification Supply), or what the event is when it doesn't change prices.
- **The tap isn't a free water mine.** The faucet gives a daily allowance in liters that changes with the line's pressure: 2-7 L on the gutterflow line, 6-11 L on the cleaner rustwater line, more with the water upgrades in Wild's network. Its tooltip shows today's pressure and what's left (once a water line is connected), and the game's tap descriptions no longer say "unlimited". Nothing comes out while the treatment plant is broken down or under maintenance.

### Bottle Printer
- **Printed bottles are ordinary bottles.** The game marked every printed bottle Shabby (−75%), which also cut the price of the water inside. Bottles you already own lose the label when the shutter opens.
- **The printer runs on filament.** The printer's window has a Filament box, filled like the feed dispenser's container: put 3D Printing Filament (48 units) or a Filament Spool in it (one item at a time), and the reel's count shows under the box (it holds two filaments, 96 units). A print unwinds the box onto the reel a filament at a time. Each small, standard or large bottle uses 3, 6 or 13 units and draws only 1, 1 or 2 kJ (the game's prints draw 4, 5 or 9 kJ, which a Current Converter turns into 6, 8 or 14₵, more than buying the bottle), so a printed bottle costs about 70% of buying one. Without enough filament nothing prints, and the printer says how much it has. Filament stays in the box, and can be taken back out, until a print needs it.
- **Power on credit.** Short on cash, a Current Converter still runs, for the printer and every other machine: what it draws goes on the power bill, paid overnight. A bill you can't pay stays owed, and the converter is cut off until a night when it's paid.
- **The locked buttons say why.** Print Bottle and Print Large Bottle are locked until the printer is upgraded with Common Electronics (3, then 9 in all); hovering them now says so.

### Chemistry
- **14 new chem-finisher recipes.** Each of the 7 products gets a "Street-Cut" version (cheaper, less volume, low purity when found as loot) and a "Lab-Grade" version (more volume, high purity, higher value). They have their own switch in Settings (Station and economy).
- **Batch quality matters when you sell.** A batch under 45% purity brings inspections up to 2 days sooner for about 6 days. A batch of 90% purity or more sold to a returning customer type counts as an extra good trade.

### Docking
- **Docking fix.** Docking at a station during ship travel now counts as being in a raid, so combat turns can no longer be skipped. A message explains it the first time.

### Cut content brought back
- **The 11 cut characters** (listed under New characters) show up as a rare extra visitor: 4% a day from day 5, at least 5 days apart.
  - Criminal ones come more when Security is lax or after shootings, Security-linked ones during crackdowns.
  - Some keep patterns: Billy comes 2–3 days running then vanishes for weeks, some come on fixed weekdays, and others come more after good trades or less after a shooting.
- **Cut items** turn up in dumping-ground scrap pulls: a passenger cabin and a few other cut goods. About 80 are wired in, but only the ones with finished art in your game version are used (6 in 1.0.1.5; organs are left out until the game releases them); spaceship parts, gun receivers, the two cut guns, the intel reports and the cut medical pouches have no art yet, so they stay out instead of showing up as blank placeholders.

### Portraits
- **83 extra customer faces** made from the game's own art (heads and bodies recombined, with hair, skin and clothes recoloured), including new scientists, medics and engineers so the lab-coat and engineering jobs don't keep sending the same one or two people. They're mixed into the random face pools, and each has an aug version with the game's own implant for when a person is taken.
- **One face, one person.** No two people wear the same head, including the game's own near-copies (its aug and merc portraits reuse plain heads, and some heads are stored again with only the hair or skin recoloured) and the extra faces above. A new person gets a head nobody has; when their pool is used up they borrow one from another pool of the same gender, and once every head is taken no new people are made (someone you know who does that job comes instead). Older saves are sorted out on load: whoever you know best keeps the face.

### Warnings and notes
- **Your answers go in the dialogue log.** The game left out what you chose and showed only the other side of the conversation.
- **The rent collector comes last.** On rent day the landlord (or the mortgage collector) is always the last customer of the day.
- **Contraband sales go on your file only if the buyer reports you, and only once they've walked out alive.** Shot, killed or taken by Security at the counter, they tell no one, and augs never report. Each buyer decides once per visit: Security always, the Upper Levels 60%, ordinary Lower Levels customers 35%, the Black Market and the Revolution 10% (and never for what they came to buy), the Cartel and your suppliers (the chem courier and the rest) never; someone buying drugs for themselves or a buyer who trusts you 5%. Sharp-eyed or connected buyers +10%, a grudge +30%, scaled by difficulty. The morning report names who told.
- **Rent and mortgage warning** once a day when a payment is due within 2 days and you can't cover it.
- **The Underground Exchange warns you.** While the Black Market distrusts you (standing below −40) the exchange ignores your trash and the janitor throws it out. The mod says so when the shutter closes, while there's still time to take things out, and in the morning report.
- **"Previous owner" notes** appear in your inventory the first time you run into each system. They cover rent, violence, heat, the informant, suppliers, regulars, world events, trust, takeovers, barter and favors.

### Dialogue and writing
The mod adds about **2,700 pieces of new text** (dialogue, notices, reports, headlines and settings). Names, amounts and pronouns are filled in as each line appears. Here is all of it.

**Small talk when customers walk in.** About 80% of visits get 1–2 lines after the greeting, picked from what's true for that person:
- **Their history with you:**
  - holds a grudge (10 lines): *"Let's keep this short. I haven't forgotten."*
  - you shot them (7): *"Still got the scar from your counter."*
  - trusted regular (10): *"There's my favourite shopkeeper."*
  - returning (9) and first visit (8)
- **Their people:**
  - someone close you killed (6): *"Every time I see this counter I see {name} on the floor."*
  - jailed because of you (4)
  - died some other way (4)
  - jailed for something else (3)
  - taken by an aug (5): *"{name} came home with new eyes."*
  - partner (5), ex (4), family (6), friend or crewmate (4), rival (4)
  - money they owe (3), money owed to them (3)
  - glad someone is gone (3)
- **The station:**
  - their faction's vendetta against you (4)
  - Security pressure (4)
  - repeating a headline (4 templates)
  - aug fear (5): *"I check people's eyes now. Did you check mine?"*
- **Their trait:** sharp (4), trusting (4), well-off (3), broke (4), connected (3), loyal (3).
- **Their faction:** Lower Levels (7), Upper Levels (5), Black Market (5), Revolution (5), tourists (10), Security (4).
- **General chatter (14):** *"Saw a rat the size of a cat on the way here. Named it."*

**Pleas.**
- **Opening asks:**
  - 4 each for the sick child's caretaker, the wounded man, the desperate lover and the addict
  - 3 for the family mother
  - 2 each for the hungry spacer, the thirsty spacer and the sick resident
  - 3 for anyone else in need
- **7 choice bubbles** ("I'll see what I can do.", "Tell me more.", "I'll pay her clinic queue fee.", "Sit down. Talk to me first."…) with their replies.
- **17 backstories** for "Tell me more", and a closing line naming who they're tied to.
- **9 notices and 2 news stories** for how each choice played out.

**What happens afterwards.** Morning report notices and newspaper stories for every plea outcome:
- sick child: 5 outcomes
- wounded man: 4
- addict: 5
- panicked shopkeeper: 4
- lover: 5 later fates
- other needs: 10 graded versions
- refusals: about 17 more

Plus generosity, bad medicine (3 and a headline), the dark shop with the power off, officers shot in your shop, Officer Lun, the waste barrels (4 and a headline), and the information dealer's briefing (8 templates): *"That lover you armed is asking where a certain someone sleeps…"*

**People repaying a gift.** 19 three-line return speeches (57 lines) across 7 kinds of need, plus a repayment notice and the headline *"Corridor shop's quiet kindness"*: *"I'm clean. Eleven days."*

**Security officers.**
- Remarks for 3 or more bodies (3), a recent killing (4), an arrest you caused (4) and a wasted tip (3)
- 5 for meeting again, 4 introductions and 8 lines of small talk: *"Coffee up here tastes like coolant. Down here it IS coolant."*
- 3 reward slips that say what really happened (corrupt official, fraudster, Revolution sympathizer)

**Shootings and arrests.** 7 kill or wound notices, 6 arrest and release notices, the overnight revenge attack (2), and 8 headlines such as *"Third body this week"*. When someone walks in, a profile banner explains their temperament (6) and standing (5).

**The Trade Board clerk.** 6 notices and 3 headlines (*"Trade Board official arrested for extortion"*), plus 5 rotating names for her and her replacements.

**Wild's network.**
- The Favors tab: 8 favors, live status text, results and 2 headlines
- The Ask Around report
- His reaction to snitching (2): *"He does not like snitches."*

**Augs.**
- 12 general tells: *"Food tastes of nothing now. It's very efficient."*
- 5 about relatives
- notices for shooting or jailing an aug (3, plus a headline)
- 4 rumour templates, plus the headline *"Residents report relatives 'not themselves'"*

**Relationships.**
- 9 corridor-talk lines: *"… and … buried the hatchet."*
- 5 kin reactions: *"…knows who killed her. Expect a visit."*
- 2 lines for trust spreading
- the vendetta visit (2, plus a headline)
- 9 relation words for banners and the dealer

**Counterfeits.**
- buyers who shrug a fake off (4): *"Fake? Don't care. Nobody I sell to will check."*
- honest sellers (3) and nervous sellers (3)
- 5 notices for paying, denying, avoiding and recovery: *"Never sold you nothing."*
- the headline *"Fraud arrest on the Lower Levels"*

**Tabs.** About 10 lines for the offer, the credit limit, payment, the tip, part payment, "What tab?", an extension, never coming back and dying in debt: *"Next week. Things are tight."*

**Barter.** 10 ways sellers ask for goods in return (*"Credits are fine. … is better."*), plus the discount notice.

**Greeting variations.** 7 common customer types get 30 greetings each, 5 for each of 6 moods: normal, good history, bad history, recent trouble, harsh station event and lenient one. That's 210 lines.
- Merchant: *"My supervisor asked why I flinch every time I pass this stall."*
- Junker
- Upper Levels charity volunteer
- Thief: *"Quality stuff, questionable paperwork."*
- Supply runner
- Food thief
- Shopping thief

**Wanted posters.**
- Lafleur's arrest lines, a Revolution contact's warning and a follow-up: *"You think a cage changes what I believe?"*
- Juan's arrest lines and hardened visit
- A real officer's warning about fake inspector Leroy, and a follow-up: *"Guy really committed to the bit, I'll give him that."*
- A neighbour's follow-up after Bailey

**Character stories.** Billy, Sergeant Mercer and Leroy, Serpico's notebook, Grandpa Cheng and Sawyer, the Blackmailer, her informant and her brother: each visit has its own lines that change with what you did before, plus night-report notices and headlines for every ending.

**Notes from the previous owner.** 10 field-manual notes, each with a title, one or two paragraphs and the signature "-- the previous owner". Topics: rent, violence, heat, the informant, suppliers, regulars, world events, trust, people who aren't themselves, barter and Wild's favors. Plus 10 toasts that hand them out.

**Everything else:**
- rent and mortgage warnings (4)
- food bank and food scavenger notices (2)
- world event start and end notices, and the "… is over" headline
- supplier unlocks (3)
- the docking notice
- rare-visitor notices (3)
- 2 new chem descriptions and 7 new item names

The 10 revived intel reports use the game's own unused text, restored as written. The game's cut mentor notes and to-do list are left out: they are notes to you from your mentor, not something you'd find in a dump.

### Settings
- **Time to read:** with the typewriter effect off, a line stays up for as long as it takes to read, at your dialogue speed, and the last thing a customer says isn't taken away when the trade opens.
- **Monitor:** pick which monitor the game opens on, in the game's Options under Display (or the mod's Interface settings). It moves right away and at every start.
Mods → the gear next to Probably Personal. Five sections (Station and economy, Customers, Violence and Security, Character stories, Interface), each switch with a one-line explanation, and one switch for everything that isn't about customers. Strength settings, shown as percentages, apply at once: tap water per day (25–400%), how often buyers want one item, how often buyers report contraband, and Fear. **No "From: Probably Personal" in the dialogue log** (on by default: the mod's visitors are the station's own people; other mods' customers keep their label). Off by default: **Buyers first in the line** (the game builds each morning's line in a fixed order and never sorts it; this puts ordinary buyers ahead of sellers, while story visits, Security, the landlord and scheduled visits keep their place).

### Safety and compatibility
- **The game keeps running if the mod fails.** Every patch is wrapped, so an error only switches off that one feature.
- **Other mods.** Patches are applied one at a time: if another mod (or a game update) changes something this mod hooks, only that feature is switched off and the log says which; the rest of the mod keeps running. Named characters other mods add keep their names and are tracked as one person. Portrait mods: turn off **Extra customer faces** and **Implant on taken faces** in the mod's settings (gear in the Mods menu); both also step aside on their own when another mod has replaced the game's portraits.
- **Never charges more than you have.** Fines, theft and damage from the mod only take what's in the till, so a broke shop (Rock Bottom) is never pushed below zero.
- **Existing saves work, with or without the mod.** Mod state is stored inside your save slot through the game's own mod data. A save that never had the mod loads fine and starts with nobody remembered. You can also remove the mod: the game plays and saves normally and keeps the mod's data in the save, so turning it back on picks up where you left off. (Tested both ways.)
- **No doubled effects.** Patches are applied once only, so daily rolls and reports aren't doubled. Each random source has its own seed, so customers drawn together don't get the same names and lines.

## Translations

Spanish is included (es), thanks to **FastWey**, who translated nearly all of the mod; the rest was filled in to match. **Brazilian Portuguese** (ptBR) is included for the whole game: the game has an empty Portuguese slot that it hides from the language menu, and the mod adds it to the menu and fills it with the game's own text as well as the mod's (`game:<Table>:<id>` lines in `Localization/ptBR.csv`, built by `tools/ptbr/`). **Simplified Chinese** (zh) is included for all of the mod's text (the game itself already ships Chinese), built by `tools/zh/` with terms taken from the game's own Chinese tables, and revised throughout by **Max Rock**. **Korean** (ko) is included for the whole game, the same way as Portuguese: the game ships an empty Korean slot (and its Korean fonts) and leaves it out of the menu, so the mod adds it and fills it (`tools/ko/`). **French** (fr) is included for all of the mod's text, using the game's own French terms (`tools/fr/`). The mod follows the game's language setting, and anything not translated shows in English.

**Adding a language:** every line of the mod's text is in `Localization/en.csv`. Copy it to `Localization/<code>.csv`, using the game's language code (`fr`, `de`, `pt-BR`...), and translate the text after the comma on each line. Keep the key before the comma as it is.
- The block marked "generated by tools/l10n.py" holds the mod's own text. Some lines are fragments of a longer sentence (" paid ", "₵ of the "); keep their spaces.
- Words in braces (`{they}`, `{them}`, `{s}`) are English pronouns filled in later. In another language, write the sentence without them, as the Spanish file does. Portuguese has its own tokens (`{they}` ele/ela, `{their}` dele/dela, `{o}` o/a, `{um}` um/uma), see `tools/ptbr/GUIDE.md`. Chinese keeps `{They}`/`{they}`/`{them}` (他/她/他们) and `{their}` (他的/她的/他们的) and drops the verb tokens, see `tools/zh/GUIDE.md`. Korean keeps `{they}`/`{them}` (그/그녀) and `{their}`; French has `{they}` il/elle, `{them}` lui/elle, `{le}` le/la, `{un}` un/une and `{e}` for the feminine ending (see the GUIDE.md in `tools/ko/` and `tools/fr/`).
- Drop the file into the mod's `Localization` folder and restart the game. Lines you leave out stay in English.

**For mod developers:** text shown to the player goes through `Tr.T("English")` (or `Tr.L(new[] {...})` for a list of lines). After changing text, run `python3 tools/l10n.py extract` to update `en.csv`. Text that the code compares (grudge reasons, ledger entries, ids) stays plain English and is listed in `tools/l10n_skip.txt`.

## Install

**Steam Workshop:** subscribe on the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3854113311), then enable the mod in the game's Mods menu.

**Manual:** download the zip from [Releases](https://github.com/Silenttttttt/ProbablyPersonal/releases/latest) and extract it into `Mods/`, or copy `manifest.xml`, `MoreConsequencesMod.dll`, `src/` and `Localization/` into `<Steam>/steamapps/common/Probably Stolen/Mods/MoreConsequences/`, then enable it in the Mods menu.

## Build from source

You need Mono (`mcs`) and your own copy of the game:

```
./build.sh "/path/to/Probably Stolen"
```

`DebugChannel.cs`, `DebugTrade.cs`, `DebugItems.cs` and `SelfTest.cs` are developer tools for testing inside the running game. They do nothing unless you create a `debug.on` file in the mod's data folder.

## License

MIT (see `LICENSE`; `NOTICE` covers the portraits). You can use, change, share and sell this mod's code and text, including inside the game itself. The only condition is keeping the copyright notice.

The portraits in `faces/` are recombined from Probably Stolen's own art. They belong to Questing Goose Studio and are not covered by the MIT license, and Questing Goose Studio is free to use them.

This is an unofficial fan mod and isn't affiliated with Questing Goose Studio.
