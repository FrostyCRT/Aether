// AJOUTÉ (2026-11-28) - onde de mana au sol (Nova et Ultime) : remplace le cylindre bleu uni. Le front de l'onde est
// exactement au rayon _Front (fraction du quad), celui des dégâts ; traîne douce, anneau intérieur, stries et sceau de
// runes au centre. Couleurs sous 1 : pas de halo néon.
Shader "Aether/ManaWave"
{
    Properties
    {
        _Color("Corps", Color) = (0.30, 0.62, 0.92, 1)
        _Core("Front", Color) = (0.88, 0.97, 1, 1)
        _Deep("Traîne", Color) = (0.16, 0.26, 0.66, 1)
        _Front("Front (0..1)", Range(0, 1)) = 0.5
        _Fade("Opacité", Range(0, 1)) = 1
        _Sigil("Sceau central", Range(0, 1)) = 1
        _Strong("Version renforcée", Range(0, 1)) = 0
        _Scale("Diamètre en mètres", Float) = 6
        _Width("Épaisseur de l'onde (Ultime)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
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
                half4 _Color, _Core, _Deep;
                float _Front, _Fade, _Sigil, _Strong, _Scale, _Width;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv * 2 - 1; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv);
                if (r > 1.0) discard;
                float a = atan2(i.uv.y, i.uv.x) / 6.2831853 + 0.5;
                float meters = _Scale * 0.5;                 // rayon du quad en mètres : épaisseurs constantes au sol
                float d = (r - _Front) * meters;             // distance signée au front, en mètres
                float2 ring = float2(cos(a * 6.2831853), sin(a * 6.2831853));
                float wobble = (AetherFbm(ring * 5.0 + _Time.y * 1.7) - 0.5) * 0.35;
                float dw = (d + wobble) / max(_Width, 1.0);        // Ultime : même dessin, bien plus épais

                // front : liseré clair net devant, bord extérieur très court
                float front = saturate(1.0 - abs(dw + 0.10) / 0.16);
                // corps de l'onde : s'efface vers l'intérieur, déchiré par du bruit
                float inside = saturate(1.0 + dw / 1.7) * step(dw, 0.04);
                float torn = AetherFbm(ring * 11.0 + float2(0, r * meters * 0.9 - _Time.y * 3.0));
                float body = inside * inside * smoothstep(0.22, 0.75, torn + inside * 0.55);
                // anneau intérieur plus fin, en retard
                float echo = saturate(1.0 - abs((r - _Front * 0.68) * meters + wobble * 0.6) / 0.11) * 0.75;
                // stries radiales emportées par l'onde
                float streakId = floor(a * 64.0);
                float streak = saturate(1.0 - abs(frac(a * 64.0) - 0.5) * 5.0) * step(0.55, AetherHash(float2(streakId, 3.0)));
                float len = 0.8 + 1.6 * AetherHash(float2(streakId, 9.0));
                streak *= saturate(1.0 + (d + 0.2) / len) * step(d, -0.1);
                // sceau : deux cercles et une couronne de glyphes qui tourne
                float sr = min(1.9, _Front * meters) ;
                float rm = r * meters;
                float seal = max(AetherBand(rm, sr * 0.98, 0.07), AetherBand(rm, sr * 0.70, 0.05));
                float band = saturate((rm - sr * 0.73) / max(0.001, sr * 0.22));
                seal = max(seal, AetherGlyphs(frac(a + _Time.y * 0.12), band, 18.0, 4.0) * step(sr * 0.73, rm) * step(rm, sr * 0.95));
                seal = max(seal, AetherBand(abs(frac(a * 6.0 - _Time.y * 0.1) - 0.5) * rm, 0.0, 0.05) * step(rm, sr * 0.70) * 0.6);
                seal *= _Sigil;

                half3 col = _Deep.rgb;
                col = lerp(col, _Color.rgb, saturate(body * 1.4));
                col = lerp(col, _Core.rgb, saturate(front + streak * 0.7 + echo * 0.8 + seal));
                float alpha = saturate(body * 0.55 + front * 0.95 + echo * 0.6 + streak * 0.55 + seal * 0.8
                                       + (1.0 - r / max(_Front, 0.001)) * 0.06 * step(r, _Front));
                // version renforcée : second front doré et glyphes sur le pourtour
                if (_Strong > 0.5)
                {
                    float f2 = saturate(1.0 - abs(dw + 0.75) / 0.12);
                    float rim = AetherGlyphs(frac(a - _Time.y * 0.05), saturate((d + 0.62) / 0.4), 46.0, 11.0) * step(-0.62, d) * step(d, -0.22);
                    // tout doré : traîne ambre, front crème, second front et couronne de glyphes
                    half3 gold = lerp(half3(0.62, 0.30, 0.08), half3(0.95, 0.70, 0.24), saturate(body * 1.4));
                    gold = lerp(gold, half3(1.0, 0.95, 0.74), saturate(front + streak * 0.7 + echo * 0.8 + seal));
                    col = lerp(gold, half3(1.0, 0.86, 0.45), saturate(f2 + rim));
                    alpha = saturate(alpha * 1.1 + f2 * 0.8 + rim * 0.7 + 0.07 * step(r, _Front));
                }
                return half4(col, alpha * _Fade);
            }
            ENDHLSL
        }
    }
}
