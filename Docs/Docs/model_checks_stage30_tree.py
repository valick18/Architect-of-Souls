# Stage 30, part 11 model check: the family chart never puts two cards on top of each other. Run: python model_checks_stage30_tree.py
import random
ok=True
def check(name,cond):
    global ok; ok&=cond; print(('OK  ' if cond else 'FAIL'),name)
CW,CH,GX,GY,UG=132.0,150.0,16.0,60.0,26.0
def make_family(seed):
    rng=random.Random(seed); nxt=[1]; unions={}; kids={}
    def person(): i=nxt[0]; nxt[0]+=1; unions[i]=[]; kids[i]={}; return i
    def grow(p,depth):
        if depth>=4: return
        for _ in range(rng.choice([0,1,1,2,3])):    # several partners
            q=person(); unions[p].append(q); unions[q].append(p)
            ch=[person() for _ in range(rng.choice([0,1,2,3]))]
            kids[p][q]=ch; kids[q][p]=ch
            for c in ch: grow(c,depth+1)
    root=person(); grow(root,0); return root,unions,kids
def layout(root,unions,kids,down=4):
    pos={}; memo={}
    def units(p): return [(q,kids[p].get(q,[])) for q in unions[p]]
    def measure(p,d):
        if (p,d) in memo: return memo[(p,d)]
        u=units(p); row=CW*(1+len(u))+GX*len(u); w=row
        if d<down:
            kw=0; first=True
            for q,ks in u:
                if not ks: continue
                if not first: kw+=UG
                first=False
                for i,k in enumerate(ks): kw+=measure(k,d+1)+(GX if i else 0)
            w=max(row,kw)
        memo[(p,d)]=w; return w
    def place(p,d,left,y):
        total=measure(p,d); u=units(p); row=CW*(1+len(u))+GX*len(u); x=left+(total-row)/2
        pos.setdefault(p,(x,y)); px=x+CW+GX
        for q,_ in u: pos.setdefault(q,(px,y)); px+=CW+GX
        if d>=down: return
        kw=0; first=True
        for q,ks in u:
            if not ks: continue
            if not first: kw+=UG
            first=False
            for i,k in enumerate(ks): kw+=measure(k,d+1)+(GX if i else 0)
        kx=left+(total-kw)/2; cy=y+CH+GY
        for q,ks in u:
            if not ks: continue
            for k in ks: w=measure(k,d+1); place(k,d+1,kx,cy); kx+=w+GX
            kx+=UG-GX
    place(root,0,0,0); return pos
worst=0
for seed in range(200):
    root,u,k=make_family(seed); pos=layout(root,u,k)
    rows={}
    for p,(x,y) in pos.items(): rows.setdefault(y,[]).append(x)
    for y,xs in rows.items():
        xs.sort()
        for a,b in zip(xs,xs[1:]):
            if b-a<CW-0.01: worst+=1
check('200 random families (up to 3 partners each, 4 generations): no overlapping cards (%d overlaps)' % worst, worst==0)
print('ALL OK' if ok else 'SOME CHECKS FAILED')
