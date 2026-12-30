// The goal net: white cords with see-through holes. The cords are worked out per pixel instead of read from a picture, so
// from far away they blend into an even haze and do not flicker. uv counts holes.
Shader "Crosse/GoalNet"
{
    Properties
    {
        _Tint("Cord colour", Color) = (1,1,1,1)
        _Cord("Cord thickness, share of a hole", Range(0.02,0.5)) = 0.17
    }
    SubShader
    {
        // before the other see-through things, so the aim marks and the ball's trail are drawn over it
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "StadiumNight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Cord;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 ws:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; float fog:TEXCOORD3; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.normal = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            // cord met between 0 and x, so the difference of two of these is exactly how much of a pixel is cord
            float2 sum(float2 x) { return floor(x) * _Cord + min(frac(x), _Cord); }
            half4 frag(Varyings i):SV_Target
            {
                float2 wide = max(fwidth(i.uv), .0005);
                float2 cord = saturate((sum(i.uv + wide * .5) - sum(i.uv - wide * .5)) / wide);
                float cover = 1 - (1 - cord.x) * (1 - cord.y);
                Light l = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float3 n = normalize(i.normal);
                float side = abs(dot(n, l.direction)); // lit from either side
                half3 color = _Tint.rgb * lerp(.74, .98, side) * lerp(.80, 1, l.shadowAttenuation);
                // up close the cords are round: a little darker along the edges
                float2 across = abs(frac(i.uv) / _Cord - .5) * 2;
                float2 on = step(across, 1);
                float round = max(on.x * (1 - across.x * across.x), on.y * (1 - across.y * across.y));
                color *= lerp(1, lerp(.72, 1.04, round), saturate(1 - max(wide.x, wide.y) * 5));
                if (_StadiumNight.x > .5) color = StadiumFigure(color, i.ws, float3(0, 1, 0));
                return half4(MixFog(color, i.fog), cover * _Tint.a);
            }
            ENDHLSL
        }
    }
}
