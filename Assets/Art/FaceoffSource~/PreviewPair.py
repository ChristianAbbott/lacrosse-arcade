"""Visual demonstration of the staggered two-player draw and exit. Does not simulate gameplay.
From repo root, set FACE_RENDER_DIR to a scratch output folder and run:
blender -b Assets/Art/FaceoffSource~/Faceoff_V1.blend -P Assets/Art/FaceoffSource~/PreviewPair.py -- animate
Use -- validate for sampled helmet and stick overlap checks, or -- test for stills.
"""
import bpy,sys,os,math,json, numpy as np
from mathutils import Vector as V,Matrix as M
from mathutils.bvhtree import BVHTree
D=bpy.data;sc=bpy.context.scene;cam=sc.camera
data=json.loads(sc['faceoff']);r=D.objects['PlayerRig'];root=D.objects['BasePlayer_v1_ROOT'];hat=D.objects['LaxHelmet_v3'];stick=D.objects['FieldStick'];top=D.objects['Top • closed'];guide=D.objects['Guide • closed'];ball=D.objects['Shot']
# Clone the actual rig and attachment hierarchy (pose bones remain independently editable).
roots=[root,hat,stick,top,guide];objs=list(dict.fromkeys([o for base in roots for o in [base,*base.children_recursive]]))
duplicates={}
for ob in objs:
 new=ob.copy();new.name='Orange | '+ob.name;sc.collection.objects.link(new);new.animation_data_clear();duplicates[ob]=new
for ob,new in duplicates.items():
 if ob.parent in duplicates:new.parent=duplicates[ob.parent];new.matrix_parent_inverse=ob.matrix_parent_inverse.copy();new.matrix_basis=ob.matrix_basis.copy()
 for mod in new.modifiers:
  if mod.type=='ARMATURE' and mod.object in duplicates:mod.object=duplicates[mod.object]
# Recolor shared materials per object (leave blue and its shared mesh untouched).
colors={'B_Shirt':(.73,.17,.025,1),'B_ShirtEdge':(.92,.26,.031,1),'B_ShirtTrim':(.96,.54,.14,1),'B_GloveMid':(.58,.105,.015,1),'B_GloveDark':(.105,.020,.008,1),'Field blue':(.72,.16,.019,1),'Knuckle blue':(.86,.24,.03,1),'B_Shorts':(.14,.04,.023,1)}
newmat={}
for name,col in colors.items():
 if name not in D.materials:continue
 original=D.materials[name];mat=original.copy();mat.name='Orange | '+name;mat.diffuse_color=col
 mat.use_nodes=True
 mat.node_tree.nodes.clear()
 shader=mat.node_tree.nodes.new('ShaderNodeBsdfPrincipled');shader.inputs['Base Color'].default_value=col;shader.inputs['Roughness'].default_value=.86
 out=mat.node_tree.nodes.new('ShaderNodeOutputMaterial');mat.node_tree.links.new(shader.outputs[0],out.inputs['Surface'])
 newmat[name]=mat
for ob,new in duplicates.items():
 for slot in new.material_slots:
  if slot.material and slot.material.name in newmat:
   mat=newmat[slot.material.name];slot.link='OBJECT';slot.material=mat
# No extra primitive actor: keep old field, hide off-axis preview landmarks, add a faceoff disc and midfield stripe.
for ob in sc.objects:
 if ob.name.startswith(('Touchline','Markers')):ob.hide_render=True
# the source's backdrop and grass are preserved.
def make_mat(n,col):
 m=D.materials.new(n);m.diffuse_color=col;m.use_nodes=True;m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=col;return m
paint=make_mat('Center line white',(.83,.91,.79,1))
def plane(name,loc,dim,mat):
 bpy.ops.mesh.primitive_plane_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.scale=dim;o.data.materials.append(mat);return o
stripe=plane('Midfield stripe',(0,0,.009),(7,.025,1),paint)
# Draw an arc around the draw on the turf at the same height as the stripe.
cu=D.curves.new('Center circle curve','CURVE');cu.dimensions='3D';cu.bevel_depth=.012;cu.resolution_u=1
spl=cu.splines.new('POLY');spl.points.add(95)
for i,p in enumerate(spl.points):a=2*math.pi*i/96;p.co=(1.65*math.cos(a),1.65*math.sin(a),.014,1)
spl.use_cyclic_u=True;ob=D.objects.new('Midfield circle',cu);sc.collection.objects.link(ob);cu.materials.append(paint)
ball.hide_render=False;ball.hide_viewport=False;ball.scale=(.08462,)*3;ball.location=(0,0,.086)
# World roots are staggered laterally to align each horizontal stick head near the ball.
side=float(os.environ.get('FACE_SIDE','.64'));depth=float(os.environ.get('FACE_DEPTH','.90'))
def placement(which,travel=(0,0),yaw=0):
 t=M.Translation(V((side+travel[0],depth+travel[1],0)))@M.Rotation(math.radians(yaw),4,'Z')
 return (M.Rotation(math.pi,4,'Z')@t) if which else t
poses={}
for f in range(1,sc.frame_end+1):
 sc.frame_set(f);bpy.context.view_layer.update()
 poses[f]=({b.name:b.matrix_basis.copy() for b in r.pose.bones},{o:o.matrix_world.copy() for o in roots})
for o in [r,*roots]:o.animation_data_clear()
def stamp(fa,fb,pa=None,pb=None):
 A=pa or placement(0);B=pb or placement(1)
 for f,t,actor,other in [(fa,A,r,False),(fb,B,duplicates[r],True)]:
  bones,rest=poses[f]
  for b in actor.pose.bones:b.matrix_basis=bones[b.name]
  for o,m in rest.items():(duplicates[o] if other else o).matrix_world=t@m
 bpy.context.view_layer.update()
