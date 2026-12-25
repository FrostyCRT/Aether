// AJOUTÉ (2026-12-12) - remplissage du bouton « maintenir pour acheter » (HoldToConfirm). Posé sur une Image dont le sprite est celui
// du bouton : le sprite donne la FORME (le parchemin), le shader dessine par-dessus, en additif, une teinte dorée qui avance de
// gauche à droite avec un bord en dégradé (« fondue »), un peu plus claire vers la tête. Sobre : pas de reflets ni de balayage.
// MODIFIÉ (même jour, retour utilisateur : « trop excessif, remet comme avant mais avec une sorte de fondue ») - version calme.
// La progression (r) et l'éclair d'achat (g) voyagent dans la couleur des sommets de l'image (se met à jour à chaque image sans
// toucher au matériau). Dérivé du shader UI par défaut (masques, découpe, pochoir).
Shader "Aether/UI/HoldFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        // rectangle UV du sprite dans sa texture (xMin, yMin, xMax, yMax) : posé une fois par HoldToConfirm
        _UVRect ("UV rect du sprite", Vector) = (0,0,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float4 _UVRect;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 tex = tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd;
                float shape = tex.a * IN.color.a;                       // la forme du bouton (le parchemin)

                float p = IN.color.r;                                   // progression 0..1
                float fl = IN.color.g;                                  // éclair d'achat 1..0
                float2 uv = (IN.texcoord - _UVRect.xy) / max(_UVRect.zw - _UVRect.xy, float2(0.0001, 0.0001));

                // MODIFIÉ (2026-12-26, retour utilisateur : « pas poignant, pas satisfaisant ») - la teinte délavait le parchemin
                // (blanc crème additif). Maintenant : or chaud qui se CHARGE avec la progression (discret au départ, riche à la
                // fin), front lumineux fin et net à la tête (le « liquide » qui avance), queue en dégradé.
                float body = 1.0 - smoothstep(p - 0.10, p + 0.01, uv.x);
                float charge = 0.22 + 0.50 * p * p;                         // la tension monte
                float3 col = lerp(float3(1.0, 0.62, 0.18), float3(1.0, 0.82, 0.40), p);
                float front = exp(-pow((uv.x - p) / 0.018, 2.0)) * step(0.001, p) * (0.55 + 0.45 * p);
                float intensity = body * charge + front;
                col = lerp(col, float3(1.0, 0.96, 0.82), saturate(front));

                // à l'achat : tout le bouton s'éclaire d'un coup puis s'estompe
                intensity += fl * fl * 0.55;
                col = lerp(col, float3(1.0, 0.93, 0.70), fl);

                fixed4 c;
                c.rgb = col;
                c.a = saturate(intensity) * shape;

                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
