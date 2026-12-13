# Looks up how the game's own French tables say something: python3 term.py "Lower Levels" ["Display Case" ...]
# Prints game lines whose English contains the words, with the French (first 8 hits each).
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
en = json.load(open(os.path.join(HERE, '..', 'ptbr', 'game_en.json'), encoding='utf-8'))
fr = json.load(open(os.path.join(HERE, 'game_fr.json'), encoding='utf-8'))
pairs = []
for t, rows in en.items():
    f = dict((i, s) for i, s in fr.get(t[:-3] + '_fr', []))
    pairs += [(s, f.get(i, '')) for i, s in rows if s.strip()]
pairs.sort(key=lambda p: len(p[0]))
for q in sys.argv[1:]:
    print('==', q)
    for e, f in [p for p in pairs if q.lower() in p[0].lower()][:8]:
        print('  EN:', e.replace('\n', ' ')[:160]); print('  FR:', f.replace('\n', ' ')[:160])
