# Stage 30, part 2 model checks (Python, no Unity): animals, paving, faith, knowledge. Run: python model_checks_stage30_world.py
import random
ok=True
def check(name,cond):
    global ok; ok&=cond; print(('OK  ' if cond else 'FAIL'),name)

# 1. A pack of 6 wolves raids a village of 15 (rules only: who may still be attacked)
def raid(new, pack=6, people=15, seed=1):
    rng=random.Random(seed); victims=0; wolves=[{'tried':0,'kills':0,'gone':False} for _ in range(pack)]
    for minute in range(0,240,5):                     # RaidUntil = 240 game minutes
        for w in wolves:
            if w['gone'] or people-victims<=0: continue
            if new:
                alive=sum(1 for o in wolves if not o['gone']); vic=sum(o['kills'] for o in wolves)
                if alive*2<pack or vic>=max(1,(pack+2)//3): w['gone']=True; continue   # PackBroken30
                if w['tried']>=2: w['gone']=True; continue                              # MaxTargets30
            if rng.random()<0.25:                     # reaches and kills its victim
                victims+=1; w['kills']+=1
                if new: w['gone']=True                # one victim, then Retreat30
            elif new and rng.random()<0.3: w['tried']+=1   # lost the target, picks another
    return victims
old=max(raid(False,seed=s) for s in range(20)); new=max(raid(True,seed=s) for s in range(20))
check('old rules: a 6-wolf pack could kill %d of 15' % old, old>=10)
check('new rules: at most %d of 15 die (pack leaves after a third of its size)' % new, new<=3)

# 2. Defenders: 3 fighters within 8 u drive a wolf off, 4 a bear; a wounded one gives way to one fewer
def need(kind,wounded): n={'bear':4,'wolf':3}.get(kind,2); return max(1,n-(1 if wounded else 0))
check('wolf: 3 defenders, bear: 4, wounded bear: 3', need('wolf',False)==3 and need('bear',False)==4 and need('bear',True)==3)

# 3. Paving never shrinks with the population
level=0; kept=0.0
for pop,houses_r in [(3,8),(8,12),(16,15),(30,20),(12,14),(4,9),(1,6)]:
    want=1 if pop>=2 else 0
    if pop>=7: want=2
    if pop>=14: want=3
    level=max(level,want); kept=max(kept,houses_r)
check('level 3 and radius 20 kept after the village fell from 30 to 1 person', level==3 and kept==20)

# 4. Faith capacity grows with the civilization and accumulated faith is never cut
def cap(pop,techs,shrines):
    c=100+min(pop,50)*6+min(max(pop-50,0),100)*3+min(max(pop-150,0),200)
    return min(2000,c+techs*12+min(shrines,10)*25)
c=0; faith=0
for pop,techs,sh in [(2,0,0),(20,3,0),(60,10,1),(40,12,2),(10,12,2)]:
    c=max(100,max(c,cap(pop,techs,sh)))
    faith=min(max(c,faith),faith+500)
check('capacity %d after growth and loss (old fixed cap 400)' % c, c>400)
check('faith kept when the population drops', faith==c)

# 5. Knowledge of two migrant groups merges without duplicates; adoption keeps prerequisites first
A={1,2,3}; Bg={2,4}; village=set()
for carried in (A,Bg): village|=carried
check('two groups give the union {1,2,3,4}', village=={1,2,3,4})
req={4:{2},5:{4}}; tier={1:0,2:0,3:1,4:1,5:2}
known={1}; offered={2,4,5}; order=[]
while True:
    cand=[t for t in offered-known if req.get(t,set())<=known]
    if not cand: break
    t=min(cand,key=lambda x:tier[x]); known.add(t); order.append(t)
check('adoption order %s respects prerequisites' % order, order==[2,4,5])
print('ALL OK' if ok else 'SOME CHECKS FAILED')
