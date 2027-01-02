import json,sys,math,gzip,os
from collections import defaultdict as D, Counter as C
O='/tmp/claude-0/s/753338524553/scratchpad/walks92/out/'
def P(l):
    w=l.split()[1:]; i=0; d={}
    while i<len(w)-1: d[w[i]]=w[i+1]; i+=2
    return d
def op(t):
    return open(O+t+'.log',errors='replace') if os.path.exists(O+t+'.log') else gzip.open(O+t+'.log.gz','rt',errors='replace')
def rows(ts):
    for t in ts.split('+'):
        for l in op(t):
            if l.startswith('WALKTELE slot'):
                r=P(l); r['T']=[] if r['t']=='-' else [dict(zip(('w','p','way','up','who'),x.split('/'))) for x in r['t'].split(',')]; yield r
pc=lambda a,n:100*a/max(1,n)
def rep(ts,lo=3,hi=9):
    G=D(list)
    for r in rows(ts):
        if lo<=int(r['m'])<=hi: G[r['obj']+('/T' if r['tower']=='1' else '')].append(r); G['ALL'].append(r)
    tot=sum(sum(x['w']=='e' for x in r['T']) for r in G['ALL'])
    print(f'\n== {ts}: M{lo}-{hi}, {len(G["ALL"])} missions, {tot} empty turns')
    print(f"{'task':12}{'n':>5}{'win%':>6}{'turns':>6}{'empty':>6}{'share':>6} | before between out | of all | moves left p b o | up p b o | end clear%")
    for g,q in sorted(G.items(),key=lambda k:-sum(sum(x['w']=='e' for x in r['T']) for r in k[1])):
        n=len(q); e=[x for r in q for x in r['T'] if x['w']=='e']; tl=sum(len(r['T']) for r in q); ph={k:[x for x in e if x['p']==k] for k in 'pbo'}
        av=lambda l,k:sum(max(0,int(x[k])) for x in l)/max(1,len(l))
        print(f"{g:12}{n:5}{pc(sum(r['win']=='1' for r in q),n):6.1f}{tl/n:6.2f}{len(e)/n:6.2f}{pc(len(e),tl):5.0f}% | "+' '.join(f"{len(ph[k])/n:5.2f}" for k in 'pbo')+f" | {pc(len(e),tot):4.0f}% | "+' '.join(f"{av(ph[k],'way'):4.1f}" for k in 'pbo')+' | '+' '.join(f"{av(ph[k],'up'):4.1f}" for k in 'pbo')+f" | {pc(sum(r['end']=='clear' for r in q),n):3.0f}")
def who(ts,lo=3,hi=9):
    W=D(C); F=D(lambda:D(list)); N=C(); Z=C()
    for r in rows(ts):
        if not lo<=int(r['m'])<=hi or r['tower']=='1': continue
        for x in r['T']:
            if x['w']!='e': continue
            k=r['obj'][:6]+' '+x['p']; N[k]+=1; L=[w for w in x['who'].split('.') if w]
            if not L: Z[k]+=1
            for c in {w[0] for w in L}: W[k][c]+=1
            for w in L: F[k][w[0]].append(int(w[1:]))
    print(f'\n-- {ts}: in an empty turn, % of turns with at least one hostile that is ... (mean tiles off); none = nobody left')
    for k,n in N.most_common(14): print(f"{k:10} {n:5} none {pc(Z[k],n):3.0f}% "+' '.join(f"{c} {pc(W[k][c],n):.0f}%({sum(F[k][c])/max(1,len(F[k][c])):.0f})" for c in 'xkgpsac' if W[k][c]))
if __name__=='__main__':
    for a in sys.argv[1:]: rep(a); who(a)
