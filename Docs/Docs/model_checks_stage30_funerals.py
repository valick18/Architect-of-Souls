# Stage 30 model check: a funeral under way across a reload. Run: python model_checks_stage30_funerals.py
ok=True
def check(name,cond):
    global ok; ok&=cond; print(('OK  ' if cond else 'FAIL'),name)
def resume(c, alive):
    able=lambda i: i>0 and i in alive
    if c['DiggerId']>=0 and not able(c['DiggerId']): c['DiggerId']=-1
    if c['CarrierId']<0: c.update(Phase=0,Helpers=None,Mourners=None); return True
    if not able(c['CarrierId']): c['CarrierId']=-1; return False
    c['Helpers']=[h for h in (c['Helpers'] or []) if able(h)]
    c['Mourners']=[m for m in (c['Mourners'] or []) if m in alive]
    return True
c=dict(CarrierId=5,Phase=2,PhaseMinutes=20,Helpers=[6,7],Mourners=[8,9],DiggerId=4,DugMinutes=75)
check('burial in progress resumes with the same people', resume(c,{4,5,6,7,8,9}) and c['Phase']==2 and c['Helpers']==[6,7] and c['DugMinutes']==75)
c=dict(CarrierId=5,Phase=1,PhaseMinutes=0,Helpers=[6],Mourners=[8],DiggerId=-1,DugMinutes=30)
check('bearer died meanwhile: the funeral starts again, the dug part of the grave is kept', (not resume(c,{6,8})) and c['DugMinutes']==30)
old=dict(CarrierId=0,Phase=0,PhaseMinutes=0,Helpers=None,Mourners=None,DiggerId=0,DugMinutes=0)
check('older save (fields absent = 0): treated as a waiting body, nobody stuck as undertaker', not resume(old,{1,2,3}) and old['DiggerId']==-1)
print('ALL OK' if ok else 'SOME CHECKS FAILED')
