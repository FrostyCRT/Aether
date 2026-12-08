// AJOUTÉ (2026-12-08) - cratère de la Pluie de Météores (fusion Boule de feu + Boue), d'après l'illustration de la carte
// (BouleDeFeu + Boue.png) : une TERRE CRAQUELÉE - plaques de pierre gris-brun tachées à l'aquarelle, fines fêlures
// sombres dans les plaques, morceaux de charbon noir, fissures de lave or-orangé entre les plaques (plus larges et plus
// vives au centre), bord de cendre irrégulier moucheté de noir, braises qui scintillent.
// Pas de disque rouge ni d'anneau : les plaques grises dominent, la lave n'est que dans les fissures (≠ télégraphe de
// boss). _Heat (1 -> 0) refroidit la lave (or -> orange sombre -> noir) ; _Spread (0 -> 1) propage les fissures du
// centre vers le bord à l'impact ; _Fade efface le tout à la fin. Unités en mètres (_Scale = diamètre du quad).
Shader "Aether/ScorchedCrater"
{
    Properties
    {
        _Stone("Pierre", Color) = (0.43, 0.41, 0.39, 1)
        _StoneDark("Pierre sombre", Color) = (0.19, 0.18, 0.17, 1)
        _Ash("Cendre", Color) = (0.20, 0.18, 0.17, 1)
        _LavaHot("Lave (cœur)", Color) = (1, 0.78, 0.34, 1)
        _Lava("Lave", Color) = (0.95, 0.46, 0.08, 1)
        _Scale("Diamètre du quad (m)", Float) = 5
        _Radius("Rayon du cratère (m)", Float) = 2
        _Seed("Graine", Float) = 0
        _Heat("Chaleur 0..1", Range(0, 1)) = 1
        _Spread("Propagation 0..1", Range(0, 1)) = 1
        _Fade("Opacité", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-41" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Game/Shaders/Include/AetherNoise.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Stone, _StoneDark, _Ash, _LavaHot, _Lava;
                float _Scale, _Radius, _Seed, _Heat, _Spread, _Fade;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv * 2 - 1; return o; }

            float2 Hash2(float2 p) { return float2(AetherHash(p + _Seed), AetherHash(p + 17.3 + _Seed)); }

            // Voronoï : x = distance au germe le plus proche, y = distance au bord de la cellule, zw = id de la cellule
            float4 Voronoi(float2 p)
            {
                float2 n = floor(p), f = frac(p);
                float2 mg = 0, mr = 0; float md = 8.0;
                for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 o = 0.15 + 0.7 * Hash2(n + g);
                    float2 r = g + o - f;
                    float d = dot(r, r);
                    if (d < md) { md = d; mr = r; mg = g; }
                }
                float ed = 8.0;
                for (int j2 = -2; j2 <= 2; j2++) for (int i2 = -2; i2 <= 2; i2++)
                {
                    float2 g = mg + float2(i2, j2);
                    float2 o = 0.15 + 0.7 * Hash2(n + g);
                    float2 r = g + o - f;
                    if (dot(mr - r, mr - r) > 1e-5) ed = min(ed, dot(0.5 * (mr + r), normalize(r - mr)));
                }
                return float4(sqrt(md), ed, n + mg);
            }

            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv);
                if (r > 1.0) discard;
                float t = _Time.y;
                float half_ = _Scale * 0.5;
                float2 pm = i.uv * half_;
                float rm = r * half_;
                float ang = atan2(pm.y, pm.x);
                float2 dirA = float2(cos(ang), sin(ang));

                // bord du cratère irrégulier (aquarelle)
                float edgeN = AetherFbm(dirA * 1.8 + _Seed * 3.1);
                float rEdge = _Radius * (0.86 + 0.20 * edgeN);
                float inCrater = smoothstep(rEdge + 0.06, rEdge - 0.06, rm);
                float ashBand = smoothstep(rEdge + 0.85, rEdge - 0.1, rm) * (1.0 - inCrater * 0.65);

                // plaques : Voronoï légèrement déformé (cellules ~0,6 m)
                float2 q = pm / 0.62 + (float2(AetherNoise(pm * 1.3 + _Seed), AetherNoise(pm * 1.3 - _Seed)) - 0.5) * 0.45;
                float4 vo = Voronoi(q);
                float edgeM = vo.y * 0.62;                       // distance à la fissure en mètres
                float cellH = AetherHash(vo.zw + _Seed * 0.37);

                // pierre : aquarelle grise/brune, plus sombre au bord de chaque plaque, éclat léger en haut à gauche
                float mott = AetherFbm(pm * 2.2 + _Seed * 5.0);
                // chaque plaque a sa valeur (quelques-unes presque charbon), bombée : claire au centre, sombre au bord
                float plateV = cellH < 0.12 ? 0.45 : lerp(0.80, 1.10, AetherHash(vo.zw + 7.7));
                half3 stone = lerp(_StoneDark.rgb, _Stone.rgb, saturate(0.30 + 0.70 * mott)) * plateV;
                stone *= lerp(0.55, 1.08, smoothstep(0.0, 0.22, edgeM));
                // liseré brun sombre le long de chaque fissure (contour peint des plaques)
                stone = lerp(stone, half3(0.16, 0.11, 0.09), (1.0 - smoothstep(0.03, 0.07, edgeM)) * 0.7);
                // fines fêlures sombres à l'intérieur des plaques
                float4 vo2 = Voronoi(q * 2.7 + 9.0);
                float fine = (1.0 - smoothstep(0.0, 0.035, vo2.y)) * step(0.55, AetherHash(vo2.zw + 3.0)) * smoothstep(0.05, 0.12, edgeM);
                stone = lerp(stone, _StoneDark.rgb * 0.55, fine * 0.75);
                // points sombres (porosité) et morceaux de charbon
                float2 gp = pm * 9.0;
                float por = step(AetherHash(floor(gp) + _Seed), 0.20) * smoothstep(0.28, 0.12, length(frac(gp) - 0.5));
                stone = lerp(stone, _StoneDark.rgb * 0.6, por * 0.6);
                float2 gc = pm * 2.4;
                float2 cc = floor(gc);
                float hc = AetherHash(cc + _Seed * 1.7);
                float2 lc = frac(gc) - 0.5 - (Hash2(cc + 4.0) - 0.5) * 0.4;
                float coal = step(hc, 0.30) * smoothstep(0.13, 0.09, max(abs(lc.x * 1.3 + lc.y * 0.4), abs(lc.y * 1.1 - lc.x * 0.3)));
                stone = lerp(stone, half3(0.07, 0.06, 0.06), coal * smoothstep(0.08, 0.14, edgeM));

                // fissures de lave : plus larges et plus vives au centre ; propagation à l'impact
                float centerK = 1.0 - saturate(rm / max(rEdge, 0.01));
                float spread = smoothstep(_Spread * (rEdge + 0.4), _Spread * (rEdge + 0.4) - 0.5, rm);
                // seule une partie du réseau porte la lave (toujours au centre) : les autres fissures restent sombres
                float lavaNet = saturate(smoothstep(0.28, 0.50, AetherFbm(pm * 0.8 + _Seed * 1.9)) + centerK * 0.9);
                float heat = _Heat * spread * (0.45 + 0.55 * centerK) * lavaNet;
                float wCore = 0.020 + 0.030 * centerK;
                float core = 1.0 - smoothstep(wCore * 0.5, wCore, edgeM);
                float glow = exp(-edgeM / (0.06 + 0.06 * centerK));
                float flick = 0.85 + 0.15 * sin(t * 6.0 + cellH * 30.0);
                half3 lavaCol = lerp(_Lava.rgb, _LavaHot.rgb, core);
                // refroidissement : or -> orange sombre -> fissure noire
                half3 cooled = lerp(half3(0.10, 0.06, 0.05), lavaCol, smoothstep(0.0, 0.6, heat));
                float lava = saturate(core + glow * 0.40) * inCrater;

                // braises : petits points or et étoiles qui scintillent
                float2 ge = pm * 3.2;
                float2 ce = floor(ge);
                float he = AetherHash(ce + _Seed * 2.3);
                float tw = 0.5 + 0.5 * sin(t * (3.0 + 4.0 * he) + he * 60.0);
                float2 le = frac(ge) - 0.5 - (Hash2(ce + 8.0) - 0.5) * 0.6;
                float ember = step(he, 0.16) * smoothstep(0.07, 0.02, length(le)) * tw;
                float2 sa = abs(le) / 0.30;
                float star = step(he, 0.035) * saturate(saturate(1.0 - sa.x * 7.0 - sa.y * 0.8) + saturate(1.0 - sa.y * 7.0 - sa.x * 0.8)) * tw;
                float sparks = saturate(ember + star) * smoothstep(rEdge + 0.5, rEdge - 0.2, rm) * saturate(_Heat * 1.4);

                // cendre autour : sombre, mouchetée de noir
                float ashN = AetherFbm(pm * 1.6 + _Seed * 2.0);
                float2 gs = pm * 6.0;
                float2 cs = floor(gs);
                float szs = 0.12 + 0.20 * AetherHash(cs + 5.5);
                float soot = step(AetherHash(cs + _Seed * 3.0), 0.40) * smoothstep(szs, szs * 0.5, length(frac(gs) - 0.5 - (Hash2(cs + 2.0) - 0.5) * 0.5));
                // gros éclats de charbon sur le bord (comme les morceaux noirs de l'illustration)
                float2 gk = pm * 2.0;
                float2 ck = floor(gk);
                float2 lk = frac(gk) - 0.5 - (Hash2(ck + 6.0) - 0.5) * 0.5;
                float chunk = step(AetherHash(ck + _Seed * 4.0), 0.45) * smoothstep(0.12, 0.09, max(abs(lk.x * 1.2 + lk.y * 0.5), abs(lk.y * 1.3 - lk.x * 0.4)))
                              * AetherBand(rm, rEdge + 0.15, 0.45);
                soot = max(soot, chunk);
                float ashA = ashBand * smoothstep(0.25, 0.6, ashN + (1.0 - saturate((rm - rEdge) / 0.75)) * 0.4) * 0.8;

                // composition
                half3 c = stone;
                float alpha = inCrater * 0.97;
                c = lerp(c, _Ash.rgb * lerp(0.8, 1.3, ashN), ashA * (1.0 - inCrater));
                alpha = max(alpha, ashA);
                c = lerp(c, half3(0.05, 0.05, 0.05), soot * ashBand * 0.85);
                alpha = max(alpha, soot * ashBand * 0.85);
                // fissure (sombre au repos, lave chaude tant que _Heat > 0)
                c = lerp(c, half3(0.08, 0.05, 0.04), core * inCrater);
                c = lerp(c, cooled * (heat > 0.01 ? flick : 1.0), lava * saturate(heat * 1.6));
                // halo orangé de la lave sur la pierre
                c += _Lava.rgb * exp(-edgeM / 0.05) * 0.18 * heat * inCrater;
                c = lerp(c, _LavaHot.rgb, sparks);
                alpha = max(alpha, sparks);
                return half4(c, saturate(alpha * _Fade));
            }
            ENDHLSL
        }
    }
}
