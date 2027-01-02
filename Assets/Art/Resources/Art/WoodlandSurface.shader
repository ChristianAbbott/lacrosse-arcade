Shader "Crosse/WoodlandSurface"
{
    Properties
    {
        _Tint("Tint", Color) = (1,1,1,1)
        _Turf("Turf texture", Float) = 0
        _Grass("Grass deformation", Float) = 0
        _V3("Woodland V3", Float) = 0
        _V4("Woodland Grass V4", Float) = 0
        _GrassDetail("V4 near layer", Float) = 0
        [NoScaleOffset] _WoodlandNap("Combed grass", 2D) = "gray" {}
        _Foliage("Forest palette", Float) = 0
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
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "StadiumNight.hlsl"
            #include "WoodlandGrassV4.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Turf;
                float _Grass;
                float _V3;
                float _V4;
                float _GrassDetail;
                float _Foliage;
            CBUFFER_END
            TEXTURE2D(_WoodlandNap);
            SAMPLER(sampler_WoodlandNap);
            TEXTURE2D(_WoodlandPressure);
            SAMPLER(sampler_WoodlandPressure);
            float4 _WoodlandPressureBounds;
            float _WoodlandPressureActive;
            float2 PressureUV(float2 ws) { return (ws-_WoodlandPressureBounds.xy)*_WoodlandPressureBounds.zw; }
            float InPressureBounds(float2 uv) { return step(0,uv.x)*step(0,uv.y)*step(uv.x,1)*step(uv.y,1); }
            float4 _WoodlandFeet[28];
            int _WoodlandFootCount;
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; float2 root:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float3 ws:TEXCOORD0; half3 normal:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; half bladeFade:TEXCOORD3; };
            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p=TransformObjectToWorld(input.positionOS.xyz);
                o.bladeFade=1;
                o.color=input.color;
                if (_Grass > .5 && _V4 > .5)
                {
                    float3 root=TransformObjectToWorld(float3(input.root.x,.023,input.root.y));
                    float2 pitchSpace=root.xz-_WoodlandPitch.xy;
                    float tip=input.uv.y;
                    float d=distance(root,_WorldSpaceCameraPos);
                    float fade=lerp(1-smoothstep(21,34,d),1-smoothstep(5,10,d),_GrassDetail);
                    fade*=1-WoodlandV4Paint(pitchSpace);
                    o.bladeFade=fade;
                    float2 uv=PressureUV(root.xz);
                    float4 imprint=SAMPLE_TEXTURE2D_LOD(_WoodlandPressure,sampler_WoodlandPressure,uv,0);
                    float valid=InPressureBounds(uv)*_WoodlandPressureActive;
                    float2 bend=(imprint.rg*255-128)/127*valid;
                    float compression=imprint.b*valid;
                    // Keep roots planted; supple midpoints and tips bow with wind and cleats.
                    // Pressure suppresses breeze, folds the blade and leaves temporary swept grain.
                    float wave;
                    float2 wind=WoodlandV4Wind(root.xz,_Time.y,wave)*(1-.75*compression);
                    p.xz+=(wind+.12*bend)*tip*tip;
                    p.y=root.y+(p.y-root.y)*(1-.87*compression);
                    p=lerp(root,p,fade);
                    p.y-=.04*(1-fade);
                    float3 tint=WoodlandV4BladeColor(pitchSpace,input.color.r,tip,d,wave);
                    // The roots darken under a cleat; the folded tips lose the sunlit highlight.
                    tint*=1-.36*compression*lerp(.65,1,tip);
                    #ifdef UNITY_COLORSPACE_GAMMA
                    tint=LinearToSRGB(tint);
                    #endif
                    o.color=half4(tint,1);
                }
                else if (_Grass > .5 && _V3 > .5)
                {
                    // All vertices of a blade use the same root texel. No athlete loop.
                    float3 root=TransformObjectToWorld(float3(input.root.x,.023,input.root.y));
                    float tip=input.uv.y;
                    float fade=1-smoothstep(17,27,distance(root,_WorldSpaceCameraPos));
                    o.bladeFade=fade;
                    float2 uv=PressureUV(root.xz);
                    float4 imprint=SAMPLE_TEXTURE2D_LOD(_WoodlandPressure,sampler_WoodlandPressure,uv,0);
                    float valid=InPressureBounds(uv)*_WoodlandPressureActive;
                    float2 press=(imprint.rg*255-128)/127*valid;
                    float compression=imprint.b*valid;
                    // Small coherent breeze; directional pressure closes the blade only at its tip.
                    float wave=sin(dot(root.xz,float2(.72,.42))+_Time.y*1.35);
                    float2 wind=float2(.010+.009*wave,.006+.005*sin(root.z*.55-_Time.y*1.1));
                    p.xz+=(wind+.105*press)*tip*tip;
                    p.y=lerp(p.y,root.y+(p.y-root.y)*.29,compression);
                    p=lerp(root,p,fade);
                    p.y-=.035*(1-fade);
                }
                else if (_Grass > .5)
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
                o.ws=p;
                // Gameplay cameras: keep the projected silhouette and lighting of
                // each blade, but fit its depth between the 2 cm turf and 4 cm
                // screen / 5 cm player rings. Cleats still occlude the sprites.
                // Leave grazing close-ups and orthographic views alone.
                if (_Grass > .5 && _V4 > .5 && _WorldSpaceCameraPos.y > 1.25 && unity_OrthoParams.w < .5)
                {
                    float3 ray = p - _WorldSpaceCameraPos;
                    float lift = max(0, p.y - .023);
                    p += ray * ((lift * .86) / max(.01, -ray.y));
                }
                o.positionCS=TransformWorldToHClip(p);
                o.normal=TransformObjectToWorldNormal(input.normalOS);
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            half4 frag(Varyings i):SV_Target
            {
                if (_Grass > .5)
                {
                    if (_V3 > .5) clip(i.bladeFade-.005);
                    else clip(32-distance(i.ws.xz,_WorldSpaceCameraPos.xz));
                }
                half3 color=(_Turf>.5?half3(1,1,1):i.color.rgb)*_Tint.rgb;
                if (_Turf > .5)
                {
                    float2 pitchSpace=i.ws.xz-_WoodlandPitch.xy;
                    bool inPitch=abs(pitchSpace.x)<=_WoodlandPitch.z && abs(pitchSpace.y)<=_WoodlandPitch.w;
                    if (_V4 > .5 && inPitch)
                    {
                        // Linear RGB holds three sizes of combed grass. Let the texture
                        // mips integrate distant fibres instead of resolving individual flecks.
                        float2 uv=PressureUV(i.ws.xz);
                        float3 imprint=SAMPLE_TEXTURE2D(_WoodlandPressure,sampler_WoodlandPressure,uv).rgb;
                        float valid=InPressureBounds(uv)*_WoodlandPressureActive;
                        float2 sweep=(imprint.rg*255-128)/127*valid;
                        float press=imprint.b*valid;
                        float wave=sin(dot(i.ws.xz,float2(.73,.43))-_Time.y*1.6);
                        float2 brushed=pitchSpace-.085*sweep-.009*wave*(1-press)*float2(1,.45);
                        float3 nap=SAMPLE_TEXTURE2D(_WoodlandNap,sampler_WoodlandNap,brushed/4.0).rgb-.5;
                        // A second, rotated scale breaks up repeating patches at midfield.
                        float2 wide=float2(.8*brushed.x+.6*brushed.y,.8*brushed.y-.6*brushed.x);
                        float3 tuft=SAMPLE_TEXTURE2D(_WoodlandNap,sampler_WoodlandNap,wide/10.7).rgb-.5;
                        float grain=dot(nap,float3(.23,.20,.12))+dot(tuft,float3(.10,.13,.20));
                        color=WoodlandV4Turf(pitchSpace)*(1+grain+.047*wave);
                        color*=1-.33*press+.075*dot(sweep,float2(.8,.6));
                        #ifdef UNITY_COLORSPACE_GAMMA
                        color=LinearToSRGB(color);
                        #endif
                    }
                    else if (_V3 > .5)
                    {
                        // Mip-friendly high frequency grain fades instead of shimmering at distance.
                        float2 p=i.ws.xz*31;
                        float pixelSize=max(length(ddx(p)),length(ddy(p)));
                        float grain=(noise(p)-.5)*(1-smoothstep(.4,1.7,pixelSize));
                        float mottling=noise(i.ws.xz*.64)-.5;
                        color*=1+grain*.12+mottling*.10;
                        float2 uv=PressureUV(i.ws.xz);
                        float press=SAMPLE_TEXTURE2D(_WoodlandPressure,sampler_WoodlandPressure,uv).b;
                        color*=1-.055*press*InPressureBounds(uv)*_WoodlandPressureActive;
                    }
                    else
                    {
                        float detail=noise(i.ws.xz*40)*.12+noise(i.ws.xz*.65)*.10;
                        color*=.89+detail;
                    }
                }
                if (_V3 > .5 && _Foliage > .5)
                {
                    // Reuse existing canopy meshes and soften their palette, not their polygon count.
                    float q=saturate((i.color.g*255-110)/87);
                    float3 canopy=lerp(float3(.23,.40,.18),float3(.53,.73,.33),q);
                    float3 bark=i.color.rgb*float3(.94,.97,1);
                    color=lerp(bark,canopy,smoothstep(.035,.065,i.color.g-i.color.r));
                    #ifndef UNITY_COLORSPACE_GAMMA
                    color=pow(max(color,.001),2.2);
                    #endif
                }
                Light l=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 n=normalize(i.normal);
                half diffuse=saturate(dot(n,l.direction));
                if (_Grass>.5) diffuse=.75;
                half3 lit=color*(.58+.53*diffuse*l.shadowAttenuation*l.color);
                if (_V3 > .5)
                {
                    if (_Grass>.5) diffuse=_V4>.5?saturate(l.direction.y):.82;
                    if (_Foliage>.5) diffuse=lerp(.42,diffuse,.58);
                    // Stable warm fill and softer shadow contrast; no change to the scene light.
                    lit=color*(half3(.67,.73,.68)+.47*diffuse*l.shadowAttenuation*l.color);
                    if(_Foliage>.5)
                    {
                        float haze=smoothstep(25,108,distance(i.ws,_WorldSpaceCameraPos))*.22;
                        lit=lerp(lit,half3(.32,.46,.42),haze);
                    }
                }
                if (_StadiumNight.x > .5)
                {
                    // Both faces of a leaf or a blade take the towers' light.
                    float3 facing=_Grass>.5?float3(0,1,0):(float3)n;
                    lit=StadiumSurface(color,i.ws,facing,l.shadowAttenuation,_Foliage>.5?.30:0);
                }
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
