import sys,collections as C
sys.path.insert(0,'/tmp/claude-0/s/753338524553/scratchpad/relief85'); from an import load
def wipes(t):
    out=[]
    for c in load(*t.split('+')):
        ms=c['missions']; i=next((k for k,m in enumerate(ms) if m['loss']=='REDEPLOYED'),None)
        if i is None or i+1>=len(ms) or 'kept' not in ms[i]['men']: continue   # an escape in the finale keeps its squad: not this squad
        a,b=ms[i],ms[i+1]; out.append((a['m'],b['win'],c['win'],c['missionsCleared'],[int(x) for x in a['men'].split()[:4]],[int(x) for x in b['men'].split()[:4]],a,b,c['slot'],c))
    return out
def band(m): return 'M1-3' if m<4 else 'M4-6' if m<7 else 'M7-9' if m<10 else 'M10'
if __name__=='__main__':
    for t in sys.argv[1:]:
        w=wipes(t); d=C.defaultdict(list)
        for x in w: d[band(x[0])].append(x); d['all'].append(x); d['M4-9'].append(x) if 4<=x[0]<=9 else 0
        print('==',t)
        for k in ('M1-3','M4-6','M7-9','M10','M4-9','all'):
            v=d[k]; n=len(v)
            if not n: continue
            g=lambda j:'men %.1f rank %.1f ups %.1f hp %.1f'%(sum(x[j][0] for x in v)/n,*[sum(x[j][i] for x in v)/sum(x[j][0] for x in v) for i in(1,2,3)])
            print(f"  {k:5} wipes {n:3} mission won {100*sum(x[1] for x in v)/n:3.0f}%  run won {sum(x[2] for x in v)} ({100*sum(x[2] for x in v)/n:.0f}%)  reached M10 {100*sum(x[3]>=9 for x in v)/n:.0f}%  | lost: {g(4)} | new: {g(5)}")
