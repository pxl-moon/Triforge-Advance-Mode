// Die Stroemung im HD-Wasser: helle und dunkle Schlieren, die mit dem Wasser nach unten ziehen. Sie liegt ueber Triforges fertigem Wasser
// und nur dort, wo Link schwimmt. Das Tempo kommt aus der ROM (Water.cs), das Aussehen ist nachgebaut.
#include "Triforge.fxh"

float Flow;                    // wie weit das Wasser schon gezogen ist, in Punkten des Spiels (0 .. 1024)
float Strength;                // 0: nichts .. 1: starke Stroemung

// eine Lage Schlieren: schmal, in Richtung der Stroemung lang gezogen und leicht gewunden
float Streaks(float2 at, float wide, float tall, float moved)
{
    float2 p = float2(at.x, at.y - moved);
    p.x += (NoiseAt(float2(at.x / 192.0, p.y / 256.0)).b - 0.5) * 14.0;
    float n = NoiseAt(float2(p.x / wide, p.y / tall)).b;
    return n;
}

float4 CurrentPS(PixelInput input) : COLOR
{
    float3 c = PictureAt(input.Uv);
    float deep = step(0.8, WaterAt(input.Uv));
    float shore = tex2Dlod(WaterInfoSampler, float4(input.Uv, 0.0, 0.0)).g;
    float2 at = WorldAt(input.Uv);
    // zwei Lagen im selben Tempo, damit alles so schnell zieht wie Link; beide wiederholen sich nach 1024 Punkten
    float near = Streaks(at, 48.0, 256.0, Flow);
    float fine = Streaks(at + float2(37.0, 11.0), 26.0, 204.8, Flow);
    float light = 0.7 * smoothstep(0.58, 0.80, near) + 0.6 * smoothstep(0.60, 0.80, fine);
    float dark = smoothstep(0.42, 0.24, near);
    float3 tint = tex2Dlod(WaterTintSampler, float4(input.Uv, 0.0, 0.0)).rgb;
    float much = deep * Strength * lerp(0.35, 1.0, saturate(shore));
    c = lerp(c, tint * 0.6, dark * 0.25 * much);
    c = lerp(c, saturate(tint * 1.25 + float3(0.30, 0.36, 0.42)), saturate(light) * 0.42 * much);
    return Result(c, input.Uv);
}
TECHNIQUE(Current, CurrentPS)
