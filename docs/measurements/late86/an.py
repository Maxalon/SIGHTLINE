import json,sys,math
from collections import defaultdict as D
import os; O=os.path.dirname(os.path.abspath(__file__))+'/out/'   # the logs of r.sh
def P(l):
    w=l.split()[1:]; i=0; d={}
    while i<len(w)-1: d[w[i]]=w[i+1]; i+=2
    return d
def load(ts):
    R={}   # (slot,m,try)
    for t in ts.split('+'):
        n=D(int)
        for l in open(O+t+'.log'):
            k=l.split(' ',1)[0]
            if k in('MTELE','KTELE','KFOE'):
                d=P(l)
                if k=='MTELE' and 'slot' not in d: continue
                key=(int(d['slot']),int(d['m'])); n[(k,key)]+=1
                R.setdefault(key+(n[(k,key)],),{})[k]=d
    return R
def camps(ts):
    c={}
    for t in ts.split('+'):
        for x in json.load(open(O+t+'.json'))['campaigns']: c[x['slot']]=x
    return c
def cut(ms):  # ms list of records (first tries)
    o={}; f=[];orders=D(int);nm=len(ms)
    for r in ms:
        k=r.get('KFOE'); 
        if not k: continue
        if k['foes']!='-':
            for x in k['foes'].split(','):
                c,h,dead,boss,bl=x.split(':'); f.append((c,int(h),dead=='1',boss=='1',[(b[0],int(b[1:])) for b in bl.split('/')]))
        if k['orders']!='-':
            for x in k['orders'].split(','): a,b=x.rsplit(':',1); orders[a]+=int(b)
    g=[x for x in f if not x[3]]; dead=[x for x in g if x[2]]
    o['hp']=sum(x[1] for x in g)/max(1,len(g))
    o['hits/kill']=sum(len(x[4]) for x in dead)/max(1,len(dead))
    o['<=2 hits%']=100*sum(len(x[4])<=2 for x in dead)/max(1,len(dead))
    o['1 hit%']=100*sum(len(x[4])==1 for x in dead)/max(1,len(dead))
    K=sum(x[2] for x in f); o['orders/kill']=sum(orders.values())/max(1,K); o['kills/m']=K/nm
    o['shots/m']=sum(int(r['KTELE']['n']) for r in ms if 'KTELE' in r)/nm
    for nmv,l,ord_ in (('frag','b','GRENADE'),('cert','c','CERTAIN_SHOT'),('pierce','p','PIERCE'),('sweep','s','SWEEP'),('scythe','y','SCYTHE'),('shot','a','SHOOT')):
        hit=[(x,i) for x in g for i,b in enumerate(x[4]) if b[0]==l]; n=orders[ord_]
        if not hit or not n: continue
        kills=sum(x[2] and i==len(x[4])-1 for x,i in hit)
        o[nmv+' use/m']=n/nm; o[nmv+' kills/use']=kills/n; o[nmv+' dmg%hp/body']=100*sum(x[4][i][1]/x[1] for x,i in hit)/len(hit); o[nmv+' dmg%hp/use']=100*sum(x[4][i][1]/x[1] for x,i in hit)/n
        o[nmv+' full kill%']=100*sum(x[2] and len(x[4])==1 for x,i in hit)/len(hit)
    return o
def rep(ts,groups=((4,),(5,),(6,),(7,),(8,),(9,),(10,),(4,5,6),(7,8,9),(7,8,9,10))):
    R=load(ts); C=camps(ts); n=len(C); print(f"\n== {ts} n {n} wins {100*sum(c['win'] for c in C.values())/n:.1f}")
    cols=[]
    for g in groups:
        ms=[v for k,v in R.items() if k[1] in g and k[2]==1]
        if not ms: cols.append({});continue
        o=cut(ms); M=[v['MTELE'] for v in ms if 'MTELE' in v]
        # json for win/turns
        o['n']=len(ms); o['win%']=100*sum(int(v['KTELE']['win']) for v in ms if 'KTELE' in v)/len(ms)
        o['turns']=sum(int(v['KTELE']['turnsown']) for v in ms if 'KTELE' in v)/len(ms)
        if M and 'start' in M[0]: o['lost/m']=sum(int(m['start'])-int(m['alive']) for m in M)/len(M)
        cols.append(o)
    keys=[]; 
    for c in cols:
        for k in c:
            if k not in keys: keys.append(k)
    print(f"{'':20}"+''.join(f"{'M'+(str(g[0]) if len(g)==1 else f'{g[0]}-{g[-1]}'):>8}" for g in groups))
    for k in ['n','win%','turns','lost/m']+[k for k in keys if k not in('n','win%','turns','lost/m')]: print(f"{k:20}"+''.join(f"{c[k]:8.2f}" if k in c else f"{'-':>8}" for c in cols))
def pair(a,b):
    A,B=camps(a),camps(b); k=sorted(set(A)&set(B)); n=len(k); d=[B[s]['win']-A[s]['win'] for s in k]; m=sum(d)/n; e=1.96*math.sqrt(sum((x-m)**2 for x in d)/(n-1)/n)
    print(f"{a} -> {b}: n {n} wins {100*sum(A[s]['win'] for s in k)/n:.1f} -> {100*sum(B[s]['win'] for s in k)/n:.1f} ({100*m:+.1f} +-{100*e:.1f})")
if __name__=='__main__':
    for x in sys.argv[1:]:
        if ',' in x: pair(*x.split(','))
        else: rep(x)
