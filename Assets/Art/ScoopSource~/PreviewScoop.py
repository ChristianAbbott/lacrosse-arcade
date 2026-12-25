import bpy,sys,os,math,json
from pathlib import Path
output=Path(os.environ.get('SCOOP_PREVIEW_DIR','/tmp/ground_ball_scoop_preview'));output.mkdir(parents=True,exist_ok=True)
from mathutils import Matrix as M,Vector as V
D=bpy.data;sc=bpy.context.scene;cam=sc.camera
data=json.loads(sc['groundball_scoop']);r=D.objects['PlayerRig'];root=D.objects['BasePlayer_v1_ROOT'];hat=D.objects['LaxHelmet_v3'];stick=D.objects['FieldStick'];top=D.objects['Top • closed'];guide=D.objects['Guide • closed'];ball=D.objects['Shot']
roots=[root,hat,stick,top,guide]
ball.hide_render=False
for o in sc.objects:
 if o.name.startswith(('Touchline','Markers')):o.hide_render=True
bg={o:o.matrix_world.copy() for o in sc.objects if o.name.startswith(('Wall rail','Canopy')) or (o.type=='MESH' and o.active_material and o.active_material.name=='Backdrop')}
sc.cycles.samples=4;sc.cycles.use_denoising=False;sc.render.resolution_x=570;sc.render.resolution_y=380;sc.render.resolution_percentage=100;sc.render.use_persistent_data=True;sc.render.image_settings.compression=11
arg=sys.argv[-1];test=arg=='test'
if test:sc.render.resolution_x=420;sc.render.resolution_y=300;sc.cycles.samples=2
poses={}
for mode,(start,N,_,C,S,trav,bps) in data.items():
 if arg=='stationaryfix' and mode!='Stationary':continue
 if arg=='stationaryfix':frames=[3,6,9,12,15]
 elif arg=="contact":frames=[C]
 elif test:frames=[0,C-5,C,S,S+7,N-1]
 else:frames=list(range(0,N,3))+([N-1] if (N-1)%3 else [])
 for f in frames:
  sc.frame_set(start+f);bpy.context.view_layer.update();poses[(mode,f)]=({b.name:b.matrix_basis.copy() for b in r.pose.bones},{o:o.matrix_world.copy() for o in roots},V(trav[f]),V(bps[f]))
for o in [r,*roots,ball,cam,cam.data]:o.animation_data_clear()
for (mode,f),(bones,mats,travel,bp) in poses.items():
 # Camera on the guide-hand side to show the hip clearance.
 angle=42
 if mode=='Contested':angle=44
 if test:angle=42
 if arg=="contact":angle=-19
 ang=math.radians(angle)
 for o,m in bg.items():o.matrix_world=M.Rotation(ang+.92,4,'Z')@m
 for b in r.pose.bones:b.matrix_basis=bones[b.name]
 for o,m in mats.items():o.matrix_world=M.Translation(travel)@m
 ball.location=bp+travel
 # Pan with the athlete; still see approach to fixed ball. 75% tracking.
 focus=V((-.31,-.84,.81))+travel*.78
 cam.location=focus+M.Rotation(ang,3,'Z')@V((0,-10,2.8))
 cam.rotation_mode='QUATERNION';cam.rotation_quaternion=(focus-cam.location).to_track_quat('-Z','Y')
 cam.data.lens=100 if mode=='Stationary' else 92
 bpy.context.view_layer.update()
 sc.render.filepath=str(output / f'{"test_" if test else "front_" if arg=="contact" else ""}{mode}_{f:03}.png')
 bpy.ops.render.render(write_still=True)
