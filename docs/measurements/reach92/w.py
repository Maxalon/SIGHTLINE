# w.py OFF ON [LIM]: paired run wins from the logs (also unfinished ones): a run is won when its last mission is won and the next slot has begun
import sys,math,os,gzip
O='/tmp/claude-0/s/753338524553/scratchpad/reach92/out/'
def wins(t,act2=False):
    p=O+t+'.log'; f=open(p) if os.path.exists(p) else gzip.open(p+'.gz','rt'); last={}; order=[]
    for l in f:
        if l.startswith('REACHTELE slot'):
            x=l.split(); s=int(x[2]); last[s]=(int(x[6]),int(x[10])); 
            if not order or order[-1]!=s: order.append(s)
    done=order if os.path.exists(O+t+'.json') else order[:-1]
    return {s:last[s][1] for s in done},{s:last[s] for s in done}
a,al=wins(sys.argv[1]); b,bl=wins(sys.argv[2]); L=int(sys.argv[3]) if len(sys.argv)>3 else 10**9
k=sorted(set(a)&set(b)); k=[s for s in k if s%1000<L] if L<1000 else k
n=len(k); A=sum(a[s] for s in k); B=sum(b[s] for s in k); up=sum(b[s]>a[s] for s in k); dn=sum(b[s]<a[s] for s in k)
d=100*(B-A)/n; se=100*math.sqrt(max(1e-9,(up+dn)/n-((up-dn)/n)**2)/n)
print(f"{sys.argv[1]} {sys.argv[2]}: n {n}  {100*A/n:.1f} -> {100*B/n:.1f}  {d:+.1f} [{d-1.96*se:+.1f}, {d+1.96*se:+.1f}]  won more {up}, lost more {dn}; missions a run {sum(al[s][0] for s in k)/n:.2f} -> {sum(bl[s][0] for s in k)/n:.2f}")
