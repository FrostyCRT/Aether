// AJOUTÉ (2026-12-21, idée de l'utilisateur : « quand l'ultime est prêt, le cristal du bâton doit être bleu scintillant, et
// quand on a l'ult x2, il est doré fort ») - posé PAR-DESSUS le cristal du bâton (même géométrie, voir StaffCrystalFX) pour
// le recolorer : facettes nettes (normale plate de chaque face), lueur sur les bords, reflet qui monte le long du cristal et
// facettes qui scintillent tour à tour. Non éclairé : il brille aussi la nuit. _Mix = 0 -> invisible (bâton d'origine).
Shader "Aether/StaffCrystal"
{
    Properties
    {
        _Tint("Teinte", Color) = (0.25, 0.62, 1, 1)
        _Core("Reflets", Color) = (0.85, 0.97, 1, 1)
        _Deep("Ombre", Color) = (0.06, 0.22, 0.62, 1)
        _Mix("Visibilité", Range(0, 1)) = 1
        _Glint("Scintillement", Range(0, 2)) = 1
        _Pop("Éclat d'arrivée", Range(0, 1)) = 0
        _Height("Hauteur du cristal (objet)", Vector) = (0.75, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Core, _Deep;
                float _Mix, _Glint, _Pop;
                float4 _Height;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float h : TEXCOORD1; };

            float Hash(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }

            V vert(A v)
            {
                V o;
                float3 p = v.positionOS.xyz + v.normalOS * 0.0015;   // à peine gonflé : recouvre le cristal sans scintillement
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.h = saturate((v.positionOS.z - _Height.x) / max(0.001, _Height.y - _Height.x));
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));   // normale plate : facettes
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                if (dot(n, view) < 0) n = -n;
                float3 light = normalize(float3(-0.35, 0.85, -0.4));
                float shade = saturate(dot(n, light)) * 0.75 + 0.25;
                float rim = pow(1.0 - saturate(dot(n, view)), 2.0);

                // reflet qui monte du pied à la pointe (une fois toutes les 1,6 s)
                float sweepPos = frac(_Time.y * 0.62) * 1.6 - 0.3;
                float sweep = exp(-pow((i.h - sweepPos) * 6.0, 2.0));
                // chaque facette scintille à son rythme
                float fid = Hash(floor(n * 5.0 + 0.5));
                float glint = pow(saturate(sin(_Time.y * (2.3 + fid * 2.6) + fid * 40.0)), 14.0) * _Glint;

                half3 col = lerp(_Deep.rgb, _Tint.rgb, shade);
                col = lerp(col, _Core.rgb, saturate(rim * 0.7 + sweep * 0.55 + glint + i.h * 0.15));
                col = lerp(col, half3(1, 1, 1), saturate(_Pop * 0.8 + glint * 0.35));
                return half4(col, _Mix);
            }
            ENDHLSL
        }
    }
}
