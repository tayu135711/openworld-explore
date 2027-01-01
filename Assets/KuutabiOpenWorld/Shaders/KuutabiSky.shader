Shader "Kuutabi/SkyGradient"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.20, 0.48, 0.92, 1)
        _HorizonColor ("Horizon Color", Color) = (0.78, 0.90, 0.98, 1)
        _BottomColor ("Bottom Color", Color) = (0.05, 0.38, 0.72, 1)
        _SunDirection ("Sun Direction", Vector) = (0.4, 0.7, 0.3, 0)
        _SunColor ("Sun Color", Color) = (1, 0.94, 0.82, 1)
        _CloudColor ("Cloud Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            float4 _TopColor;
            float4 _HorizonColor;
            float4 _BottomColor;
            float4 _SunDirection;
            float4 _SunColor;
            float4 _CloudColor;

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.55;
                for (int i = 0; i < 4; i++)
                {
                    value += amplitude * ValueNoise(p);
                    p = p * 2.03 + float2(17.3, 9.1);
                    amplitude *= 0.5;
                }
                return value;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float h = dir.y;
                float3 color = h > 0.0
                    ? lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(h), 0.55))
                    : lerp(_HorizonColor.rgb, _BottomColor.rgb, saturate(-h * 2.0));

                // 薄い雲の層（ゆっくり流れる）
                if (h > 0.015)
                {
                    float2 cloudUv = dir.xz / (h + 0.18);
                    float clouds = Fbm(cloudUv * 1.35 + float2(_Time.y * 0.006, _Time.y * 0.002));
                    float cloudMask = smoothstep(0.52, 0.78, clouds)
                                      * smoothstep(0.015, 0.16, h)
                                      * (1.0 - smoothstep(0.55, 0.95, h) * 0.55);
                    float sunGlow = pow(saturate(dot(dir, normalize(_SunDirection.xyz))), 3.0);
                    float3 cloudColor = _CloudColor.rgb * (0.92 + sunGlow * 0.25);
                    color = lerp(color, cloudColor, cloudMask * 0.75);
                }

                float sunAmount = saturate(dot(dir, normalize(_SunDirection.xyz)));
                color += _SunColor.rgb * pow(sunAmount, 350.0) * 1.6;
                color += _SunColor.rgb * pow(sunAmount, 8.0) * 0.12;
                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
