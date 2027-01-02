# REVIEW ONLY: exact C# blade records and pressure RGBA frames; CPU transcription of
# WoodlandGrassV4.hlsl & WoodlandSurface.shader vertex math. Blender light/shadows
# approximate URP; previous staged scene and real authored player/equipment meshes.
import bpy, numpy as np, math, os, struct, sys
from mathutils import Vector, Matrix
D=bpy.data;s=bpy.context.scene
out=os.path.abspath(os.environ.get('WOODLAND_V4_REVIEW_DIR','woodland_v4'))
hw,hl=21.5,34.
grass=D.collections['02 | Grass blades']
for o in list(grass.objects):D.objects.remove(o,do_unlink=True)
def smooth(a,b,x):
 t=np.clip((x-a)/(b-a),0,1);return t*t*(3-2*t)
def turf(x,z):
 patch=np.sin(x*.71+z*.38)*np.sin(z*.61-x*.29)*.5+.5
 stripe=np.floor(np.clip((z+hl)/(hl/8),0,15.99))%2
 c=np.array([.096,.240,.043])+patch[...,None]*np.array([.053,.070,.021])
 return c*(.917+.166*stripe[...,None])

tile=D.images.load(os.path.join(os.path.dirname(__file__),'../Resources/Art/WoodlandNap.png'))
tile.colorspace_settings.name='Non-Color'
data=np.empty(512*512*4,np.float32);tile.pixels.foreach_get(data)
nap=data.reshape(512,512,4)[:,:,:3]-.5
def read_nap(x,z,period,channel):
 u=x*(512/period)-.5;v=z*(512/period)-.5
 i=np.floor(u).astype(np.int32);j=np.floor(v).astype(np.int32)
 a=(u-i).astype(np.float32);b=(v-j).astype(np.float32)
 return ((channel[j%512,i%512]*(1-a)+channel[j%512,(i+1)%512]*a)*(1-b)
        +(channel[(j+1)%512,i%512]*(1-a)+channel[(j+1)%512,(i+1)%512]*a)*b)
fine=nap@np.array([.23,.20,.12],np.float32)
wide=nap@np.array([.10,.13,.20],np.float32)
def surface(x,z,t,imprint=None):
 sx,sz,press=(0.,0.,0.) if imprint is None else imprint.T
 wave=np.sin(x*.73+z*.43-t*1.6)
 u=x-.085*sx-.009*wave*(1-press);v=z-.085*sz-.009*.45*wave*(1-press)
 grain=read_nap(u,v,4,fine)+read_nap(.8*u+.6*v,.8*v-.6*u,10.7,wide)
 return turf(x,z)*((1+grain+.047*wave)*(1-.33*press+.075*(.8*sx+.6*sz)))[...,None]
def mask(x,z):
 m=.36
 bad=(abs(x)>=hw-m)|(abs(z)>=hl-m)|(abs(z)<m)|(abs(np.hypot(x,z)-3)<m)|((abs(x)<.82)&(abs(z)<.82))
 for sign in [-1,1]:
  dz=z-sign*(hl-7);rad=np.hypot(x,dz)
  bad|=(abs(rad-2.74)<m)|np.where(dz*sign<0,abs(rad-13.5)<m,abs(abs(x)-13.5)<m)
 return bad
def wind(x,z,time):
 swell=np.sin(x*.73+z*.43-time*1.6);cross=np.sin(x*-.38+z*.86-time*1.17);gust=.5+.5*np.sin(x*.21+z*.17-time*.76)
 return np.stack([.012+.014*swell+.012*gust,.006+.010*cross+.006*gust],1)
patterns=[]
with open(out+'/patterns.bin','rb') as f:
 for i in range(8):
  n=struct.unpack('<i',f.read(4))[0]
  patterns.append(np.frombuffer(f.read(n*28),dtype='<f4').reshape(n,7).copy())
profiles=[];triangles=[]
with open(out+'/profiles.bin','rb') as f:
 for i in range(2):
  n=struct.unpack('<i',f.read(4))[0]
  profiles.append(np.frombuffer(f.read(n*16),dtype='<f4').reshape(n,4).copy())
  n=struct.unpack('<i',f.read(4))[0]
  triangles.append(np.frombuffer(f.read(n*4),dtype='<i4').reshape(-1,3).copy())
