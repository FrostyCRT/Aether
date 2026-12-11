// AJOUTÉ (2026-12-09, retour utilisateur : « il faut faire le modèle 3D du bouclier de mana ») - bulle du Bouclier de Mana
// de Kael sur le maillage SM_ManaShield (Blender/build_mana_shield.py), d'après l'icône du nœud :
//  - coque ovoïde en cellules hexagonales : arêtes lumineuses (R de la couleur des sommets), cellules à peine teintées,
//    voile de flammes vertes qui tourne lentement, liseré clair sur le pourtour (Fresnel) ;
//  - collier de runes incliné à la taille + 4 losanges vers l'extérieur (G = 0,5 / 1, UV) : lisibles depuis la caméra de jeu ;
//  - onde d'impact qui part du point touché (_HitDir, _HitT) et allume les arêtes sur son passage ;
//  - _Alpha pilote toute la bulle (0 = invisible au repos, piloté par ManaShield.cs).
// Fond (Cull Front, atténué) puis face avant : la bulle garde du volume sans masquer Kael.
Shader "Aether/ManaShield"
{
    Properties
    {
        _Color("Vert du bouclier", Color) = (0.24, 0.86, 0.30, 1)
        _Light("Arêtes / runes", Color) = (0.78, 1, 0.62, 1)
        _Sky("Reflet bleu ciel", Color) = (0.62, 0.90, 1, 1)
        _Alpha("Intensité globale", Range(0, 1)) = 1
        _HitDir("Direction de l'impact (objet)", Vector) = (0, 0, 1, 0)
        _HitT("Progression de l'onde d'impact", Range(0, 1)) = 1
        _Radii("Rayons de l'ovoïde (x, y)", Vector) = (0.95, 1.55, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Include/AetherNoise.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color, _Light, _Sky;
            float4 _HitDir, _Radii;
            half _Alpha, _HitT;
        CBUFFER_END

        struct A { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
        struct V { float4 positionCS : SV_POSITION; float3 posOS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float4 col : TEXCOORD3; float2 uv : TEXCOORD4; };

        V vert(A v)
        {
            V o;
            VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
            o.positionCS = p.positionCS;
            o.positionWS = p.positionWS;
            o.posOS = v.positionOS.xyz;
            float2 r = max(_Radii.xy, 0.01);
            float3 nOS = normalize(v.positionOS.xyz / float3(r.x * r.x, r.y * r.y, r.x * r.x));
            o.normalWS = TransformObjectToWorldNormal(nOS);
            o.col = v.color; o.uv = v.uv;
            return o;
        }

        // renvoie une couleur prémultipliée
        half4 Shade(V i, half backFace)
        {
            float t = _Time.y;
            float3 n = normalize(i.normalWS);
            float3 vd = normalize(GetCameraPositionWS() - i.positionWS);
            float fres = pow(1.0 - saturate(abs(dot(n, vd))), 2.2);

            float3 d = normalize(i.posOS);
            float ang = atan2(d.z, d.x) / 6.2831853 + 0.5;
            // onde d'impact : anneau qui part du point touché et s'éteint en traversant la bulle
            float hd = acos(clamp(dot(d, normalize(_HitDir.xyz)), -1.0, 1.0)) / 3.14159;
            float wave = AetherBand(hd, _HitT * 1.05, 0.12) * (1.0 - _HitT);
            float hitCore = saturate(1.0 - hd / 0.22) * saturate(1.0 - _HitT * 2.5);

            half3 col = 0; half a = 0;
            float part = i.col.g;
            if (part < 0.25)
            {
                // coque hexagonale
                float edge = smoothstep(0.80, 0.97, i.col.r);
                float cellRnd = i.col.a;
                float flame = AetherFbm(float2(ang * 7.0 + t * 0.12, d.y * 2.2 - t * 0.55 + cellRnd * 0.6));
                flame = smoothstep(0.42, 0.85, flame);
                float pulse = 0.5 + 0.5 * sin(t * 2.2 + cellRnd * 6.2831);
                float cell = 0.05 + 0.05 * cellRnd * pulse + 0.10 * flame + 0.35 * fres + 0.5 * hitCore;
                float e = edge * (0.30 + 0.40 * fres + 0.25 * flame + 1.2 * wave + 0.5 * hitCore);
                col = _Color.rgb * cell + lerp(_Light.rgb, _Sky.rgb, 0.25 * fres) * e + _Sky.rgb * fres * 0.18;
                a = saturate(cell * 0.9 + e);
            }
            else if (part < 0.75)
            {
                // bande runique
                float v = i.uv.y;
                float border = AetherBand(v, 0.07, 0.07) + AetherBand(v, 0.93, 0.07);
                float rr = (v - 0.2) / 0.6;
                float gl = (rr > 0 && rr < 1) ? AetherGlyphs(frac(i.uv.x + t * 0.03), rr, 14, 5.0) : 0;
                float lit = 0.55 + 0.45 * sin(t * 1.6 - i.uv.x * 25.0);
                float glow = 0.22 * AetherBand(v, 0.5, 0.55);
                col = _Light.rgb * (gl * lit * 1.4 + border * 0.8) + _Color.rgb * (glow + 0.35 * wave);
                a = saturate(gl * lit + border * 0.75 + glow + 0.3 * wave);
            }
            else
            {
                // losanges (comme sur l'icône)
                float dd = abs(i.uv.x - 0.5) + abs(i.uv.y - 0.5);
                float rim = AetherBand(dd, 0.44, 0.06);
                float inner = AetherBand(dd, 0.24, 0.05);
                float core = saturate(1.0 - dd / 0.16);
                col = _Light.rgb * (rim * 0.9 + inner * 0.6) + lerp(_Light.rgb, 1.0, 0.5) * core;
                a = saturate(rim * 0.8 + inner * 0.5 + core * 0.9 + 0.12 * step(dd, 0.5));
            }

            half k = _Alpha * lerp(1.0, 0.4, backFace);
            return half4(col * k, a * k);
        }
        ENDHLSL

        Pass
        {
            Name "ShieldBack"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target { return Shade(i, 1); }
            ENDHLSL
        }

        Pass
        {
            Name "ShieldFront"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target { return Shade(i, 0); }
            ENDHLSL
        }
    }
}
