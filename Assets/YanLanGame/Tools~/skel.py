import numpy as np, sys, os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from fbxparse import parse, child, p70
top=parse(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','Models','YanLan_Unity.fbx'))
objs=child(next(t for t in top if t[0]=='Objects'),None) 
O=[t for t in top if t[0]=='Objects'][0]; C=[t for t in top if t[0]=='Connections'][0]
models={}
for n in O[2]:
    if n[0]=='Model':
        models[n[1][0]]=(n[1][1].split(b'\x00')[0].decode(),p70(n))
parent={}
for c in C[2]:
    if c[1][0]==b'OO' and c[1][1] in models and c[1][2] in models: parent[c[1][1]]=c[1][2]
def Rx(a):a=np.radians(a);c,s=np.cos(a),np.sin(a);return np.array([[1,0,0],[0,c,-s],[0,s,c]])
def Ry(a):a=np.radians(a);c,s=np.cos(a),np.sin(a);return np.array([[c,0,s],[0,1,0],[-s,0,c]])
def Rz(a):a=np.radians(a);c,s=np.cos(a),np.sin(a);return np.array([[c,-s,0],[s,c,0],[0,0,1]])
def local(d):
    T=np.eye(4);R=np.eye(4)
    t=d.get('Lcl Translation') or [0,0,0]; r=d.get('Lcl Rotation') or [0,0,0]
    T[:3,3]=t; R[:3,:3]=Rz(r[2])@Ry(r[1])@Rx(r[0]); return T@R
W={}
def world(i):
    if i in W: return W[i]
    m=local(models[i][1])
    if i in parent: m=world(parent[i])@m
    W[i]=m;return m
names={}
for i,(nm,d) in models.items():
    w=world(i); p=w[:3,3].copy(); p[0]=-p[0]  # to Unity (flip X)
    names[nm]=p
    print(f"{nm:15s} parent={models[parent[i]][0] if i in parent else '-':15s} unity_pos={np.round(p,3)}")
print('toe-foot L', names['LeftToes']-names['LeftFoot'])
