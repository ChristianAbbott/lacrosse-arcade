Shader "Crosse/WoodlandSurface"
{
    Properties
    {
        _Tint("Tint", Color) = (1,1,1,1)
        _Turf("Turf texture", Float) = 0
        _Grass("Grass deformation", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Turf;
                float _Grass;
            CBUFFER_END
            float4 _WoodlandFeet[28];
            int _WoodlandFootCount;
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 ws:TEXCOORD0; half3 normal:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; };
            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 p=TransformObjectToWorld(input.positionOS.xyz);
                if (_Grass > .5)
                {
                    float tip=input.uv.y;
                    float fade=saturate((33-distance(p.xz,_WorldSpaceCameraPos.xz))/10);
                    p.y-=tip*.09*(1-fade);
                    float2 bend=float2(sin(p.x*.7+p.z*.38+_Time.y*1.45),cos(p.z*.55-_Time.y*1.1))*.018;
                    [loop] for(int i=0;i<_WoodlandFootCount;i++)
                    {
                        float2 d=p.xz-_WoodlandFeet[i].xz;
                        float w=saturate(1-length(d)/.48);
                        bend+=normalize(d+float2(.001,.001))*w*.10*_WoodlandFeet[i].w;
                        p.y-=w*tip*.035*_WoodlandFeet[i].w;
                    }
                    p.xz+=bend*tip*fade;
                }
                o.ws=p; o.positionCS=TransformWorldToHClip(p);
                o.normal=TransformObjectToWorldNormal(input.normalOS);
                o.color=input.color; o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            half4 frag(Varyings i):SV_Target
            {
                if (_Grass > .5) clip(32-distance(i.ws.xz,_WorldSpaceCameraPos.xz));
                half3 color=(_Turf>.5?half3(1,1,1):i.color.rgb)*_Tint.rgb;
                if (_Turf > .5)
                {
                    float detail=noise(i.ws.xz*40)*.12+noise(i.ws.xz*.65)*.10;
                    color*=.89+detail;
                }
                Light l=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 n=normalize(i.normal);
                half diffuse=saturate(dot(n,l.direction));
                if (_Grass>.5) diffuse=.75;
                half3 lit=color*(.58+.53*diffuse*l.shadowAttenuation*l.color);
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma target 3.5
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            float4 shadowVert(A a):SV_POSITION
            {
                float3 p=TransformObjectToWorld(a.positionOS.xyz);
                float3 n=TransformObjectToWorldNormal(a.normalOS);
                float3 l=_LightDirection;
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                l=normalize(_LightPosition-p);
                #endif
                float4 clipPos=TransformWorldToHClip(ApplyShadowBias(p,n,l));
                #if UNITY_REVERSED_Z
                clipPos.z=min(clipPos.z,clipPos.w*UNITY_NEAR_CLIP_VALUE);
                #else
                clipPos.z=max(clipPos.z,clipPos.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return clipPos;
            }
            half4 shadowFrag():SV_Target{return 0;}
            ENDHLSL
        }
    }
}
