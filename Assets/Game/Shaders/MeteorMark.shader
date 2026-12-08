// AJOUTÉ (2026-12-08, retour utilisateur : « il faut mettre une zone de warning qui montre où ça tombe ») - marque au sol
// de la Pluie de Météores. Grammaire JOUEUR, pas celle des télégraphes ennemis (anneaux lisses/gradués, disques pleins,
// rouge) : un SCEAU DE FEU or-ambré - couronne de langues de flammes irrégulières (trouée, jamais un anneau lisse) au rayon
// d'impact, cercle de runes qui tournent et s'allument une à une avec _Progress, étoile qui grandit au centre, sol qui
// roussit doucement dessous (ombre de la boule qui approche). Unités en mètres (_Scale = diamètre du quad).
Shader "Aether/MeteorMark"
{
    Properties
    {
        _Gold("Or", Color) = (1, 0.84, 0.40, 1)
        _Amber("Ambre", Color) = (1, 0.55, 0.12, 1)
        _Scorch("Roussi", Color) = (0.22, 0.10, 0.04, 1)
        _Scale("Diamètre du quad (m)", Float) = 6
        _Radius("Rayon d'impact (m)", Float) = 2.2
        _Progress("Progression 0..1", Range(0, 1)) = 0
        _Seed("Graine", Float) = 0
        _Alpha("Opacité", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-40" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Game/Shaders/Include/AetherNoise.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Gold, _Amber, _Scorch;
                float _Scale, _Radius, _Progress, _Seed, _Alpha;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv * 2 - 1; return o; }

            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.uv * (_Scale * 0.5);                      // mètres
                float r = length(p);
                float2 dir = p / max(r, 1e-4);
                float a = atan2(p.y, p.x) / 6.2831853 + 0.5;            // 0..1
                float R = _Radius;
                float pr = _Progress;

                // --- sol roussi (doux, bord bruité : pas un disque net)
                float edgeN = AetherFbm(dir * 2.5 + _Seed) * 0.5;
                float scorchM = (1.0 - smoothstep(R * (0.55 + edgeN * 0.4), R * (1.0 + edgeN * 0.25), r)) * (0.16 + 0.34 * pr);

                // --- couronne de FLAMMES SÉPARÉES (pas un anneau) : N langues de feu en goutte, pointées vers l'extérieur,
                //     chacune de hauteur et d'oscillation propres, qui grandissent avec la progression
                float N = 18.0;
                float cell = floor(a * N);
                float hc = AetherHash(float2(cell, _Seed + 7.0));
                float arcW = 6.2831853 * R / N;                          // largeur d'une case le long du cercle (m)
                float fx = (frac(a * N) - 0.5) * arcW;                   // position en travers (m)
                float base = R * 0.93;
                float fy = r - base;                                     // position en long, vers l'extérieur (m)
                float flick = 0.5 + 0.5 * sin(t * (9.0 + 5.0 * hc) + hc * 30.0);
                float H = (0.32 + 0.38 * hc + 0.14 * flick) * (0.45 + 0.55 * pr);
                fx += sin(fy * 9.0 - t * 11.0 + hc * 20.0) * 0.05 * saturate(fy / H);   // la flamme ondule
                float yn = fy / H;
                float hw = arcW * 0.36 * pow(saturate(1.0 - yn), 0.85) * smoothstep(-0.32, 0.02, yn);
                float flameM = (1.0 - smoothstep(hw * 0.55, hw, abs(fx))) * step(-0.35, yn) * step(yn, 1.0);
                float flameHot = 1.0 - saturate(yn * 1.2) ;               // base claire, pointe ambrée
                flameM *= lerp(0.55, 1.0, flameHot);

                // --- cercle de runes qui tournent, s'allument une à une avec la progression
                float runeR = R * 0.66, runeW = R * 0.16;
                float rr = (r - (runeR - runeW * 0.5)) / runeW;
                float ar = frac(a + t * 0.06);
                float count = 14.0;
                float glyph = (rr > 0 && rr < 1) ? AetherGlyphs(ar, rr, count, _Seed) : 0;
                float lit = step(AetherHash(float2(floor(ar * count), _Seed + 2.0)) * 0.85, pr * 1.15);
                glyph *= lerp(0.18, 1.0, lit);

                // --- étoile centrale à 4 branches qui grandit, petit noyau lumineux
                float star = 0;
                {
                    float2 ap = abs(p);
                    float s = R * (0.12 + 0.30 * pr);
                    float arms = max(1.0 - (ap.x * 8.0 + ap.y) / s, 1.0 - (ap.y * 8.0 + ap.x) / s);
                    star = saturate(arms) + (1.0 - smoothstep(0.0, R * (0.05 + 0.10 * pr), r));
                    star *= 0.4 + 0.6 * pr;
                }

                // --- étincelles qui tombent vers le centre
                float2 sp = p * 2.2 + float2(0, t * 1.2);
                float spark = step(0.965, AetherHash(floor(sp))) * (1.0 - smoothstep(0.0, 0.12, length(frac(sp) - 0.5)));
                spark *= (1.0 - smoothstep(R * 0.5, R, r)) * pr;

                half3 glow = 0; float ga = 0;
                half3 fcol = lerp(_Amber.rgb * float3(1.0, 0.85, 0.7), _Gold.rgb, flameHot);
                fcol += float3(1.0, 0.9, 0.6) * saturate(1.0 - abs(fx) / max(hw, 1e-3)) * flameHot * 0.35;   // âme claire
                glow += fcol * flameM; ga = max(ga, flameM);
                glow += _Gold.rgb * glyph * 1.1; ga = max(ga, glyph);
                glow += lerp(_Gold.rgb, 1.0, 0.5) * star; ga = max(ga, saturate(star));
                glow += _Gold.rgb * spark; ga = max(ga, spark);

                // sombre dessous (prémultiplié), lumineux par-dessus
                half3 col = _Scorch.rgb * scorchM * (1.0 - ga) + glow;
                float alpha = saturate(scorchM + ga);
                return half4(col, alpha) * _Alpha;
            }
            ENDHLSL
        }
    }
}
