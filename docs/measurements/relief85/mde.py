from pair import *
def w(off,on,lo,hi):
    A={x[8]:x for x in wipes(off)}; B={x[8]:x for x in wipes(on)}
    q=[s for s in A if s in B and lo<=A[s][0]<=hi and A[s][0]==B[s][0]]; d=[B[s][1]-A[s][1] for s in q]; n=len(d); m=sum(d)/n; sd=(sum((x-m)**2 for x in d)/(n-1)/n)**.5
    print(off,lo,hi,n,f"{100*m:+.1f} +-{196*sd:.1f}")
import sys
w('F4off+F4off2','F4on+F4on2',4,9); w('G-1off','G-1on',7,9); w('G-1off','G-1on',4,9)
