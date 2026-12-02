// Éclair en relief : cœur presque blanc, bords jaunes, liseré ambre foncé (lisible sur tous les sols, sans néon).
Shader "Aether/LightningBolt"
{
    Properties
    {
        _Core ("Coeur", Color) = (1, 0.99, 0.9, 1)
        _Edge ("Bord", Color) = (1, 0.85, 0.36, 1)
        _Outline ("Lisere", Color) = (0.62, 0.4, 0.1, 1)
        _Width ("Epaisseur du lisere", Float) = 0.022
        _Alpha ("Opacite", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Core, _Edge, _Outline;
        float _Width, _Alpha;
        CBUFFER_END
        struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
        struct V { float4 positionCS : SV_POSITION; float core : TEXCOORD0; };
        ENDHLSL

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            V vert(A i)
            {
                V o;
                // épaisseur donnée en unités du monde : indépendante de l'étirement de l'éclair
                float3 world = TransformObjectToWorld(i.positionOS.xyz) + TransformObjectToWorldNormal(i.normalOS) * _Width;
                o.positionCS = TransformWorldToHClip(world);
                o.core = 0;
                return o;
            }
            half4 frag(V i) : SV_Target { return half4(_Outline.rgb, _Alpha); }
            ENDHLSL
        }

        Pass
        {
            Name "Body"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            V vert(A i)
            {
                V o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.core = i.color.r;
                return o;
            }
            half4 frag(V i) : SV_Target { return half4(lerp(_Edge.rgb, _Core.rgb, smoothstep(0.25, 0.8, i.core)), _Alpha); }
            ENDHLSL
        }
    }
}
