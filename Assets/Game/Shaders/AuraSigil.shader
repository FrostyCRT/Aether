// AJOUTÉ (2026-11-28) - aura de Kael : remplace le trait + disque. Cercle runique qui tourne au bord de la zone (le rayon
// des dégâts), voile très léger, volutes de vent et onde qui part du centre à chaque coup (_Pulse 0..1). Jade clair à
// liserés ivoire : se détache de l'herbe sans cacher ce qui se passe dedans.
Shader "Aether/AuraSigil"
{
    Properties
    {
        _Color("Aura", Color) = (0.34, 0.90, 0.62, 1)
        _Light("Liserés", Color) = (0.90, 1, 0.86, 1)
        _Dark("Cerne", Color) = (0.03, 0.22, 0.17, 1)
        _Pulse("Onde (0..1)", Range(0, 1)) = 0
        _Scale("Diamètre en mètres", Float) = 13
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
                half4 _Color, _Light, _Dark;
                float _Pulse, _Scale;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv * 2 - 1; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv);
                if (r > 1.0) discard;
                float a = atan2(i.uv.y, i.uv.x) / 6.2831853 + 0.5;
                float meters = _Scale * 0.5;
                float rm = r * meters;
                float d = rm - (meters - 0.06);                 // 0 au bord de la zone

                float outer = AetherBand(d, -0.04, 0.085);
                float inner = AetherBand(d, -0.62, 0.045);
                float glyph = AetherGlyphs(frac(a + _Time.y * 0.018), saturate((d + 0.54) / 0.40), floor(meters * 6.0), 7.0)
                              * step(-0.54, d) * step(d, -0.14);
                // six nœuds posés sur le cercle, qui tournent en sens inverse
                float na = frac(a * 6.0 - _Time.y * 0.07) - 0.5;
                float2 nodeP = float2(na * 6.2831853 * rm / 6.0, d + 0.34);
                float node = AetherBand(length(nodeP), 0.27, 0.05) + step(length(nodeP), 0.10);
                float nodeMask = step(length(nodeP), 0.30);
                glyph *= 1.0 - nodeMask;
                // cerne sombre sous les traits pour les détacher de l'herbe
                float shade = max(AetherBand(d, -0.04, 0.17), max(AetherBand(d, -0.62, 0.11), saturate((d + 0.66) / 0.1) * step(d, 0.0) * 0.55));
                // voile et volutes de vent
                float veil = smoothstep(0.35, 1.0, r) * 0.13;
                float2 dir = float2(cos(a * 6.2831853), sin(a * 6.2831853));
                float swirlA = frac(a + r * 0.55 - _Time.y * 0.09);
                float wind = AetherBand(frac(swirlA * 5.0), 0.5, 0.10) * smoothstep(0.30, 0.75, r) * smoothstep(0.98, 0.80, r)
                             * smoothstep(0.35, 0.75, AetherFbm(dir * 3.0 + float2(rm * 0.7 - _Time.y * 1.1, 0)));
                // onde du coup
                float pr = _Pulse * (meters - 0.6);
                float wave = (AetherBand(rm, pr, 0.14) + saturate(1.0 - (pr - rm) / 1.1) * step(rm, pr) * 0.35) * (1.0 - _Pulse) * step(0.001, _Pulse);

                half3 col = _Color.rgb;
                float line01 = saturate(outer + inner + glyph + node);
                col = lerp(_Dark.rgb, _Color.rgb, saturate(line01 + wave + wind + veil * 3.0));
                col = lerp(col, _Light.rgb, saturate(outer * 0.8 + glyph * 0.75 + node * 0.8 + wind * 0.5 + wave * 0.6));
                float alpha = saturate(veil + shade * 0.34 + outer * 0.85 + inner * 0.55 + glyph * 0.75 + node * 0.8 + wind * 0.28 + wave * 0.55);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
