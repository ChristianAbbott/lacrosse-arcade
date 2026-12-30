Shader "Crosse/WoodlandSky"
{
    Properties
    {
        [NoScaleOffset] _CloudSky("Baked woodland sky", 2D)="white" {}
        _BakedSky("Use baked sky", Float)=0
        _Night("Night sky", Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CloudSky);
            SAMPLER(sampler_CloudSky);
            CBUFFER_START(UnityPerMaterial)
                float _BakedSky;
                float _Night;
            CBUFFER_END
            struct A{float4 positionOS:POSITION;};
            struct V{float4 positionCS:SV_POSITION; float3 direction:TEXCOORD0;};
            V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.direction=a.positionOS.xyz;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            float hash3(float3 p){return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453);}
            // One possible star in each small block of sky, at least a pixel wide so it does not flicker as the camera moves.
            float stars(float3 d,float blocks,float share)
            {
                float3 cell=floor(d*blocks);
                float pick=hash3(cell);
                float3 at=normalize(cell+.25+.5*float3(hash3(cell+7),hash3(cell+19),hash3(cell+31)));
                float size=max(length(fwidth(d))*.62,.0009);
                float bright=pow(hash3(cell+43),3)*.85+.15;
                float twinkle=.86+.14*sin(_Time.y*(1+2*hash3(cell+3))+pick*600);
                return step(1-share,pick)*bright*twinkle*saturate(1.5-length(d-at)/size);
            }
            half4 night(float3 d)
            {
                float y=saturate(d.y);
                float3 sky=lerp(float3(.022,.042,.105),float3(.004,.009,.032),pow(y,.45));
                sky+=float3(.055,.070,.095)*exp(-y*10); // the towers light up the haze over the trees
                // the day's clouds, thin and lit by the moon
                float u=atan2(d.z,d.x)/6.283185307+.5-.216;
                float v=asin(clamp(d.y,-1,1))/3.141592654+.5;
                float2 dx=ddx(float2(u,v)),dy=ddy(float2(u,v));
                dx.x-=round(dx.x);dy.x-=round(dy.x);
                float3 day=SAMPLE_TEXTURE2D_GRAD(_CloudSky,sampler_CloudSky,float2(u,v),dx,dy).rgb;
                float cloud=smoothstep(.35,.95,day.r/max(day.b,.01))*smoothstep(.015,.09,d.y)*_BakedSky;
                float3 moon=normalize(float3(-.30,.235,.92));
                float off=length(d-moon);
                float px=max(length(fwidth(d)),.0005);
                float disc=1-smoothstep(.030-px,.030+px,off);
                float marks=noise(d.xy*95)*.6+noise(d.xy*190)*.4;
                sky+=stars(d,95,.05)*float3(.85,.92,1.05)*(1-cloud)*smoothstep(.02,.20,y)*(1-smoothstep(.12,.04,off));
                sky=lerp(sky,float3(.022,.032,.062)+float3(.075,.085,.11)*day.r*exp(-off*2.4),cloud*.55);
                sky+=float3(.34,.40,.52)*(.40*exp(-off*15)+.05*exp(-off*4));
                sky=lerp(sky,float3(.96,.95,.88)*(.80+.24*smoothstep(.35,.65,marks)),disc);
                return half4(sky,1);
            }
            half4 frag(V i):SV_Target
            {
                float3 d=normalize(i.direction);
                if(_Night>.5) return night(d);
                if(_BakedSky>.5)
                {
                    // The panorama is equirectangular, with a horizontal repeat seam.
                    // Align its warm sunlit side approximately with FieldBuilder's fixed sun.
                    float u=atan2(d.z,d.x)/6.283185307+.5-.216;
                    float v=asin(clamp(d.y,-1,1))/3.141592654+.5;
                    float2 dx=ddx(float2(u,v)),dy=ddy(float2(u,v));
                    dx.x-=round(dx.x);dy.x-=round(dy.x); // avoid a mip seam at the meridian
                    return half4(SAMPLE_TEXTURE2D_GRAD(_CloudSky,sampler_CloudSky,float2(u,v),dx,dy).rgb,1);
                }
                float y=saturate(d.y);
                float3 sky=lerp(float3(.65,.81,.96),float3(.19,.48,.88),sqrt(y));
                float2 p=d.xz/max(d.y,.09)*1.6+float2(.04,.01)*_Time.y;
                float f=noise(p)*.55+noise(p*2.1)*.27+noise(p*4.2)*.12+noise(p*8.4)*.06;
                float cloud=smoothstep(.56,.74,f)*smoothstep(.025,.18,y);
                return half4(lerp(sky,float3(.96,.97,1),cloud),1);
            }
            ENDHLSL
        }
    }
}
