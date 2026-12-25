import numpy as np, copy
BONES=['Hips','Spine','Chest','UpperChest','Neck','Head','LeftShoulder','LeftUpperArm','LeftLowerArm','LeftHand',
'RightShoulder','RightUpperArm','RightLowerArm','RightHand','LeftUpperLeg','LeftLowerLeg','LeftFoot','LeftToes',
'RightUpperLeg','RightLowerLeg','RightFoot','RightToes']
IDX={b:i for i,b in enumerate(BONES)}
class P:
    def __init__(s,base=None):
        s.r=np.zeros((22,3)) if base is None else base.r.copy()
        s.h=np.zeros(3) if base is None else base.h.copy()
    def c(s): return P(s)
    def t(s,b,x=0,y=0,z=0): s.r[IDX[b]]=[x,y,z]; return s
    def add(s,b,x=0,y=0,z=0): s.r[IDX[b]]+=[x,y,z]; return s
    def L(s,b,x=0,y=0,z=0): s.r[IDX['Left'+b]]=[x,y,z]; return s
    def R(s,b,x=0,y=0,z=0): s.r[IDX['Right'+b]]=[x,-y,-z]; return s
    def LR(s,b,x=0,y=0,z=0): return s.L(b,x,y,z).R(b,x,y,z)
    def hip(s,x=0,y=0,z=0): s.h=np.array([x,y,z],float); return s
    def mirror(s):
        m=P(s)
        for b in BONES:
            if b.startswith('Left'):
                o='Right'+b[4:]; a=s.r[IDX[b]]; bb=s.r[IDX[o]]
                m.r[IDX[o]]=[a[0],-a[1],-a[2]]; m.r[IDX[b]]=[bb[0],-bb[1],-bb[2]]
            elif not b.startswith('Right'):
                a=s.r[IDX[b]]; m.r[IDX[b]]=[a[0],-a[1],-a[2]]
        m.h=s.h*np.array([-1,1,1]); return m
CLIPS=[]
class Clip:
    def __init__(s,name,dur,loop=False,ease=True,ev=None):
        s.name=name;s.dur=dur;s.loop=loop;s.keys=[];s.ease=ease;s.ev=ev or {}
        CLIPS.append(s)
    def k(s,t,p): s.keys.append((t,p.c())); return s

# ---------- base poses ----------
ARMS_DOWN=P().L('UpperArm',0,0,72).R('UpperArm',0,0,72).L('LowerArm',0,15,0).R('LowerArm',0,15,0)
def legs(p,lt,lk,rt,rk,la=-4,ra=-4):
    p.L('UpperLeg',lt,0,la).L('LowerLeg',lk).L('Foot',-(lt+lk)*0.9)
    p.R('UpperLeg',rt,0,ra).R('LowerLeg',rk).R('Foot',-(rt+rk)*0.9); return p
def guard(p,lead=1.0):
    p.L('Shoulder',0,0,0).L('UpperArm',-50,0,58).L('LowerArm',0,128,0).L('Hand',0,0,-10)
    p.R('UpperArm',-28,0,66).R('LowerArm',0,138,0).R('Hand',0,0,-10); return p
STANCE=P()
STANCE.hip(0,-0.07,0).t('Hips',0,28,0).t('Spine',6,-8,0).t('Chest',4,-8,0).t('UpperChest',4,-6,0).t('Neck',-6,-3,0).t('Head',-6,-3,0)
guard(STANCE)
# lead (left) leg forward, rear (right) leg back; hips yawed right so legs are rotated too
legs(STANCE,-30,38,14,30,la=-6,ra=-10)

idle=Clip('Idle',2.4,loop=True)
a=STANCE.c(); b=STANCE.c().hip(0,-0.085,0).add('UpperChest',3).add('Head',-2).add('LeftUpperArm',-3).add('RightUpperArm',-3)
legs(b,-31,42,15,34,la=-6,ra=-10)
idle.k(0,a).k(1.2,b).k(2.4,a)

