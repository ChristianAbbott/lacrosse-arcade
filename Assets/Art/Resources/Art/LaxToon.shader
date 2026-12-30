// Flat cartoon look for the player: 4 fixed tones per material, picked by how much a surface faces up,
// plus a dark outline (inverted hull). Mesh data comes from ToonPlayerModel.cs:
//   uv0 = (palette row, outline width, outline depth push, uses the body tone steps), tangent = welded outline normal,
//   uv1 = (across, up, 1 front / -1 back / 0 none) on the jersey lettering. _Print holds distances (JerseyPrint.cs).
Shader "Crosse/LaxToon"
{
    Properties
    {
        [NoScaleOffset] _Palette("Palette", 2D) = "white" {}
        _Rows("Palette rows", Float) = 1
        _OutlineWidth("Outline width (m)", Float) = 0.017
        _OutlinePush("Outline depth push (m)", Float) = 0.035
        _OutlineColor("Outline color", Color) = (0.067,0.071,0.086,1)
        [NoScaleOffset] _Print("Jersey lettering", 2D) = "black" {}
        _HasPrint("Has lettering", Float) = 0
        [HideInInspector] _OwnsPrint("Lettering made in code", Float) = 0
        _PrintInk("Lettering", Color) = (1,1,1,1)
        _PrintOutline("Lettering outline", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Palette);
        TEXTURE2D(_Print); SAMPLER(sampler_Print);
        CBUFFER_START(UnityPerMaterial)
            float4 _OutlineColor;
            float _Rows;
            float _OutlineWidth;
            float _OutlinePush;
            float _HasPrint;
            float _OwnsPrint;
            float4 _PrintInk;
            float4 _PrintOutline;
        CBUFFER_END
        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float4 info:TEXCOORD0; float3 lettering:TEXCOORD1; };
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "StadiumNight.hlsl"
            struct Varyings { float4 positionCS:SV_POSITION; float3 normal:TEXCOORD0; nointerpolation float2 info:TEXCOORD1; float fog:TEXCOORD2; float3 lettering:TEXCOORD3; float3 ws:TEXCOORD4; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.normal = TransformObjectToWorldNormal(i.normalOS);
                o.lettering = i.lettering;
                o.ws = TransformObjectToWorld(i.positionOS.xyz);
                o.info = i.info.xw;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float up = normalize(i.normal).y * .5 + .5;
                float a = i.info.y > .5 ? .12 : .10, b = i.info.y > .5 ? .32 : .16;
                int tone = up > .93 ? 3 : up > b ? 2 : up > a ? 1 : 0;
                half3 c = LOAD_TEXTURE2D(_Palette, int2(tone, (int)(i.info.x + .5))).rgb;
                // the lettering: .5 is the edge of a letter, .3 the edge of its outline (InkAt and OutlineAt in JerseyPrint)
                float2 at = float2(clamp(i.lettering.x, .002, .998) * .5 + (i.lettering.z < 0 ? .5 : 0), i.lettering.y);
                float d = SAMPLE_TEXTURE2D(_Print, sampler_Print, at).r;
                float w = clamp(fwidth(d) * .7, .004, .2);
                float on = _HasPrint * step(.9, abs(i.lettering.z)) * step(abs(i.lettering.x - .5), .5) * step(abs(i.lettering.y - .5), .5);
                half shade = tone == 0 ? .8 : 1;
                c = lerp(c, _PrintOutline.rgb * shade, on * smoothstep(.3 - w, .3 + w, d));
                c = lerp(c, _PrintInk.rgb * shade, on * smoothstep(.5 - w, .5 + w, d));
                if (_StadiumNight.x > .5) c = StadiumFigure(c, i.ws, normalize(i.normal));
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS:SV_POSITION; float fog:TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                float3 n = normalize(TransformObjectToWorldDir(i.tangentOS.xyz) + float3(0,1e-5,0));
                float depth = abs(TransformWorldToView(ws).z);
                // About one pixel at least, so the outline does not shimmer in the wide camera.
                float pixel = 2 * depth / max(1, _ScreenParams.y * abs(UNITY_MATRIX_P._m11));
                float width = _OutlineWidth * i.info.y;
                width = min(max(width, pixel * 1.15 * i.info.y), width * 2.4);
                float3 view = TransformWorldToView(ws + n * width);
                o.positionCS = TransformWViewToHClip(view);
                // Only the depth moves back: outlines stay on silhouettes and big steps, not on every seam.
                float4 back = TransformWViewToHClip(float3(view.xy, view.z - _OutlinePush * i.info.z));
                o.positionCS.z = back.z / back.w * o.positionCS.w;
                if (i.info.y < .01) o.positionCS = float4(10, 10, 10, 1); // decals and seams have no outline
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i):SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fog), 1); }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            float4 shadowVert(Attributes a):SV_POSITION
            {
                float3 p = TransformObjectToWorld(a.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(a.normalOS);
                float3 l = _LightDirection;
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                l = normalize(_LightPosition - p);
                #endif
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, n, l));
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
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(Attributes i):SV_POSITION { return TransformObjectToHClip(i.positionOS.xyz); }
            half4 frag(float4 p:SV_POSITION):SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS:SV_POSITION; float3 normal:TEXCOORD0; };
            Varyings vert(Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normal = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(Varyings i):SV_Target { return half4(normalize(i.normal), 0); }
            ENDHLSL
        }
    }
}
