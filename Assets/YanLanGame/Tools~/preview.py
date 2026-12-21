import sys,io,contextlib
with contextlib.redirect_stdout(io.StringIO()):
    import skel
import numpy as np, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from poses import CLIPS, sample
from fk import solve, SEGS
sel=sys.argv[1].split(',') if len(sys.argv)>1 else [c.name for c in CLIPS]
clips=[c for c in CLIPS if c.name in sel]
N=6
fig=plt.figure(figsize=(N*2.4,len(clips)*2*2.4))
for ci,c in enumerate(clips):
    for i in range(N):
        t=c.dur*i/(N-1) if not c.loop else c.dur*i/N
        pos=solve(sample(c,t))
        for vi,(view) in enumerate(['side','front']):
            ax=fig.add_subplot(len(clips)*2,N,(ci*2+vi)*N+i+1)
            for a,b in SEGS:
                pa,pb=pos[a],pos[b]
                col='r' if 'Left' in a else ('b' if 'Right' in a else 'k')
                if view=='side': ax.plot([pa[2],pb[2]],[pa[1],pb[1]],col,lw=2)   # +Z forward to the right
                else: ax.plot([pa[0],pb[0]],[pa[1],pb[1]],col,lw=2)            # front: x right
            ax.axhline(0,color='g',lw=0.5); ax.set_xlim(-1.1,1.1); ax.set_ylim(-0.1,2.4); ax.set_aspect('equal'); ax.set_xticks([]);ax.set_yticks([])
            ax.set_title(f"{c.name} {t:.2f} {view}",fontsize=7)
plt.tight_layout(); plt.savefig(sys.argv[2] if len(sys.argv)>2 else 'prev.png',dpi=60)
