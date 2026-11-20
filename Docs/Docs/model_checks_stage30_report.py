# Stage 30 model checks for the bug report of day 98. Run: python model_checks_stage30_report.py
import random
ok=True
def check(n,c):
    global ok; ok&=c; print(('OK  ' if c else 'FAIL'),n)
# homes: a family owning two homes
def assign(homes, members, head, old):
    moves=0
    owned=[h for h in homes if homes[h]==head]
    if not old:
        keep=members[head] if members[head] in owned else owned[0]
        for h in owned:
            if h!=keep: homes[h]=-1
        owned=[keep]
    for h in owned:
        for m in members:
            if members[m]==h: continue
            if m==head and members[m] in owned: continue
            if not old and homes.get(members[m])==head: continue
            members[m]=h; moves+=1
    return moves
for old in (True,False):
    homes={1:'A',2:'A'}; members={'A':1,'B':1,'C':2}
    total=sum(assign(homes,members,'A',old) for _ in range(50))
    if old: old_moves=total
    else: new_moves=total
check('family with two homes: old rule %d moves in 50 calls, new %d' % (old_moves,new_moves), old_moves>=50 and new_moves<=2)
# trades
def trades(adults, food_per, wood):
    food=round(adults*(0.42 if food_per<4 else 0.3 if food_per<10 else 0.22))
    w=max(1,round(adults*(0.22 if wood<30 else 0.14)))
    return food+w
check('137 people (97 grown-ups, food 14/head, wood 3): about %d get food or wood trades instead of 0' % trades(97,14,3), trades(97,14,3)>=40)
print('ALL OK' if ok else 'SOME CHECKS FAILED')
