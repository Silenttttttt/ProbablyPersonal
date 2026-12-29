# Simplified Chinese (zh) for the mod's own text

`prep.py` cuts `Localization/en.csv` into `in/Z_NN.tsv` (key, English); translations go in `out/Z_NN.tsv`
(key, Chinese); `assemble.py` writes `Localization/zh.csv`. The game itself already ships zh.

Rules
- Keep every `{0}`-style placeholder and every pronoun token. Chinese uses only `{They}`/`{they}`/`{them}`
  (他/她/他们) and `{their}`/`{theirs}` (他的/她的/他们的); drop `{are}`, `{is}`, `{were}`, `{s}`, `{They're}`
  (write 他/她 forms directly if needed: `{They're}` becomes `{They}`).
- Fragments are concatenated with names and numbers in code: keep a leading/trailing space only where the
  English has one and Chinese needs none, so usually drop them; never move text across the fragment boundary.
- Keep `\n`, `<color=...>`, `<size=...>`, `₵`, person names, and item names the game does not translate.
- Terms (from the game's own zh tables): Lower Levels 下层区, Upper Levels 上层区, Black Market 黑市,
  Security 治安部, Revolution 革命军, Cartel 卡特尔, Scavenger 拾荒客, Spacer 星际客, aug 改造体,
  Aug Scanner 改造体扫描仪, Credits 信用点, Appraiser Board 鉴定委员会, Trade Board 贸易委员会,
  Wild 王尔德, Oxymore 奥克西莫, Naloxgone 纳洛通, Dream Dust 梦尘, Basewater 基础水, Nutrifruit 营养果,
  station 空间站, shotgun 霰弹枪, Landlord 房东, rent 租金, reputation 声望, contraband 违禁品,
  inspection 检查 (the game uses 盘查 too), Mentor 导师, Business Permit 营业许可证, Information Dealer 情报贩子.
- `Localization/zh.csv` was revised by Max Rock (1.3.2). `out/ZZ_revised.tsv` holds that text and wins over the older
  files. `{their}`/`{theirs}` already end in 的: never write `{their}的`.
