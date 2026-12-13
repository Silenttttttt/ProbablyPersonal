# French (fr) translation guide (Probably Personal mod)

Cyberpunk shopkeeper sim on a space station: you run a pawn/junk shop in the poor Lower Levels and buy and
sell stolen goods. Gritty, informal street tone. The game itself already has an official French translation;
this is only the mod's text (keys `pp.xxxxxxxx`), and it must read like the game's own French: same terms,
same register. Customers usually say "vous" to the shopkeeper; rough characters and friends may say "tu".
Notices, the night report, tooltips and settings are neutral written French. Keep lines about as short as the
English (UI space is tight). French typography as the game uses it: « » quotes with non-breaking spaces,
space before ; : ! ? is fine but keep it consistent.

## File format
Input `in/X_NN.tsv`: `key<TAB>English`. Write `out/X_NN.tsv`: `key<TAB>Français`, same keys, same order,
one line per key. `\n` in the text is a literal two-character line break marker: keep the same number.
Never put a real tab or newline inside the text.

## Must keep exactly
- Placeholders: `{0}`, `{1}`, `{0:P0}`, `{count}` etc. Same set as the English.
- Rich-text tags: `<b>`, `</b>`, `<i>`, `<color=#CC4849>`, `</color>`, `<wave a=0.25>`, `<slide a=0.25>`,
  `<sprite name="c" tint=1 >`, `<u>` ... same tags, same count. Translate the words inside them.
- Leading and trailing spaces: many mod lines are FRAGMENTS joined in code (" paid ", "₵ at gunpoint.",
  " told Security what you sold {them}."). Keep the exact leading/trailing spaces and the edge punctuation,
  and make the fragment read naturally when joined with a name or number before/after it.
- `₵` currency symbol, numbers, `*emphasis*` asterisks.
- Proper names of people (Georgio, Joe Wild, Arthur Lafleur, Serpico, Lun...) and brands (Red Imp, ETERNAL).
  Translate titles and roles (see below).


- Person names stay as they are (Georgio, Joe Wild, Arthur Lafleur...). Translate titles/roles using the
  game's own French ("Security Officer" -> "Agent de sécurité", "The Landlord" -> "Le propriétaire").

## Pronoun tokens (mod lines only)
Only on lines whose English already has pronoun tokens (the code fills them by the person's gender;
unknown gender falls back to masculine). French may use ONLY:
- `{They}` / `{they}` -> Il / Elle, il / elle (subject)
- `{them}` -> lui / elle (stressed form, after a preposition: "avec {them}", "pour {them}", "chez {them}")
- `{Le}` / `{le}` -> Le / La, le / la (article or direct object: "{le} client", "vous {le} payez")
- `{un}` -> un / une
- `{e}` -> "" / "e" (feminine agreement: "content{e}", "arrivé{e}", "furieux" has no simple form: rephrase)
Possessives agree with the thing owned in French, so write son / sa / ses directly (no token).
Indirect object "him/her" (lui) is the same for both genders: write lui directly.
Never use {their} {theirs} {they're} {are} {is} {were} {s}. Dropping the pronoun or repeating the name is
often the most natural French.

## Glossary: ALWAYS take terms from the game's own French
Run `python3 term.py "English words"` (from this folder) to see how the game's French tables say a term,
before using any recurring game term. Already looked up:
Lower Levels = strates inférieures | Upper Levels = strates supérieures | Black Market = Marché noir
Security = Sécurité | Security Officer = Agent de sécurité | Revolution = Révolution | Credits = crédits (₵)
Scavenger / Scav = Fureteur / Fureteuse | Spacer = Stationaute | Aug Scanner = Détecteur d'Augs (aug = Aug)
Appraiser Board = comité d'estimation | Dream Dust = Poussière onirique | Basewater = Eau basique
Station = Station | Rent = loyer | Reputation = Réputation | Contraband = Contrebande
Business Permit = Licence commerciale | Display Case = Vitrine | Commissary = Intendance
Lower Level Citizen = Citoyen(ne) des strates inférieures | The Landlord = Le propriétaire
Shopkeeper = Commerçant | fence (selling stolen goods) = recel / receleur | Wanted = Avis de recherche
Clinic Volunteer = Bénévole de la clinique | Lower Level Parent = Parent des strates inférieures
Look up the rest yourself (Trade Board, Oxymore, Naloxgone, Mentor, Information Dealer, Wholesale,
Negotiation, Perk, Expedition, shotgun, Landlord as a person...). If a term is not in the game, coin one
and append it to the bottom of this glossary so the other translator uses it too.

Coined/confirmed while translating F_01-F_12:
Mentor's Note: X = Mot du mentor - X | the previous owner (signature) = l'ancien gérant | Deck 4 = pont 4
Nightly Report = Bilan nocturne | Information Dealer (the dealer) = vendeur d'infos | Trade Board = comité de commerce
Trade Board official = représentante du comité de commerce | Favor (Wild) = Faveur | Rustwater = eau-de-rouille
tab (credit) = ardoise | fake / knock-off = contrefaçon / copie | rat (snitch) = balance | waste barrel = tonneau
corridor shop = boutique du couloir | holding = détention | manslaughter = homicide involontaire | Dispatch = Central
Friends' price = Prix d'ami | Risk premium = Prime de risque | at cost = à prix coûtant | Kind price = Prix solidaire
"Not my problem" = « Pas mon problème » | Lab-Grade / Street-Cut (prefix) = Labo · / Rue · | wanted board = tableau des avis de recherche
Desperate Lover = Amoureux paniqué | Desperate Addict = Addict désespéré | Panicked Shopkeeper = Commerçant angoissé (game's own)
Reputation lines: "Lower Levels reputation up/down" = "Réputation des strates inférieures en hausse/en baisse"

## Work
Translate chunk by chunk, writing each output file fully (you can write it in two or three appends for
big chunks). After each chunk run `python3 check.py out/X_NN.tsv` from this folder and fix every problem
it reports before moving on. Do not edit `in/`, `check.py` or anything outside `out/`.
