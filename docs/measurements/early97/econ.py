import json,sys,random,statistics as st
O=sys.argv[3]+'/'      # the folder of the batch files
def camps(t):      # d0<5: only its runs lost before mission 5; d0<3: before mission 3
    t,_,lo=t.partition('<'); C=json.load(open(O+t+'.json'))['campaigns']
    return [c for c in C if not c['win'] and c['endMission']<int(lo)] if lo else C
SHOP_OLD=[35,50,50,50,50]; SHOP_NEW=[20,35,60,60,60]
def pay(c,rule):
    """(every time, once: list of ids)"""
    w=c['win']; m=c['endMission']; h=c['heat']; k=sum(x['killed'] for x in c['missions'])
    once=[]
    if w: once.append('FIRST_WIN')
    if m>=10 or (rule!='old' and m>=6): once.append('DEEP')
    if rule!='old': once.append('FIRST_RUN')
    if rule!='old' and m>=3: once.append('MISSION3')
    if w: return (25+6*10)*(10+h)//10, once
    s=4*(m-1)+2*(h if rule=='old' else max(0,h))
    if rule!='old': s+=min(rule,c['missions'][-1]['killed'])
    return max(0,s), once
def career(pop,rule,shop,runs=60,seed=0):
    R=random.Random(seed); bank=0; have=set(); at=[]; left=list(shop); earned=0; rep=0
    for r in range(1,runs+1):
        s,once=pay(R.choice(pop),rule); bank+=s; rep+=s
        for o in once:
            if o not in have: have.add(o); bank+=20
        while left and bank>=left[0]: bank-=left.pop(0); at.append(r)
    return at+[999]*(len(shop)-len(at)), rep/runs
def q(v,p): return sorted(v)[int(p*(len(v)-1))]
if __name__=='__main__':
    T=sys.argv[1].split(','); rules=[x if x=='old' else int(x) for x in sys.argv[2].split(',')]
    for t in T:
        C=camps(t); n=len(C); L=[c for c in C if not c['win']]
        print(f"\n## {t}: n {n}, won {100*(n-len(L))/n:.1f}%; lost in M1 {100*sum(c['endMission']==1 for c in L)/n:.0f}%, M2 {100*sum(c['endMission']==2 for c in L)/n:.0f}%, M3-4 {100*sum(c['endMission'] in(3,4) for c in L)/n:.0f}%, M5+ {100*sum(c['endMission']>4 for c in L)/n:.0f}%; kills of a lost run, median {st.median([sum(x['killed'] for x in c['missions']) for c in L]) if L else '-'}")
        for r in rules:
            shop=SHOP_OLD if r=='old' else SHOP_NEW
            A=[career(C,r,shop,seed=i) for i in range(2000)]; p=[pay(c,r)[0] for c in C]; pl=[pay(c,r)[0] for c in L] or [0]
            # lost runs only, until the first win
            B=[career(L,r,shop,seed=i) for i in range(2000)] if L else A
            f=lambda Z,i:f"{q([a[0][i] for a in Z],.5)} ({q([a[0][i] for a in Z],.1)}-{q([a[0][i] for a in Z],.9)})"
            print(f"| {t} {r} | a run {st.mean(p):.1f}, a lost one {st.mean(pl):.1f} (median {st.median(pl)}) | all runs: 1st {f(A,0)}, 2nd {f(A,1)}, 3rd {f(A,2)}, all {f(A,-1)} | only lost: 1st {f(B,0)}, 2nd {f(B,1)}, 3rd {f(B,2)}, all {f(B,-1)} |")
