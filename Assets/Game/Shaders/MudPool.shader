// AJOUTÉ (2026-11-28) - flaque de boue : remplace le cylindre marron. Bord irrégulier et éclaboussures, berge claire,
// cœur sombre et luisant, remous lents, bulles qui gonflent et éclatent. _BaseColor = couleur de la boue (les fusions la
// reteintent via un bloc de propriétés, comme avant). Le quad couvre le diamètre de la zone.
Shader "Aether/MudPool"
{
    Properties
    {
        _BaseColor("Boue", Color) = (0.40, 0.25, 0.13, 1)
        _Opacity("Opacité", Range(0, 1)) = 0.96
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" }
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
                half4 _BaseColor;
                float _Opacity;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv * 2 - 1;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float seed = frac(dot(centre.xz, float2(0.137, 0.291))) * 40.0;
                float2 p = i.positionWS.xz - centre.xz;          // mètres
                float r = length(i.uv);
                float a = atan2(i.uv.y, i.uv.x);
                float2 ring = float2(cos(a), sin(a));
                // bord irrégulier mais lisible : son rayon moyen est la portée des dégâts (MudPuddleZone.EdgeRatio)
                float edge = 0.92 + (AetherFbm(ring * 2.2 + seed) - 0.5) * 0.17 + (AetherNoise(ring * 7.0 + seed) - 0.5) * 0.045;
                float inside = smoothstep(edge + 0.015, edge - 0.015, r);
                half3 mud = _BaseColor.rgb;
                float2 flow = p + float2(AetherFbm(p * 0.9 + _Time.y * 0.18 + seed), AetherFbm(p * 0.9 - _Time.y * 0.15 + seed + 4)) * 1.4;
                float swirl = AetherFbm(flow * 1.25);
                half3 col = lerp(mud * 0.52, mud * 0.98, smoothstep(0.30, 0.72, swirl));
                col = lerp(col, mud * 1.45, AetherBand(swirl, 0.62, 0.025) * 0.55);          // traînées claires
                float depth = saturate(r / max(edge, 0.001));
                col *= lerp(0.78, 1.06, depth * depth);
                // berge : liseré clair puis cerne sombre
                col = lerp(col, mud * 1.60, AetherBand(r, edge - 0.075, 0.045) * (0.55 + 0.45 * AetherNoise(ring * 9.0)));
                col = lerp(col, mud * 0.40, smoothstep(edge - 0.045, edge, r));
                // reflet humide orienté (haut gauche)
                float gloss = smoothstep(0.66, 0.80, AetherFbm(flow * 2.6 + 11.0)) * saturate(0.6 + dot(i.uv, float2(-0.6, 0.7)));
                col = lerp(col, half3(0.86, 0.74, 0.55), gloss * 0.28);
                // bulles : une par case, gonfle puis éclate en petit anneau
                float2 bc = floor(p * 1.15 + seed * 3.0);
                float2 bj = (float2(AetherHash(bc + 1.3), AetherHash(bc + 2.7)) - 0.5) * 0.55;
                float2 bp = (frac(p * 1.15 + seed * 3.0) - 0.5 - bj) / 1.15;
                float cycle = frac(_Time.y * (0.35 + 0.35 * AetherHash(bc)) + AetherHash(bc + 8.8));
                float has = step(0.45, AetherHash(bc + 4.4)) * step(r, edge - 0.16);
                float br = 0.05 + 0.15 * AetherHash(bc + 6.1);
                float grow = saturate(cycle / 0.75);
                float dist = length(bp);
                if (cycle < 0.75)
                {
                    float bubble = smoothstep(br * grow + 0.012, br * grow - 0.012, dist);
                    col = lerp(col, mud * 1.25, bubble * has);
                    col = lerp(col, mud * 0.45, AetherBand(dist, br * grow, 0.022) * has);
                    col = lerp(col, half3(0.95, 0.86, 0.66), smoothstep(br * grow * 0.32, 0.0, length(bp - float2(-0.3, 0.32) * br * grow)) * has);
                }
                else
                {
                    float pop = (cycle - 0.75) / 0.25;
                    col = lerp(col, mud * 1.7, AetherBand(dist, br * (1.0 + pop * 0.8), 0.025) * (1.0 - pop) * has);
                }
                float alpha = inside * _Opacity * _BaseColor.a;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
