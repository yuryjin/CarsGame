Shader "CarsGame/ReconstructionHull"
{
    Properties { [HideInInspector] _ScanPlane ("Mesh-local scan plane", Vector) = (0,0,1,0) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ FOG_LINEAR
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ScanPlane;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float behind : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.behind = dot(_ScanPlane, float4(v.positionOS.xyz, 1));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(i.behind);
                half shade = 0.48h + 0.52h * saturate(dot(normalize(i.normalWS), half3(0.35h, 0.85h, 0.39h)));
                half edge = 1.0h - smoothstep(0.015, 0.12, i.behind);
                half3 color = lerp(half3(0.025h, 0.42h, 0.60h) * shade, half3(0.65h, 1.0h, 1.0h), edge);
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
