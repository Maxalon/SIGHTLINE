# cmp.py DIR old new: paired run wins, and RESCUE of missions 3 to 9 on the ground
import json,sys,math
O=sys.argv[1]; L=lambda t:{x['slot']:x for x in json.load(open(f'{O}/{t}.json'))['campaigns']}
def R(t):
    out=[]
    for l in open(f'{O}/{t}.log',errors='replace'):
        if l.startswith('WALKTELE slot'):
            w=l.split()[1:]; d=dict(zip(w[::2],w[1::2]))
            if d['obj']=='Rescue' and 3<=int(d['m'])<=9 and d['tower']=='0': out.append(d)
    return out
a,b=sys.argv[2:4]; A,B=L(a),L(b); k=sorted(set(A)&set(B)); d=[B[s]['win']-A[s]['win'] for s in k]; n=len(k); m=sum(d)/n; e=1.96*math.sqrt(sum((x-m)**2 for x in d)/(n-1)/n)
print(f"{a} -> {b}: n {n}, run wins {100*sum(A[s]['win'] for s in k)/n:.1f} -> {100*sum(B[s]['win'] for s in k)/n:.1f} ({100*m:+.1f} +-{100*e:.1f}), {sum(x!=0 for x in d)} campaigns end otherwise")
for t in (a,b):
    q=R(t); T=sum(len([x for x in r['t'].split(',') if x!='-']) for r in q); print(f"  {t}: RESCUE {len(q)}, won {100*sum(r['win']=='1' for r in q)/len(q):.1f}, {T/len(q):.2f} turns")
