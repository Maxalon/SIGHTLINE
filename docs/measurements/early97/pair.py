import json,sys,math
O=sys.argv[3]+'/'
def L(t):return json.load(open(O+t+'.json'))['campaigns']
a,b=L(sys.argv[1]),L(sys.argv[2]); n=min(len(a),len(b)); A=[c['win'] for c in a[:n]];B=[c['win'] for c in b[:n]]
up=sum(y and not x for x,y in zip(A,B));dn=sum(x and not y for x,y in zip(A,B))
d=(up-dn)/n; se=math.sqrt(max(up+dn-(up-dn)**2/n,0))/n
print(f"{sys.argv[1]} {100*sum(A)/n:.1f}% -> {sys.argv[2]} {100*sum(B)/n:.1f}%  n {n}  {100*d:+.1f} points, 95% {100*(d-1.96*se):+.1f} to {100*(d+1.96*se):+.1f}  (turned {up}/{dn}) same campaigns {sum(json.dumps(x)==json.dumps(y) for x,y in zip(a,b))}; missions reached {sum(c['endMission'] for c in a)/n:.2f} -> {sum(c['endMission'] for c in b)/n:.2f}")
