"""
Model checks of the TerrainTileStore (VILLAGE LIFE, stage 29: merged terrain edits).
Mirrors the C# maths of TerrainEdit.Weight / PlateauWeight / PlanetEdits.ApplyHeight and of the new
per-area store (World/TerrainTileStore.cs):
  * the planet surface is split into tiles of an equal-angle cube-sphere grid (6 faces x 120 x 120 tiles,
    32 x 32 cells each, a cell is ~0.245 units, a tile ~7.9 units);
  * every tile keeps the edits that touch it, in the order they were made (exact, like before);
  * a flatten edit whose flat top covers the whole tile replaces the tile's height history by one constant
    (exact: lerp(h, T, 1) = T whatever came before);
  * when a tile holds more than MaxOps edits, the oldest are merged into the tile's grid: every grid point
    keeps the affine map h -> A*h + B (the exact composition of those edits) and the temperature / moisture
    sums; between grid points the maps are interpolated bilinearly.
Run: python3 terrain_tiles_model.py
"""
import numpy as np, math, time, random, sys

R = 600.0
TILE = 32            # cells per tile side
CELLS = 3840         # cells per cube face side
TPF = CELLS // TILE  # tiles per face side
CELL = (math.pi / 2) / CELLS
MAX_OPS, BAKE = 40, 24

AX = [(np.array([1.,0,0]),np.array([0,1.,0]),np.array([0,0,1.])),
      (np.array([-1.,0,0]),np.array([0,0,1.]),np.array([0,1.,0])),
      (np.array([0,1.,0]),np.array([0,0,1.]),np.array([1.,0,0])),
      (np.array([0,-1.,0]),np.array([1.,0,0]),np.array([0,0,1.])),
      (np.array([0,0,1.]),np.array([1.,0,0]),np.array([0,1.,0])),
      (np.array([0,0,-1.]),np.array([0,1.,0]),np.array([1.,0,0]))]
TAN = np.tan(-math.pi/4 + np.arange(CELLS+1)*CELL)

class Edit:
    def __init__(s, kind, c, radius, amount, inner=0.0):
        s.kind=kind; s.c=np.asarray(c,float)/np.linalg.norm(c); s.r=radius; s.a=amount; s.inner=inner
    def weight(s, d):
        rel=s.r/R; mind=max(-1.0001,1-0.5*rel*rel); inv=1/(rel*rel)
        dot=d@s.c; q=(2-2*dot)*inv
        return np.where((dot>mind)&(q<1),(1-q)**2,0.0)
    def pweight(s,d):
        w=s.weight(d); q=1-np.sqrt(w); t=np.sqrt(np.maximum(0,q))
        inner=s.inner if 0.05<s.inner<0.97 else 0.55
        x=np.clip((1-t)/(1-inner),0,1)
        return np.where(w>0, x*x*(3-2*x), 0.0)
    def flat_radius(s):
        return (s.inner if 0.05<s.inner<0.97 else 0.55)*s.r

def noise(d):
    p=d*R
    return 4+3*np.sin(p[...,0]/11.3)*np.cos(p[...,1]/9.1)+2*np.sin(p[...,2]/23.7+p[...,0]/31.0)+0.8*np.sin(p[...,1]/6.3)

def analytic(edits, d):
    h=noise(d).copy(); t=np.zeros(len(d))
    for e in edits:
        if e.kind==0:
            if e.a!=0: h=h+e.a*e.weight(d)
        elif e.kind==3:
            w=e.pweight(d); h=h+(e.a-h)*w
        elif e.kind==1: t=t+e.a*e.weight(d)
    return h,t

def face_of(d):
    m=int(np.argmax(np.abs(d))); return m*2+(0 if d[m]>0 else 1)

