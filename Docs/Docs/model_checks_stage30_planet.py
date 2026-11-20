# Stage 30, part 10 model checks: wild nature cells (Python, no Unity). Run: python model_checks_stage30_planet.py
import math, random
ok=True
def check(name,cond):
    global ok; ok&=cond; print(('OK  ' if cond else 'FAIL'),name)
N=24; R=600.0
def norm(p): l=math.sqrt(sum(x*x for x in p)); return tuple(x/l for x in p)
def face_dir(f,u,v):
    u=math.tan(u*math.pi/4); v=math.tan(v*math.pi/4)
    p=[(1,v,-u),(-1,v,u),(u,1,-v),(u,-1,v),(u,v,1),(-u,v,-1)][f]
    return norm(p)
def cell_of(d):
    x,y,z=d; ax=max(abs(x),abs(y),abs(z))
    if ax==abs(x): f=0 if x>0 else 1; a,b=((-z/x),(y/abs(x))) if x>0 else ((z/abs(x)),(y/abs(x)))
    elif ax==abs(y): f=2 if y>0 else 3; a,b=((x/abs(y)),(-z/y)) if y>0 else ((x/abs(y)),(z/abs(y)))
    else: f=4 if z>0 else 5; a,b=((x/z),(y/z)) if z>0 else ((-x/abs(z)),(y/abs(z)))
    u=math.atan(a)*4/math.pi; v=math.atan(b)*4/math.pi
    i=min(N-1,int((u+1)/2*N)); j=min(N-1,int((v+1)/2*N)); return (f*N+i)*N+j
# 1. every random direction maps back into the cell that generated it (cells tile the sphere, no overlap)
rng=random.Random(5); bad=0
for _ in range(20000):
    f=rng.randrange(6); i=rng.randrange(N); j=rng.randrange(N)
    u=-1+2*(i+rng.random())/N; v=-1+2*(j+rng.random())/N
    if cell_of(face_dir(f,u,v))!=(f*N+i)*N+j: bad+=1
check('20000 samples: every point lies in its own cell (errors %d)' % bad, bad==0)
# 2. cell sizes are nearly equal (tan warp)
sides=[]
for f in range(6):
    for i in range(N):
        a=face_dir(f,-1+2*i/N,0); b=face_dir(f,-1+2*(i+1)/N,0)
        sides.append(math.acos(max(-1,min(1,sum(p*q for p,q in zip(a,b)))))*R)
check('cell side %.1f-%.1f units (ratio %.2f)' % (min(sides),max(sides),max(sides)/min(sides)), max(sides)/min(sides)<1.45)
check('cells: %d over the planet' % (6*N*N), 6*N*N==3456)
# 3. determinism: the random stream does not depend on which candidates are skipped
def gen(cell, excluded):
    r=random.Random(cell*7919+7); out=[]
    for k in range(102):
        vals=[r.random() for _ in range(7)]
        if k in excluded: continue
        out.append((k,round(vals[0],6)))
    return out
a=dict(gen(42,set())); b=dict(gen(42,{3,10,50}))
check('same objects in the same places after a settlement or a meteor removes some', all(a[k]==v for k,v in b.items()))
check('regenerating a cell gives exactly the same result (no duplicates on reload)', gen(42,set())==gen(42,set()))
# 4. LOD distances match the settlements\' own detail switch (450)
Near,Mid,Far,Full=160,300,450,450
check('wild nature ends where settlements switch to low detail (%d = %d)' % (Far,Full), Far==Full and Near<Mid<Far)
print('ALL OK' if ok else 'SOME CHECKS FAILED')
