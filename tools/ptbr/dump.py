# Dumps the game's English string tables to game_en.json (local only, not published).
# Needs UnityPy: python3 dump.py "<game>/Probably Stolen_Data/StreamingAssets/aa/StandaloneWindows64/localization-string-tables-english(en)_assets_all.bundle" game_en.json
import UnityPy, sys, json
env = UnityPy.load(sys.argv[1])
out = {}
for obj in env.objects:
    if obj.type.name != "MonoBehaviour": continue
    try: t = obj.read_typetree()
    except Exception as e: continue
    if "m_TableData" in t:
        name = t.get("m_Name","?")
        out[name] = [(d.get("m_Id"), d.get("m_Localized","")) for d in t["m_TableData"]]
json.dump(out, open(sys.argv[2],"w"), ensure_ascii=False)
n = sum(len(v) for v in out.values()); w = sum(len(s.split()) for v in out.values() for _,s in v)
print(len(out), "tables", n, "entries", w, "words")
for k,v in out.items(): print(" ", k, len(v))
