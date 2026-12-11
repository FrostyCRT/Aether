// AJOUTÉ (2026-12-08) - sol de la Couronne Prismatique (fusion Aura + Pierres runiques), d'après l'illustration de la
// carte (Mana+Orbites.png) : un ÉPAIS ANNEAU DE MANA JADE TORSADÉ (trois brins qui s'enroulent, traînées claires qui
// filent dans le sens de rotation), bordé d'une poussière de fumée gris-violet mouchetée, parsemé de points clairs et
// d'étincelles en étoile. L'intérieur garde un voile léger dont l'intensité suit la densité du champ.
// Tout est en mètres (le quad est mis à l'échelle par PrismaticCrownVisual) : l'anneau garde la même épaisseur quelle
// que soit la portée réglée avec A/E. _Band = demi-épaisseur de l'anneau = zone de contact du contour.
Shader "Aether/ManaCrown"
{
    Properties
    {
        _Deep("Émeraude profond", Color) = (0.03, 0.36, 0.27, 1)
        _Jade("Jade", Color) = (0.16, 0.70, 0.48, 1)
        _Light("Traînées", Color) = (0.62, 0.87, 1, 1)   // bleu ciel (2026-12-09)
        _Dust("Poussière", Color) = (0.46, 0.42, 0.54, 1)
        _Scale("Diamètre du quad (m)", Float) = 20
        _Radius("Rayon de l'anneau (m)", Float) = 6.5
        _Band("Demi-épaisseur (m)", Float) = 0.85
        _Angle("Rotation (rad)", Float) = 0
        _Density("Densité du champ 0..1", Range(0, 1)) = 0.5
        _Charge("Charge 0..1", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-40" "RenderPipeline" = "UniversalPipeline" }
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
                half4 _Deep, _Jade, _Light, _Dust;
                float _Scale, _Radius, _Band, _Angle, _Density, _Charge;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv * 2 - 1; return o; }

            // étincelle en étoile à 4 branches (f = position dans la cellule, -0.5..0.5)
            float Star(float2 f, float size)
            {
                float2 a = abs(f) / size;
                float cross = saturate(1.0 - a.x * 6.0 - a.y * 0.9) + saturate(1.0 - a.y * 6.0 - a.x * 0.9);
                return saturate(cross + saturate(1.0 - length(f) / (size * 0.35)));
            }

            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv);
                if (r > 1.0) discard;
                float t = _Time.y;
                float half_ = _Scale * 0.5;
                float2 pm = i.uv * half_;                       // mètres
                float rm = r * half_;
                float th = atan2(pm.y, pm.x);
                float phi = th - _Angle;                        // suit la rotation des cristaux
                float v = (rm - _Radius) / _Band;               // -1..1 dans l'anneau
                float av = abs(v);
                float2 dirF = float2(cos(phi - t * 0.35), sin(phi - t * 0.35));   // la matière file un peu plus vite que les cristaux
                float circ = _Radius;                            // échelle des bruits le long de l'anneau (mètres)

                // ---- corps de l'anneau : aquarelle émeraude -> jade
                float body = smoothstep(1.0, 0.72, av);
                float pig = AetherFbm(dirF * circ * 0.55 + float2(v * 0.9, 0.0));
                float pig2 = AetherFbm(dirF * circ * 1.30 + float2(v * 2.1, 5.0));
                half3 col = lerp(_Deep.rgb, _Jade.rgb, smoothstep(0.25, 0.75, pig));
                float aBody = body * (0.62 + 0.22 * pig);
                // cerne plus sombre sur les deux bords (le pigment s'accumule au bord d'une touche d'aquarelle)
                float edgeDark = AetherBand(av, 0.80, 0.14) * (0.6 + 0.4 * pig2);
                col = lerp(col, _Deep.rgb * 0.75, edgeDark * 0.6);
                aBody = max(aBody, edgeDark * 0.75);

                // ---- trois brins qui s'enroulent (corde de mana) : nombre de tours entier => aucune couture
                float K = max(3.0, floor(circ * 0.95));
                float strands = 0.0;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float c = 0.62 * sin(phi * K + k * 2.094 - t * 0.9);
                    float w = 0.13 + 0.06 * sin(phi * K * 0.5 + k);
                    strands += AetherBand(v - c, 0.0, w) * (0.55 + 0.45 * cos(phi * K + k * 2.094 - t * 0.9)); // brin du dessus plus clair
                }
                strands = saturate(strands) * body;

                // ---- traînées fines qui filent le long de l'anneau
                float lane = v * 5.0 + (AetherNoise(dirF * circ * 0.4) - 0.5) * 1.6;
                float seg = AetherFbm(dirF * circ * 0.9 + float2(floor(lane) * 3.1, 0.0));
                float streaks = AetherBand(frac(lane), 0.5, 0.10) * smoothstep(0.45, 0.70, seg) * body;

                // ---- INTÉRIEUR (MODIFIÉ 2026-12-08, retour : « c'est vide complètement dans la surface de la zone, alors que
                //      l'aura est sur tout un disque ») - même langage que l'Aura de mana (AuraSigil) mais léger : pigment
                //      aquarelle jade qui tourne (plus vite au centre), arcs de tourbillon interrompus, œil clair au centre,
                //      poussières claires. Opacité basse : la boue, les projectiles et les gemmes restent lisibles dessous.
                float rIn = max(_Radius - _Band * 0.6, 0.5);
                float rn = rm / rIn;
                float insideF = smoothstep(1.02, 0.92, rn);
                float twist = t * 0.22 + (1.0 - saturate(rn)) * 0.9;
                float sT = sin(twist), cT = cos(twist);
                float2 sw = float2(cT * pm.x - sT * pm.y, sT * pm.x + cT * pm.y);
                float2 dirw = sw / max(length(sw), 1e-4);
                float pg = AetherFbm(sw * 0.42 + 3.1);
                float pg2 = AetherFbm(sw * 1.10 - 5.7);
                half3 inCol = lerp(_Deep.rgb, _Jade.rgb, smoothstep(0.30, 0.75, pg));
                inCol = lerp(inCol, _Light.rgb * 0.9, smoothstep(0.40, 0.0, rn) * 0.45);
                float veil = (0.11 + 0.08 * pg + 0.04 * pg2 + 0.05 * _Density) * insideF;
                float warp = AetherNoise(dirw * 1.3 + float2(rn * 1.6, t * 0.05)) * 0.7 + AetherNoise(dirw * 2.6 + float2(rn * 3.0, 4.0)) * 0.3 - 0.5;
                float uA = rn * rIn * 1.6 + warp * 1.5;                 // un arc tous les ~0,6 m
                float laneA = floor(uA);
                float segA = AetherFbm(dirw * (2.2 + AetherHash(float2(laneA, 1.0)) * 1.6) + float2(laneA * 1.37, 0.0));
                float arcs = AetherBand(frac(uA), 0.5, 0.04 + 0.05 * segA) * smoothstep(0.45, 0.68, segA)
                             * (0.5 + 0.5 * AetherHash(float2(laneA, 9.0))) * smoothstep(0.08, 0.30, rn) * insideF;
                float2 gm = sw * 1.35;
                float2 cm = floor(gm);
                float hm = AetherHash(cm + 21.0);
                float twm = 0.5 + 0.5 * sin(t * (2.0 + 3.0 * hm) + hm * 40.0);
                float motes = step(hm, 0.16) * smoothstep(0.10, 0.0, length(frac(gm) - 0.5 - (float2(AetherHash(cm + 7.1), AetherHash(cm + 3.3)) - 0.5) * 0.6)) * twm * insideF;

                // ---- poussière de fumée gris-violet, mouchetée, des deux côtés de l'anneau
                float dustN = AetherFbm(dirF * circ * 0.8 + float2(v * 1.3, 11.0));
                float dustZone = smoothstep(1.9, 0.95, av) * smoothstep(0.6, 0.95, av);
                float dustN2 = AetherFbm(pm * 1.7 + float2(t * 0.04, 3.0));
                float dust = dustZone * smoothstep(0.30, 0.68, dustN * 0.7 + dustN2 * 0.3 + (1.0 - av) * 0.30) * 0.72;
                // mouchetures fines et irrégulières (taille, position et teinte tirées au hasard), plus denses près de l'anneau
                float2 gd = pm * 7.0;
                float2 cd = floor(gd);
                float hd = AetherHash(cd);
                float2 od = float2(AetherHash(cd + 4.2), AetherHash(cd + 8.9)) - 0.5;
                float sz = 0.10 + 0.16 * AetherHash(cd + 2.7);
                float speck = step(hd, 0.22 * smoothstep(2.4, 1.0, av)) * smoothstep(sz, sz * 0.4, length(frac(gd) - 0.5 - od * 0.5)) * smoothstep(0.6, 0.95, av);

                // ---- points clairs et étincelles qui tournent avec l'anneau
                float around = frac(phi / 6.2831853);           // 0..1 sans couture
                float2 gs = float2(around * floor(6.2831853 * circ * 1.6), v * 1.6);
                float2 cellS = floor(gs);
                float hs = AetherHash(cellS + 0.5);
                float tw = 0.5 + 0.5 * sin(t * (2.5 + 3.0 * hs) + hs * 50.0);
                float dots = step(hs, 0.35) * smoothstep(0.16, 0.05, length(frac(gs) - 0.5 - (AetherHash(cellS + 3.7) - 0.5) * 0.5)) * smoothstep(1.7, 0.6, av) * (0.5 + 0.5 * tw);
                float2 gx = float2(around * floor(6.2831853 * circ * 0.45), v * _Band * 0.45 + 0.5);   // cellules carrées (~2,2 m)
                float2 cellX = floor(gx);
                float hx = AetherHash(cellX + 9.1);
                float stars = step(hx, 0.30) * Star(frac(gx) - 0.5 - (AetherHash(cellX + 1.3) - 0.5) * 0.4, 0.20) * tw * smoothstep(1.6, 0.8, av);

                // ---- composition
                half3 c = col;
                float alpha = aBody;
                // voile + poussière sous le corps
                c = lerp(c, inCol, saturate(veil / max(alpha + veil, 1e-3)));
                alpha = alpha + veil * (1.0 - alpha);
                c = lerp(c, _Light.rgb, arcs * 0.75);
                alpha = alpha + arcs * 0.40 * (1.0 - alpha);
                float dustA = saturate(dust + speck * 0.8);
                c = lerp(c, _Dust.rgb * lerp(0.8, 1.1, dustN), dustA * (1.0 - body));
                alpha = alpha + dustA * (1.0 - alpha) * (1.0 - body * 0.6);
                // brins et traînées
                c = lerp(c, lerp(_Jade.rgb, _Light.rgb, 0.8), strands * 0.85);
                c = lerp(c, _Light.rgb, streaks * 0.8);
                alpha = max(alpha, max(strands * 0.85, streaks * 0.8));
                // charge de la Réfraction : l'anneau blanchit
                c = lerp(c, _Light.rgb, _Charge * 0.55 * body);
                alpha = saturate(alpha + _Charge * 0.15 * body);
                // points et étincelles
                float sp = saturate(dots * 0.9 + stars + motes * 0.85);
                c = lerp(c, half3(0.92, 0.98, 1.0), sp);
                alpha = max(alpha, sp);
                return half4(c, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
