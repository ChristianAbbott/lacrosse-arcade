// Shared V4 look: short grass, blended mowing pattern and root-to-tip tones.
// Coordinates stay anchored to the local field, not the camera or a moving athlete.
#ifndef CROSSE_WOODLAND_GRASS_V4
#define CROSSE_WOODLAND_GRASS_V4
float4 _WoodlandPitch; // world X,Z of field centre, half-width, half-length
float4 _WoodlandMarkings; // goal Z, arch radius, crease radius, reserved
float WoodlandV4Paint(float2 p)
{
    const float m=.36;
    float2 a=abs(p);
    float mark=step(_WoodlandPitch.z-m,a.x)+step(_WoodlandPitch.w-m,a.y);
    mark+=1-step(m,a.y);
    mark+=1-step(m,abs(length(p)-3));
    mark+=(1-step(.82,a.x))*(1-step(.82,a.y));
    // Both ends, each crease and the semicircular arch plus its straight extensions.
    [unroll] for(int s=-1;s<=1;s+=2)
    {
        float dz=p.y-s*_WoodlandMarkings.x;
        float r=length(float2(p.x,dz));
        mark+=1-step(m,abs(r-_WoodlandMarkings.z));
        mark+=1-step(m,dz*s<0?abs(r-_WoodlandMarkings.y):abs(a.x-_WoodlandMarkings.y));
    }
    return saturate(mark);
}
float WoodlandV4Patch(float2 p)
{
    return sin(p.x*.71+p.y*.38)*sin(p.y*.61-p.x*.29)*.5+.5;
}
float3 WoodlandV4Turf(float2 p)
{
    float stripe=fmod(floor(clamp((p.y+_WoodlandPitch.w)/(_WoodlandPitch.w/8),0,15.99)),2);
    float patch=WoodlandV4Patch(p);
    float3 c=lerp(float3(.085,.195,.037),float3(.132,.265,.063),patch);
    c*=lerp(.96,1.055,stripe);
    return c;
}
float3 WoodlandV4BladeColor(float2 p,float tone,float tip)
{
    float3 baseColor=WoodlandV4Turf(p);
    float3 root=baseColor*float3(.79,.83,.70);
    float3 top=baseColor*float3(1.62,1.56,1.31)+float3(.018,.012,.003);
    return lerp(root,top,smoothstep(0,.83,tip))*lerp(.86,1.14,tone);
}
float2 WoodlandV4Wind(float2 p,float time)
{
    float swell=sin(dot(p,float2(.73,.43))-time*1.6);
    float cross=sin(dot(p,float2(-.38,.86))-time*1.17);
    float gust=.5+.5*sin(dot(p,float2(.21,.17))-time*.76);
    return float2(.012+.014*swell+.012*gust,.006+.010*cross+.006*gust);
}
#endif
