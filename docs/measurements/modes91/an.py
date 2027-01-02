import json,sys,math
from collections import defaultdict as D, Counter as C
O='/tmp/claude-0/s/753338524553/scratchpad/modes91/out/'
def P(l):
    w=l.split()[1:]; i=0; d={}
    while i<len(w)-1: d[w[i]]=w[i+1]; i+=2
    return d
def rows(ts,tag='MODETELE'):
    for t in ts.split('+'):
        for l in open(O+t+'.log'):
            if l.startswith(tag+' slot'): yield P(l)
def camps(ts):
    c={}
    for t in ts.split('+'):
        for x in json.load(open(O+t+'.json'))['campaigns']: c[x['slot']]=x
    return c
pc=lambda a,n: 100*a/max(1,n)
def grp(r):
    m=int(r['m']); return 'M2' if m==2 else 'M3-5' if m<6 else 'M6-9' if m<10 else 'M10'
def rep(ts):
    R=list(rows(ts)); cc=camps(ts); print(f"\n== {ts} n {len(cc)} wins {pc(sum(x['win'] for x in cc.values()),len(cc)):.1f}")
    for ob in('Defend','Decapitate'):
        G=D(list)
        for r in R:
            if r['obj'].lower()==ob.lower(): G[grp(r)+(' tower' if r['tower']=='1' else '')].append(r); G['all<10'].append(r) if int(r['m'])<10 else 0
        for g in sorted(G):
            q=G[g]; n=len(q); F=[[tuple(map(int,x.split(':'))) for x in r['foe'].split(',')] if r['foe']!='-' else [] for r in q]
            sh=[sum(x[1] for x in f) for f in F]; quiet=[sum(x[1]==0 and x[2]==0 for x in f) for f in F]; tl=sum(map(len,F))
            s=f"{ob[:6]} {g:10} n {n:4} win {pc(sum(r['win']=='1' for r in q),n):5.1f} turns {sum(int(r['turns']) for r in q)/n:5.2f} shots {sum(sh)/n:5.1f} 0shots {pc(sum(x==0 for x in sh),n):4.1f}% <=2 {pc(sum(x<=2 for x in sh),n):4.1f}% unshot-turns {pc(sum(quiet),tl):4.1f}% nobodyawake {pc(sum(x[0]==0 for f in F for x in f),tl):4.1f}% hurt {sum(int(r['hurt']) for r in q)/n:4.2f} hp {sum(int(r['hp']) for r in q)/n:5.1f} lost {sum(int(r['start'])-int(r['alive']) for r in q)/n:4.2f} boards {C(r['board'] for r in q).most_common(2)}"
            print(s)
            if ob=='Defend':
                W=[w.split('/') for r in q if r['waves']!='-' for w in r['waves'].split(',')]; k=D(lambda:[0,0,0])
                for t,e,a,b in W: k[t][0]+=1;k[t][1]+=int(a);k[t][2]+=int(b)
                print('     waves',' '.join(f"T{t}: n{v[0]} bodies {v[1]/v[0]:.1f} died unfired {pc(v[2],v[1]):.0f}%" for t,v in sorted(k.items(),key=lambda x:int(x[0]))),'edges',dict(C(w[1] for w in W)))
                # late turns
                ln=max(map(len,F)) if F else 0
                print('     by turn unshot% ',' '.join(f"{i+1}:{pc(sum(len(f)>i and f[i][1]==0 and f[i][2]==0 for f in F),sum(len(f)>i for f in F)):.0f}" for i in range(min(ln,10))))
            else:
                E=[int(r['end']) for r in q if int(r['end'])>=0]; e=len(E)
                print('     end turn',' '.join(f"{i}:{pc(E.count(i),e):.0f}" for i in range(1,11)),f">10:{pc(sum(x>10 for x in E),e):.0f} | by T2 {pc(sum(x<=2 for x in E),e):.0f}% by T3 {pc(sum(x<=3 for x in E),e):.0f}% by T4 {pc(sum(x<=4 for x in E),e):.0f}%")
                w=C(r['woke'].split('/')[-1].rstrip('!') for r in q); K=[r for r in q if int(r['end'])>=0]; av=lambda k: sum(int(r[k]) for r in K)/max(1,len(K))
                st=sorted(int(r['steps']) for r in K)
                near=[r for r in K if int(r['steps'])>=6]
                print(f"     woke {({k:round(pc(v,n)) for k,v in w.items()})} from {av('from'):.1f} wokefar {av('wokefar'):.1f} steps {av('steps'):.1f} (>=6: {pc(len(near),len(K)):.0f}%) gone {av('gone'):.1f} guards {av('guards'):.2f} endphase foe {pc(sum(r['endphase']=='foe' for r in K),len(K)):.0f}% ; squad still >10 from post at the end {pc(sum(int(r['gone'])>10 for r in K),len(K)):.0f}%")
def pair(a,b):
    A,B=camps(a),camps(b); k=sorted(set(A)&set(B)); n=len(k); d=[B[s]['win']-A[s]['win'] for s in k]; m=sum(d)/n; e=1.96*math.sqrt(sum((x-m)**2 for x in d)/(n-1)/n)
    print(f"{a} -> {b}: n {n} wins {pc(sum(A[s]['win'] for s in k),n):.1f} -> {pc(sum(B[s]['win'] for s in k),n):.1f} ({100*m:+.1f} +-{100*e:.1f})")
if __name__=='__main__':
    for x in sys.argv[1:]: pair(*x.split(',')) if ',' in x else rep(x)
