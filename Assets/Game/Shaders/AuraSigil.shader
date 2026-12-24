// REFAIT (2026-12-08) - aura de Kael, d'après l'illustration de la carte (AuraV2.png) : un vortex d'aquarelle jade qui
// tourne au sol, strié de traits clairs en spirale, cerné par un liseré lumineux AU RAYON DES DÉGÂTS (_Rim), avec une
// brume verte qui déborde au-delà (jusqu'au bord du quad) et des poussières dorées qui scintillent. Onde claire à chaque
// coup (_Pulse 0..1). Les volutes qui montent et les poussières qui s'élèvent sont des particules (WeaponAura).
// _Scale = diamètre du quad en mètres ; _Rim = rayon des dégâts / rayon du quad.
Shader "Aether/AuraSigil"
{
    Properties
    {
        _Deep("Fond profond", Color) = (0.13, 0.52, 0.44, 1)
        _Color("Jade", Color) = (0.36, 0.80, 0.62, 1)
        _Light("Liserés", Color) = (0.90, 1, 0.84, 1)
        _Fog("Brume", Color) = (0.50, 0.84, 0.58, 1)
        _Spark("Poussières", Color) = (1, 0.98, 0.74, 1)
        _Pulse("Onde (0..1)", Range(0, 1)) = 0
        _Scale("Diamètre du quad en mètres", Float) = 17
        _Rim("Rayon des dégâts (0..1 du quad)", Range(0.5, 1)) = 0.76
        _Opacity("Opacité générale", Range(0, 1.5)) = 1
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
                half4 _Deep, _Color, _Light, _Fog, _Spark;
                float _Pulse, _Scale, _Rim, _Opacity;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv * 2 - 1; return o; }

            float2 Rot(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }

            // AJOUTÉ (2026-12-19, retour : « dans la spirale, on voit des petites imperfections, c'est pas lisse ») - trait
            // anticrénelé : jamais plus fin qu'~1,3 pixel (px = taille d'un pixel dans l'unité de x, mesurée AVANT frac),
            // l'intensité baisse d'autant => plus de traits en pointillés qui scintillent quand le tourbillon tourne.
            float AABand(float x, float c, float w, float px)
            {
                float ww = max(w, px * 1.3);
                return AetherBand(x, c, ww) * (w / ww);
            }

            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv);
                if (r > 1.0) discard;
                float t = _Time.y;
                float meters = _Scale * 0.5;                     // rayon du quad en mètres
                float rimM = meters * _Rim;                      // rayon des dégâts en mètres
                float rn = r / _Rim;                             // 1 = bord des dégâts
                float2 pm = i.uv * meters;                       // position en mètres
                float a = atan2(i.uv.y, i.uv.x);

                // ---- tourbillon : rotation différentielle (le centre tourne plus vite) => les motifs s'enroulent
                float twist = t * 0.22 + 1.9 * saturate(1.0 - rn) * saturate(1.0 - rn);
                float2 sw = Rot(pm, twist);
                float aw = a - t * (0.55 - 0.25 * saturate(rn));  // angle qui tourne pour les traits
                float2 dirw = float2(cos(aw), sin(aw));

                // ---- pigment aquarelle (dans le disque)
                float pig = AetherFbm(sw * 0.42 + 3.1);
                float pig2 = AetherFbm(sw * 1.10 - 5.7);
                half3 col = lerp(_Deep.rgb, _Color.rgb, smoothstep(0.30, 0.75, pig));
                col = lerp(col, _Light.rgb * 0.92, smoothstep(0.42, 0.0, rn) * 0.55);       // œil clair au centre
                col = lerp(col, _Deep.rgb, smoothstep(0.62, 0.97, rn) * smoothstep(1.02, 0.95, rn) * 0.45 * pig2); // anneau plus profond près du bord
                float inside = step(rn, 1.0);
                // ADOUCI (2026-12-08, retour : « on arrive même pas à distinguer ce qu'il y a en dessous ») - voile plus léger
                // ALLÉGÉ (2026-12-24, retour : « on ne voit pas bien le jeu, trop d'éléments et trop épais ») - voile, traits, liseré,
                // brume et poussières plus discrets (voir NOTES.md, captures avant/après)
                float aIn = (0.06 + 0.06 * pig + 0.03 * pig2 + 0.06 * smoothstep(0.55, 0.98, rn)) * inside;
                // auréoles d'aquarelle : pigment plus dense au bord des taches
                float bloom = AetherBand(pig2, 0.52, 0.035) * inside * 0.06;
                aIn += bloom;

                // ---- traits du tourbillon : arcs presque concentriques, légèrement en spirale, interrompus
                // spirale déformée par un bruit lent : des arcs inégaux qui se resserrent et s'écartent, jamais une cible
                float warp = AetherNoise(dirw * 1.3 + float2(rn * 1.6, t * 0.05)) * 0.7 + AetherNoise(dirw * 2.6 + float2(rn * 3.0, 4.0)) * 0.3 - 0.5;
                float u = rn * 11.0 + warp * 1.5;   // pas de terme d'angle : la couture à ±180° se verrait (indice de voie)
                float lane = floor(u);
                float pxU = fwidth(u);
                float seg = AetherFbm(dirw * (2.2 + AetherHash(float2(lane, 1.0)) * 1.6) + float2(lane * 1.37, 0.0));
                // extrémités en fondu long (avant : coupure sèche => bouts de traits isolés), pas de traits au cœur
                // (minuscules cercles qui crénelaient autour de Kael)
                float th = 0.40 + 0.10 * AetherHash(float2(lane, 5.0));
                float strokes = AABand(frac(u), 0.5, 0.025 + 0.03 * seg, pxU) * smoothstep(th, th + 0.30, seg)
                                * (0.60 + 0.40 * AetherHash(float2(lane, 9.0)))
                                * smoothstep(0.16, 0.42, rn) * smoothstep(1.0, 0.92, rn);
                // quelques longues traînées plus larges et plus claires (les « coups de pinceau » de l'illustration)
                float u2 = rn * 3.4 + (a / 6.2831853) * 2.0 + 0.12 * sin(a * 2.0 + t * 0.3);   // spirale lisse, sans cassure
                float seg2 = AetherFbm(dirw * 1.4 + float2(rn * 2.0 + 11.0, 0.0));
                float sweeps = AABand(frac(u2), 0.5, 0.045, fwidth(u2)) * smoothstep(0.45, 0.75, seg2)
                               * smoothstep(0.20, 0.45, rn) * smoothstep(0.98, 0.82, rn);

                // ---- liseré lumineux au rayon des dégâts, légèrement ondulé (trait d'aquarelle)
                float d = (rn - 1.0) * rimM;                    // mètres jusqu'au bord des dégâts
                float wob = (AetherNoise(dirw * 3.0 + t * 0.15) - 0.5) * 0.10;
                float rimCore = AABand(d + wob, 0.0, 0.045, fwidth(d));
                float rimGlow = exp(-abs(d + wob) / 0.20);
                float rim2 = AetherBand(d - wob * 1.6, -0.24, 0.035) * smoothstep(0.35, 0.60, AetherNoise(dirw * 5.0 - t * 0.2 + 4.0));

                // ---- brume au-delà du bord (et un peu en dedans), bord découpé à l'aquarelle
                float q = saturate((rn - 1.0) / max(1.0 / _Rim - 1.0, 1e-3));   // 0 au liseré, 1 au bord du quad
                float2 fw = Rot(pm, t * 0.06);
                float fogN = AetherFbm(fw * 0.55 + float2(0.0, t * 0.08)) * 0.65 + AetherFbm(fw * 1.6 - t * 0.05) * 0.35;
                float fogField = fogN - q * 0.85 + 0.12;
                float fog = smoothstep(0.06, 0.26, fogField) * step(1.0, rn) * smoothstep(1.0, 0.92, r);
                float fogEdge = AetherBand(fogField, 0.08, 0.045) * step(1.0, rn) * smoothstep(1.0, 0.92, r); // liseré d'aquarelle sombre
                float fogIn = smoothstep(0.80, 1.0, rn) * inside * (0.35 + 0.65 * fogN) * 0.55;
                half3 fogCol = lerp(_Fog.rgb * 0.80, lerp(_Fog.rgb, _Light.rgb, 0.35), fogN);

                // ---- poussières dorées qui scintillent (cellules qui tournent avec le tourbillon)
                float2 g = sw * 1.35;
                float2 cell = floor(g);
                float2 f = frac(g) - 0.5;
                float h = AetherHash(cell);
                float2 off = float2(AetherHash(cell + 7.1), AetherHash(cell + 3.3)) - 0.5;
                float tw = 0.5 + 0.5 * sin(t * (2.0 + 3.0 * h) + h * 40.0);
                float spark = step(h, 0.08) * smoothstep(0.11, 0.0, length(f - off * 0.6)) * tw * step(rn, 1.25);

                // ---- onde du coup : un anneau clair qui part du centre
                float wave = AetherBand(rn, _Pulse, 0.035) * (1.0 - _Pulse) * step(0.001, _Pulse) * step(rn, 1.0);

                // ---- composition
                half3 c = col;
                float alpha = aIn;
                // brume
                // ALLÉGÉ (2026-12-19, retour : « la brume dans l'aura est trop forte/épaisse ») - environ deux fois moins dense
                float fogA = fog * (0.06 + 0.03 * fogN) + fogEdge * 0.04 + fogIn * 0.18;
                c = lerp(c, fogCol, saturate(fogA / max(alpha + fogA, 1e-3)));
                c = lerp(c, _Deep.rgb * 0.9, fogEdge * 0.6);
                alpha = alpha + fogA * (1.0 - alpha);
                // traits clairs
                float lines = saturate(strokes * 0.70 + sweeps * 0.65 + wave * 0.5);
                c = lerp(c, _Light.rgb, lines);
                alpha = alpha + lines * 0.32 * (1.0 - alpha);
                // liseré
                c = lerp(c, lerp(_Color.rgb, _Light.rgb, 0.7), saturate(rimGlow * 0.55));
                c = lerp(c, _Light.rgb, saturate(rimCore + rim2 * 0.8));
                alpha = alpha + saturate(rimCore * 0.85 + rim2 * 0.40 + rimGlow * 0.12) * (1.0 - alpha);
                // poussières
                c = lerp(c, _Spark.rgb, saturate(spark));
                alpha = alpha + spark * 0.9 * (1.0 - alpha);

                return half4(c, saturate(alpha * _Opacity));
            }
            ENDHLSL
        }
    }
}
