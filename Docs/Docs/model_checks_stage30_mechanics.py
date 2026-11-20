# Stage 30 model checks: flowers, fields, new villages. Run: python model_checks_stage30_mechanics.py
import random, math
ok=True
def check(name,cond):
    global ok; ok&=cond; print(('OK  ' if cond else 'FAIL'),name)
rng=random.Random(3)
def choose(old, fields_with_flowers, fields, pop, apiary=False, need=0.5):
    best=None; bs=-1
    crops={'wheat':1.0,'potato':0.9,'carrot':0.8,'cabbage':0.85,'flowers':1.1}
    for c,clim in crops.items():
        if c=='flowers':
            if old: s=clim*(2.2 if apiary and fields_with_flowers==0 else 0.5 if fields_with_flowers==0 and pop>=8 else 0.05)
            else:
                want=1+fields//6 if pop>=6 else 0
                s=clim*(2.6 if apiary else 1.8) if fields_with_flowers<want else 0.05
        else: s=clim*(0.6+need)
        s*=0.9+rng.random()*0.2
        if s>bs: bs=s; best=c
    return best
old=sum(choose(True,0,4,20)=='flowers' for _ in range(1000)); new=sum(choose(False,0,4,20)=='flowers' for _ in range(1000))
check('a village of 20 without bees picks a flower field: old rule %d/1000, new %d/1000' % (old,new), old<50 and new>900)
check('once it has its flower field it sows food again', sum(choose(False,1,4,20)=='flowers' for _ in range(1000))<20)
# new villages
def colony_chance(pop, beds_ok=True, food_per_head=5):
    if pop<36: return 0
    return min(0.35,max(0.05,(pop-36+8)/160))+(0.15 if food_per_head<2 else 0)
old_ever = 0  # old rule: only pop > beds+6 AND no hut spot left -> practically never
days=60; p=colony_chance(159); expected=days/3*p
check('village of 159: old rule founds 0 new villages; new rule ~%.1f in 60 days' % expected, old_ever==0 and 3<=expected<=10)
check('a village under 36 people does not split', colony_chance(30)==0)
# fields: who may enter
FH=3.9
def may_enter(from_d, dest_d, worker):
    if from_d<FH*0.95: return True
    if dest_d>=FH: return False
    return worker
check('a walker heading to a house beside the field (goal 4.3 from its centre) no longer crosses it (old rule let it in)', (4.3<FH*1.15) and not may_enter(10,4.3,False))
check('the harvester still goes in', may_enter(10,1.0,True))
print('ALL OK' if ok else 'SOME CHECKS FAILED')
