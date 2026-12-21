// Comète des gemmes d'XP aspirées (2026-12-19, XPGemField.RenderStreaks) : quad étiré, uv.x en travers (0..1), uv.y de la
// queue (0) à la tête (1). Lueur douce calculée (pas de texture) : profil gaussien en travers, fondu progressif vers la
// queue et arrondi à la tête ; mélange additif léger, couleur et intensité par sommet.
Shader "Aether/XPGemStreak"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float x = (i.uv.x - 0.5) * 2.0;
                float y = i.uv.y;
                float across = exp(-x * x * 3.5);
                float along = y * y * (3.0 - 2.0 * y);            // fondu doux vers la queue
                float head = saturate((1.0 - y) * 6.0);           // pas d'arête nette à la tête
                float a = across * along * head * i.color.a;
                return half4(i.color.rgb, a);
            }
            ENDHLSL
        }
    }
}
