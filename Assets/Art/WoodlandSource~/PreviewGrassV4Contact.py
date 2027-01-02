# Independent close-up of the real pressure fixture. No live gameplay claims.
import os
exec(open(os.path.join(os.path.dirname(__file__), 'PreviewGrassV4.py')).read().split('# Render actual existing')[0])
# Keep the actual player's right cleat as a test fixture, isolate the grass around it.
for c in s.collection.children:
 if c!=grass:c.hide_render=True
fixture=D.collections.new('Animated sole contact fixture');s.collection.children.link(fixture)
source=D.collections['V3 ready']
parts=[o for o in source.objects if o.type=='MESH' and o.name.startswith('Cleat') and (' R /' in o.name or 'Cleat_R' in o.name)]
allpoints=[o.matrix_local@v.co for o in parts for v in o.data.vertices]
mn=np.min(np.array(allpoints),axis=0);mx=np.max(np.array(allpoints),axis=0);center=(mn+mx)/2;center[2]=mn[2]
boot=D.objects.new('Current athlete cleat',None);fixture.objects.link(boot)
for o in parts:
 ob=D.objects.new(o.name+' contact',o.data.copy());fixture.objects.link(ob);ob.parent=boot
 ob.matrix_local=Matrix.Translation(Vector(-center))@o.matrix_local
 # Use the authored boot mesh and material colors, not a substitute.
 for m in ob.data.materials:
  if m and m.use_nodes:
   p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
   if p:m.diffuse_color=p.inputs['Base Color'].default_value
 if ob.data.color_attributes:
  pass
 # Workbench vertex color uses per-point values; preserve per-material shoe colors.
 me=ob.data;attrs=me.color_attributes
 attr=attrs.new(name='V4Shoe',type='FLOAT_COLOR',domain='CORNER')
 for poly in me.polygons:
  mat=me.materials[poly.material_index] if len(me.materials) else None
  col=mat.diffuse_color if mat else (.1,.12,.13,1)
  for idx in poly.loop_indices:attr.data[idx].color=col
 attrs.active_color=attr
# Tight crop with a few meters of real tile blades. Same channels and height as V4.
pos=(7.30,-8.85,.52);target=(7.35,-10.10,.07)
cam=camera('Pressure demonstration',pos,target,55)
x,z=allblades[:,0],allblades[:,1]
blades=allblades[(x>4.8)&(x<10)&(z>7.5)&(z<13)]
first=raw[0];o=make_mesh('Actual V4 geometry',blades,pos,0,first['pixels'])
o.data.color_attributes.active_color=o.data.color_attributes['V4Color']
# Populate a fine ground mesh with the same Turf and pressure colors. This is the
# isolated offline test's surface; in Unity the ground has no added geometry.
xx=np.linspace(4.5,10.5,181,dtype=np.float32);zz=np.linspace(7,13,181,dtype=np.float32)
X,Z=np.meshgrid(xx,zz);X=X.ravel();Z=Z.ravel();N=len(xx)
verts=np.stack((X,-Z,np.zeros_like(X)),1)
idx=np.arange((N-1)*(N-1),dtype=np.int32);i=idx%(N-1);j=idx//(N-1);k=j*N+i
quads=np.stack((k,k+N,k+N+1,k+1),1)
me=D.meshes.new('Fixture floor');me.from_pydata(verts,[],quads);me.update();floor=D.objects.new('V4 ground color',me);fixture.objects.link(floor)
a=me.color_attributes.new(name='V4Floor',type='FLOAT_COLOR',domain='POINT');me.color_attributes.active_color=a
base=turf(X,Z)
grain=noise((X*.91+Z*.42)*32,(Z*.91-X*.42)*65)-.5;clump=noise(X*5.7,Z*5.7)-.5
s.render.engine='BLENDER_WORKBENCH';s.render.resolution_x=720;s.render.resolution_y=450;s.render.resolution_percentage=100
s.display.shading.light='FLAT'
s.display.shading.color_type='VERTEX';s.display.shading.show_shadows=False;s.display.shading.show_cavity=False;s.display.shading.show_specular_highlight=False
s.display.shading.background_type='WORLD';s.world.color=(.1,.15,.10)
s.view_settings.view_transform='Standard';s.view_settings.look='None';s.view_settings.exposure=0
s.render.image_settings.file_format='PNG';s.render.film_transparent=False
s.render.threads_mode='FIXED';s.render.threads=6
os.makedirs(out+'/frames',exist_ok=True)
for f in range(0,72,2):
 entry=raw[f];xp,zp,h=entry['pose'];pixels=entry['pixels'];t=f/24
 boot.location=(float(xp),-float(zp),float(h))
 v,c=geom(blades,pos,t,pixels)
 o.data.vertices.foreach_set('co',v.ravel());o.data.color_attributes['V4Color'].data.foreach_set('color',c.ravel());o.data.update()
 press=sample(X,Z,pixels)[:,2]
 wave=np.sin(X*.73+Z*.43-t*1.6)
 col=base*(1+grain[:,None]*.38+clump[:,None]*.23+wave[:,None]*.022)*(1-.14*press[:,None])
 a.data.foreach_set('color',np.column_stack((col,np.ones(len(col),np.float32))).astype(np.float32).ravel());me.update()
 s.render.filepath=out+'/frames/%03d.png'%(f//2)
 bpy.ops.render.render(write_still=True)
 print('DONE',f,flush=True)
