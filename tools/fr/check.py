# Validates translated chunks: python3 check.py out/A_01.tsv [...]  (or no args: all)
import glob, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__))
PRON_EN = {'{they}', '{They}', '{them}', '{their}', '{they\'re}', '{They\'re}', '{are}', '{is}', '{were}', '{s}', '{theirs}'}
PRON_PT = {'{they}', '{They}', '{them}', '{le}', '{Le}', '{un}', '{e}'}
PH = re.compile(r'\{[^{}\s]*\}')
TAG = re.compile(r'<[^<>]*>')

def load(p):
    rows = []
    for n, l in enumerate(open(p, encoding='utf-8', newline='').read().split('\n'), 1):
        l = l.rstrip('\n')
        if not l:
            continue
        if '\t' not in l:
            rows.append((None, l, n)); continue
        k, v = l.split('\t', 1)
        rows.append((k, v, n))
    return rows

def check(outp):
    inp = os.path.join(HERE, 'in', os.path.basename(outp))
    src, dst = load(inp), load(outp)
    errs = []
    sk = [k for k, _, _ in src]
    dmap = {}
    for k, v, n in dst:
        if k is None:
            errs.append('line %d: no tab' % n); continue
        if k in dmap:
            errs.append('line %d: duplicate key %s' % (n, k))
        dmap[k] = (v, n)
    for k in set(dmap) - set(sk):
        errs.append('unknown key %s (line %d)' % (k, dmap[k][1]))
    for k, en, _ in src:
        if k not in dmap:
            errs.append('missing %s' % k); continue
        pt, n = dmap[k]
        if not pt.strip():
            errs.append('line %d %s: empty' % (n, k)); continue
        if '\t' in pt:
            errs.append('line %d %s: tab inside text' % (n, k))
        pe = sorted(p for p in PH.findall(en) if p not in PRON_EN)
        pp = sorted(p for p in PH.findall(pt) if p not in PRON_PT)
        if pe != pp:
            errs.append('line %d %s: placeholders %s vs %s' % (n, k, pe, pp))
        bad = [p for p in PH.findall(pt) if p in PRON_EN - PRON_PT]
        if bad:
            errs.append('line %d %s: English-only pronoun token %s' % (n, k, bad))
        if sorted(TAG.findall(en)) != sorted(TAG.findall(pt)):
            errs.append('line %d %s: tags differ %s vs %s' % (n, k, TAG.findall(en), TAG.findall(pt)))
        if en[:len(en) - len(en.lstrip())] != pt[:len(pt) - len(pt.lstrip())] or en[len(en.rstrip()):] != pt[len(pt.rstrip()):]:
            errs.append('line %d %s: leading/trailing spaces differ' % (n, k))
        if en.count('\\n') != pt.count('\\n'):
            errs.append('line %d %s: \\n count %d vs %d' % (n, k, en.count('\\n'), pt.count('\\n')))
    return errs

files = sys.argv[1:] or sorted(glob.glob(os.path.join(HERE, 'out', '*.tsv')))
bad = 0
for f in files:
    e = check(f)
    print('%s: %s' % (os.path.basename(f), 'OK' if not e else '%d problems' % len(e)))
    for x in e[:40]:
        print('   ', x)
    bad += len(e)
sys.exit(1 if bad else 0)
