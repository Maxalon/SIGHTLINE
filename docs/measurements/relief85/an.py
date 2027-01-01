import json,sys,collections as C
def load(*t): 
    d=[]
    for x in t: d+=json.load(open(f'/tmp/claude-0/s/753338524553/scratchpad/relief85/out/{x}.json'))['campaigns']
    return d
def rep(tag,cs):
    n=len(cs); used=[];nou=[]
    bym=C.defaultdict(lambda:[0,0,0]); pw=[[],[]]; byobj=C.defaultdict(lambda:[0,0]); ex=C.Counter(); own=C.defaultdict(lambda:[0,0])
    after=0; kept=[0,0]
    for c in cs:
        ms=c['missions']; i=next((k for k,m in enumerate(ms) if m['loss']=='REDEPLOYED'),None)
        for m in ms:
            if m['loss']!='REDEPLOYED' and not (i is not None and ms.index(m)==i+1): own[m['m']][0]+=1; own[m['m']][1]+=m['win']
        if i is None: nou.append(c); continue
        used.append(c); a=ms[i]; b=ms[i+1] if i+1<len(ms) else None
        r=bym[a['m']]; r[0]+=1
        t=a['men'].split(); d=dict(zip(t[4::2],map(int,t[5::2])))
        for k in d: ex[k]+=d[k]; ex[k+'>0']+=d[k]>0
        if b:
            r[1]+=b['win']; r[2]+=c['win']; o=byobj[a['obj']]; o[0]+=1;o[1]+=b['win']
            pw[0].append([int(x) for x in t[:4]]); pw[1].append([int(x) for x in b['men'].split()[:4]])
    f=lambda L:' '.join('%s %.1f'%(nm,sum(x[i] for x in L)/max(1,sum(x[0] for x in L))) for i,nm in ((1,'rank'),(2,'ups'),(3,'hp')))+' men %.1f'%(sum(x[0] for x in L)/max(1,len(L)))
    u=len(used); w=sum(c['win'] for c in used)
    won=sum(r[1] for r in bym.values())
    print(f"== {tag} n {n} wins {100*sum(c['win'] for c in cs)/n:.1f}%  relief called {u} ({100*u/n:.0f}%), won its mission {won} ({100*won/max(1,u):.0f}%), run won {w} ({100*w/max(1,u):.0f}%); runs without it win {100*sum(c['win'] for c in nou)/max(1,len(nou)):.0f}% of {len(nou)}")
    print('   mission: called/its mission won/run won | first-try win% there'); print('   '+'  '.join(f"M{m} {r[0]}/{r[1]}/{r[2]} |{100*own[m][1]/max(1,own[m][0]):.0f}%" for m,r in sorted(bym.items())))
    print('   lost squad:',f(pw[0]),'\n   relief:    ',f(pw[1])); print('   ',dict(ex)); print('   obj',dict(byobj))
def hold(tag,cs):
    rows=C.defaultdict(list)
    for c in cs:
        seen=set()
        for m in c['missions']:
            if m['hold']: rows[m['m']].append((m['hold'],m['win'],m['turns']))
    al=[x for v in rows.values() for x in v]
    if not al: return
    st=lambda h:max([len(x) for x in ''.join(ch if ch=='C' else ' ' for ch in h).split()] or [0])
    def line(nm,v):
        n=len(v); print(f"   {nm}: n {n} win {100*sum(x[1] for x in v)/n:.0f}%  rounds {sum(len(x[0]) for x in v)/n:.1f} contested {sum(x[0].count('C') for x in v)/n:.2f}  streak "+' '.join(f"{lo}:{sum(st(x[0])==lo for x in v)*100/n:.0f}%" for lo in range(4))+f" 4+:{100*sum(st(x[0])>=4 for x in v)/n:.0f}%"+'  win by streak '+' '.join(f"{a}-{b}:{100*sum(x[1] for x in q)/len(q):.0f}%({len(q)})" for a,b in((0,0),(1,2),(3,3),(4,99)) if (q:=[x for x in v if a<=st(x[0])<=b])))
    print('== hold',tag); line('all',al)
    for m in sorted(rows): line(f'M{m}',rows[m])
if __name__=='__main__':
    for t in sys.argv[1:]:
        cs=load(*t.split('+')); rep(t,cs); hold(t,cs)
