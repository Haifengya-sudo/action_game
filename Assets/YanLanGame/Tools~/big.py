import sys,io,contextlib
with contextlib.redirect_stdout(io.StringIO()):
    import skel
import numpy as np, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from poses import CLIPS, sample
from fk import solve, SEGS
# args: clip:time,clip:time,... out
items=[(a.split(':')[0],float(a.split(':')[1])) for a in sys.argv[1].split(',')]
fig=plt.figure(figsize=(3.2*len(items),9))
for i,(cn,t) in enumerate(items):
    c=[c for c in CLIPS if c.name==cn][0]; pos=solve(sample(c,t))
    for vi,v in enumerate(['side','front','top']):
        ax=fig.add_subplot(3,len(items),vi*len(items)+i+1)
        for a,b in SEGS:
            pa,pb=pos[a],pos[b]; col='r' if 'Left' in a else ('b' if 'Right' in a else 'k')
            if v=='side': X=[pa[2],pb[2]];Y=[pa[1],pb[1]]
            elif v=='front': X=[pa[0],pb[0]];Y=[pa[1],pb[1]]
            else: X=[pa[0],pb[0]];Y=[pa[2],pb[2]]
            ax.plot(X,Y,col,lw=2)
        if v=='top': ax.set_ylim(-1.1,1.1); ax.annotate('fwd',(0,1.0))
        else: ax.set_ylim(-0.1,2.5); ax.axhline(0,color='g',lw=.5)
        ax.set_xlim(-1.2,1.2); ax.set_aspect('equal'); ax.set_title(f'{cn} {t} {v}',fontsize=8)
plt.tight_layout(); plt.savefig(sys.argv[2],dpi=55)
