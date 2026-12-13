# Korean (ko) translation guide (Probably Stolen + Probably Personal mod)

Cyberpunk shopkeeper sim on a space station: you run a pawn/junk shop in the poor Lower Levels and buy and
sell stolen goods. Gritty, informal street tone. Write Korean the way a good official Korean localization of
an indie game reads: natural, not literal, never translationese. The game itself ships NO Korean, so this
covers both the game's own text (keys like `Dialogue:123`, `Item:45`, `UI:7`) and the mod's text (keys
`pp.xxxxxxxx`). Keep lines about as short as the English (UI space is tight, item names especially).

Speech levels: customers talking to the shopkeeper use polite 해요체 by default; rough characters (thugs,
gang members, angry or drunk people, Joe Wild, scavs) may use 반말; officials, the Appraiser Board, Security
officers speaking formally may use 합쇼체. Notices, the night report, tooltips, menus and UI text are
neutral written Korean (~다 / noun endings for log lines, ~하세요 / ~합니다 for instructions and buttons;
short button labels are plain nouns or verbs like 확인, 취소, 판매). Keep one speaker consistent inside a line.

## File format
Input `in/X_NN.tsv`: `key<TAB>English`. Write `out/X_NN.tsv`: `key<TAB>한국어`, same keys, same order,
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


Korean-specific notes for the "must keep" rules above:
- Person names stay in Latin letters (Georgio, Joe Wild, Arthur Lafleur, Serpico, Lun): the mod makes
  hundreds of people at runtime with Latin-letter names, so every name must look the same. Translate roles
  and titles ("The Landlord" -> "집주인", "Security Officer" -> "보안 요원", "Officer Lun" -> "Lun 요원").
- Particles after a name or a number: the final consonant is unknown, so use the double forms Korean games
  use: 이(가), 은(는), 을(를), 과(와), (으)로; or reshape ("{0} 씨가", "손님 {0}"). This matters most for
  fragments that start right after a name (English text beginning with a space, like " paid you back.").
- `₵` stays; amounts: "50₵" stays as written.
- Fragments joined in code: keep the leading/trailing spaces exactly like the English; Korean word order
  differs, so make each fragment read correctly in the position it sits (look at neighbouring keys: they
  are usually consecutive pieces of one sentence) without moving words between fragments.