def frame(n,t=0):return data[n][0]+t
seq=[]
# 60 Hz reference sequence. Real game holds SET/SCRUM as long as needed.
def add(n,k,l=None):
 for i in range(k):seq.append((frame(n,min(i,data[n][1]-1)),frame(n,min(i,data[n][1]-1)),placement(0),placement(1),V((0,0,.086))))
add('Ready',12);add('Down',55);add('Set',35);add('Clamp',16);add('Scrum',36)
for i in range(43):
 t=i/42
 # Illustrative exit travel (the game owns actual direction). Open sideways, away from each other, then pursue.
 w=max(0,min(1,(t-.32)/.68));w=w*w*(3-2*w);g=math.sin(math.pi*t*.5);back=max(0,min(1,t/.42));back=back*back*(3-2*back)
 # blue pulls to its stick side / backs off briefly while rising, orange opens the other way.
 a=placement(0,(-.56*w,.46*back+.14*g),-90*w)
 b=placement(1,(-.32*w,.46*back+.23*g),-90*w)
 step=max(0,(i-9)/33)
 bp=V((-.9*step, -.08*step,.086+.15*math.sin(math.pi*step)))
 seq.append((frame('Win',i),frame('Lose',i),a,b,bp))
if 'run_reference' in sc:
 start,N=json.loads(sc['run_reference'])
 for i in range(N):
  t=i/(N-1);a=placement(0,(-.56-.86*t,.60),-90);b=placement(1,(-.32-.86*t,.69),-90)
  seq.append((start+i,start+i,a,b,V((-.9-.75*t,-.08,.086))))
# Blender mesh vertex trees check helmets and sticks, including opponent intersection.
def tree(objects):
 verts=[];polys=[]
 for o in objects:
  if o.type!='MESH':continue
  off=len(verts);verts+= [o.matrix_world@v.co for v in o.data.vertices];polys.extend(tuple(off+i for i in p.vertices) for p in o.data.polygons)
 return BVHTree.FromPolygons(verts,polys),verts
def vecs(ob):return np.array([tuple(ob.matrix_world@v.co)for v in ob.data.vertices])
def bounds(ob):
 a=np.concatenate([vecs(o)for o in ob.children_recursive if o.type=='MESH']);return a.min(0),a.max(0)
def clearance():
 a,av=tree(hat.children_recursive);b,bv=tree(duplicates[hat].children_recursive)
 # Sample mesh surface points on both helmets. Exact triangle overlap catches intersection.
 gap=min(min(b.find_nearest(v)[3] for v in av[::17]),min(a.find_nearest(v)[3] for v in bv[::17]))
 return len(a.overlap(b)),gap
sc.cycles.samples=2;sc.cycles.use_denoising=False;sc.render.resolution_x=640;sc.render.resolution_y=384;sc.render.resolution_percentage=100;sc.render.use_persistent_data=True;sc.render.image_settings.compression=10
bg={o:o.matrix_world.copy() for o in sc.objects if o.name.startswith(('Wall rail','Canopy')) or (o.type=='MESH' and o.active_material and o.active_material.name=='Backdrop')}
def camera(angle,elev=3.4,lens=114,center=(0,0,.80)):
 for ob,m in bg.items():ob.matrix_world=M.Rotation(math.radians(angle)+.92,4,'Z')@m
 ctr=V(center);cam.location=ctr+M.Rotation(math.radians(angle),3,'Z')@V((0,-10,elev));cam.rotation_mode='QUATERNION';cam.rotation_quaternion=(ctr-cam.location).to_track_quat('-Z','Y');cam.data.lens=lens
outdir=os.path.abspath(os.environ.get('FACE_RENDER_DIR',os.path.join(os.getcwd(),'faceoff_preview_frames')))
os.makedirs(outdir,exist_ok=True)
arg=sys.argv[-1]
if arg=='test':
 sc.render.resolution_x=640;sc.render.resolution_y=384
 for n,f in [('Ready',0),('Set',0),('Clamp',7),('Win',25)]:
  a=frame(n,f);b=frame('Lose',f) if n=='Win' else a
  stamp(a,b);print(n,'helmet',clearance(), 'stick',stick.matrix_world.translation[:],duplicates[stick].matrix_world.translation[:],flush=True)
  for i,(ang,el) in enumerate([(64,3.3),(23,7.1)]):
   camera(ang,el,112 if el<5 else 101)
   sc.render.filepath=os.path.join(outdir,f'test_{n}_{i}.png');bpy.ops.render.render(write_still=True)
elif arg=='validate':
 worst=(99,None);overlap=[];overstick=[];minground=99
 for i in range(0,len(seq),3):
  fa,fb,a,b,bp=seq[i]
  stamp(fa,fb,a,b);hits,gap=clearance();sa,_=tree([stick]);sb,_=tree([duplicates[stick]])
  if hits:overlap.append(i)
  if sa.overlap(sb):overstick.append(i)
  worst=min(worst,(gap,i));minground=min(minground,vecs(stick)[:,2].min(),vecs(duplicates[stick])[:,2].min())
 print('PAIR helmet intersections',overlap,'sampled minimum helmet gap',worst,'stick mesh intersection frames',overstick,'stick ground',minground,flush=True)
else:
 for i in range(int(os.environ.get('FACE_START','0')),len(seq),3):
  fa,fb,a,b,bp=seq[i];stamp(fa,fb,a,b);ball.location=bp
  camera(44,5.3,95 if i<154 else 95-30*min(1,(i-154)/65),(0,0,.86))
  sc.render.filepath=os.path.join(outdir,f'pair_{i//3:03d}.png');bpy.ops.render.render(write_still=True)
