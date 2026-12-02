// AJOUTÉ (2026-11-29) - pièces 3D des explosions (cristal, boue) : aplats peints (sombre au pied, clair à la pointe,
// couleur de sommet R = hauteur) et ombrage net par facette. _Gloss : éclat humide ou cristallin.
Shader "Aether/BurstPiece"
{
    Properties
    {
        _Deep("Pied", Color) = (0.3, 0.02, 0.1, 1)
        _Color("Teinte", Color) = (0.86, 0.14, 0.3, 1)
        _Light("Pointe", Color) = (1, 0.72, 0.55, 1)
        _Gloss("Brillance", Range(0, 1)) = 0.5
        _Glow("Lumière propre", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Deep, _Color, _Light;
            float _Gloss, _Glow;
        CBUFFER_END
        struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
        struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float height : TEXCOORD2; };
        V vert(A v)
        {
            V o;
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.height = v.color.r;
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight();
                half3 col = lerp(_Deep.rgb, _Color.rgb, smoothstep(0.0, 0.5, i.height));
                col = lerp(col, _Light.rgb, smoothstep(0.55, 1.0, i.height));
                float lit = smoothstep(-0.3, 0.9, dot(n, light.direction)) * 0.6 + 0.55;
                float gloss = pow(saturate(dot(n, normalize(view + light.direction))), 24.0) * _Gloss;
                float rim = pow(1.0 - saturate(dot(n, view)), 3.0) * _Gloss;
                col = col * lerp(lit, 1.0, _Glow) + _Light.rgb * (gloss + rim * 0.5);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half frag(V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
