Shader "Crosse/WoodlandSky"
{
    Properties
    {
        [NoScaleOffset] _CloudSky("Baked woodland sky", 2D)="white" {}
        _BakedSky("Use baked sky", Float)=0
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
            CBUFFER_END
            struct A{float4 positionOS:POSITION;};
            struct V{float4 positionCS:SV_POSITION; float3 direction:TEXCOORD0;};
            V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.direction=a.positionOS.xyz;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            half4 frag(V i):SV_Target
            {
                float3 d=normalize(i.direction);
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