def runkey(ph,amp,knee,arm,bob,lean,base_h):
    s=np.sin(ph);c=np.cos(ph)
    p=P(ARMS_DOWN)
    p.t('Hips',0,-s*8*amp,0).t('Spine',lean,0,0).t('Chest',0,s*12*amp,0).t('UpperChest',2,s*4*amp,0).t('Head',-lean*0.7,-s*3,0)
    lt=-amp*38*s-4*amp; rt=amp*38*s-4*amp
    lk=12+knee*max(0,np.cos(ph+0.6))+8*amp; rk=12+knee*max(0,np.cos(ph+np.pi+0.6))+8*amp
    p.L('UpperLeg',lt,0,-2).L('LowerLeg',lk).L('Foot',-(lt+lk)*0.55+8*amp*max(0,-c))
    p.R('UpperLeg',rt,0,-2).R('LowerLeg',rk).R('Foot',-(rt+rk)*0.55+8*amp*max(0,c))
    p.L('UpperArm',arm*s,0,70).L('LowerArm',0,55+35*amp,0).L('Hand',0,0,-15)
    p.R('UpperArm',-arm*s,0,70).R('LowerArm',0,55+35*amp,0).R('Hand',0,0,-15)
    p.hip(0,base_h+bob*abs(np.cos(ph)),0)
    return p
walk=Clip('Walk',1.0,loop=True,ease=False)
run=Clip('Run',0.66,loop=True,ease=False)
for i in range(9):
    ph=i/8*2*np.pi
    walk.k(i/8*1.0,runkey(ph,0.55,40,28,0.03,4,-0.04))
    run.k(i/8*0.66,runkey(ph,1.0,75,48,0.06,14,-0.08))
# Air (jump)
air=Clip('Air',0.6,loop=True)
pa=P(ARMS_DOWN).t('Spine',8).t('Head',-6).L('UpperArm',-20,0,45).R('UpperArm',10,0,50).L('LowerArm',0,70).R('LowerArm',0,70)
legs(pa,-60,85,10,55)
pb=pa.c().add('LeftUpperArm',-5,0,-5).add('RightUpperArm',5,0,-5)
air.k(0,pa).k(0.3,pb).k(0.6,pa)

# ---------- player attacks ----------
# 1: lead jab (left)
j=Clip('Jab',0.40,ev={'hit':(0.08,0.17),'cancel':0.22,'bone':'LeftHand'})
j0=STANCE.c()
j1=STANCE.c().hip(0,-0.09,0.06).t('Hips',0,40,0).t('Spine',8,-4).t('Chest',4,10).t('UpperChest',2,8).t('Head',-6,-30)
j1.L('UpperArm',-8,80,8).L('LowerArm',0,8,0).L('Hand',0,0,0)
legs(j1,-34,34,18,26,la=-6,ra=-10)
j.k(0,j0).k(0.10,j1).k(0.17,j1).k(0.40,j0)
# 2: rear cross (right)
x=Clip('Cross',0.44,ev={'hit':(0.10,0.20),'cancel':0.25,'bone':'RightHand'})
x1=STANCE.c().hip(0,-0.10,0.1).t('Hips',0,-12,0).t('Spine',10,-10).t('Chest',4,-8).t('UpperChest',2,-6).t('Head',-8,28)
x1.R('UpperArm',-8,74,8).R('LowerArm',0,6,0).R('Hand',0,0,0)
x1.L('UpperArm',-40,0,62).L('LowerArm',0,135,0)
legs(x1,-28,32,22,18,la=-6,ra=-6); x1.R('Foot',-10)
x.k(0,STANCE).k(0.11,x1).k(0.20,x1).k(0.44,STANCE)
# 3: spinning roundhouse (right leg), full 360 spin
sp=Clip('SpinKick',0.68,ev={'hit':(0.24,0.42),'cancel':0.55,'bone':'RightFoot','aoe':1})
s0=STANCE.c()
s1=STANCE.c().t('Hips',0,120,0).hip(0,-0.06,0)
s2=P(ARMS_DOWN).t('Hips',-6,260,22).hip(0,0.02,0).t('Spine',-6,0,-10).t('Chest',0,-10).t('Head',8,-40,25)
s2.L('UpperArm',-30,0,30).L('LowerArm',0,90).R('UpperArm',20,0,20).R('LowerArm',0,30)
s2.L('UpperLeg',-8,0,-4).L('LowerLeg',18).L('Foot',-10)
s2.R('UpperLeg',-15,0,-80).R('LowerLeg',8).R('Foot',30)
s3=s2.c().t('Hips',-6,390,22)
s4=STANCE.c().t('Hips',0,360+28,0)
sp.k(0,s0).k(0.14,s1).k(0.26,s2).k(0.42,s3).k(0.68,s4)
# heavy: crane palm strike (right) with windup
hv=Clip('HeavyPalm',0.85,ev={'hit':(0.40,0.52),'cancel':0.66,'bone':'RightHand'})
h1=STANCE.c().hip(0,-0.16,-0.06).t('Hips',0,55,0).t('Spine',4,10).t('Chest',0,15).t('Head',-6,-60)
h1.R('UpperArm',35,0,62).R('LowerArm',0,-100,0).R('Hand',0,0,0)
h1.L('UpperArm',-10,70,10).L('LowerArm',0,15,0).L('Hand',0,0,60)
legs(h1,-34,58,22,48,la=-6,ra=-12)
h2=STANCE.c().hip(0,-0.22,0.18).t('Hips',0,-20,0).t('Spine',12,-10).t('Chest',6,-20).t('UpperChest',2,-10).t('Head',-10,50)
h2.R('UpperArm',-4,86,4).R('LowerArm',0,4,0).R('Hand',0,0,70)
h2.L('UpperArm',30,0,60).L('LowerArm',0,120,0)
legs(h2,-46,48,30,10,la=-8,ra=-8)
hv.k(0,STANCE).k(0.30,h1).k(0.40,h2).k(0.56,h2).k(0.85,STANCE)
# special: rising whirlwind kick, 720 spin in air
wk=Clip('Whirlwind',1.0,ev={'hit':(0.25,0.75),'bone':'Hips','aoe':1})
w0=STANCE.c().hip(0,-0.22,0).t('Hips',0,28,0).t('Spine',20)
legs(w0,-60,90,30,80)
w1=P(ARMS_DOWN).hip(0,0.55,0).t('Hips',-5,0,0).t('Spine',-4)
w1.LR('UpperArm',0,0,15).LR('LowerArm',0,20,0)
w1.L('UpperLeg',-50,0,-55).L('LowerLeg',10).R('UpperLeg',-50,0,-55).R('LowerLeg',10)
w2=w1.c().t('Hips',-5,360,0).hip(0,0.65,0); w3=w1.c().t('Hips',-5,720,0).hip(0,0.4,0)
w4=STANCE.c().t('Hips',0,720+28,0)
wk.k(0,STANCE).k(0.18,w0).k(0.30,w1.c().t('Hips',-5,60,0)).k(0.52,w2).k(0.74,w3).k(1.0,w4)
# dodge: forward roll
dg=Clip('Roll',0.55,ev={'iframe':(0.03,0.40)})
d0=P(ARMS_DOWN).hip(0,-0.25,0).t('Spine',35).t('Chest',15).t('Head',30)
d0.LR('UpperArm',-60,0,40).LR('LowerArm',0,90)
legs(d0,-70,100,-10,90)
def roll(a,h):
    p=d0.c().t('Hips',a).hip(0,h,0)
    p.LR('UpperLeg',-110,0,-5).LR('LowerLeg',140).LR('Foot',30); return p