def tile_of(d):
    f=face_of(d); n,u,v=AX[f]; major=d@n
    fi=(math.atan((d@u)/major)+math.pi/4)/CELL; fj=(math.atan((d@v)/major)+math.pi/4)/CELL
    i0=min(CELLS-1,max(0,int(math.floor(fi)))); j0=min(CELLS-1,max(0,int(math.floor(fj))))
    return (f,i0//TILE,j0//TILE), fi, fj

def grid_dir(f,i,j):
    n,u,v=AX[f]; d=n+u*TAN[i]+v*TAN[j]; return d/np.linalg.norm(d)

class Tile:
    def __init__(s,key):
        s.key=key; s.A=None; s.B=None; s.T=None; s.const=None; s.ops=[]
        f,tx,ty=key
        i=np.arange(tx*TILE,tx*TILE+TILE+1); j=np.arange(ty*TILE,ty*TILE+TILE+1)
        n,u,v=AX[f]; d=n+u*TAN[i][:,None,None]+v*TAN[j][None,:,None]
        s.pts=d/np.linalg.norm(d,axis=-1,keepdims=True)
        s.corners=[grid_dir(f,a,b) for a in (tx*TILE,tx*TILE+TILE) for b in (ty*TILE,ty*TILE+TILE)]

class Store:
    def __init__(s): s.tiles={}; s.compactions=0; s.bakes=0
    def candidates(s,e):
        out=set(); c=e.c
        t1=np.cross(c,[0,1,0]); t1=t1/np.linalg.norm(t1) if np.linalg.norm(t1)>1e-3 else np.cross(c,[1,0,0]); t2=np.cross(c,t1)
        step=TILE*CELL*R*0.5; reach=e.r+0.5
        samples=[c]
        for k in range(1,int(math.ceil(reach/step))+1):
            rr=min(reach,k*step); n=max(6,int(math.ceil(2*math.pi*rr/step)))
            for m in range(n):
                a=2*math.pi*m/n; ang=rr/R
                samples.append(c*math.cos(ang)+(t1*math.cos(a)+t2*math.sin(a))*math.sin(ang))
        margin=TILE*CELL*1.5
        for p in samples:
            for f in range(6):
                n,u,v=AX[f]; major=p@n
                if major<0.5: continue
                aa=math.atan((p@u)/major); bb=math.atan((p@v)/major)
                if abs(aa)>math.pi/4+margin or abs(bb)>math.pi/4+margin: continue
                tx=int(min(TPF-1,max(0,(aa+math.pi/4)/CELL//TILE))); ty=int(min(TPF-1,max(0,(bb+math.pi/4)/CELL//TILE)))
                for dx in (-1,0,1):
                    for dy in (-1,0,1):
                        x,y=tx+dx,ty+dy
                        if 0<=x<TPF and 0<=y<TPF: out.add((f,x,y))
        # conservative filter: the cap reaches the tile
        res=[]
        cap=2*math.asin(min(1,e.r/(2*R)))+1e-4
        for key in out:
            f,x,y=key
            cen=grid_dir(f,x*TILE+TILE//2,y*TILE+TILE//2)
            circ=max(math.acos(min(1,cen@grid_dir(f,a,b))) for a in (x*TILE,x*TILE+TILE) for b in (y*TILE,y*TILE+TILE))
            if math.acos(min(1,cen@c))<=cap+circ: res.append(key)
        return res
    def add(s,e):
        for key in s.candidates(e):
            t=s.tiles.get(key)
            if t is None: t=s.tiles[key]=Tile(key)
            if e.kind==3 and all(np.linalg.norm(cc-e.c)*R <= e.flat_radius()-1e-3 for cc in t.corners):
                t.ops=[o for o in t.ops if o.kind not in (0,3)]   # exact: the flat top replaces the height history
                t.A=None; t.B=None; t.const=(0.0,e.a); s.compactions+=1
                continue
            t.ops.append(e)
            if len(t.ops)>MAX_OPS: s.bake(t,BAKE)
    def bake(s,t,n):
        old,t.ops=t.ops[:n],t.ops[n:]
        if t.A is None:
            ca,cb=t.const if t.const else (1.0,0.0)
            t.A=np.full(t.pts.shape[:2],ca); t.B=np.full(t.pts.shape[:2],cb); t.const=None
        for e in old:
            if e.kind==0: t.B+=e.a*e.weight(t.pts)
            elif e.kind==3: w=e.pweight(t.pts); t.A*=(1-w); t.B=t.B*(1-w)+e.a*w
            elif e.kind==1:
                if t.T is None: t.T=np.zeros(t.pts.shape[:2])
                t.T+=e.a*e.weight(t.pts)
        s.bakes+=1
    def eval(s,d):
        key,fi,fj=tile_of(d); base=float(noise(d[None])[0]); t=s.tiles.get(key)
        if t is None: return base,0.0
        f,tx,ty=key; i0=min(CELLS-1,max(0,int(math.floor(fi)))); j0=min(CELLS-1,max(0,int(math.floor(fj))))
        li,lj=i0-tx*TILE,j0-ty*TILE; u=fi-i0; v=fj-j0
        bil=lambda X: X[li,lj]*(1-u)*(1-v)+X[li+1,lj]*u*(1-v)+X[li,lj+1]*(1-u)*v+X[li+1,lj+1]*u*v
        if t.A is not None: h=bil(t.A)*base+bil(t.B)
        elif t.const: h=t.const[0]*base+t.const[1]
        else: h=base
        temp=bil(t.T) if t.T is not None else 0.0
        for e in t.ops:
            if e.kind==0: h+=e.a*float(e.weight(d[None])[0])
            elif e.kind==3: w=float(e.pweight(d[None])[0]); h+=(e.a-h)*w
            elif e.kind==1: temp+=e.a*float(e.weight(d[None])[0])
        return h,temp

def near(c,dist,rng):
    t1=np.cross(c,[0,1,0]); t1/=np.linalg.norm(t1); t2=np.cross(c,t1)
    a=rng.random()*2*math.pi; r=dist*math.sqrt(rng.random())/R
    p=c*math.cos(r)+(t1*math.cos(a)+t2*math.sin(a))*math.sin(r); return p/np.linalg.norm(p)

def scenario(n_strokes, seed=1):
    rng=random.Random(seed)
    centres=[np.array([1,1,0.02]),np.array([1,1,1.]),np.array([0.2,0.95,0.3])]   # a cube edge, a cube corner, open ground
    centres=[c/np.linalg.norm(c) for c in centres]
    edits=[]
    for ci,c in enumerate(centres):
        edits.append(Edit(3,c,54,6.0,24/54))                         # founding plateau: flat 24 + slope 30
        p=c.copy()
        for k in range(n_strokes):                                    # the plateau brush, three heights, one area
            p=near(p,3.5,rng)
            if SphericalDist(p,c)>45: p=c.copy()
            edits.append(Edit(3,p,18,[5.0,7.5,3.0][(3*k)//n_strokes],10/18))
            if k%40==0: edits.append(Edit(0,near(c,60,rng),16,rng.choice([5,-5])))
            if k%130==0: edits.append(Edit(0,near(c,60,rng),20,16))
            if k%90==0: edits.append(Edit(3,near(c,40,rng),15,4.0))
            if k%200==0: edits.append(Edit(1,near(c,40,rng),60,6.0))
        q=near(c,30,rng); bed=4.0
        for k in range(120):                                          # a river (narrow channel 1.3 below its banks)
            q=near(q,3.0,rng); bed-=0.01; edits.append(Edit(3,q,3.4,bed))
    return edits,centres

def SphericalDist(a,b): return math.acos(max(-1,min(1,a@b)))*R

def check(edits,centres,label,npts=4000,seed=7):
    st=Store(); t0=time.time()
    for e in edits: st.add(e)
    bt=time.time()-t0
    rng=random.Random(seed)
    pts=np.array([near(centres[i%len(centres)],90,rng) for i in range(npts)])
    ref_h,ref_t=analytic(edits,pts)
    got=np.array([st.eval(p) for p in pts]); err=np.abs(ref_h-got[:,0]); terr=np.abs(ref_t-got[:,1])
    exact=[]; baked=[]
    for k,p in enumerate(pts):
        key,_,_=tile_of(p); t=st.tiles.get(key)
        (baked if (t is not None and t.A is not None) else exact).append(err[k])
    ops=[len(t.ops) for t in st.tiles.values()]
    mem=sum((2+(1 if t.T is not None else 0))*(TILE+1)**2*4 for t in st.tiles.values() if t.A is not None)
    print(f"[{label}] edits {len(edits)}, tiles {len(st.tiles)} (merged {sum(1 for t in st.tiles.values() if t.A is not None)}, "
          f"flat-top compactions {st.compactions}), ops per tile max {max(ops)} / mean {np.mean(ops):.1f}, store build {bt:.1f}s (python)")
    print(f"   exact tiles: max |dh| {max(exact) if exact else 0:.2e} ({len(exact)} pts);  merged tiles: max {max(baked) if baked else 0:.3f}, "
          f"p99 {np.percentile(baked,99) if baked else 0:.4f}, mean {np.mean(baked) if baked else 0:.4f} ({len(baked)} pts);  temperature max {terr.max():.2e};  grid memory {mem/1e6:.2f} MB")
    return st, err, (max(exact) if exact else 0.0), (max(baked) if baked else 0.0)

if __name__=="__main__":
    ok=True
    # 1. the same edit order, little editing: everything stays exact
    e1,c1=scenario(30); st,err,ex,bk=check(e1,c1,"light editing")
    ok&= ex<1e-6 and bk<0.1
    # 2. heavy editing on one area: bounded edits per tile, small error only where history was merged
    e2,c2=scenario(1200); st,err,ex,bk=check(e2,c2,"heavy editing (3 areas x 1200 strokes)")
    ok&= ex<1e-6 and max(len(t.ops) for t in st.tiles.values())<=MAX_OPS and np.percentile(err,99)<0.05
    # 3. the old cap: more than 3000 edits keeps working
    print("   total edits", len(e2), "> 3000:", len(e2)>3000)
    # 4. seams and corners of the cube: a cap centred exactly on a cube corner is evaluated the same on all three faces
    c=np.array([1,1,1.])/math.sqrt(3); s=Store(); E=[Edit(3,c,20,9.0,0.4),Edit(0,c,12,3.0)]
    for e in E: s.add(e)
    rng=random.Random(3); P=np.array([near(c,22,rng) for _ in range(2000)])
    rh,_=analytic(E,P); g=np.array([s.eval(p)[0] for p in P]); 
    print(f"[cube corner] max |dh| {np.abs(rh-g).max():.2e}"); ok&=np.abs(rh-g).max()<1e-6
    print("MODEL CHECKS", "PASSED" if ok else "FAILED")
    sys.exit(0 if ok else 1)
