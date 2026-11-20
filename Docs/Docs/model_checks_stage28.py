import random, math, collections
LEAVE=3
RULES28=False
# ---------- 1. demography: the rules of SettlementManager.Life (old kin ban vs stage 28) ----------
def sim(kin_ban, days=160, seed=1):
    global RULES28
    RULES28 = not kin_ban
    rng=random.Random(seed)
    P=[]; nid=[0]
    def new(sex,age,m=-1,f=-1,gen=1):
        nid[0]+=1; p=dict(id=nid[0],sex=sex,age=age,m=m,f=f,sp=-1,preg=-1.0,cool=0.0,alive=True,gen=gen,like=collections.defaultdict(float),home=-1,born=0)
        P.append(p); return p
    a=new('M',21); b=new('F',20); a['sp']=b['id']; b['sp']=a['id']
    homes={}   # home id -> residents ; a couple gets its own hut 2 days after the wedding
    hid=[1]; homes[1]=[a['id'],b['id']]; a['home']=b['home']=1
    pending=[]
    def related(x,y):
        if x['m']==y['id'] or x['f']==y['id'] or y['m']==x['id'] or y['f']==x['id']: return True
        if x['m']>=0 and x['m']==y['m']: return True
        if x['f']>=0 and x['f']==y['f']: return True
        return False
    byid=lambda i: next((p for p in P if p['id']==i),None)
    for hour in range(days*24):
        day=hour//24; dy=1/24
        for t,(c1,c2) in list(pending):
            if t<=hour:
                hid[0]+=1; homes[hid[0]]=[]
                for c in ((c1,) if c1 is c2 else (c1,c2)):
                    if c['home'] in homes and c['id'] in homes[c['home']]: homes[c['home']].remove(c['id'])
                    c['home']=hid[0]; homes[hid[0]].append(c['id'])
                pending.remove((t,(c1,c2)))
        alive=[p for p in P if p['alive']]
        for p in alive:
            p['age']+=dy
            if p['preg']>=0: p['preg']+=dy
            if p['cool']>0: p['cool']-=dy
            if p['age']>60 and rng.random()<0.02*((p['age']-60)/10)**2: p['alive']=False; continue
            if p['age']>82: p['alive']=False
        alive=[p for p in P if p['alive']]
        ids={p['id'] for p in alive}
        for p in alive:
            if p['sp']>=0 and p['sp'] not in ids: p['sp']=-1
        # courtship: hourly chance 0.12-0.27 for the best liked single of the other sex
        singles=[p for p in alive if p['sp']<0 and 16<=p['age']<=55]
        for p in singles:
            cands=[o for o in singles if o is not p and o['sex']!=p['sex'] and abs(o['age']-p['age'])<=15 and (not kin_ban or not related(p,o))]
            if not cands: continue
            o=max(cands,key=lambda o:p['like'][o['id']]-abs(o['age']-p['age'])*0.8-(25 if related(p,o) else 0))
            if rng.random()<0.12+0.15*min(1,p['like'][o['id']]/45):
                for x,y in ((p,o),(o,p)): x['like'][y['id']]+=8
                if p['like'][o['id']]>=45 and p['sp']<0 and o['sp']<0:
                    p['sp']=o['id']; o['sp']=p['id']; pending.append((hour+48,(p,o)))
        # conception and birth
        for w in alive:
            if w['sex']!='F': continue
            if w['preg']>=0.6:
                h=byid(w['sp']) if w['sp']>=0 else None
                sex=rng.choice('MF')
                if RULES28 and len(alive)<12:
                    un=[p for p in alive if p['sp']<0 and p['age']<=45]
                    bm=sum(1 for p in un if p['sex']=='M'); gf=len(un)-bm
                    if bm>=gf+2: sex='F'
                    elif gf>=bm+2: sex='M'
                c=new(sex,0.0,w['id'],h['id'] if h else -1,max(w['gen'],h['gen'] if h else 1)+1)
                c['home']=w['home']; homes.setdefault(w['home'],[]).append(c['id'])
                w['preg']=-1; w['cool']=1.0
                continue
            if w['sp']<0 or w['preg']>=0 or w['cool']>0 or not(16<=w['age']<=45): continue
            home=homes.get(w['home'],[])
            if sum(1 for i in home if i in ids)>=5 and not (RULES28 and len(alive)<8): continue
            if any(k['alive'] and k['m']==w['id'] and k['age']<1 for k in P): continue
            if rng.random()<0.05*1.4: w['preg']=0.0
        # Family.NeedsOwnHome: a grown-up child (AdultAge + LeaveHomeYears) builds a home of its own within ~2 days
        for p in alive:
            if p['sp']<0 and p['age']>=16+LEAVE and not p.get('moving') and p['home'] in homes and len([i for i in homes[p['home']] if i in ids])>1 and p['m']>=0:
                p['moving']=True; pending.append((hour+48,(p,p)))
    alive=[p for p in P if p['alive']]
    return len(alive), len(P), max(p['gen'] for p in P)
