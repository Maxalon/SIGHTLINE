import sys,collections as C
for t in sys.argv[1:]:
    a=C.defaultdict(list)
    for x in t.split('+'):
        seen=set()
        for l in open(f'out/{x}.log'):
            if l.startswith('KFOE'):
                w=l.split(); k=(w[2],w[4])
                if k in seen: continue
                seen.add(k); a[int(w[4])].append(int(w[w.index('answers')+1]))
    l=[v for m in(7,8,9) for v in a[m]]
    print(t,{m:round(sum(v)/len(v),2) for m,v in sorted(a.items())},'M7-9 %.2f, 5 or more in %.0f%%'%(sum(l)/len(l),100*sum(v>4 for v in l)/len(l)))
