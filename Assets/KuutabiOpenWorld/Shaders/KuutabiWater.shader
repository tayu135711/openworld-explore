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
                // 頂点色: r=浅さ(0深い..1浅い) g=泡の強さ。深度テクスチャに依存しない。
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 shore : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            float4 _ShallowColor;
            float4 _DeepColor;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                // ゆるやかな波（見た目だけ。判定は海面の高さ0で固定）
                float wave = sin(posWS.x * 0.11 + _Time.y * 1.1) * 0.05
                           + cos(posWS.z * 0.09 + _Time.y * 0.8) * 0.05;
                posWS.y += wave * (0.35 + input.color.r * 0.65);
                output.positionWS = posWS;
                output.shore = input.color.rg;
                output.positionCS = TransformWorldToHClip(posWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float fresnel = pow(1.0 - saturate(viewDir.y), 2.0);

                float shallow = saturate(input.shore.x);
                float4 color = lerp(_DeepColor, _ShallowColor, shallow);

                float sparkle = sin(input.positionWS.x * 1.7 + _Time.y * 2.0)
                              * sin(input.positionWS.z * 1.9 - _Time.y * 1.6);
                sparkle = smoothstep(0.82, 1.0, sparkle) * 0.16;
                color.rgb += sparkle;

                // 波打ち際の泡（寄せては返す帯）
                float foamBand = sin(_Time.y * 1.4
                                     - length(input.positionWS.xz) * 0.55) * 0.5 + 0.5;
                float foam = saturate(input.shore.y) * smoothstep(0.25, 0.9, foamBand);
                color.rgb = lerp(color.rgb, float3(0.97, 1.0, 1.0), foam * 0.75);
                color.a = saturate(color.a + foam * 0.25);

                color.rgb = lerp(color.rgb, float3(0.75, 0.92, 1.0), fresnel * 0.4);
                color.rgb = MixFog(color.rgb, input.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
