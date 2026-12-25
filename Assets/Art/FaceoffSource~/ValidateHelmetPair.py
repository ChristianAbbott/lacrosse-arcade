"""Check full helmet geometry at every 60 Hz source frame in the staged two-player preview.
The projected separating-plane gap is a conservative distance lower bound; if the
plane does not separate the clouds, BVH triangle overlap is checked. Not a Unity test.
Run with Blender on Faceoff_V1.blend from the repository root.
"""
import bpy,math,numpy as np,json
from mathutils import Vector as V, Matrix as M, Quaternion
from mathutils.bvhtree import BVHTree
sc=bpy.context.scene;hat=bpy.data.objects['LaxHelmet_v3'];data=json.loads(sc['faceoff']);a=hat.animation_data.action
curves={(f.data_path,f.array_index):f for f in a.fcurves}
def trs(f):
 props=[V([curves[n,i].evaluate(f) for i in range(k)]) for n,k in [('location',3),('rotation_quaternion',4),('scale',3)]]
 return M.LocRotScale(props[0],Quaternion(props[1]),props[2])
hm=hat.matrix_world.inverted();v=[];p=[]
for o in hat.children_recursive:
 if o.type!='MESH':continue
 n=len(v);v.extend([tuple(hm@o.matrix_world@x.co) for x in o.data.vertices]);p.extend([tuple(n+j for j in x.vertices) for x in o.data.polygons])
pts=np.array(v)
def pcloud(m):
 a=np.array(m);return pts@a[:3,:3].T+a[:3,3]
def placement(which,travel=(0,0),yaw=0):
 t=M.Translation(V((.64+travel[0],.90+travel[1],0)))@M.Rotation(math.radians(yaw),4,'Z')
 return (M.Rotation(math.pi,4,'Z')@t) if which else t
def frame(n,t=0):return data[n][0]+t
seq=[]
for n,k in [('Ready',12),('Down',55),('Set',35),('Clamp',16),('Scrum',36)]:
 for i in range(k):
  f=frame(n,min(i,data[n][1]-1));seq.append((f,f,placement(0),placement(1)))
for i in range(43):
 t=i/42;w=max(0,min(1,(t-.32)/.68));w=w*w*(3-2*w);g=math.sin(math.pi*t*.5);back=max(0,min(1,t/.42));back=back*back*(3-2*back)
 seq.append((frame('Win',i),frame('Lose',i),placement(0,(-.56*w,.46*back+.14*g),-90*w),placement(1,(-.32*w,.46*back+.23*g),-90*w)))
start,N=json.loads(sc['run_reference'])
for i in range(N):
 t=i/(N-1);seq.append((start+i,start+i,placement(0,(-.56-.86*t,.60),-90),placement(1,(-.32-.86*t,.69),-90)))
low=(99,-1);overlaps=[]
for i,(fa,fb,a,b) in enumerate(seq):
 A=pcloud(a@trs(fa));B=pcloud(b@trs(fb))
 axis=B.mean(0)-A.mean(0);axis/=np.linalg.norm(axis)
 bound=np.min(B@axis)-np.max(A@axis)
 if bound<=0:
  ta=BVHTree.FromPolygons(A.tolist(),p);tb=BVHTree.FromPolygons(B.tolist(),p)
  if ta.overlap(tb):overlaps.append(i)
 low=min(low,(bound,i))
print('HELMET bound',low,'game metres',low[0]*2.12/1.794,'overlaps',overlaps,'frames',len(seq),flush=True)
