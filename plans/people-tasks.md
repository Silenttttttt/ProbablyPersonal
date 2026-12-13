# People tab and NPC depth: task queue

| ID | Task | Priority | Depends On | Status | Added | Notes |
|----|------|----------|------------|--------|-------|-------|
| P1 | Rebuild HeadTwins from live sprite dumps (1.0.25 table had shifted mod-face keys) incl. job faces' donor heads | High | - | done 1.0.26 | 12-11 | live dumps in scratchpad/live; rule iou>=0.96 & corr>=0.72; job donors iou=1,corr=1 with shift |
| P2 | Met people with no face (Priya Palmer, Bram Moreau, Goran Maalouf, Keziah Reyes, Leif Sokolov, Orrin Rasmussen) | High | - | done 1.0.26 | 12-11 | likely mentioned (off-screen) people who later walked in; sprite never stored |
| P3 | Grid labels: no "(dead)/(jailed)" suffix (overflows); dead name red, jailed amber | High | - | done 1.0.26 | 12-11 | |
| P4 | Clerk duplicate "Appraiser Board Member" (u: record, same admin face) | Med | - | done 1.0.26 | 12-11 | |
| P5 | Search bar on People tab | Med | - | done 1.0.26 | 12-11 | TMP_InputField |
| P6 | Chat #13: item from scavenge (imgur 04aKC8l) | Med | - | done 1.0.26 | 12-11 | |
| P7 | Chat #14: wish-discount sellers lack budget for the wished items | Med | - | done 1.0.26 | 12-11 | budget should cover the wished count |
| P8 | Release 1.0.26 (P1-P7 + earlier 1.0.26 work), reply on Workshop | High | P1-P7 | done 1.0.26 | 12-11 | |
| P9 | Specific relations: wife/husband/girlfriend/boyfriend, sister/brother/parent/child; same surname must mean related (or different surnames) | Med | - | done 1.0.27 | 12-11 | |
| P10 | Player knowledge: NPC fates/events only known once heard (paper, someone tells you); card says how and by whom ("You shot him", "killed by X, in the paper") | High | - | done 1.0.27 | 12-11 | |
| P11 | NPCs act on each other: grudge -> asks you for a weapon -> may kill rival -> jailed; news reports; your part matters | High | P10 | done 1.0.27 | 12-11 | |
| P12 | Kin of criminals react (jailed/wanted/killed criminals' people) | Med | P10 | done 1.0.27 | 12-11 | |
| P13 | Gun-pointing: "do you think I'm an aug" then they run off; wanted the intimidation logic discussed earlier | High | - | done 1.0.27 | 12-11 | find earlier design in transcript |
| P14 | Neck seam on the blonde lab-coat face (femaleSci8, Freya Kowalski) | Med | - | done 1.0.26 | 12-11 | fix that PNG by hand; regenerating would shift keys |
| P15 | Answer: the Butcher holds a grudge + blood for Hector; what else should follow from killing a criminal's crew | Low | - | done 1.0.27 | 12-11 | |
| P16 | Security confiscates the shotgun depending on what you did; back once investigation < 20% (now they say they need you to take out augs) | Med | - | done 1.0.27 | 12-11 | |
| P17 | Officer lines after you kill a non-aug are always the same: vary them (and tie to P16 confiscation) | Med | P16 | done 1.0.27 | 12-11 | |
| P18 | Player choice lines missing from the dialogue log (only NPC lines show) | Med | - | done 1.0.27 | 12-11 | |
| P19 | Plea answers are pointless: always "I'll see what I can do"; refusal/honesty should matter (and when you have nothing) | High | - | done 1.0.27 | 12-11 | |
| P20 | Nightly report text gets tiny when there are many lines (mod adds a line per death/tie) | High | - | done 1.0.26 | 12-11 | group lines (deaths, who blames you) and/or keep a readable size |
| P21 | Killing depends on who: Upper Levels (crackdown, investigation), Security (severe), Revolution (rev retaliation / security shrugs), etc. | High | P10 | done 1.0.27 | 12-11 | build on existing faction costs |
| P22 | Confiscated shotgun switched the aug infection off (Infection.Active gated on isShootingUnlocked) | High | - | done 1.0.27 | 12-11 | found by selftest after a real confiscation |
| P23 | Reply to Chat #13-#17 on Workshop Bug Reports | Med | P8 | done 1.0.29 (#18 posted) | 12-11 | |
| P43 | Newspaper overflow never ran (cards hidden at SelectLayout) and pushed game events off; divider + headline for extras | High | - | done 1.0.29 | 12-11 | verified in game: 4 mod + 2 game events |
| P44 | One-item buyers: no 350+, +100..300% by standing, 2.5x budget, extra items greyed | High | - | done 1.0.29 | 12-11 | Chat #17 + Muni |
| P45 | Passenger Cabin stuck in scrap; Large Storage Bay removed | Med | - | done 1.0.29 | 12-11 | Chat #16 |
| P46 | Robbery news folds across days; Security record prison/execution warnings; lighter robbery weight | High | - | done 1.0.29 | 12-11 | test save executed twice |
| P47 | Not my problem deters pleas; ignored Security calls explained; go-betweens shootable; debug speed/robnews | Med | - | done 1.0.29 | 12-11 | |
| P48 | Chat #6: Power Hijack treated as power off (dark shop, lost customers) | High | - | done 1.0.30 | 12-11 | missed in the #7 reply |
| P49 | Workshop description out of date (1.0.28-1.0.29 features) | Med | - | done 1.0.30 | 12-11 | 6647 bytes |
| P50 | Kin of the dead: reckoning visit with answers (sorry, blood money 300/450, lie judged by what happened, get out), memory lines, softening; death lines say you shot them; relation in brackets; tablet hover; tie role repair; no Lafleur toast | High | - | done 1.0.31 | 12-12 | tested in game: all 4 answers, toast, no-cash case |
| P51 | Inspector "N bodies" remark counted aug kills | Low | - | done 1.0.31 | 12-12 | test save had many kills |
| P52 | Killings stick: permanent grudge, believable apology, statements to Security; difficulty severity; debug loadsave by title | High | - | done 1.0.32 | 12-12 | tested: rejected apology +188 record on hard, warning fired |
| P53 | One-item buyers retuned to +35% (15-55 by standing), 1.5x budget (Chat #19) | Med | - | done 1.0.33 | 12-12 | reply to Chat once 1.0.33 is live |
| P54 | Old-save "Lower Level Inventor" kept job as name (migration used Contains) | Med | - | done 1.0.34 | 12-12 | Rock Bottom record; fixes on load |
| P55 | Pointless toasts: Billy "rare face", "is back again"; Officer Lun tail sentence | Low | - | done 1.0.34 | 12-12 | |
| P56 | Plea bubbles show the reply's first line (cost hidden); Tell me more dead-ended | High | - | done 1.0.34 | 12-12 | tested in game |
| P57 | Tablet name hover useless/hard to trigger; click opens People | Med | - | done 1.0.34 | 12-12 | click tested mid-trade; hover not testable by debug |
| P58 | Lower Levels people got Upper Levels faces when the pool ran out (Cosmin Laine) | Med | - | done 1.0.34 | 12-12 | migration on load, unverified on Rock Bottom |
| P59 | Plea cons (20%, 10% trusting/loyal), no reward; card remembers | Med | - | done 1.0.34 | 12-12 | morning outcome not seen in game |
| P60 | Wording: my family Rhea, barter offers, aug rumours, People tie labels (leads/boss, debts), rep "The Lower Levels" | Med | - | done 1.0.34 | 12-12 | |
| P61 | Customer side lines (fakes, plea recall) in their speech bubble, not toasts | Med | - | done 1.0.34 | 12-12 | |
| P62 | Hold-ups spread only when the victim leaves (or 30% witness); no bounty for a robbed aug; Pull the trigger / Go choices; hint bar hidden in the talk | High | - | done 1.0.34 | 12-12 | tested: no bounty, deferred note, trigger fires |
| P63 | Upload 1.0.34 to Workshop (Muni, steamcmd) | Med | - | done | 12-12 | Chat already answered; no extra reply |
| P64 | Verify in game: con morning line, no-bounty slip, witness path, one-item tag | Low | - | done | 12-12 | all seen on test save; witness fired on an aug and contradicted the grief line: augs now exempt. Still unseen: hover tooltip, fake-seller bubble, Rock Bottom migrations (Muni's save) |
| P65 | New screenshots: README, Workshop description, Workshop gallery (uploaded via browser, old 6 removed) | Med | - | done 1.0.35 | 12-12 | old docs/images kept until the description is re-uploaded |
| P66 | AzraelDulans: extra portraits with leftover collar at the neck (Wren Joshi chemist) | Med | - | done 1.0.36 | 12-12 | 0114, 0134, 0150, 0158 + aug versions repainted |
| P67 | Relation in () on every reckoning/heard line (Muni, repeated) | High | - | done 1.0.36 | 12-12 | Kin.Tagged |
| P68 | Kai: small talk shoved mid-pitch; moved after the customer's lines | Med | - | done 1.0.36 | 12-12 | tested on farmer |
| P69 | Kai: tap allowance too tight; +4 bottles per water purifier (max 3) | Med | - | done 1.0.36 | 12-12 | not testable on test save (no tap) |
| P70 | Reply on Workshop comments: AzraelDulans, Kai, Chat (shoot an aug: Pull the trigger, 1.0.34) | Med | P66-P69 | done | 12-12 | posted after 1.0.36 went live |
| P24 | Clean up worktrees MC-gunpoint, MC-plea and their branches | Low | - | done | 12-11 | |
| P25 | Client header tag line wraps under BUYING & SELLING bar (Lena Hossain: 5 tags) | High | - | done 1.0.28 | 12-11 | |
| P26 | While aiming, clicks shoot instead of advancing the standoff text; risk of accidental shots | High | - | done 1.0.28 | 12-11 | |
| P27 | Robbery "reported you to Security" toast fires while the gun is still on them; report only after they leave | High | - | done 1.0.28 | 12-11 | |
| P28 | Faction-specific reactions to gunpoint: thieves/Black Market don't report but retaliate (theft, crew, vandalism), etc. | High | P27 | done 1.0.28 | 12-11 | |
| P29 | News: fold repeated robbery/hold-up articles into one; use the empty slot under the first card for one more article | Med | - | done 1.0.28 | 12-11 | |
| P30 | Nightly report: wrapped long line overlaps the next line; long and repetitive: fold gunpoint "Taken from"+"You held" lines, count repeats (7x Nutrifruit), capitalised "The Lower Levels reputation" | High | - | done 1.0.28 | 12-11 | |
| P31 | Store attractiveness unmoved by robberies/killings ("neighbours will shop elsewhere") | Med | - | done 1.0.28 | 12-11 | |
| P32 | Day 44: Mob Leader + armed plastic explosive at once, then LYNCHED ending + confiscation toast: "two endings and it all bugged" | High | - | done 1.0.28 | 12-11 | check Player.log; mod rep hits (-8 per robbery) may drive the lynch |
| P33 | Card: say why someone holds a grudge | Med | - | done 1.0.28 | 12-11 | |
| P34 | Heard-of people (Mei Ingram) shown though nobody named them; reveal only when a line names them | High | - | done 1.0.28 | 12-11 | Radu named Obi: fine |
| P35 | Web: tie label ("crew") crossed by the spoke line | Low | - | done 1.0.28 | 12-11 | |
| P36 | Shootout officer shows 'Security Officer' instead of the officer's name for that face | Med | - | done 1.0.28 | 12-11 | |
| P37 | Call Security is disabled on the mod's Revolution contact (Yetunde Ibarra, Lafleur warning) | Med | - | done 1.0.28 | 12-11 | |
| P38 | Security answers your call differently by your Security standing / record | Med | - | done 1.0.28 | 12-11 | |
| P39 | Shotgun hold scales with record (kills, robberies, times taken) | Med | - | done | 12-11 | |
| P40 | Gunpoint: story figures excluded; cash+goods; deferred report; faction reprisals; one report line; Armed robbery crime | High | - | done 1.0.28 | 12-11 | took over from stopped agent |
| P41 | People mention what they heard you did (from kin, word of mouth, the paper): robberies, killings, events | High | - | done 1.0.28 | 12-11 | Gus Ingram (kin of robbed Lena) said nothing |
| P42 | Grudge holders act like it: cold lines, worse prices; currently full price and neutral talk | High | - | done 1.0.28 | 12-11 | |
| P71 | Muni: purifier bonus wrong; tap flow varies daily by pressure, in liters (2-7 L gutterflow, 6-11 L rustwater); vanilla "unlimited" texts fixed | Med | - | done 1.0.37 | 12-12 | Workshop reply for Kai deleted by Muni; repost after release |
| P72 | Water amount upgrades: Roof Tank / Booster Pump / Wider Main on the Water Merchant card, own icons (Textures/Items) | Med | P71 | done 1.0.37 (persistence: same saved dict as Wild favors) | 12-12 | Textures/ must ship in workshop content + zip |
| P73 | New favors with own icons: Get the Gun Back, Smooth Things Over, Calm the Corridor | Med | - | done 1.0.37 | 12-12 | |
| P74 | Release 1.0.37 (zip incl. Textures, workshop content, GitHub release), then repost Kai reply | Med | P71-P73 | done: live 12-12 4:05pm, reply reposted | 12-12 | needs game restart: ask Muni first |
| P75 | Muni: holding up an obvious aug (augTier 4) gave no options; Eligible excluded them. Now included, with robotic aug reaction lines | High | - | done 1.0.38 | 12-12 | release as 1.0.38 |
| P76 | Muni: fake sellers "will be back" was a promise; 10-45% now keep away (reportable after 3 days), morning note no longer promises | Med | - | done 1.0.38 | 12-12 | release with P75 as 1.0.38 |
| P77 | Muni: bugged necks (Magda femaleEng8, Irina femaleMed8) = game art with hair cut flat above the shoulders. Scan found 10 such portraits (Eng8, Med3, Med7, Med8, Sci10, Sci7, Sci9, maleMed4, maleMed8, maleSci6); all repainted, faces/mcf.05xx.fix.*, comparison in plans/portrait_neck_fixes.png | Med | - | done 1.0.38 | 12-12 | release with P75-P76 as 1.0.38 |
| P78 | Muni: "do they not know it was me?" Walk-in gossip about news told stories from your own counter as "a shop around here"; 33 lines now say it to your face (supply-chain stories stay vague) | Med | - | done 1.0.38 | 12-12 | release with P75-P77 as 1.0.38 |
| P79 | Muni: the landlord (or mortgage collector) should always be the last customer of the day; RentLastPatch moves them to the back on every GetNextClient | Med | - | done 1.0.38 | 12-12 | release with P75-P78 as 1.0.38 |
| P80 | Muni: fake debts. Half payment now says "could only pay half: 11 of 22"; settling in full takes the fake back and refunds its worth (you get everything back); denial says you can report or pull the shotgun; debt hold-up lines are spoken (via the gun reaction) | Med | - | done 1.0.38 | 12-12 | release with P75-P79 as 1.0.38 |
| P81 | Muni: plea with nothing in stock only offered "Not my problem." The honest no (Keep 40) got squeezed out of 3 bubbles; now always kept (95) and worded as an apology; the promise drops before real offers | Med | - | done 1.0.38 | 12-12 | release with P75-P80 as 1.0.38 |
| P82 | Muni: two customers in a row with the same aug-cousin rumour. Small talk remembers topics said today (aug fear + "not themselves" news = one topic) and never repeats one that day | Med | - | done 1.0.38 | 12-12 | release with P75-P81 as 1.0.38 |
| P83 | Muni: name lists joined with commas ("Nestor Pereira, Faisal Delacroix") now read "A, B and C" in 9 sentences; "Sickness spreads on Deck 4" said "several" for one person turned away, now one resident | Low | - | done 1.0.38 | 12-12 | release with P75-P82 as 1.0.38 |
| P84 | Muni: bugged neck on Bram Kader = game maleMed3, head sunk into the shirt collar (mouth at collar height, no neck). Head moved up 6 px, neck painted in his skin tone; faces/mcf.0510.fix.maleMed3.png | Med | - | done 1.0.38 | 12-12 | release with P75-P83 as 1.0.38 |
| P85 | Muni: contraband/stolen sales only go on the Security file if the buyer reports it. Per-visit roll: Security 100, Upper 60, Lower 35, BM/Rev 10, Cartel 0; addict buying drugs or a trusting/trusted buyer 5; sharp/connected +10, grudge +30; scaled by difficulty. Morning report names who told | High | - | done 1.0.38 | 12-12 | release with P75-P84 as 1.0.38 |
| P86 | Muni: one-item buyer stayed after buying ("Was there anything else?"). IsClientBusinessDone now true for a BUY one-item buyer who bought: goodbye lines + leaves | Med | - | done 1.0.38 | 12-12 | release with P75-P85 as 1.0.38 |
| P87 | Muni: "Was there anything else?" out of place for an aug. Augs get stiff versions of the after-sale/goodbye util lines (dialog_util_after_sell/_done/after_buy/all_done_1/2) | Low | - | done 1.0.38 | 12-12 | release with P75-P86 as 1.0.38 |
| P88 | Muni: hold-up sometimes showed the vanilla shoot/holster: debtors got the old auto-collection. Debt is now a "Pay what you owe" option in the menu; skipped hold-ups are logged with the reason; "Go." no longer flashes the shoot/holster hint (game lowers the gun when they leave) | High | - | done 1.0.38 | 12-12 | 1.0.38 |
| P89 | Muni: Bram neck still bugged; redone (jaw rounded, neck under chin, shadow) and same fix for maleMed5 (same body). maleMed4 neck was a different, redder skin with orange stripes: recoloured to his face | Med | - | done 1.0.38 | 12-12 | 1.0.38 |
| P90 | Release 1.0.38 | High | P75-P89 | done, live | 12-12 | |
| P91 | Senpai (Workshop): compat. OneItemBuyingPatch now Priority.Last so other mods cannot flip it. AddClient refusal stays a prefix skip (deliberate: that customer does not come); other mods should check __runOriginal | Med | - | built, ships next version | 12-12 | Spanish translation offered on Drive: needs Muni OK to download |
| P92 | Localization: all player text via Tr.T/Tr.L into Localization/en.csv (tools/l10n.py); Spanish es.csv from FastWey (1904/1915); README guide; release 1.0.39 | High | P91 | done, live | 12-12 | Senpai/FastWey reply posted 12-12 (Muni asked) |
| P93 | pt-BR "fully": mod (2176 lines) + the game's own text (7374 entries; game ships an empty ptBR table and hides it from the language menu). tools/ptbr: prep.py chunks, GUIDE.md, check.py; 3 translator agents (A mod+perks, B dialogue, C mechanic/UI/items). Code: GameText injects into ptBR string tables, dropdown gets Português, Pron pt tokens | High | - | done 1.0.40: 9595/9595 lines, menu entry, tested in game (menu, shop, dialogue), selftest 26/0 in pt | 12-12 | |
| P94 | Compat with Pen's QoL Tweaks (3829957165) and Lag Fixes: Muni "should also remain compatible with it". Decompile, diff Harmony targets vs ours (slips auto-discard, quick sell/buy, trash collection) | High | - | done 1.0.40: Lag Fixes no overlap; Pen overlaps LoadGame/SaveGame/TryAddDirectSelling/InitPanel, only InitPanel clashed (scroll report), fixed | 12-12 | |
| P95 | QoL ideas from Pen's mod worth adding to Probably Personal (Muni: "a general mod, focus is consequences"); per-feature toggles in Mods → Settings | Med | P94 | todo | 12-12 | |
| P96 | zh (Chinese) translation: biggest Workshop audience (Pen 224k subs, Chinese comments) | Med | P93 | todo | 12-12 | |
| P97 | More events (Muni, after Shutter Events mod): new world/station events with price effects and consequences | Med | - | done 1.0.41: 4 events (MoreEvents.cs) tested (calendar, tap halves, incompatibility) | 12-12 | |
| P98 | Selling: price discount/increase only shown when one item is on the counter; show it per item / for several | High | - | done, tested (-15% shows on every closed row) | 12-12 | TradeRowPatch |
| P99 | Settings like Smart Inventory Arrange (grouped options, one-line help, per-feature toggles, compat diagnostics) | Med | P95 | done 1.0.40: 15 feature switches (Features.cs), pt/es labels, tested off->4 patches skipped | 12-12 | number sliders possible later |
| P100 | Release 1.0.40 (pt-BR, trade rows, Pen compat) | High | P93,P94,P98 | done, live | 12-12 | |
| P101 | Settings v2 (Muni + AlexisBlade): 4 sections, 28 switches, station master switch, % dropdowns (slider showed no value); release 1.0.41 | High | P99 | done, live 1.0.41, AlexisBlade replied | 12-12 | |
| P102 | Chat (Workshop): Odin (wanted, Revolution) reported a contraband sale. Wanted never report, outlaws capped 5 | High | - | done 1.0.41, tested (wanted3 0%) | 12-12 | reply to Chat after upload |
| P103 | Muni: wanted fugitives showed as 'Lower Level Citizen'; show real name (displayName = realName on admit) | Med | - | done 1.0.41, tested (Arthur Lafleur) | 12-12 | |
| P104 | Workshop replies after 1.0.41 (Chat/Odin, AlexisBlade master switch) | Med | P101 | done, posted 12-12 | 12-12 | |
| P105 | Muni: Appraiser Board "come back later" repeats forever with no cost. +25% fee per postponement, last-visit warning, 3rd = Board stops (join and promotion) | Med | - | done 1.0.42, tested (fee 170->212->255, last-visit line, stops) | 12-12 | Muni playing, can't restart |
| P106 | Muni: make the mod interact with the clinic volunteer's free Naloxgone: trust for recipients, handed-out injectors rescue overdoses for 14 days, wave raises addict OD | Med | - | done 1.0.42, tested (2 handed out, 2 rescues) | 12-12 | |
| P107 | Muni: "Sick Child Caretaker left your store..." used job title as name; use real name, clearer child line | Med | - | done 1.0.42, live | 12-12 | |
| P108 | Muni: taken aug (Keziah) mixed human and robot lines. Util lines now a rare, self-corrected slip (25%/line, max 1 per visit); partner/family line translated | Med | - | done 1.0.42, live | 12-12 | |
| P109 | Muni: shooting an unseen taken aug = permanent family penalty. Morgue reveal in 2-5 days clears grudges/blood/manslaughter; "it was an aug" choice at the reckoning | High | - | done 1.0.42, tested on Muni save (Keziah reveal cleared Ada+Dmitri) | 12-12 | |

| P110 | Muni: same scav greeting twice in a row. LineRepeatPatch on LocalizedLines.get_Item (pool keyed by first key) | Low | - | done 1.0.43 | 12-12 | |
| P111 | Muni: Lower Level Parent says food but buys household; full-price plea sales gave goodwill free. Household lines + con; FullPrice() zeroes gains | Med | - | done 1.0.43, tested (paid 10 fair 10 -> full price) | 12-12 | |
| P112 | Plea Question/Recalled/story lines and TalkPatch reckon lines were untranslated (no Tr.T); wrapped, pt+es | Med | - | done 1.0.43 | 12-12 | |
| P96 | zh (Chinese) translation of all mod text (tools/zh, 2454 lines, game glossary, zh pronouns in Pron) | Med | - | done 1.0.44, tested in game (renders, self-test 26/0) | 12-13 | |
| P113 | Muni: killing reactions should depend on the tie (family/friend/work), robbery and trait. Kin.Fury; friend may only stay away, work tie often keeps out; reckoning odds by fury | Med | - | done 1.0.44, tested (brother visit, friend stays away) | 12-13 | |
| P114 | Muni: maleMed3 (Quentin Xu) neck still bugged: 'fix' repaints skipped the mod's own faces (11 of 12 never applied). Loader now repaints ours too | High | - | done 1.0.44, all 12 verified in game | 12-13 | |
| P115 | ko (whole game + mod) and fr (mod) translations; Korean menu entry; ko/fr pronouns | High | - | done 1.0.45, ko tested in game (menu, UI, dialogue), fr tested (standoff, report) | 12-13 | |
| P116 | Muni: can I threaten a relative at a reckoning? Own standoff (let it go / get out / trigger), stances cowed/gun | Med | - | done (1.0.45), tested 3 paths | 12-13 | |
| P117 | Muni: short-money popup ("only has 112 left, miss 17") should sometimes go on the tab, with the customer agreeing | Med | - | done 1.0.45 (agree odds by trait, why-no-tab line) | 12-13 | |
| P118 | Muni: Water Filter shows +40% water crisis and -40% household relief drive at once: contradictory | Low | - | vanilla: event modifiers stack per item type; explained, no change | 12-13 | |
| P119 | Muni: recorder header "From Probably Personal:" over Billy's lines | Low | - | game labels customers a mod adds; Billy is revived cut content (explained) | 12-13 | |
| P120 | Muni: Lottery Representative shows Would buy + errand line (Shopping for Ivo) though he only sells | Med | - | done 1.0.45 | 12-13 | |
| P121 | Muni: does "New transit line opens on mid-level" news do anything? | Low | - | vanilla cosmetic event, no effect (explained) | 12-13 | |
| P122 | Muni: drop the morgue sentence from the aug-kill notice | Low | - | done 1.0.45 | 12-13 | |
| P123 | Muni: water buyers (Irina Koroma, Elke Ramos, both sharp-eyed) refuse Basewater bottles; Would buy flashes | High | - | done 1.0.45: LineRepeatPatch hit Mechanic pools (water grades); Dialogue only + selftest; tested sale | 12-13 | |
| P124 | Muni: Billy sells nothing (empty panel) | Med | - | done 1.0.45: Billy3 out of revived pool | 12-13 | |
| P125 | Muni: Irina Koroma broken face; Elke Ramos scav in lab coat + bugged neck | Med | - | done 1.0.46: femaleSci4 repainted; Elke = femaleMed7 choker removed (+aug, fix); uniform faces only for uniform jobs (migration, selftest faces.uniform) | 12-13 | |
