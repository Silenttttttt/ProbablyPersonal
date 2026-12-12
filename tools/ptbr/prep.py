# Builds translation input chunks for pt-BR: mod text (Localization/en.csv, by key)
# and the game's own string tables (game_en.json, dumped from the en bundle).
import json, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
LOC = os.path.join(HERE, '..', '..', 'Localization')

def parse_csv_value(v):
    v = v.strip()
    if v.startswith('"') and v.endswith('"') and len(v) >= 2:
        v = v[1:-1].replace('""', '"')
    return v.replace('\\n', '\n')

def mod_rows():
    rows = []
    for l in open(os.path.join(LOC, 'en.csv'), encoding='utf-8'):
        l = l.rstrip('\n')
        if not l.strip() or l.lstrip().startswith('#') or ',' not in l:
            continue
        k, v = l.split(',', 1)
        rows.append((k.strip(), parse_csv_value(v)))
    return rows

def game_rows(tables):
    d = json.load(open(os.path.join(HERE, 'game_en.json'), encoding='utf-8'))
    rows = []
    for t in tables:
        for i, s in d[t + '_en']:
            if s.strip() and s.strip() != 'placeholder':
                rows.append(('%s:%d' % (t, i), s))
    return rows

def esc(s):
    return s.replace('\\', '\\\\').replace('\t', '\\t').replace('\r', '').replace('\n', '\\n')

def chunks(name, rows, words=2500):
    os.makedirs(os.path.join(HERE, 'in'), exist_ok=True)
    os.makedirs(os.path.join(HERE, 'out'), exist_ok=True)
    out, cur, n, i = [], [], 0, 1
    for r in rows:
        cur.append(r); n += len(r[1].split())
        if n >= words:
            out.append(cur); cur, n = [], 0
    if cur: out.append(cur)
    for j, c in enumerate(out, 1):
        with open(os.path.join(HERE, 'in', '%s_%02d.tsv' % (name, j)), 'w', encoding='utf-8') as f:
            for k, v in c:
                f.write(k + '\t' + esc(v) + '\n')
    print(name, len(rows), 'rows', len(out), 'chunks')

if __name__ == '__main__':
    chunks('A', mod_rows() + game_rows(['NetworkUpgrade', 'PerkTable', 'RepPerkTable']))
    chunks('B', game_rows(['Dialogue', 'PhoneDialogue', 'MainMenu', 'Tutorial', 'Hint', 'NewGame', 'Interactable', 'ClientName']))
    chunks('C', game_rows(['Mechanic', 'UI', 'Item']))