dg.k(0,STANCE).k(0.08,d0).k(0.2,roll(120,-0.5)).k(0.32,roll(250,-0.5)).k(0.42,roll(360,-0.3)).k(0.55,STANCE.c().t('Hips',360,28,0))
# hit reaction
hit=Clip('Hit',0.38)
hr=STANCE.c().hip(0,-0.1,-0.08).t('Spine',-18).t('Chest',-10).t('Head',-20,10).add('LeftUpperArm',20,0,-10).add('RightUpperArm',20,0,-10)
hit.k(0,STANCE).k(0.06,hr).k(0.38,STANCE)
# death: fall on back
dt=Clip('Death',1.1)
d1=STANCE.c().hip(0,-0.2,-0.1).t('Spine',-20).t('Head',-25)
d2=P(ARMS_DOWN).t('Hips',-85,10,0).hip(0,-0.76,-0.3).t('Head',-10,30).LR('UpperArm',0,0,50).LR('LowerArm',0,20)
legs(d2,-10,15,-25,30,la=-10,ra=-14)
d3=d2.c().hip(0,-0.78,-0.32)
dt.k(0,STANCE).k(0.25,d1).k(0.7,d2).k(1.1,d3)
# victory
vc=Clip('Victory',1.4)
v1=P(ARMS_DOWN).t('Hips',0,10,0).t('Spine',-4).t('Head',-12,-10)
v1.R('UpperArm',-10,0,-80).R('LowerArm',0,20).L('UpperArm',0,0,60).L('LowerArm',0,120).L('Hand',0,0,0)
legs(v1,-6,8,4,6,la=-8,ra=-8)
vc.k(0,STANCE).k(0.35,v1).k(1.4,v1)

