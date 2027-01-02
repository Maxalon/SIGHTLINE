import sys; sys.path.insert(0,'/tmp/claude-0/s/753338524553/scratchpad/walks92'); from walk import *
def camps(ts):
    c={}
    for t in ts.split('+'):
        for x in json.load(open(O+t+'.json'))['campaigns']: c[x['slot']]=x
    return c
def pair(a,b):
    A,B=camps(a),camps(b); k=sorted(set(A)&set(B)); n=len(k); d=[B[s]['win']-A[s]['win'] for s in k]; m=sum(d)/n; e=1.96*math.sqrt(sum((x-m)**2 for x in d)/(n-1)/n)
    print(f"\n## {a} -> {b}: n {n}, run wins {pc(sum(A[s]['win'] for s in k),n):.1f} -> {pc(sum(B[s]['win'] for s in k),n):.1f} ({100*m:+.1f} +-{100*e:.1f})")
T=['Steal','Rescue','Hack','Sabotage','Eliminate','Decapitate']
def cmp(a,b,lo=3,hi=9):
    X=[list(r for r in rows(t) if lo<=int(r['m'])<=hi and r['tower']=='0') for t in(a,b)]
    print('| mission | n | won | turns | empty a mission | before | between | out | lost a mission |\n|---|---|---|---|---|---|---|---|---|')
    for g in ['six types']+T+['Defend']:
        q=[[r for r in x if r['obj'] in (T if g=='six types' else [g])] for x in X]
        if not all(q): continue
        def s(f,k='.2f'): u=[f(y) for y in q]; return f"{u[0]:{k}} > {u[1]:{k}}"
        em=lambda y,p=None: sum(x['w']=='e' and p in(None,x['p']) for r in y for x in r['T'])/len(y)
        e=[em(y) for y in q]
        print(f"| {g} | {len(q[0])}, {len(q[1])} | {s(lambda y:pc(sum(r['win']=='1' for r in y),len(y)),'.1f')} | {s(lambda y:sum(len(r['T']) for r in y)/len(y))} | **{e[0]:.2f} > {e[1]:.2f}** ({100*(e[1]/max(e[0],.001)-1):+.0f}%) | "+' | '.join(s(lambda y:em(y,p)) for p in 'pbo')+f" | {s(lambda y:sum(int(r['start'])-int(r['alive']) for r in y)/len(y))} |")
if __name__=='__main__':
    for x in sys.argv[1:]: 
        a,b=x.split(',')
        try: pair(a,b)
        except Exception as e: print('no pair',e)
        cmp(a,b)
