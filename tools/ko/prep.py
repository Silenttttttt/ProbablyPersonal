# Builds the Korean chunks: the mod's text and the game's own tables (the game ships ko empty).
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'ptbr'))
import prep
A = prep.mod_rows() + prep.game_rows(['NetworkUpgrade', 'PerkTable', 'RepPerkTable'])
B = prep.game_rows(['Dialogue', 'PhoneDialogue', 'MainMenu', 'Tutorial', 'Hint', 'NewGame', 'Interactable', 'ClientName'])
C = prep.game_rows(['Mechanic', 'UI', 'Item'])
prep.HERE = HERE
for f in os.listdir(os.path.join(HERE, 'in')) if os.path.isdir(os.path.join(HERE, 'in')) else []:
    os.remove(os.path.join(HERE, 'in', f))
prep.chunks('A', A); prep.chunks('B', B); prep.chunks('C', C)
