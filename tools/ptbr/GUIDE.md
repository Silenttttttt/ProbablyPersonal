# pt-BR translation guide (Probably Stolen + Probably Personal mod)

Cyberpunk shopkeeper sim on a space station. Gritty, informal, street tone. Brazilian Portuguese
as a Brazilian player would expect from a good official localization: natural, not literal, not Portugal.
Customers talk to the shopkeeper (the player) with "você". Keep it as short as the English (UI space).

## File format
Input `in/X_NN.tsv`: `key<TAB>English`. Write `out/X_NN.tsv`: `key<TAB>Português`, same keys, same order,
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
  Translate titles/roles in names: "The Landlord" -> "O Senhorio", "Security Officer" -> "Oficial da Segurança",
  "Lower Level Citizen" -> "Cidadão dos Níveis Inferiores", "Officer Lun" -> "Oficial Lun".

## Pronoun tokens (mod lines only)
English mod lines use {they} {them} {their} {They} {they're} {are} {is} {were} {s}, filled in by the
character's gender. In Portuguese you may ONLY use these tokens:
- `{they}` / `{They}` -> ele / ela (Ele / Ela)
- `{them}` -> ele / ela (use after a preposition: "para {them}", "com {them}", "contra {them}")
- `{their}` -> dele / dela (put it after the noun: "o dinheiro {their}")
- `{o}` -> o / a (gender ending or article: "assustad{o}", "{o} cliente")  `{O}` -> O / A
- `{um}` -> um / uma
Never use {they're} {are} {is} {were} {s} in Portuguese (rewrite: "{they} está", or no pronoun at all).
Dropping the pronoun is often the most natural Portuguese ("Pagou." instead of "{They} paid.").
The game's own lines (keys like `Dialogue:123`) have no such tokens.

## Glossary (use consistently)
Credits = créditos (₵) | Security = Segurança | Lower Levels = Níveis Inferiores | Upper Levels = Níveis Superiores
Black Market = Mercado Negro | Revolution = Revolução | Cartel = Cartel | Station = Estação | Deck = Deck
Shopkeeper = lojista | store/shop = loja | customer = cliente | counter = balcão | Display Case = Vitrine
Shutter = porta de enrolar | Storage = Depósito | Bay = Baia | Reputation = Reputação | Perk = Vantagem
Contraband = contrabando | stolen = roubado | fence/fencing = receptação (fence person: receptador)
trafficking = tráfico | Appraisal = Avaliação | Wholesale = Atacado | Negotiation = Negociação
Landlord = Senhorio | Rent = aluguel | Aug / Augment = Aug / Aumento (aug person: "aug", "aumentado")
Scav = Scav (catador) | Spacer = Espacial | Commissary = Comissariado | Expedition = Expedição
Smuggler's stash = esconderijo de contrabandista | Wild's network = rede do Wild | favor = favor
Gutterflow, Rustwater = keep the names (water lines) | tab (debt) = fiado / conta | debt = dívida
hold-up / hold someone up = assalto / render alguém | shotgun = escopeta | grudge = rancor
news / newspaper = notícias / jornal | slip = recibo | file (Security file) = ficha | gossip = fofoca

## Work
Translate chunk by chunk, writing each output file fully (you can write it in two or three appends for
big chunks). After each chunk run `python3 check.py out/X_NN.tsv` from this folder and fix every problem
it reports before moving on. Do not edit `in/`, `check.py` or anything outside `out/`.
