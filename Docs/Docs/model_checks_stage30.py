# Stage 30 model checks (Python, no Unity). Run: python model_checks_stage30.py
import math
ok=True
def check(name,cond):
    global ok; ok&=cond; print(('OK  ' if cond else 'FAIL'),name)

# 1. Settlement visibility loop after an erase (SettlementManager.Update)
class S:
    def __init__(s,i,erased=False): s.id=i; s.erased=erased; s.active=False
setts=[S(1),S(2,True),S(3),S(4)]
roots={1:'r1',3:'r3',4:'r4'}   # DoErase removed the root of 2
def old_loop():
    for s in setts:
        r=roots[s.id]          # KeyError for the erased one
        s.active=True
def new_loop():
    for s in setts:
        r=roots.get(s.id)
        if r is None: continue
        s.active=True
try: old_loop(); thrown=False
except KeyError: thrown=True
check('old loop throws and leaves settlements 3,4 hidden', thrown and not setts[2].active and not setts[3].active)
for s in setts: s.active=False
new_loop()
check('new loop shows every settlement after the erased one', setts[2].active and setts[3].active)

# 2. Cursor over water: the point is moved from the bed to the visible water surface
R=600.0; C=(0,0,0)
def sub(a,b): return tuple(x-y for x,y in zip(a,b))
def add(a,b): return tuple(x+y for x,y in zip(a,b))
def mul(a,k): return tuple(x*k for x in a)
def dot(a,b): return sum(x*y for x,y in zip(a,b))
def norm(a): l=math.sqrt(dot(a,a)); return mul(a,1/l)
origin=(0.0,R+60.0,-60.0); d=norm((0.0,-1.0,1.0))          # 45 deg camera
def hit_sphere(o,d,r):
    oc=sub(o,C); b=dot(oc,d); disc=b*b-(dot(oc,oc)-r*r)
    return -b-math.sqrt(disc)
t_bed=hit_sphere(origin,d,R-3.0)       # sea bed 3 units deep
t_surf=hit_sphere(origin,d,R)
p_bed=add(origin,mul(d,t_bed)); p_surf=add(origin,mul(d,t_surf))
ang=math.acos(max(-1,min(1,dot(norm(p_bed),norm(p_surf)))))*R
check('old point on the bed was %.2f units off the visible water point' % ang, ang>2.5)
check('new point lies on the water surface', abs(math.sqrt(dot(p_surf,p_surf))-R)<1e-6)

# 3. Cursor on a tree crown / person: old ray passed the trigger and hit the ground behind
# (cursor on a chest, 1 u high, the old point was 1 u behind: still inside the 1.5 u reach, so only head-high aims missed)
for h,reach,name in [(6.0,1.3,'tree crown 6 u'),(1.8,1.5,'person head 1.8 u'),(4.0,3.0,'house roof 4 u')]:
    behind=h/math.tan(math.radians(45))
    check('%s: old miss %.1f u > reach %.1f; new aim at its foot (0 u)' % (name,behind,reach), behind>reach)

# 4. AimTarget: valid only for the same direction and frame (+1)
def take(set_dir,set_frame,dir,frame): return frame-set_frame<=1 and sum((a-b)**2 for a,b in zip(norm(set_dir),norm(dir)))<1e-6
check('same click accepted', take((1,2,3),10,(1,2,3),10))
check('other direction rejected', not take((1,2,3),10,(1,2,3.1),10))
check('stale aim rejected', not take((1,2,3),10,(1,2,3),13))
print('ALL OK' if ok else 'SOME CHECKS FAILED')
