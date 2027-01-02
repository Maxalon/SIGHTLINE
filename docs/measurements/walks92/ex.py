from cmp import *
import random
def per(t):
    d=D(lambda:[0,0])
    for r in rows(t):
        if 3<=int(r['m'])<=9 and r['tower']=='0' and r['obj'] in T: d[r['slot']][0]+=sum(x['w']=='e' for x in r['T']); d[r['slot']][1]+=1
    return d
for a,b in [x.split(',') for x in sys.argv[1:]]:
    A,B=per(a),per(b); k=sorted(set(A)|set(B)); f=lambda X,K:sum(X[s][0] for s in K)/sum(X[s][1] for s in K)
    print(a,b,round(f(A,k),4),round(f(B,k),4),f'{100*(f(B,k)/f(A,k)-1):.2f}%'); rr=random.Random(1); q=sorted(f(B,K)/f(A,K)-1 for K in (rr.choices(k,k=len(k)) for _ in range(1000))); print('95%',round(100*q[25],1),round(100*q[975],1))
