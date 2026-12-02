// AJOUTÉ (2026-11-27, Lotus - test en jeu : le joueur disparaissait sous les pétales du boss) - SILHOUETTE du héros,
// dessinée par le renderer URP (Render Objects « joueur caché ») UNIQUEMENT là où il est masqué par quelque chose
// (test de profondeur « plus loin que »). Aplat clair translucide + liseré : on voit toujours où l'on est.
//
// CORRIGÉ (2026-11-29, retour utilisateur : « le player a sa texture buggée ») - « masqué » incluait le héros masqué par
// LUI-MÊME (bras devant le torse, plis de la robe) : de grandes taches blanches le couvraient. Passe 1 (Render Objects
// « marque du héros visible », exécutée juste avant) : marque au stencil les pixels où le héros est devant, sans rien
// dessiner. Passe 0 (silhouette) : ignore ces pixels. L'ORDRE des passes compte (les Render Objects les désignent par
// leur numéro).
Shader "Aether/PlayerSilhouette"
{
    Properties
    {
        _Color("Silhouette", Color) = (0.92, 0.96, 1, 0.55)
        _RimColor("Liseré", Color) = (1, 1, 1, 0.9)
        _RimPower("Finesse du liseré", Range(0.5, 6)) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Stencil { Ref 1 ReadMask 1 Comp NotEqual Pass Keep }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON      // GPU Resident Drawer du projet (sinon erreur + rendu magenta)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _RimColor; half _RimPower;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws); o.n = TransformObjectToWorldNormal(i.normalOS); o.v = GetWorldSpaceViewDir(ws);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half rim = pow(1.0h - saturate(dot(normalize(i.n), normalize(i.v))), _RimPower);
                return lerp(_Color, _RimColor, rim);
            }
            ENDHLSL
        }
        Pass
        {
            Name "VisibleMask"
            Tags { "LightMode" = "UniversalForward" }
            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Offset -1, -1       // le héros est déjà dans la profondeur : sa propre surface doit passer le test
            Cull Back
            Stencil { Ref 1 WriteMask 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _RimColor; half _RimPower;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(i.positionOS.xyz));
                return o;
            }
            half4 frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
