# Stage 30, owner's requests: cemetery, herd, gardens (Python models, no Unity). Run: python model_checks_stage30_village.py
import math
ok=True
def check(name,cond):
    global ok; ok&=cond; print(('OK  ' if cond else 'FAIL'),name)

# 1. Cemetery: fixed greatest radius, newest grave per place, every burial listed
MAX=11.0
def radius_for(n): return 6.2 if n<=12 else min(6.2+0.12*(n-12), 40.0)   # model of CemeteryView.RadiusFor (grows with graves)
def capacity(r): return 12+int(max(0.0,r-6.2)/0.12)
old_r=radius_for(151)
new_r=min(radius_for(151),MAX)
cap=capacity(new_r)
graves=[(slot,day) for day,slot in enumerate(range(150))]
top={}
for slot,day in graves:
    place=slot if slot<cap else slot%cap
    if place not in top or day>top[place][1]: top[place]=(slot,day)
check('old fence for 150 graves: radius %.1f (onto the houses)' % old_r, old_r>MAX)
check('new fence stays at %.1f, %d places drawn, 150 burials listed' % (new_r,len(top)), new_r<=MAX and len(top)==cap and len(graves)==150)
check('the newest burial is drawn on a reused place', top[149%cap][0]==149)

# 2. Herd: sale / slaughter keeps a breeding pair of each kind
herd=[('cow',True,30),('cow',False,20),('cow',True,10),('cow',False,5),('sheep',True,3),('sheep',False,4)]
def pick(h,keep):
    best=None;bs=-1e9
    for i,(k,m,age) in enumerate(h):
        same=sum(1 for o in h if o[0]==k); males=sum(1 for o in h if o[0]==k and o[1])
        if keep and (same<=2 or (m and males<=1) or ((not m) and same-males<=1)): continue
        s=age*0.01+(2 if m and males>1 else 0)
        if s>bs: bs=s;best=i
    return best
h=list(herd); out=[]
while True:
    i=pick(h,True)
    if i is None: break
    out.append(h.pop(i))
check('surplus taken %s, a pair of each kind left' % [o[0] for o in out], sorted(o[0] for o in h)==['cow','cow','sheep','sheep'])

# 3. Gardens: the old hourly clearing removed every plot of a fenced garden
foot=3.6; clear_r=foot*0.9+0.6
plots=[math.hypot(ix*1.6,iz*1.0) for iz in (-1,1) for ix in (-1,0,1)]
check('old rule: all %d plots (%.1f-%.1f u from the centre) inside the cleared %.2f u' % (len(plots),min(plots),max(plots),clear_r), all(p<clear_r for p in plots))
print('ALL OK' if ok else 'SOME CHECKS FAILED')
