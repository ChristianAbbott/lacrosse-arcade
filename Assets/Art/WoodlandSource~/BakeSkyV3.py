"""Original procedurally baked sky: 3D cloud density and lighting, no runtime volumetrics."""
import numpy as np
from scipy.ndimage import map_coordinates, zoom, shift, gaussian_filter
from PIL import Image
from pathlib import Path
from math import pi
rng=np.random.default_rng(1624)
out=Path(__file__).parent
# World bounds, in km. Cloud formations have flat-ish bases, billowy towers and natural spacing.
N=352; Z=96; lo=-18.; hi=18.; zb=.9; zt=3.8
xs=np.linspace(lo,hi,N,dtype=np.float32);zs=np.linspace(zb,zt,Z,dtype=np.float32)
x=xs[None,None,:];y=xs[None,:,None];z=zs[:,None,None]
density=np.zeros((Z,N,N),np.float32)
# A ring of formations plus a few closer overhead formations; no tiling at horizon.
centers=[]
for i in range(17):
 a=i*2*pi/17+rng.uniform(-.12,.12);r=rng.uniform(7,16)
 centers.append((np.cos(a)*r,np.sin(a)*r,rng.uniform(1.0,2.6)))
for _ in range(11):
 a=rng.uniform(0,2*pi);r=rng.uniform(2.8,10);centers.append((np.cos(a)*r,np.sin(a)*r,rng.uniform(.7,1.8)))
for cx,cy,s in centers:
 a=rng.uniform(0,2*pi)
 for j in range(rng.integers(14,24)):
  ox=rng.uniform(-1.4,1.4)*s;oy=rng.uniform(-.65,.65)*s
  xx=cx+np.cos(a)*ox-np.sin(a)*oy;yy=cy+np.sin(a)*ox+np.cos(a)*oy
  # flatten all puffs toward shared lower cloud base; allow taller crowns.
  rz=rng.uniform(.23,.78)*min(1.2,s);rx=rng.uniform(.23,.63)*s;ry=rng.uniform(.22,.58)*s
  cz=1.38+rz*.85+rng.uniform(-.18,.43)
  ix=np.flatnonzero(abs(xs-xx)<rx*1.5);iy=np.flatnonzero(abs(xs-yy)<ry*1.5);iz=np.flatnonzero(abs(zs-cz)<rz*1.5)
  if not(len(ix) and len(iy) and len(iz)):continue
  sl=np.s_[iz[0]:iz[-1]+1,iy[0]:iy[-1]+1,ix[0]:ix[-1]+1]
  d=1-np.sqrt(((x[:,:,ix]-xx)/rx)**2+((y[:,iy,:]-yy)/ry)**2+((z[iz,:,:]-cz)/rz)**2)
  density[sl]=np.maximum(density[sl],d)
# Multi-scale 3D billow noise adds small rounded cauliflower folds, not spheres.
noise=np.zeros_like(density)
for shape,amp in [((9,32,32),.20),((17,64,64),.17),((35,128,128),.12),((65,245,245),.067),((96,352,352),.018)]:
 a=rng.random(shape,dtype=np.float32)-.5
 a=zoom(a,(Z/shape[0],N/shape[1],N/shape[2]),order=1,mode='nearest',prefilter=False)[:Z,:N,:N]
 noise+=a*amp*2
d=np.clip((density+noise-.11)*4.2,0,1)
# Suppress isolated noise outside silhouette.
d*=np.clip((density+.035)*11,0,1)
d*=np.clip((z-1.20)*4,0,1)
sun=np.array([-.53,-.47,.705],np.float32);sun/=np.linalg.norm(sun)
dx=(hi-lo)/(N-1);dz=(zt-zb)/(Z-1)
# Integrate shadow density along sun direction before projecting; softened multiple scattering.
light=np.zeros_like(d)
for step in np.linspace(.14,1.5,10):
 light+=shift(d,(-step*sun[2]/dz,-step*sun[1]/dx,-step*sun[0]/dx),order=1,mode='constant',prefilter=False)
light=np.exp(-light*.36)
del density,noise
W,H=2048,1024
# Blender's equirectangular convention: U measured around world Z from -X; orientation tuned in scene.
lon=(np.arange(W,dtype=np.float32)+.5)/W*2*pi-pi
lat=pi/2-(np.arange(H,dtype=np.float32)+.5)/H*pi
u=np.cos(lat[:,None])*np.cos(lon[None,:]);v=np.cos(lat[:,None])*np.sin(lon[None,:]);w=np.broadcast_to(np.sin(lat[:,None]),u.shape)
up=np.clip(w,0,1)
# Calm blue zenith to pale warm horizon.
haze=np.exp(-up*5.4)
zen=np.array([.105,.30,.58],np.float32);hor=np.array([.62,.78,.86],np.float32)
sky=zen[None,None,:]*(1-haze[...,None])+hor[None,None,:]*haze[...,None]
# Broad soft sun glow, not a distracting visible lens flare.
dot=u*sun[0]+v*sun[1]+w*sun[2];halo=np.clip(dot,0,1)**22
sky+=halo[...,None]*np.array([.13,.092,.047],np.float32)
sky[w<0]=np.array([.53,.66,.71],np.float32)
# Raymarch only the upper region where finite clouds can appear.
mask=w>.055;rr,cc=np.where(mask);U=u[mask];V=v[mask];Wz=w[mask]
n=len(U);trans=np.ones(n,np.float32);acc=np.zeros((n,3),np.float32)
# 52 samples in height; depth-dependent extinction.
steps=52
for i in range(steps):
 h=zb+(zt-zb)*(i+.5)/steps;t=h/Wz
 xx=U*t;yy=V*t
 coords=np.stack([np.full(n,(h-zb)/dz,np.float32),(yy-lo)/dx,(xx-lo)/dx])
 den=map_coordinates(d,coords,order=1,mode='constant',prefilter=False)
 if not np.any(den>.001):continue
 li=map_coordinates(light,coords,order=1,mode='constant',prefilter=False)
 # soft blue-gray underside, warm sunlit white tops.
 shade=np.clip(.14+.74*li+.11*np.clip((h-1.35)/1.6,0,1),0,1)
 cloud=np.array([.29,.39,.51],np.float32)+(np.array([1.18,1.15,1.07],np.float32)-np.array([.29,.39,.51],np.float32))*shade[:,None]
 a=1-np.exp(-den*4.8*(zt-zb)/steps/Wz)
 acc+=trans[:,None]*a[:,None]*cloud
 trans*=1-a
 if i%13==0:print('sky layer',i,flush=True)
clouded=acc+trans[:,None]*sky[mask]
fade=np.clip((Wz-.055)/.13,0,1);fade=fade*fade*(3-2*fade)
sky[mask]=sky[mask]*(1-fade[:,None])+clouded*fade[:,None]
# Encode a plain 2K texture with daylight colors; Unity can sample it once per pixel.
# Tone tame the overbright cloud faces so the sky can be used in LDR.
sky=np.clip(sky,0,1)
srgb=np.where(sky<.0031308,sky*12.92,1.055*sky**(1/2.4)-.055)
Image.fromarray(np.uint8(np.clip(srgb*255+.5,0,255))).save(out/'Woodland_Sky_V3.png',optimize=True)
print('saved baked sky',flush=True)