# ---------- enemy attacks ----------
ep=Clip('EnemyLunge',1.05,ev={'hit':(0.62,0.74),'bone':'RightHand'})
e1=STANCE.c().hip(0,-0.14,-0.08).t('Hips',0,50,0).t('Chest',-4,15).t('Head',-4,-60)
e1.R('UpperArm',40,0,70).R('LowerArm',0,-110)
legs(e1,-30,55,24,45,la=-6,ra=-10)
e2=x1.c().hip(0,-0.12,0.15)
ep.k(0,STANCE).k(0.45,e1).k(0.58,e1).k(0.64,e2).k(0.76,e2).k(1.05,STANCE)
bs=Clip('BruteSlam',1.4,ev={'hit':(0.86,0.98),'bone':'Hips','aoe':1})
b1=P(ARMS_DOWN).hip(0,0.0,-0.05).t('Spine',-14).t('Chest',-8).t('Head',-10)
b1.LR('UpperArm',-30,0,-75).LR('LowerArm',0,50)
legs(b1,-20,20,10,15,la=-10,ra=-10)
b2=P(ARMS_DOWN).hip(0,-0.3,0.12).t('Spine',40).t('Chest',15).t('Head',-30)
b2.LR('UpperArm',55,80,0).LR('LowerArm',0,10)
legs(b2,-55,70,20,60,la=-12,ra=-12)
bs.k(0,STANCE).k(0.75,b1).k(0.86,b2).k(1.0,b2).k(1.4,STANCE)
# stagger knockdown-lite used by heavy hits
kb=Clip('Knockback',0.6)
k1=STANCE.c().hip(0,-0.18,-0.15).t('Spine',-30).t('Chest',-15).t('Head',-25).LR('UpperArm',30,0,30).LR('LowerArm',0,40)
kb.k(0,STANCE).k(0.08,k1).k(0.35,k1).k(0.6,STANCE)


# ---------- air attacks ----------
# 飞拳：空中前冲右直拳
ap=Clip('AirPunch',0.44,ev={'hit':(0.11,0.24),'cancel':0.28,'bone':'RightHand'})
a0=pa.c()
a1=pa.c().t('Hips',0,30,0).t('Spine',6).t('Chest',0,12).t('Head',-6,-30)
a1.R('UpperArm',35,0,62).R('LowerArm',0,-100,0)
a1.L('UpperArm',-40,0,62).L('LowerArm',0,130,0)
a2=pa.c().t('Hips',0,-18,0).t('Spine',16).t('Chest',4,-10).t('UpperChest',2,-6).t('Head',-12,26)
a2.R('UpperArm',-6,80,6).R('LowerArm',0,6,0).R('Hand',0,0,0)
a2.L('UpperArm',-40,0,62).L('LowerArm',0,135,0)
legs(a2,-70,95,20,60)
ap.k(0,a0).k(0.08,a1).k(0.13,a2).k(0.24,a2).k(0.44,a0)
# 飞脚：右腿前伸的俯冲飞踢
fk=Clip('FlyingKick',0.62,ev={'hit':(0.15,0.52),'cancel':0.56,'bone':'RightFoot'})
k1=pa.c().t('Spine',10).t('Head',-8)
k1.R('UpperLeg',-95,0,-6).R('LowerLeg',125).R('Foot',-20)
k1.L('UpperLeg',-25,0,-6).L('LowerLeg',70).L('Foot',-30)
k1.L('UpperArm',-45,0,58).L('LowerArm',0,125,0).R('UpperArm',-30,0,66).R('LowerArm',0,135,0)
k2=P(ARMS_DOWN).t('Hips',-12,-25,0).t('Spine',-10).t('Chest',-6,10).t('Head',8,15)
k2.R('UpperLeg',-80,0,-4).R('LowerLeg',4).R('Foot',35)
k2.L('UpperLeg',25,0,-6).L('LowerLeg',95).L('Foot',-20)
k2.L('UpperArm',-55,0,50).L('LowerArm',0,110,0).R('UpperArm',40,0,55).R('LowerArm',0,30,0)
fk.k(0,pa).k(0.1,k1).k(0.17,k2).k(0.5,k2).k(0.62,pa)

def sample(clip,t):
    ks=clip.keys
    if clip.loop: t=t%clip.dur
    if t<=ks[0][0]: return ks[0][1]
    for (t0,p0),(t1,p1) in zip(ks,ks[1:]):
        if t<=t1:
            u=(t-t0)/(t1-t0) if t1>t0 else 1
            if clip.ease: u=u*u*(3-2*u)
            p=P(); p.r=p0.r+(p1.r-p0.r)*u; p.h=p0.h+(p1.h-p0.h)*u; return p
    return ks[-1][1]
