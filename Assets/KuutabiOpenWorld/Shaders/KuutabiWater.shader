Shader "Kuutabi/Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.25, 0.75, 0.82, 0.82)
        _DeepColor ("Deep Color", Color) = (0.05, 0.38, 0.72, 0.92)
        _SkyColor ("Sky Color", Color) = (0.62, 0.82, 0.96, 1)
        _SunDirection ("Sun Direction", Vector) = (0.4, 0.7, 0.3, 0)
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
            float4 _SkyColor;
            float4 _SunDirection;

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
                // 深さのグラデーションに中間の青緑を挟む
                float4 midColor = float4(0.12, 0.58, 0.74, 0.88);
                float4 color = shallow < 0.5
                    ? lerp(_DeepColor, midColor, shallow * 2.0)
                    : lerp(midColor, _ShallowColor, shallow * 2.0 - 1.0);

                // 細かい波の法線風ゆらぎときらめき（太陽の反射方向で強く）
                float2 p = input.positionWS.xz;
                float ripple = sin(p.x * 2.3 + _Time.y * 1.7) * sin(p.y * 2.1 - _Time.y * 1.3)
                             + sin((p.x + p.y) * 1.35 - _Time.y * 2.2) * 0.6;
                float sparkle = smoothstep(1.05, 1.55, ripple) * 0.22;
                float3 sunDir = normalize(_SunDirection.xyz);
                float3 halfDir = normalize(viewDir + sunDir);
                float spec = pow(saturate(halfDir.y), 90.0) * 0.35
                             * (0.5 + 0.5 * smoothstep(0.2, 1.2, ripple));
                color.rgb += sparkle + spec;

                // 波打ち際の泡（寄せては返す2重の帯＋細かい泡立ち）
                float shoreDist = length(input.positionWS.xz);
                float foamBand = sin(_Time.y * 1.4 - shoreDist * 0.55) * 0.5 + 0.5;
                float foamBand2 = sin(_Time.y * 2.3 - shoreDist * 1.15 + 1.7) * 0.5 + 0.5;
                float foamNoise = sin(p.x * 6.0 + _Time.y * 2.0) * sin(p.y * 5.4 - _Time.y * 1.7);
                float foam = saturate(input.shore.y)
                             * saturate(smoothstep(0.3, 0.95, foamBand) * 0.8
                                        + smoothstep(0.55, 1.0, foamBand2) * 0.45
                                        + smoothstep(0.55, 1.0, foamNoise) * 0.3);
                color.rgb = lerp(color.rgb, float3(0.97, 1.0, 1.0), foam * 0.8);
                color.a = saturate(color.a + foam * 0.3);

                // 見る角度で空の色を映す
                color.rgb = lerp(color.rgb, _SkyColor.rgb, fresnel * 0.5);
                color.rgb = MixFog(color.rgb, input.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
