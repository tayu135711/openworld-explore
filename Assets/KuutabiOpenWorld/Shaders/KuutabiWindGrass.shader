Shader "Kuutabi/WindGrass"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.34, 0.68, 0.30, 1)
        _WindStrength ("Wind Strength", Float) = 0.14
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 color : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 _BaseColor;
            float _WindStrength;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                // 風揺れ: UV.y（根元0→先端1）の二乗で曲げる。
                // 陣風の波が島を移動し、揺れの強弱が場所で変わる。
                float bend = input.uv.y * input.uv.y;
                float phase = posWS.x * 0.35 + posWS.z * 0.28;
                float gust = 0.55 + 0.45 * sin(_Time.y * 0.7 - posWS.x * 0.045 - posWS.z * 0.03);
                gust *= 0.75 + 0.25 * sin(_Time.y * 0.23 + posWS.z * 0.02);
                float sway = (sin(_Time.y * 1.9 + phase)
                              + sin(_Time.y * 3.7 + phase * 1.7) * 0.35) * gust;
                posWS.x += sway * _WindStrength * bend;
                posWS.z += sway * _WindStrength * 0.6 * bend;
                posWS.y -= abs(sway) * _WindStrength * 0.35 * bend;
                output.positionWS = posWS;
                output.color = input.color;
                output.positionCS = TransformWorldToHClip(posWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                // 場所による色むら（ワールド座標のハッシュで黄緑〜深緑に振る）
                float hash = frac(sin(dot(floor(input.positionWS.xz * 0.5),
                                          float2(12.9898, 78.233))) * 43758.5453);
                float3 tint = lerp(float3(0.92, 1.0, 0.88), float3(1.10, 1.06, 0.82), hash);
                float3 albedo = _BaseColor.rgb * input.color.rgb * tint;
                // 上向き法線として扱い、太陽光と環境光で柔らかく照らす
                Light mainLight = GetMainLight();
                float ndotl = saturate(dot(float3(0.0, 1.0, 0.0), mainLight.direction));
                float3 lighting = mainLight.color * (0.45 + 0.55 * ndotl)
                                  + SampleSH(float3(0.0, 1.0, 0.0));
                float3 color = albedo * lighting;
                color = MixFog(color, input.fogFactor);
                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
