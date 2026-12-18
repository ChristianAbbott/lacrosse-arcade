import bpy,math,struct,gzip,os
from mathutils import Vector
out=os.path.join(os.path.dirname(os.path.abspath(__file__)),'Assets/Art/Resources/Art')
def linear2s(v):return max(0,min(255,round(255*(v*12.92 if v<.0031308 else 1.055*v**(1/2.4)-.055))))
def col(m):
 c=m.diffuse_color if m else (.6,.6,.6,1)
 return bytes([linear2s(v) for v in c[:3]]+[255])
def export(name,objects,transform,limit=100000):
 # evaluated geometry, simplify individual parts if needed; per-vertex colour from material
 verts=[];idx=[];dg=bpy.context.evaluated_depsgraph_get()
 for o in objects:
  if o.type not in ('MESH','CURVE') or o.hide_render:continue
  temp=None
  if o.type=='MESH' and len(o.data.polygons)>limit:
   temp=o.copy();temp.data=o.data.copy();bpy.context.scene.collection.objects.link(temp)
   mod=temp.modifiers.new('Game preview reduction','DECIMATE');mod.ratio=limit/len(o.data.polygons);o=temp
   bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
  e=o.evaluated_get(dg);m=bpy.data.meshes.new_from_object(e,depsgraph=dg);m.calc_loop_triangles()
  # group vertices by source vertex and colour for smooth normal interpolation, separate materials
  seen={};T=transform@e.matrix_world
  for p in m.loop_triangles:
   color=col(m.materials[p.material_index] if p.material_index<len(m.materials) else None)
   for vi in reversed(p.vertices):
    key=(vi,color)
    if key not in seen:
     v=T@m.vertices[vi].co;seen[key]=len(verts);verts.append((v.x,v.z,-v.y,color))
    idx.append(seen[key])
  bpy.data.meshes.remove(m)
  if temp:bpy.data.objects.remove(temp,do_unlink=True)
 # quantize to millimeters, bounds fit +/-32m per local mesh; uint32 indices
 with gzip.open(os.path.join(out,name+'.bytes'),'wb',compresslevel=6) as f:
  f.write(struct.pack('<4sII',b'LAM1',len(verts),len(idx)))
  for x,y,z,c in verts:f.write(struct.pack('<hhh',round(x*1000),round(y*1000),round(z*1000))+c)
  f.write(struct.pack('<%dI'%len(idx),*idx))
 print(name,len(verts),len(idx)//3,flush=True)
from mathutils import Matrix
if 'stick_fit' in bpy.data.filepath:
 bpy.context.scene.frame_set(1)
 root=next(o for o in bpy.data.objects if o.name.startswith('Stick_ROOT'))
 pocket=next(o for o in root.children_recursive if o.name.startswith('PocketSeat'))
 t=Matrix.Scale(2.12/1.794,4) @ Matrix.Translation(-pocket.location) @ root.matrix_world.inverted()
 export('StickFitV4',[o for o in root.children_recursive if 'Ball /' not in o.name],t,3000)
else:
 for i in range(5):
  c=bpy.data.collections['Tree species %d'%i]
  # collections unlinked; link temporarily to evaluate objects; hidden originals skipped.
  bpy.context.scene.collection.children.link(c);bpy.context.view_layer.update()
  export('WoodlandTree%d'%i,list(c.all_objects),Matrix.Identity(4),8000)
  bpy.context.scene.collection.children.unlink(c)
