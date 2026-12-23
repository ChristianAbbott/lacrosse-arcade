import bpy, math, gzip, struct, os
from mathutils import Vector
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','Resources','Art')
scene=bpy.context.scene
def color(m):
 c=m.diffuse_color if m else (.5,.5,.5,1)
 return bytes([max(0,min(255,round(255*(v*12.92 if v<.0031308 else 1.055*v**(1/2.4)-.055)))) for v in c[:3]]+[255])
def bake(name, objects, to_local, budget):
 objects=[o for o in list(objects) if o.type in ('MESH','CURVE') and not o.hide_render]
 # Retain all real vent, cage, plate and pocket surfaces, reduce dense bevel tessellation for field use.
 for o in objects:
  if o.type=='CURVE':
   o.data.resolution_u=min(o.data.resolution_u,4)
   o.data.bevel_resolution=min(o.data.bevel_resolution,1)
  for md in o.modifiers:
   if md.type=='BEVEL':md.segments=min(md.segments,2)
   if md.type=='SUBSURF':md.levels=min(md.levels,1)
 bpy.context.view_layer.update()
 verts=[];indices=[];meshes=[]
 dg=bpy.context.evaluated_depsgraph_get()
 # Snapshot first, avoid modifying scene while reading evaluated geometry.
 for o in objects:
  e=o.evaluated_get(dg);me=bpy.data.meshes.new_from_object(e,depsgraph=dg)
  meshes.append((o.name,me,e.matrix_world.copy()))
 for n,me,mat in meshes:
  me.transform(mat);me.calc_loop_triangles()
  target=budget(n)
  if len(me.loop_triangles)>target:
   tmp=bpy.data.objects.new('Export temporary',me);scene.collection.objects.link(tmp)
   bpy.ops.object.select_all(action='DESELECT');tmp.select_set(True);bpy.context.view_layer.objects.active=tmp
   md=tmp.modifiers.new('Preview triangle reduction','DECIMATE');md.ratio=target/len(me.loop_triangles);md.use_collapse_triangulate=True
   bpy.ops.object.modifier_apply(modifier=md.name);me=tmp.data
  else:tmp=None
  me.calc_loop_triangles();lookup={}
  for tri in me.loop_triangles:
   mat=me.materials[tri.material_index] if tri.material_index<len(me.materials) else None
   c=color(mat);face=[]
   for i in reversed(tri.vertices):
    key=(i,c)
    if key not in lookup:
     p=to_local(me.vertices[i].co);xyz=tuple(round(v*1000) for v in p)
     assert all(-32768<=v<=32767 for v in xyz)
     lookup[key]=len(verts);verts.append((xyz,c))
    face.append(lookup[key])
   a,b,c=(Vector(verts[k][0]) for k in face)
   if (b-a).cross(c-a).length_squared>0:indices.extend(face)
  if tmp:bpy.data.objects.remove(tmp,do_unlink=True)
  bpy.data.meshes.remove(me)
 assert 3<=len(verts)<=200000 and 3<=len(indices)<=1200000
 path=os.path.join(OUT,name+'.bytes')
 with gzip.GzipFile(path,'wb',compresslevel=9,mtime=0) as f:
  f.write(struct.pack('<4sII',b'LAM1',len(verts),len(indices)))
  for p,c in verts:f.write(struct.pack('<hhh',*p)+c)
  f.write(struct.pack('<%dI'%len(indices),*indices))
 print(name,len(verts),len(indices)//3,os.path.getsize(path),'bounds',[(min(p[i] for p,c in verts),max(p[i] for p,c in verts)) for i in range(3)],flush=True)
def budget_helmet(n):
 if 'one-piece' in n: return 18000
 if 'fitted foam' in n:return 5000
 if 'Cage' in n:return 600
 return 600
if 'Field_Player_V5' in bpy.data.filepath:
 rig=bpy.data.objects['PlayerRig'];h,c,f=[rig.matrix_world@rig.data.bones[n].head_local for n in ['Head','CrownMarker','FrontMarker']]
 u=(c-h).normalized();front=(f-h)-u*(f-h).dot(u);front.normalize();right=u.cross(front).normalized()
 # Blender +X, forward -Y, up +Z; match Quaternion.LookRotation at the source marker frame.
 assert right.x>.99
 def head_local(v):
  v=v-h
  return (v.dot(right),v.dot(u),v.dot(front))
 print('head crown distance',(c-h).length,'front components',head_local(f),flush=True)
 bake('HelmetFitV5',list(bpy.data.collections['HELMET / Lacrosse V5'].all_objects),head_local,budget_helmet)
 head_objs=[o for o in list(bpy.data.collections['PLAYER • Base v1'].all_objects) if o.name.startswith(('Head','Eye','Nose','Smile','Neck'))]
 bake('HeadFitV5',head_objs,head_local,lambda n: 2500 if n.startswith('Head') else 600)
else:
 scale=2.12/1.794
 bake('GoalieProtectorV2',list(bpy.data.collections['GOALIE  |  chest protector'].all_objects),lambda v:(v.x,v.z,-v.y),lambda n:500)
 # The shaft stays on the actual gameplay grip axis. Stretch only the handle below its socket
 # to cover both hand positions. Widen/deepen as authored; use a small depth offset that ramps
 # into the pocket so its ball seat coincides with the unchanged gameplay anchor.
 root=bpy.data.objects['Goalie crosse | butt pivot'];inv=root.matrix_world.inverted()
 seat_z=1.15;seat_y=.1185;socket=.8758
 socketY=(socket-seat_z)*scale
 def stick_local(v):
  v=inv@v
  y=(v.z-seat_z)*scale if v.z>=socket else -1.5+(socketY+1.5)*v.z/socket
  depth_weight=max(0,min(1,(v.z-socket)/(seat_z-socket)))
  return (v.x*scale,y,-(v.y-seat_y*depth_weight)*scale)
 def stick_budget(n):
  if 'rail' in n or 'Scoop' in n:return 1700
  if 'Diamond mesh family' in n:return 400
  if 'attachment loop' in n:return 90
  return 350
 bake('GoalieStickV2',list(root.children_recursive),stick_local,stick_budget)
