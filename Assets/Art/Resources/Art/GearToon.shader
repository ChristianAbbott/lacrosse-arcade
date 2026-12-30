// Small cel shade for the stick and the ball: three light steps and a hard glint, colours from the mesh (or _Tint alone).
// The outline is its own shader (GearOutline), so the thin strings do not get one.
Shader "Crosse/GearToon"
{
    Properties
    {
        _Tint("Tint", Color) = (1,1,1,1)
        _UseMeshColor("Use the mesh colours", Float) = 1
        _Shade("Shade step", Range(0,1)) = 0.60
        _Mid("Middle step", Range(0,1)) = 0.86
        _Glint("Glint strength", Range(0,1)) = 0.35
        _GlintSize("Glint size", Range(0,1)) = 0.10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _UseMeshColor;
            float _Shade;
            float _Mid;
            float _Glint;
            float _GlintSize;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "StadiumNight.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 ws:TEXCOORD0; float3 normal:TEXCOORD1; half4 color:COLOR; float fog:TEXCOORD2; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.normal = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            // a hard step, softened over one pixel so it does not crawl
            float edge(float at, float x) { float w = max(fwidth(x), .002); return smoothstep(at - w, at + w, x); }
            half4 frag(Varyings i):SV_Target
            {
                half3 color = lerp(half3(1,1,1), i.color.rgb, _UseMeshColor) * _Tint.rgb;
                Light l = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float3 n = normalize(i.normal), v = normalize(GetWorldSpaceViewDir(i.ws));
                float light = dot(n, l.direction) * lerp(.35, 1, l.shadowAttenuation);
                float tone = lerp(_Shade, _Mid, edge(-.05, light));
                tone = lerp(tone, 1.08, edge(.42, light));
                float shine = edge(1 - _GlintSize, dot(n, normalize(l.direction + v)));
                half3 lit = lerp(color * tone, half3(1,1,1), shine * _Glint * l.shadowAttenuation);
                if (_StadiumNight.x > .5) lit = StadiumFigure(lit, i.ws, n);
                return half4(MixFog(lit, i.fog), 1);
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            float4 shadowVert(A a):SV_POSITION
            {
                float3 p = TransformObjectToWorld(a.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(a.normalOS);
                float3 d = _LightDirection;
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                d = normalize(_LightPosition - p);
                #endif
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, n, d));
                #if UNITY_REVERSED_Z
                c.z = min(c.z, c.w * UNITY_NEAR_CLIP_VALUE);
                #else
                c.z = max(c.z, c.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            half4 shadowFrag():SV_Target { return 0; }
            ENDHLSL
        }
    }
}