for rule,ban in (('old rule (kin ban)',True),('stage 28 (no ban)',False)):
    res=[sim(ban,seed=s) for s in range(1,21)]
    print('%-20s 20 worlds, 160 days: villages alive %d/20 | people alive (median) %d | generations (max) %d' % (rule, sum(1 for r in res if r[0]>0), sorted(r[0] for r in res)[10], max(r[2] for r in res)))

# ---------- 2. founding plateau: steepest slope of the new ground ----------
def smooth(x): x=max(0,min(1,x)); return x*x*(3-2*x)
for spread in (1,3,6,10,15,20):
    flat=24; slope=min(30,max(8,spread*3))
    dh=spread/2   # median target: half the spread to each side at most
    steep=max(abs(dh*(smooth((flat+slope-r)/slope)-smooth((flat+slope-r-0.1)/slope)))/0.1 for r in [flat+i*0.1 for i in range(int(slope*10))])
    print('spread %4.1f: flat r=%d, slope %4.1f -> steepest %.2f (%.0f deg)' % (spread,flat,slope,steep,math.degrees(math.atan(steep))))

# ---------- 3. pathfinder: a 2-unit footbridge over water, old 2x2 sampling vs per-cell ----------
def passable(per_cell, angle, cell=1.1, half=1.0, length=18):
    w=h=40; ox=oy=-22
    ca,sa=math.cos(angle),math.sin(angle)
    def water(x,y):
        t=x*ca+y*sa; d=abs(-x*sa+y*ca)
        on_bridge = 0<=t<=length and d<=half
        on_deck = math.hypot(x,y)<=3 or math.hypot(x-length*ca,y-length*sa)<=3
        return not (on_bridge or on_deck)
    blocked=[[False]*w for _ in range(h)]
    for y in range(0,h,2):
        for x in range(0,w,2):
            cx=ox+(x+0.5)*cell; cy=oy+(y+0.5)*cell
            if water(cx,cy):
                blocked[y][x]=True
                for dx,dy in ((1,0),(0,1),(1,1)):
                    if x+dx<w and y+dy<h:
                        if not per_cell or water(ox+(x+dx+0.5)*cell, oy+(y+dy+0.5)*cell): blocked[y+dy][x+dx]=True
    cell_of=lambda px,py:(int((px-ox)/cell),int((py-oy)/cell))
    s=cell_of(0,0); g=cell_of(length*ca,length*sa)
    q=[s]; seen={s}
    while q:
        cx,cy=q.pop()
        if (cx,cy)==g: return True
        for dx,dy in ((1,0),(-1,0),(0,1),(0,-1),(1,1),(-1,-1),(1,-1),(-1,1)):
            n=(cx+dx,cy+dy)
            if 0<=n[0]<w and 0<=n[1]<h and n not in seen and not blocked[n[1]][n[0]]:
                seen.add(n); q.append(n)
    return False
angles=[i*math.pi/36 for i in range(72)]
print('footbridge reachable (72 directions): old 2x2 sampling %d/72, stage 28 per-cell %d/72' % (sum(passable(False,a) for a in angles), sum(passable(True,a) for a in angles)))
