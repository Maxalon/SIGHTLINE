import sys,an
from collections import defaultdict as D
Rs=[an.load(t) for t in sys.argv[1:]]
def tab(name,f):
    print('--',name); rows=D(lambda:[[0,0,0] for _ in Rs])
    for i,R in enumerate(Rs):
        for k,v in R.items():
            if k[1] in(4,5,6) and k[2]==1 and 'MTELE' in v and 'KTELE' in v:
                for g in f(k,v): r=rows[g][i]; r[0]+=1; r[1]+=int(v['KTELE']['win']); r[2]+=int(v['MTELE']['start'])-int(v['MTELE']['alive'])
    for g in sorted(rows,key=str): print(f"{str(g):28}"+'  '.join(f"{r[0]:4} {100*r[1]/max(1,r[0]):6.1f}% lost {r[2]/max(1,r[0]):5.2f}" for r in rows[g]))
tab('objective',lambda k,v:[v['MTELE']['obj']]); tab('m,obj',lambda k,v:[(k[1],v['MTELE']['obj'])]); tab('force',lambda k,v:[v['MTELE']['force']])
def cl(k,v):
    c=[x.split(':')[0] for x in v['KFOE']['foes'].split(',')] if 'KFOE' in v else []
    return [x for x in('HUNTER','SNIPER','SPOTTER') if x in c]
tab('has',cl)
tab('m,force',lambda k,v:[(k[1],int(v['MTELE']['force']))]); tab('board,force',lambda k,v:[(v['MTELE']['board'],int(v['MTELE']['force']))]); tab('obj,force',lambda k,v:[(v['MTELE']['obj'],int(v['MTELE']['force']))])