arr=[]
for layer in [0,1]:
 size=3 if layer else 6
 nx,nz=math.ceil(2*hw/size),math.ceil(2*hl/size);w,l=2*hw/nx,2*hl/nz
 for j in range(nz):
  for i in range(nx):
   pat=(i*3+j+j//3+i//2)%4
   a=patterns[pat*2+layer].copy();a[:,0]+=(-hw+i*w);a[:,1]+=(-hl+j*l)
   a=np.column_stack((a,np.full(len(a),layer,np.float32)));a=a[~mask(a[:,0],a[:,1])]
   arr.append(a)
allblades=np.concatenate(arr)
raw=np.memmap(out+'/contact.bin',mode='r',dtype=np.dtype([('pose','<f4',(3,)),('pixels','u1',(384,384,4))]))
def sample(x,z,pixels):
 if pixels is None:return np.zeros((len(x),3),np.float32)
 u=np.clip((x+hw+.5)/(2*hw+1)*384-.5,0,383);v=np.clip((z+hl+.5)/(2*hl+1)*384-.5,0,383)
 i=u.astype(int);j=v.astype(int);i1=np.minimum(i+1,383);j1=np.minimum(j+1,383);a=(u-i)[:,None];b=(v-j)[:,None]
 val=((pixels[j,i,:3]*(1-a)+pixels[j,i1,:3]*a)*(1-b)+(pixels[j1,i,:3]*(1-a)+pixels[j1,i1,:3]*a)*b)
 val[:,:2]=(val[:,:2]-128)/127;val[:,2]/=255
 return val
def geom_layer(blades,cam,time,pixels,layer):
 x,z,ang,width,height,lean,tone,_=blades.T
 dist=np.sqrt((x-cam[0])**2+(z+cam[1])**2+(.023-cam[2])**2)
 fade=1-smooth(5,10,dist) if layer else 1-smooth(21,34,dist)
 p=sample(x,z,pixels);comp=p[:,2];sw=np.sin(ang);cs=np.cos(ang)
 side,heights,leanweights,tip=profiles[layer].T[:,None,:]
 stride=len(profiles[layer]);v=np.zeros((len(blades),stride,3),np.float32)
 windv=wind(x,z,time)*(1-.75*comp[:,None])+.12*p[:,:2]
 dx=sw[:,None]*width[:,None]*side-cs[:,None]*lean[:,None]*leanweights+windv[:,0,None]*tip**2
 dz=cs[:,None]*width[:,None]*side+sw[:,None]*lean[:,None]*leanweights+windv[:,1,None]*tip**2
 v[:,:,0]=x[:,None]+dx*fade[:,None];v[:,:,1]=-(z[:,None]+dz*fade[:,None])
 v[:,:,2]=.023+height[:,None]*heights*(1-.87*comp[:,None])*fade[:,None]-.04*(1-fade[:,None])
 if cam[2]>1.25:
  ray=v-np.asarray(cam,dtype=np.float32)
  v+=ray*(.86*np.maximum(0,v[:,:,2]-.023)/np.maximum(.01,-ray[:,:,2]))[:,:,None]
 contrast=.19+.81*(1-smooth(2.8,8.8,dist))
 tone=np.round(tone*255)/255
 value=-.26+.58*smooth(0,.94,tip)+.19*(tone[:,None]-.5)
 wave=np.sin(x*.73+z*.43-time*1.6)
 col=turf(x,z)[:,None,:]*((1+contrast[:,None]*value+.047*wave[:,None])*(1-.36*comp[:,None]*(.65+.35*tip)))[:,:,None]
 rgba=np.ones((len(blades),stride,4),np.float32);rgba[:,:,:3]=col*daylight(x,z)[:,None,:]
 return v.reshape(-1,3),rgba.reshape(-1,4)
def geom(blades,cam,time,pixels=None):
 parts=[geom_layer(blades[blades[:,7]==layer],cam,time,pixels,layer) for layer in [0,1]]
 return np.concatenate([p[0] for p in parts]),np.concatenate([p[1] for p in parts])
def mesh_triangles(blades):
 parts=[];offset=0
 for layer in [0,1]:
  n=np.count_nonzero(blades[:,7]==layer);stride=len(profiles[layer])
  parts.append((triangles[layer][None,:,:]+(np.arange(n,dtype=np.int32)*stride+offset)[:,None,None]).reshape(-1,3))
  offset+=n*stride
 return np.concatenate(parts)
# Cycles clamps diffuse light on backfaces even with a custom up normal.
# Use the daytime shader's explicit up-facing illumination on turf and ribbons.
# Approximate the player's soft shadow by projecting the staged meshes onto
# the pitch along LacrosseMatch's sun. This excludes off-pitch shadow casters.
def player_shadows():
 shadow=np.zeros((2048,2048),np.float32)
 for actor in D.collections['05 | Player scale previews'].objects:
  if not actor.instance_collection:continue
  for part in actor.instance_collection.objects:
   if part.type!='MESH':continue
   pts=np.empty((len(part.data.vertices),3),np.float32)
   part.data.vertices.foreach_get('co',pts.ravel())
   m=np.array(actor.matrix_world@part.matrix_local,dtype=np.float32)
   x,y,h=(pts@m[:3,:3].T+m[:3,3]).T
   i=((.5+(x-.41955*h)/(2*hw))*2048).astype(int)
   j=((.5+(.72668*h-y)/(2*hl))*2048).astype(int)
   shadow[j.clip(0,2047),i.clip(0,2047)]=1
 for axis in (0,1):
  shadow=np.maximum.reduce([np.roll(shadow,k,axis) for k in range(-2,3)])
 for axis in (0,1,0,1):
  shadow=sum(np.roll(shadow,k,axis) for k in range(-2,3))*.2
 return shadow
shadow=player_shadows()
def daylight(x,z):
 i=((.5+x/(2*hw))*2048).astype(int).clip(0,2047)
 j=((.5+z/(2*hl))*2048).astype(int).clip(0,2047)
 return np.array([.67,.73,.68],np.float32)+(.47*.76604*1.15)*(1-shadow[j,i,None])*np.array([1,.96,.88],np.float32)
def color_mat(name,attribute=False,texture=False):
 m=D.materials.new(name);m.use_nodes=True;nt=m.node_tree;nt.nodes.clear()
 p=nt.nodes.new('ShaderNodeEmission')
 dest=nt.nodes.new('ShaderNodeOutputMaterial');nt.links.new(p.outputs[0],dest.inputs['Surface'])
 if attribute:
  src=nt.nodes.new('ShaderNodeVertexColor');src.layer_name='V4Color';c=src.outputs['Color']
 else:
  src=nt.nodes.new('ShaderNodeTexImage');src.image=texture;src.interpolation='Linear';src.extension='EXTEND'
  pos=nt.nodes.new('ShaderNodeNewGeometry')
  mul=nt.nodes.new('ShaderNodeVectorMath');mul.operation='MULTIPLY';mul.inputs[1].default_value=(1/(2*hw),-1/(2*hl),0)
  add=nt.nodes.new('ShaderNodeVectorMath');add.operation='ADD';add.inputs[1].default_value=(.5,.5,0)
  nt.links.new(pos.outputs['Position'],mul.inputs[0]);nt.links.new(mul.outputs[0],add.inputs[0]);nt.links.new(add.outputs[0],src.inputs['Vector']);c=src.outputs['Color']
 nt.links.new(c,p.inputs['Color'])
 return m
# Offline full-field sample. Blender image filtering and shadows approximate
# Unity. The runtime instead samples the packed mipmapped tile per fragment.
N=4096
im=D.images.new('V4 runtime turf field sample',width=N,height=N,alpha=True,float_buffer=True);im.colorspace_settings.name='Non-Color'
xx=np.linspace(-hw,hw,N,endpoint=False,dtype=np.float32)+hw/N
zz=np.linspace(-hl,hl,N,endpoint=False,dtype=np.float32)+hl/N
rgba=np.empty((N,N,4),np.float32)
for start in range(0,N,128):
 x,z=np.meshgrid(xx,zz[start:start+128])
 rgba[start:start+len(z),:,:3]=surface(x,z,1.1)*daylight(x,z)
 rgba[start:start+len(z),:,3]=1
im.pixels.foreach_set(rgba.ravel());im.update()
gm=color_mat('V4 actual field palette',texture=im)
for o in D.collections['01 | Field and markings'].objects:
 if o.type=='MESH' and (o.name.startswith('Mowing stripe') or any(m and 'Turf /' in m.name for m in o.data.materials)):
  if o.name.startswith('Mowing stripe'):o.data.materials.clear();o.data.materials.append(gm)
bm=color_mat('V4 actual blade palette',attribute=True)
def make_mesh(name,blades,cam,time,pixels=None):
 v,c=geom(blades,cam,time,pixels)
 tri=mesh_triangles(blades)
 # Blender uses CCW and X,-Z,Y conversion. Mesh arrays are exact blade records.
 me=D.meshes.new(name)
 me.vertices.add(len(v));me.vertices.foreach_set('co',v.ravel())
 me.loops.add(len(tri)*3);me.loops.foreach_set('vertex_index',tri.ravel())
 me.polygons.add(len(tri));me.polygons.foreach_set('loop_start',np.arange(0,len(tri)*3,3,dtype=np.int32))
 me.update(calc_edges=True);me.materials.append(bm)
 att=me.color_attributes.new(name='V4Color',type='FLOAT_COLOR',domain='POINT');att.data.foreach_set('color',c.ravel())
 o=D.objects.new(name,me);grass.objects.link(o);o.visible_shadow=False
 return o
def camera(name,pos,target,fov):
 c=D.cameras.new(name);c.sensor_fit='VERTICAL';c.lens=c.sensor_height/(2*math.tan(math.radians(fov)/2));c.clip_start=.03;c.clip_end=200
 o=D.objects.new(name,c);s.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector(target)-Vector(pos)).to_track_quat('-Z','Y').to_euler();s.camera=o
 return o
