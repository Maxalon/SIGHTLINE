import json,sys,math
from collections import defaultdict as D
O='/tmp/claude-0/s/753338524553/scratchpad/reach92/out/'
import os,gzip
def op(t):
    p=O+t+'.log'; return open(p) if os.path.exists(p) else gzip.open(p+'.gz','rt')
def P(l):
    w=l.split()[1:]; return dict(zip(w[::2],w[1::2]))
def camps(ts):
    c={}
    for t in ts.split('+'):
        for x in json.load(open(O+t+'.json'))['campaigns']: c[x['slot']]=x
    return c
LIM=int(os.environ.get('LIM','0'))
OK=lambda s: not LIM or int(s)%1000<LIM
pc=lambda a,n:100*a/max(1,n)
def rep(ts,grp=None):
    R=[];K=[]
    for t in ts.split('+'):
        for l in op(t):
            if l.startswith('REACHTELE slot') and OK(l.split()[2]): R.append(P(l))
            if l.startswith('KSQD slot') and OK(l.split()[2]): K.append(l.split())
    try: cc=camps(ts)
    except Exception: cc={r['slot']:{'win':0} for r in R}
    nr=len(cc); nm=len(R)
    print(f"\n== {ts}: runs {nr} won {pc(sum(x['win'] for x in cc.values()),nr):.1f}% missions {nm}")
    cl=D(lambda:[0]*8); tot=0;kt=0
    late=D(lambda:[0]*3)
    for k in K:
        m=int(k[4])
        for s in k[8:]:
            f=s.split(':')
            if len(f)<12: continue
            a,p,su,re,bl,ki=map(int,f[5:11]); d=a+p+su+re+bl; c=cl[f[1]]; c[0]+=1;c[1]+=d;c[2]+=ki;c[3]+=p;c[4]+=su;c[5]+=int(f[18].split('/')[0]) if 0 else 0; tot+=d;kt+=ki
            if m>=6: late[f[1]][0]+=1; late[f[1]][1]+=d; late[f[1]][2]+=ki
    lt=sum(v[1] for v in late.values()); lk=sum(v[2] for v in late.values()); ln=sum(v[0] for v in late.values())
    for c,v in sorted(cl.items(),key=lambda x:-x[1][1]):
        L=late[c]
        print(f"  {c:13} seats {pc(v[0],sum(x[0] for x in cl.values())):4.1f}% dmg {pc(v[1],tot):4.1f}% kills {pc(v[2],kt):4.1f}% a man-mission {v[1]/max(1,v[0]):5.1f} HP | pierce {pc(v[3],v[1]):4.1f}% certain {pc(v[4],v[1]):4.1f}% of theirs | M6+: seats {pc(L[0],ln):4.1f} dmg {pc(L[1],lt):4.1f} kills {pc(L[2],lk):4.1f}")
    print(f"  all damage: pierce {pc(sum(v[3] for v in cl.values()),tot):.1f}% certain {pc(sum(v[4] for v in cl.values()),tot):.1f}%")
    for V in 'PC':
        U=[]; 
        for r in R:
            if r['uses']=='-': continue
            for u in r['uses'].split(','):
                T,v,l=u.split('/'); 
                if v==V: U.append([tuple(map(int,x.split(':'))) for x in l.split('+')])
        n=len(U)
        if not n: continue
        d=[sum(h[4] for h in u) for u in U]; first=[u[0] for u in U]; H=[h for u in U for h in u]
        q=sorted(h[0] for h in first); td=sum(d)
        print(f"  {V}: {n} uses, {n/nm:.2f} a mission, {td/n:.1f} HP a use, kills {sum(h[5] for h in H)/n:.2f}; on the line {len(H)/n:.2f}; aimed at: tiles median {q[n//2]}, 90% {q[int(n*.9)]}, >10 {pc(sum(x>10 for x in q),n):.0f}% >15 {pc(sum(x>15 for x in q),n):.0f}% >20 {pc(sum(x>20 for x in q),n):.0f}%"
              f"; walls to the aimed 0/1/2/3+ {'/'.join(f'{pc(sum(min(3,h[1])==w for h in first),n):.0f}' for w in range(4))}")
        print(f"     HP by walls 0/1/2/3+ {'/'.join(f'{pc(sum(h[4] for h in H if min(3,h[1])==w),td):.0f}' for w in range(4))}%, HP beyond 15 tiles {pc(sum(h[4] for h in H if h[0]>15),td):.0f}%; unseen: {pc(sum(not h[2] for h in H),len(H)):.1f}% of those on lines, {pc(sum(h[4] for h in H if not h[2]),td):.1f}% of HP, {pc(sum(h[5] for h in H if not h[2]),sum(h[5] for h in H)):.1f}% of kills, uses with one {pc(sum(any(not h[2] for h in u) for u in U),n):.1f}%; asleep {pc(sum(not h[3] for h in H),len(H)):.1f}%; 30+ HP {pc(sum(x>=30 for x in d),n):.1f}% 20+ {pc(sum(x>=20 for x in d),n):.1f}%")
    S=[]; mm=D(list)
    for r in R:
        for s in (r['foe'].split(',') if r['foe']!='-' else []):
            x=s.split(':'); S.append((int(r['m']),x)); mm[r['slot'],r['m']].append(x)
    for nme,f in (('seen',lambda x:x[1]=='1'),('dark',lambda x:x[1]=='0'),('  never seen',lambda x:x[8]=='1'),('  10+ tiles',lambda x:x[1]=='0' and float(x[2])>=10)):
        q=[x for m,x in S if f(x)]; n=len(q); h=[x for x in q if x[3]!='0']; c=[x for x in q if x[3]=='2']
        hp=sum(int(x[4]) for x in q); thp=sum(int(x[4]) for _,x in S); dn=sum(x[5]=='1' for x in q); tdn=sum(x[5]=='1' for _,x in S)
        print(f"  foe {nme:13} {n/nm:5.2f} shots a mission {pc(n,len(S)):4.1f}% | hit {pc(len(h),n):4.1f} crit of hits {pc(len(c),len(h)):4.1f} | HP {pc(hp,thp):4.1f}% in crits {pc(sum(int(x[4]) for x in c),hp):3.0f}% | downs {dn/nm:.3f} a mission, {dn/nr:.2f} a run, {pc(dn,tdn):4.1f}% of all, by crit {sum(x[5]=='1' for x in c)/nr:.2f} a run; crits of 6+ {sum(int(x[4])>=6 for x in c)/nr:.2f} a run")
def pair(a,b):
    A,B=camps(a),camps(b); k=sorted(set(A)&set(B)); n=len(k); d=[B[s]['win']-A[s]['win'] for s in k]; m=sum(d)/n; e=1.96*math.sqrt(sum((x-m)**2 for x in d)/(n-1)/n)
    print(f"{a} -> {b}: n {n} wins {pc(sum(A[s]['win'] for s in k),n):.1f} -> {pc(sum(B[s]['win'] for s in k),n):.1f} ({100*m:+.1f} +-{100*e:.1f})")
if __name__=='__main__':
    for x in sys.argv[1:]: pair(*x.split(',')) if ',' in x else rep(x)
