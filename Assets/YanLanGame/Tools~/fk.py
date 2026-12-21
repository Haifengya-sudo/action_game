import numpy as np
from poses import BONES, IDX
from skel import names  # unity bind positions
PARENT={'Hips':None,'Spine':'Hips','Chest':'Spine','UpperChest':'Chest','Neck':'UpperChest','Head':'Neck',
'LeftShoulder':'UpperChest','LeftUpperArm':'LeftShoulder','LeftLowerArm':'LeftUpperArm','LeftHand':'LeftLowerArm',
'RightShoulder':'UpperChest','RightUpperArm':'RightShoulder','RightLowerArm':'RightUpperArm','RightHand':'RightLowerArm',
'LeftUpperLeg':'Hips','LeftLowerLeg':'LeftUpperLeg','LeftFoot':'LeftLowerLeg','LeftToes':'LeftFoot',
'RightUpperLeg':'Hips','RightLowerLeg':'RightUpperLeg','RightFoot':'RightLowerLeg','RightToes':'RightFoot'}
def Rx(a):a=np.radians(a);c,s=np.cos(a),np.sin(a);return np.array([[1,0,0],[0,c,-s],[0,s,c]])
def Ry(a):a=np.radians(a);c,s=np.cos(a),np.sin(a);return np.array([[c,0,s],[0,1,0],[-s,0,c]])
def Rz(a):a=np.radians(a);c,s=np.cos(a),np.sin(a);return np.array([[c,-s,0],[s,c,0],[0,0,1]])
def solve(p):
    A={};pos={}
    for b in BONES:
        e=p.r[IDX[b]]; R=Rx(e[0])@Ry(e[1])@Rz(e[2])
        par=PARENT[b]
        if par is None: A[b]=R; pos[b]=names[b]+p.h
        else:
            A[b]=A[par]@R; pos[b]=pos[par]+A[par]@(names[b]-names[par])
    ext={'LeftFinger':('LeftHand',np.array([-0.14,0,0])),'RightFinger':('RightHand',np.array([0.14,0,0])),
         'HeadTop':('Head',np.array([0,0.27,0.02])),'LeftToeEnd':('LeftToes',np.array([0,-0.02,0.08])),'RightToeEnd':('RightToes',np.array([0,-0.02,0.08])),
         'Nose':('Head',np.array([0,0.12,0.12]))}
    for k,(b,o) in ext.items(): pos[k]=pos[b]+A[b]@o
    return pos
SEGS=[(b,PARENT[b]) for b in BONES if PARENT[b]]+[('LeftFinger','LeftHand'),('RightFinger','RightHand'),('HeadTop','Head'),('LeftToeEnd','LeftToes'),('RightToeEnd','RightToes'),('Nose','Head')]
