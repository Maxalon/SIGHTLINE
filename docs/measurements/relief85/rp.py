import sys,re,math
S='/tmp/claude-0/s/753338524553/scratchpad/relief85/rp/'
def L(t): 
    d={}
    for l in open(S+t+'.log'):
        m=re.match(r'REPLAY slot (\d+) heat \S+ m (\d+) rep (\d+) obj (\w+) win (\d)',l)
        if m: d[(m[1],int(m[2]),m[3])]=(int(m[5]),m[4])
    return d
b=None
for t in sys.argv[1:]:
    d=L(t); b=b or d; k=[x for x in d if x in b]; n=len(k)
    df=[d[x][0]-b[x][0] for x in k]; m=sum(df)/n; sd=math.sqrt(sum((x-m)**2 for x in df)/(n-1)/n)
    f=lambda a,z:(lambda q:f"{100*sum(d[x][0] for x in q)/max(1,len(q)):.0f}% ({len(q)})")([x for x in k if a<=x[1]<=z])
    print(f"{t:28} all {f(1,10)} M1-3 {f(1,3)} M4-6 {f(4,6)} M7-9 {f(7,9)} against first {100*m:+.1f} +-{196*sd:.1f}  err {sum('xception' in l for l in open(S+t+'.log'))}")
