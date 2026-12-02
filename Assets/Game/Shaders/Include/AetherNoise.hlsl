#ifndef AETHER_NOISE_INCLUDED
#define AETHER_NOISE_INCLUDED

// Bruits procéduraux partagés par les effets au sol (ManaWave, MudPool, AuraSigil).
float AetherHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

float AetherNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(AetherHash(i), AetherHash(i + float2(1, 0)), f.x),
                lerp(AetherHash(i + float2(0, 1)), AetherHash(i + float2(1, 1)), f.x), f.y);
}

float AetherFbm(float2 p)
{
    return AetherNoise(p) * 0.55 + AetherNoise(p * 2.13 + 7.3) * 0.3 + AetherNoise(p * 4.37 + 19.1) * 0.15;
}

// bande douce centrée sur c, de demi-largeur w
float AetherBand(float x, float c, float w) { return saturate(1.0 - abs(x - c) / max(w, 1e-4)); }

// glyphes : petits traits pseudo-runiques répétés autour d'un anneau (a = angle 0..1, r = position en travers 0..1)
float AetherGlyphs(float a, float r, float count, float seed)
{
    float cell = floor(a * count);
    float2 uv = float2(frac(a * count), r);
    float h = AetherHash(float2(cell, seed)), k = AetherHash(float2(seed, cell + 3.0));
    float stem = AetherBand(uv.x, 0.3 + 0.4 * h, 0.07) * step(0.15, uv.y) * step(uv.y, 0.85);
    float bar = AetherBand(uv.y, 0.25 + 0.5 * k, 0.07) * step(0.2, uv.x) * step(uv.x, 0.8);
    float diag = AetherBand(uv.y - 0.5, (uv.x - 0.5) * (h > 0.5 ? 1.0 : -1.0), 0.09) * step(0.28, uv.x) * step(uv.x, 0.72) * step(0.4, k);
    return saturate(max(stem, max(bar, diag)));
}
#endif
