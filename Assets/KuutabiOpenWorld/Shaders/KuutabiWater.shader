Shader "Kuutabi/Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.25, 0.75, 0.82, 0.82)
        _DeepColor ("Deep Color", Color) = (0.05, 0.38, 0.72, 0.92)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            float4 _ShallowColor;
            float4 _DeepColor;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                // ゆるやかな波（見た目だけ。判定は海面の高さ0で固定）
                posWS.y += sin(posWS.x * 0.11 + _Time.y * 1.1) * 0.05
                         + cos(posWS.z * 0.09 + _Time.y * 0.8) * 0.05;
                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float fresnel = pow(1.0 - saturate(viewDir.y), 2.0);

                float distFromCenter = length(input.positionWS.xz);
                float deepAmount = saturate((distFromCenter - 90.0) / 160.0);

                float sparkle = sin(input.positionWS.x * 1.7 + _Time.y * 2.0)
                              * sin(input.positionWS.z * 1.9 - _Time.y * 1.6);
                sparkle = smoothstep(0.82, 1.0, sparkle) * 0.18;

                float4 color = lerp(_ShallowColor, _DeepColor, deepAmount);
                color.rgb = lerp(color.rgb, float3(0.75, 0.92, 1.0), fresnel * 0.45);
                color.rgb += sparkle;
                color.rgb = MixFog(color.rgb, input.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