def select_blades(cam,close=False):
 x,z,layer=allblades[:,0],allblades[:,1],allblades[:,7]
 d=np.sqrt((x-cam[0])**2+(z+cam[1])**2+(.023-cam[2])**2)
 return allblades[(d<np.where(layer==1,10,34)) & ((d<10) if close else True)]
# Render actual existing game-scale field and player geometry, with the game's
# unrotated gameplay camera positions and vertical FOV values from CameraRig.cs.
s.render.engine='CYCLES';s.cycles.samples=24;s.cycles.use_denoising=False;s.cycles.use_adaptive_sampling=True;s.cycles.adaptive_threshold=.12;s.cycles.adaptive_min_samples=4
s.cycles.max_bounces=1;s.cycles.diffuse_bounces=0;s.cycles.glossy_bounces=0
s.render.threads_mode='FIXED';s.render.threads=8;s.render.resolution_percentage=100
s.view_settings.view_transform='Standard';s.view_settings.look='None';s.view_settings.exposure=-.10
s.render.image_settings.file_format='PNG';s.render.film_transparent=False
views=[('Woodland_Soft_Turf_Solo',(1.2,21.4,3.2),(1.2,9.8,1.3),60,1534,560),
       ('Woodland_Soft_Turf_Ground_Level',(2.9,18.35,.59),(1.1,15.6,.56),56,1000,650),
       ('Woodland_Soft_Turf_Behind_Player',(1.2,24.3,5.4),(1.2,8.8,1),62,1534,560),
       ('Woodland_Soft_Turf_Broadcast',(1.2,26.8,17),(1.2,12.8,.5),50,1100,680)]
for name,pos,target,fov,resx,resy in views:
 cam=camera(name,pos,target,fov)
 blades=select_blades(pos,False)
 # Triangle geometry actually submitted by runtime, excluding collapsed masked and out-of-range roots.
 o=make_mesh('V4 '+name,blades,pos,1.1)
 print('RENDER',name,len(blades),'blades',flush=True)
 s.render.resolution_x=resx;s.render.resolution_y=resy;s.render.filepath=out+'/'+name+'.png'
 bpy.ops.render.render(write_still=True)
 me=o.data;D.objects.remove(o,do_unlink=True);D.meshes.remove(me)