## Pronoun tokens (mod lines only)
Only on lines whose English already has pronoun tokens. Korean may use ONLY: `{they}` `{They}` `{them}`
(all become 그 / 그녀, both end in a vowel so write the vowel-form particle after them: {they}는, {they}가,
{them}를, {them}에게), `{their}` (그의 / 그녀의), `{theirs}` (그의 것 / 그녀의 것). Never use {they're} {are}
{is} {were} {s}. Usually the most natural Korean drops the pronoun altogether or repeats the name/role; do
that whenever you can. The game's own lines (Dialogue:, Item: ...) have no tokens.

## Glossary (the game has no Korean; these are THE terms, use them everywhere)
Credits 크레딧 (₵) | Security 보안국 | Security Officer 보안 요원 | Lower Levels 하층 구역 | Upper Levels 상층 구역
Lower Level Citizen 하층 주민 | Black Market 암시장 | Revolution 혁명군 | Cartel 카르텔 | Station 정거장
Scavenger / Scav 고물상 (person: 고물꾼) | Spacer 우주인 | aug / augmented person 증강인 | augment (implant) 증강 장치
Aug Scanner 증강 스캐너 | Appraiser Board 감정 위원회 | Trade Board 무역 위원회 | Appraisal 감정 | appraiser 감정사
Shopkeeper 상점 주인 | shop 가게 | customer 손님 | counter 카운터 | Display Case 진열장 | Storage 창고 | Shutter 셔터
Reputation 평판 | Perk 특전 | Rank 등급 | Trust 신뢰 | Contraband 밀수품 | stolen 장물 / 훔친 | fence (verb) 장물을 넘기다
fence (person) 장물아비 | Wholesale 도매 | Negotiation 흥정 | Landlord 집주인 | Rent 집세 | debt 빚 | tab (debt) 외상
Commissary 보급소 | Expedition 원정 | Business Permit 영업 허가증 | Information Dealer 정보상 | Mentor 멘토
Wild's network Wild의 네트워크 | Oxymore 옥시모어 | Naloxgone 날록스곤 | Dream Dust 드림 더스트
Basewater 베이스워터 | Nutrifruit 뉴트리프루트 | Gutterflow, Rustwater: transliterate (거터플로, 러스트워터)
Medkit 구급 키트 | shotgun 산탄총 | hold-up 강도질 / 총을 들이대다 | grudge 원한 | news / newspaper 뉴스 / 신문
gossip 소문 | Clinic Volunteer 진료소 자원봉사자 | Lower Level Parent 하층 부모 | overdose 과다 복용
Brands (Red Imp, ETERNAL) stay in Latin letters.
If you must coin a new recurring term, add it to the bottom of this glossary (append only) so the others
use it too.
Favor (Wild's currency) 호의 | Favors (tab) 부탁 | Junker 폐품업자 | Ruined Machine 파손된 기계
Current Converter 전류 변환기 | Underground Exchange 지하 거래소 | Dr. Jackson Jackson 박사 | Insurance 보험
"Not my problem" (shopkeeper quote) "내 알 바 아니에요" | "I'll see what I can do" "어떻게든 해 볼게요"
Mod fragments starting with a space right after a name: " 씨는 / 씨가 / 씨에게"
Heat (stolen) 위험도 | Hemingway Cigarettes 헤밍웨이 담배 | Ribwich 립위치 | Pure Water 순수한 물
Wild's Fixers Wild의 해결사들 | Hypertech 하이퍼테크 | Immunivax 이뮤니백스 | Sentinel Collapse 센티널 붕괴 | Inspection 단속

Purity: Lab Pure 연구소 순수 | Pharma Grade 제약 등급 | Near Pharma 준제약 등급 | Street Standard 길거리 표준 | Junk grade 쓰레기 등급
Ghostwater 고스트워터 | High Quality Water 고품질 물 | Hypertech 하이퍼테크 | Republic 공화국 | Liquid Luck 리퀴드 럭
Dumping Ground 쓰레기 매립지 | Nightly Service 야간 서비스 | Clientele Interface 고객층 인터페이스 | Negotiation Counter 흥정 카운터
Crackdown 단속 | Dispatch (Security) 상황실 | Requisition Officer 징발 담당관 | Trade Board official 무역 위원회 공무원
Mod: gave/sold inserted as adnominal 거저 준 / 판; aid fallback "They" = 그 (+ " 손님"); " days" = " 일"; " for " = " — "

Items: Meal/Dream/Nightmare Cap 밀캡/드림캡/나이트메어캡 | Kotton 코튼 | Hydroreed 하이드로리드 | Fillerweed 필러위드 | BloomBerry 블룸베리
Chem Finisher 화학 마감기 | Evaporator 증발기 | (Cryptographic) Desequencer (암호) 디시퀀서 | Hydroponic System 수경 시스템 | Storage Bay 보관함
AP 철갑 | Non-Lethal 비살상 | Projectiles 탄두 | Casings/Hulls 탄피 | Ammo Reloading Press 탄약 재장전 프레스 | "3D Printer Chip (x{0} X)" -> "3D 프린터 칩 (X x{0})"
Gun brands stay Latin + Korean type: Peacemaker 중기관단총, Lancewell 리볼버 | Module Impact 모듈 효과 (효율/성능/품질)

## Work
Translate chunk by chunk, writing each output file fully (you can write it in two or three appends for
big chunks). After each chunk run `python3 check.py out/X_NN.tsv` from this folder and fix every problem
it reports before moving on. Do not edit `in/`, `check.py` or anything outside `out/`.
