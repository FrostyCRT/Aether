// AJOUTÉ (2026-12-08, retour utilisateur : « il faut que ce soit bien plus reconnaissable d'une boule de feu dans la
// fantasy ») - boule de feu de la Pluie de Météores, dessinée sur un quad face caméra (MeteorFallRunner l'oriente pour que
// la queue (+Y du quad) parte à l'opposé du mouvement à l'écran). Tête ronde en bas du quad, queue de flammes effilée vers
// le haut ; flammes animées par un bruit qui défile vers la queue ; dégradé cœur blanc-jaune -> jaune -> orange ->
// orange brûlé au bord. Mélange prémultiplié (lumineux sur l'herbe sans tout blanchir).
Shader "Aether/Fireball"
{
    Properties
    {
        _Core("Cœur", Color) = (1, 0.98, 0.86, 1)
        _Yellow("Jaune", Color) = (1, 0.84, 0.32, 1)
        _Orange("Orange", Color) = (1, 0.48, 0.08, 1)
        _Edge("Bord", Color) = (0.72, 0.20, 0.04, 1)
        _HeadY("Centre de la tête (uv -1..1)", Float) = -0.52
        _HeadR("Rayon de la tête", Float) = 0.36
        _TailLen("Longueur de la queue", Float) = 1.35
        _Seed("Graine", Float) = 0
        _Alpha("Opacité", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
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
                half4 _Core, _Yellow, _Orange, _Edge;
                float _HeadY, _HeadR, _TailLen, _Seed, _Alpha;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv * 2 - 1; return o; }

            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 q = i.uv - float2(0, _HeadY);
                float along = saturate(q.y / _TailLen);                 // 0 à la tête, 1 au bout de la queue

                // flammes : bruit qui défile vers la queue, plus fort dans la queue
                float2 np = float2(i.uv.x * 3.2, i.uv.y * 2.4 - t * 5.5) + _Seed;
                float n = AetherFbm(np) - 0.5;
                float n2 = AetherFbm(np * 2.1 + 5.0) - 0.5;
                float wob = sin(i.uv.y * 7.0 - t * 9.0 + _Seed) * 0.05 * along;

                // goutte : tête ronde, queue qui s'effile (rayon horizontal décroissant)
                float taper = lerp(1.0, 0.08, pow(along, 0.8));
                float dx = (q.x + wob + n2 * 0.18 * along) / (_HeadR * taper * 1.05);
                float dy = q.y < 0 ? q.y / _HeadR : (q.y / _TailLen) * 1.0;
                float d = length(float2(dx, q.y < 0 ? dy : along * along * 0.9));
                d -= n * (0.35 + 0.55 * along);                         // bord déchiqueté par les flammes
                d += step(1.0, along) * 9.0;                            // rien au-delà de la queue

                // langues de flammes séparées dans la queue
                float tongues = AetherFbm(float2(i.uv.x * 6.0, i.uv.y * 1.6 - t * 7.0) + _Seed * 2.0);
                d += saturate(along - 0.25) * (0.55 - tongues) * 0.9;

                float body = 1.0 - smoothstep(0.78, 1.0, d);
                if (body <= 0.001) return 0;

                // dégradé de chaleur (cœur blanc au centre de la tête, plus froid vers le bord et le bout de la queue)
                float heat = saturate(1.0 - d) * (1.0 - along * 0.55);
                half3 col = _Edge.rgb;
                col = lerp(col, _Orange.rgb, smoothstep(0.02, 0.22, heat));
                col = lerp(col, _Yellow.rgb, smoothstep(0.25, 0.48, heat));
                col = lerp(col, _Core.rgb, smoothstep(0.52, 0.72, heat));
                col *= 1.0 + 0.25 * smoothstep(0.5, 0.8, heat);

                float a = body * _Alpha * lerp(1.0, 0.75, along);
                return half4(col * a, a);
            }
            ENDHLSL
        }
    }
}
