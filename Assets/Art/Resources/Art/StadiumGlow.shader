// Light you can see at night, and the soft shadows the light towers throw. Colours are premultiplied: alpha 0 only adds light,
// black with alpha only darkens. One small mesh each; see StadiumNight.cs.
//   uv0 = where in the shape, uv1 = (corner offset x, y in metres, kind: 0 lamp face, 1 halo, 2 beam, 3 shadow)
Shader "Crosse/StadiumGlow"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" "IgnoreProjector"="True" }
        Pass
        {
            Name "Glow"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; float3 shape:TEXCOORD1; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 ws:TEXCOORD0; float3 normal:TEXCOORD1; float4 color:COLOR; float2 uv:TEXCOORD2; nointerpolation float kind:TEXCOORD3; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                float3 n = TransformObjectToWorldDir(i.normalOS);
                o.color = i.color;
                if (i.shape.z > .5 && i.shape.z < 1.5)
                {
                    float3 to = _WorldSpaceCameraPos - ws;
                    float d = max(length(to), .01);
                    to /= d;
                    o.color.rgb *= lerp(.30, 1, smoothstep(-.2, .8, dot(to, n))); // brightest looking into the lamps
                    float3 right = normalize(float3(to.z, 0, -to.x) + float3(1e-5, 0, 0));
                    float3 up = cross(to, right);
                    ws += right * i.shape.x + up * i.shape.y + to * min(1.2, d * .5); // in front of its own tower
                }
                o.ws = ws;
                o.normal = n;
                o.uv = i.uv;
                o.kind = i.shape.z;
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                if (i.kind < .5) return half4(i.color.rgb, 1);
                if (i.kind < 1.5)
                {
                    float r = length(i.uv);
                    float glow = saturate(1 - r);
                    return half4(i.color.rgb * (glow * glow * glow + .8 * pow(glow, 12)), 0);
                }
                if (i.kind < 2.5)
                {
                    // the air in a beam: thickest through its middle, gone before the ground and close to the camera
                    float3 to = _WorldSpaceCameraPos - i.ws;
                    float d = length(to);
                    float through = abs(dot(normalize(i.normal), to / d));
                    float fade = (1 - i.uv.y) * (1 - i.uv.y) * smoothstep(3, 14, d);
                    return half4(i.color.rgb * (through * through * fade), 0);
                }
                // a standing player: legs, shoulders, head, softer the farther it falls
                float v = i.uv.y, soft = lerp(.10, .30, v);
                float wide = v < .5 ? lerp(.36, .50, v * 2) : v < .8 ? .50 : lerp(.50, .20, saturate((v - .8) / .1));
                float a = 1 - smoothstep(wide - soft, wide + soft, abs(i.uv.x));
                a *= smoothstep(-.02, .05, v) * (1 - smoothstep(.86, 1, v)) * lerp(1, .55, v);
                return half4(0, 0, 0, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
