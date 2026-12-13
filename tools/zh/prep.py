# Mod text (Localization/en.csv) -> in/Z_NN.tsv chunks of "key<TAB>text" for the zh translation.
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'ptbr'))
from prep import mod_rows
rows = mod_rows()
os.makedirs(os.path.join(HERE, 'in'), exist_ok=True)
for f in os.listdir(os.path.join(HERE, 'in')):
    os.remove(os.path.join(HERE, 'in', f))
N = 250
for i in range(0, len(rows), N):
    with open(os.path.join(HERE, 'in', 'Z_%02d.tsv' % (i // N + 1)), 'w', encoding='utf-8') as f:
        for k, v in rows[i:i + N]:
            f.write(k + '\t' + v.replace('\\', '\\\\').replace('\n', '\\n').replace('\t', '\\t') + '\n')
print(len(rows), 'rows', (len(rows) + N - 1) // N, 'chunks')
