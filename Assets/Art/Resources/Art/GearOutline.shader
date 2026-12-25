// Dark outline for the stick and the ball: the mesh again, a little fatter and inside out.
Shader "Crosse/GearOutline"
{
    Properties
    {
        _Color("Color", Color) = (0.067,0.071,0.086,1)
        _Width("Width (m)", Float) = 0.010
        _Back("Pushed away from the camera (m), so it does not show through grooves", Float) = 0.025
        _FromUV("Direction from uv1 (1) or the normal (0)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="UniversalForward" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Width;
                float _Back;
                float _FromUV;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float3 hull:TEXCOORD1; };
            struct Varyings { float4 positionCS:SV_POSITION; float fog:TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                float3 n = normalize(TransformObjectToWorldNormal(lerp(i.normalOS, i.hull, _FromUV)) + float3(0, 1e-5, 0));
                float depth = abs(TransformWorldToView(ws).z);
                // about one pixel at least, so it does not shimmer in the wide camera
                float pixel = 2 * depth / max(1, _ScreenParams.y * abs(UNITY_MATRIX_P._m11));
                float width = min(max(_Width, pixel * 1.1), _Width * 2.2);
                o.positionCS = TransformWorldToHClip(ws + n * width - normalize(GetWorldSpaceViewDir(ws)) * _Back);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i):SV_Target { return half4(MixFog(_Color.rgb, i.fog), 1); }
            ENDHLSL
        }
    }
}
