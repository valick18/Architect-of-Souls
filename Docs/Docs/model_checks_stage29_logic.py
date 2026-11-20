"""Stage 29 logic model checks (same rules as the C# code): cemetery removal by a meteor, decks rebuilt from the
buildings, combat target selection with a baby in arms. Run: python3 model_checks_stage29_logic.py"""
import math, random, sys
ok = True
def check(name, cond, detail=""):
    global ok; ok &= bool(cond); print(("PASS " if cond else "FAIL ") + name + (f"  [{detail}]" if detail else ""))

# ---- 1. RemoveYard29: graves of yard k go, later yards shift down, inherited yard 0 is promoted
def remove_yard(s, k):
    lost = 0
    keep = []
    for g in s['graves']:
        if g['yard'] == k: lost += 0 if g['raised'] else 1; continue
        if g['yard'] > k: g['yard'] -= 1
        keep.append(g)
    s['graves'] = keep
    for c in s['corpses']:
        if c['plot'] and c['yard'] == k: c['plot'] = False
        elif c['plot'] and c['yard'] > k: c['yard'] -= 1
    if k == 0:
        if s['inherited']: s['own'] = s['inherited'].pop(0)
        else: s['own'] = None; s['inherited'] = []
    else: s['inherited'].pop(k - 1)
    return lost
s = {'own': 'A', 'inherited': ['B', 'C'], 'graves': [{'yard': y, 'raised': r, 'name': f'{y}{i}'} for y in (0, 1, 2) for i, r in enumerate((False, False, True))],
     'corpses': [{'plot': True, 'yard': 1}, {'plot': True, 'yard': 2}]}
lost = remove_yard(s, 1)
check("cemetery: middle yard removed, 2 graves lost (open grave not counted)", lost == 2 and s['inherited'] == ['C'])
check("cemetery: graves of the later yard keep their yard (index shifted)", all(g['yard'] in (0, 1) for g in s['graves']) and sum(1 for g in s['graves'] if g['name'].startswith('2')) == 3 and all(g['yard'] == 1 for g in s['graves'] if g['name'].startswith('2')))
check("cemetery: reserved plot in the destroyed yard released, the other shifted", s['corpses'][0]['plot'] is False and s['corpses'][1]['yard'] == 1)
lost0 = remove_yard(s, 0)
check("cemetery: own yard destroyed -> inherited one becomes the own", s['own'] == 'C' and s['inherited'] == [] and all(g['yard'] == 0 for g in s['graves']), f"lost {lost0}")
remove_yard(s, 0)
check("cemetery: last yard destroyed -> no cemetery, no graves (resurrection impossible)", s['own'] is None and s['graves'] == [])

# ---- 2. decks: rebuilt from the buildings (BuildWalkways): own deck + footbridge per house on the water, shared deck stays
def walkways(settlement):
    out = [('deck', 'square'), ('pier', 'shore')]
    for b in settlement['buildings']:
        if b['water']: out += [('deck', b['id']), ('bridge', b['id'])]
    return out
v = {'buildings': [{'id': 1, 'water': True}, {'id': 2, 'water': True}, {'id': 3, 'water': False}]}
before = walkways(v); v['buildings'] = [b for b in v['buildings'] if b['id'] != 1]; after = walkways(v)
check("decks: the demolished house loses its deck and footbridge", ('deck', 1) not in after and ('bridge', 1) not in after)
check("decks: the other house and the shared deck / pier stay", ('deck', 2) in after and ('deck', 'square') in after and ('pier', 'shore') in after)
v['buildings'] = []; last = walkways(v)
check("decks: after the last house only the village's own deck and pier remain (they carry the fire)", last == [('deck', 'square'), ('pier', 'shore')])

# ---- 3. combat target: the baby has its carrier's position; old rule picked it on ties / by stickiness
rng = random.Random(4); old_baby = new_baby = 0
for trial in range(2000):
    mother = (rng.uniform(-1, 1), rng.uniform(-1, 1)); baby = mother
    people = [('baby', baby, True), ('mother', mother, False)] if rng.random() < 0.5 else [('mother', mother, False), ('baby', baby, True)]
    me = (mother[0] + rng.uniform(-1, 1), mother[1] + rng.uniform(-1, 1))
    prev = 'baby' if rng.random() < 0.3 else None   # the baby was the target a moment ago (TargetStick)
    def pick(skip_arms):
        best, who = 1e9, None
        for name, pos, inarms in people:
            if skip_arms and inarms: continue
            d = math.dist(me, pos) - (0.9 if name == prev else 0)
            if d < best: best, who = d, name
        return who
    old_baby += pick(False) == 'baby'; new_baby += pick(True) == 'baby'
check("combat: old rule sent blows to the baby in arms", old_baby > 0, f"{old_baby} of 2000")
check("combat: new rule: the blow always goes to the carrier", new_baby == 0)
print("LOGIC MODEL CHECKS", "PASSED" if ok else "FAILED"); sys.exit(0 if ok else 1)
