// The night game's light, shared by the grass, trees, players and sticks. StadiumNight.cs sets every value here.
// They are all 0 in a day game, and then nothing in this file changes a colour.
#ifndef CROSSE_STADIUM_NIGHT
#define CROSSE_STADIUM_NIGHT
float4 _StadiumNight;   // x: 1 at night, y: how hard one tower's real shadow is
float4 _StadiumLamp[4]; // xyz: a tower's lamps, w: strength
float4 _StadiumAim[4];  // xyz: the way they point, w: softness of the falloff (m2)
float4 _StadiumWarm;    // xyz: the snack bar's lamp, w: how far it reaches (m)

static const float3 StadiumWhite = float3(1.0, .985, .93);
static const float3 StadiumMoon = float3(.030, .050, .115);

// How much of the towers' light lands here: about 1 on the pitch, fading to nothing in the trees. The same sum as StadiumNight.Level.
float StadiumLevel(float3 ws, float3 n, float wrap)
{
    float sum = 0;
    [unroll] for (int i = 0; i < 4; i++)
    {
        float3 to = _StadiumLamp[i].xyz - ws;
        float d2 = dot(to, to);
        float3 dir = to / sqrt(max(d2, .01));
        float beam = smoothstep(.45, .93, -dot(dir, _StadiumAim[i].xyz));
        sum += beam * _StadiumLamp[i].w / (d2 + _StadiumAim[i].w) * saturate(dot(n, dir) * (1 - wrap) + wrap);
    }
    return sum;
}

float3 StadiumWarm(float3 ws, float3 n)
{
    float3 to = _StadiumWarm.xyz - ws;
    float d = length(to);
    float close = saturate(1 - d / max(_StadiumWarm.w, .01));
    return float3(1.0, .62, .26) * (close * close * 1.9 * saturate(dot(n, to / max(d, .01)) * .6 + .4));
}

// Grass, trees and props: replaces the daylight sum.
float3 StadiumSurface(float3 color, float3 ws, float3 n, float shadow, float wrap)
{
    float level = StadiumLevel(ws, n, wrap);
    float lit = level * 1.16 / (1 + max(level - 1, 0) * .55); // the bright spots do not burn out
    return color * (StadiumMoon + StadiumWhite * lit * lerp(1 - _StadiumNight.y, 1, shadow) + StadiumWarm(ws, n));
}

// Players, sticks and the ball keep their flat tones: dimmer off the pitch, never dark on it.
float3 StadiumFigure(float3 color, float3 ws, float3 n)
{
    float level = saturate(StadiumLevel(ws, float3(0, 1, 0), .35) * 1.15);
    float3 light = lerp(float3(.20, .25, .38), float3(1.03, 1.02, 1.0), level) + StadiumWarm(ws, n) * .35;
    // a hard cool edge from the lamps behind him
    float3 v = normalize(_WorldSpaceCameraPos - ws);
    float away = 1 - saturate(dot(n, v));
    float rim = smoothstep(.62, .70, away) * smoothstep(-.05, .35, n.y) * level;
    return lerp(color, color * light + float3(.20, .23, .27) * rim, _StadiumNight.x);
}
#endif
