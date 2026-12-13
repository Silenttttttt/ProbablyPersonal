# Builds the French chunks: only the mod's text (the game has its own French).
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'ptbr'))
import prep
A = prep.mod_rows()
prep.HERE = HERE
for f in os.listdir(os.path.join(HERE, 'in')) if os.path.isdir(os.path.join(HERE, 'in')) else []:
    os.remove(os.path.join(HERE, 'in', f))
prep.chunks('F', A, words=2000)
