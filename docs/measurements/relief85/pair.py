import sys,math; sys.path.insert(0,'/tmp/claude-0/s/753338524553/scratchpad/relief85')
from wipe import wipes,load,band
import collections as C
def strip(c): return [(m['m'],m['win'],m['turns'],m['killed'],m['loss']) for m in c['missions']]
def pair(off,on):
    a={c['slot']:c for c in load(*off.split('+'))}; b={c['slot']:c for c in load(*on.split('+'))}; k=sorted(set(a)&set(b)); n=len(k)
    d=[b[s]['win']-a[s]['win'] for s in k]; m=sum(d)/n; sd=math.sqrt(sum((x-m)**2 for x in d)/(n-1)/n)
    print(f"== {off} -> {on}: n {n}  run wins {100*sum(a[s]['win'] for s in k)/n:.1f} -> {100*sum(b[s]['win'] for s in k)/n:.1f}  ({100*m:+.1f} +-{196*sd:.1f})  campaigns that differ {sum(strip(a[s])!=strip(b[s]) for s in k)}")
    A={x[8]:x for x in wipes(off)}; B={x[8]:x for x in wipes(on)}
    for nm,f in (('M1-3',lambda m:m<4),('M4-6',lambda m:4<=m<7),('M7-9',lambda m:7<=m<10),('M4-9',lambda m:4<=m<10),('all',lambda m:1)):
        q=[s for s in A if s in B and f(A[s][0]) and A[s][0]==B[s][0]]; 
        if q: print(f"  {nm:5} wipes {len(q):3}: its mission {100*sum(A[s][1] for s in q)/len(q):.0f} -> {100*sum(B[s][1] for s in q)/len(q):.0f}%   run won {100*sum(A[s][2] for s in q)/len(q):.0f} -> {100*sum(B[s][2] for s in q)/len(q):.0f}%   ups a man {sum(A[s][5][2] for s in q)/sum(A[s][5][0] for s in q):.1f} -> {sum(B[s][5][2] for s in q)/sum(B[s][5][0] for s in q):.1f} (lost squad {sum(B[s][4][2] for s in q)/sum(B[s][4][0] for s in q):.1f})   missions cleared {sum(A[s][3] for s in q)/len(q):.1f} -> {sum(B[s][3] for s in q)/len(q):.1f}")
if __name__=='__main__':
    for x in sys.argv[1:]: pair(*x.split(','))
