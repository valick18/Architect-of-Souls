# Stage 30 model check: war campaigns in the save. Run: python model_checks_stage30_warbands.py
import json
ok=True
def check(name,cond):
    global ok; ok&=cond; print(('OK  ' if cond else 'FAIL'),name)
bands=[{"Id":3,"FromId":1,"ToId":2,"Phase":0,"Travelled":40.0,"Distance":120.0,"Members":[10,11,12],"Defenders":[]},
       {"Id":5,"FromId":2,"ToId":1,"Phase":1,"BattleMinutes":20.0,"Members":[20,21],"Defenders":[30,31,32]}]
villagers={10:1,11:1,12:1,20:2,21:2,30:1,31:1,32:9}
save=json.loads(json.dumps({"Warbands30":bands}))
restored=[]
for r in save["Warbands30"]:
    mem=[i for i in r["Members"] if villagers.get(i)==r["FromId"]]
    if not mem: continue
    d=[i for i in r["Defenders"] if i in villagers] if r["Phase"]==1 else []
    restored.append((r["Id"],r["Phase"],r.get("Travelled",0),mem,d))
check('both bands come back with their phase and progress', [(x[0],x[1],x[2]) for x in restored]==[(3,0,40.0),(5,1,0)])
check('warriors and defenders are the same people', restored[0][3]==[10,11,12] and restored[1][4]==[30,31,32])
old=json.loads('{"Villagers":[]}')
check('older save without Warbands30: nothing to restore, nobody stuck in a campaign', old.get("Warbands30") is None)
print('ALL OK' if ok else 'SOME CHECKS FAILED')
