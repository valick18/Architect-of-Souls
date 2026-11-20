# Stage 30 model check: eaters at the storehouse. Run: python model_checks_stage30_eating.py
import math
ok=True
def check(name,cond):
    global ok; ok&=cond; print(('OK  ' if cond else 'FAIL'),name)
FOOT=3.4; WALL=FOOT+0.2
door=(FOOT+0.9,0.0)            # the door is 0.9 outside the wall, the store centre at (0,0)
def old_spot(i):
    r=1.8+(i%4)*0.6; a=i*2.399963
    return (door[0]+math.cos(a)*r, door[1]+math.sin(a)*r)
def new_spot(i,now,pop):
    seed=i*7+int(now/30); rings=max(2,min(10,1+pop//14)); r=1.4+(seed%rings)*0.8
    frac=((seed*0.6180339)%1+1)%1
    for k in range(6):
        ang=math.radians((frac*2-1)*75+k*37*(1 if k%2==0 else -1))
        p=(door[0]+math.cos(ang)*r, door[1]+math.sin(ang)*r)
        if math.hypot(*p)>FOOT+0.6: return p
    return door
inside_old=sum(1 for i in range(159) if math.hypot(*old_spot(i))<WALL)
check('old rule: %d of 159 villagers were sent INSIDE the storehouse walls (could never eat)' % inside_old, inside_old>0)
for now in (0,30,600,1200):
    inside=sum(1 for i in range(159) if math.hypot(*new_spot(i,now,159))<WALL)
    check('new rule at minute %d: %d of 159 spots inside the walls' % (now,inside), inside==0)
spots=set((round(new_spot(i,0,159)[0],1),round(new_spot(i,0,159)[1],1)) for i in range(159))
check('159 eaters get %d different spots (old rule: %d)' % (len(spots), len(set((round(old_spot(i)[0],1),round(old_spot(i)[1],1)) for i in range(159)))), len(spots)>=60)
print('ALL OK' if ok else 'SOME CHECKS FAILED')
