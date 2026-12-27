# 1.1.0: people arrive through people, and Security's orders become a choice

Muni, 27/12/2026: "improve all that 10x" (slow release + referrals by standing/events) and "fully rework" the daily
bulletins, tied to Security standing and standing with the person. Players asked how to turn them off (NekoMilo).

## A. How people find you (src/Referrals.cs)
- Newcomer budget: about 5 a day the first 10 days, then ~1 a day x mood (0.5-1.5 by regulars vs grudges). Past it, someone
  you know with that job comes. Setting: how fast you meet new people (live). Old saves start with an empty budget.
- Referrals: becoming a regular, a gift, a kept promise, serving someone an order shuts out, and regulars now and then ->
  someone they know (already named in the registry) comes within days AS THEMSELVES (same name) and says who sent them.
- Regular asks "all right if I send my sister?": send them / do they sell anything? / not right now.
- Bad standing: people of someone with a grudge don't come, or come warned. Killing: heard-of kin come on their day.
- It reflects back: treat the one they sent well -> trust from the sender; wrong them -> sender loses trust and stops sending.
- Heard-of people keep their own name when they walk in; picked by standing with who knows them, not at random.
- People card: who sent them, how many they sent.

## B. Security orders (src/Bulletins.cs)
- Not daily: an order lasts 1-3 days, then a quiet gap (3-6 days; longer with good Security standing, shorter with bad).
  Setting: how often (0% = never, live; 400% = near daily).
- Each has a reason, from what happened (shooting, break-in, shortage) when there is one.
- Seen before it happens: an item that would break the order says so on the counter, with what they pay extra (+25%).
- Serving someone it shuts out: extra money, trust, and they may send people. Risk: who reports depends on who they are to you.
- Plain-clothes check: one stranger may be Security. They have a tell; a regular may warn you. Turning them away: standing +1.
- Security standing: >=30 a day's notice; >=60 the first reported breach of each order is let go; keeping orders earns the same
  favour (max 2); <=-20 charges x1.5 and more checks.
- End of order: a line with how it went; kept = Security +1, third in a row +2 and a later inspection.

| ID | Task | Status |
|----|------|--------|
| W1 | Referrals state, budget, roster gate, arrival, lines | done 1.1.0 |
| W2 | Regular asks to send someone (choices) | done 1.1.0 |
| W3 | Outcomes back to the sender; People card | done 1.1.0 |
| W4 | Orders: cadence, reasons, standing, end summary | done 1.1.0 |
| W5 | Orders: counter flag + premium, affected customers, trust | done 1.1.0 |
| W6 | Plain-clothes check, tells, warnings | done 1.1.0 |
| W7 | Settings, field manual, 5 languages | done 1.1.0 |
| W8 | Long-run simulation of people met per day; self-tests | done 1.1.0 |
| W9 | Real play test on the test save, save compat (old save, downgrade) | done 1.1.0 |
| W11 | Gossip (Muni: "can people think differently of you based on what others tell them", "and can that cause events too"): src/Gossip.cs | done 1.1.0 |
| W10 | README, changelog, Workshop description, release, reply NekoMilo | done 27/12/2026: 1.2.0 live on the Workshop, comment posted (answers NekoMilo) |

## 1.2.0 (Muni, 27/12/2026: "improve it much further")
| ID | Task | Status |
|----|------|--------|
| X1 | Gossip carries the deed (robbed Cyrus, helped Nadia...), judged by who hears it; effects and lines per deed | done 1.2.0 |
| X2 | "Ask" button at the counter: what's said about you, talk to X for me, who sells, what Security is up to | done 1.2.0 |
| X3 | Officer visit during an order: give your word, buy an exception, name someone | done 1.2.0 |
| X4 | Petition against an order: sign, refuse, tell Security; may be withdrawn | done 1.2.0 |
| X5 | People page: your name on the station in one line | done 1.2.0 |
| X6 | See in real play what 1.1.0 only simulated: avoid, rush, a day's notice, tips; other languages on screen | done 1.2.0 |
| X8 | Favours owed both ways (Muni: "and maybe favors about that"): src/Favours.cs | done 1.2.0 |
| X7 | 5 languages, self-tests, changelog, release | done 1.2.0 |

## 1.3.0: orders come from events, and set events off (Muni, 27/12/2026: "events cause them, and they cause events , you see")
- Cause: a station event, a Security status or something you did -> an order a day or two later that names it. Nothing
  happened: no order (after a long quiet, now and then a routine one that says so).
- Effect: when an order ends it leaves a station event, different if it held or was broken (your breaches count).
- Loop: that event can be the cause of the next order. src/OrderChain.cs

| ID | Task | Status |
|----|------|--------|
| Y1 | Causes: table, queue, timing, reasons on the slip and in the paper | done 1.3.0 |
| Y2 | Effects: 16 events (held / broken for each of 8 orders), switch in the settings | done 1.3.0 |
| Y3 | Ask: what order is coming and why | done 1.3.0 |
| Y4 | Simulation with events, self-tests | done 1.3.0 |
| Y5 | Real days on the test save, old save, downgrade | done 1.3.0 |
| Y6 | 5 languages, README, changelog, description, release | GitHub done; waiting for Muni's upload, then post the comment |
| Y7 | Seven of the game's own unused events (riot, strike, gang war, raids, aid, food drive) follow orders gone wrong | done 1.3.0 |
