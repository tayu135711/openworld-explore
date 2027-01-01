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
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.72, 0.80, 0.92, 1)
        _HazeColor ("Haze Color", Color) = (0.86, 0.93, 0.98, 1)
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
            float4 _CloudShadowColor;
            float4 _HazeColor;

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
                float3 sunDir = normalize(_SunDirection.xyz);
                float sunAmount = saturate(dot(dir, sunDir));

                // 3段グラデーション（地平の霞→中空→天頂）＋太陽側の暖かさ
                float3 midColor = lerp(_HorizonColor.rgb, _TopColor.rgb, 0.45);
                float3 color = h > 0.0
                    ? lerp(lerp(_HazeColor.rgb, midColor, smoothstep(0.0, 0.18, h)),
                           _TopColor.rgb, pow(saturate(h), 0.6))
                    : lerp(_HazeColor.rgb, _BottomColor.rgb, saturate(-h * 2.0));
                color += _SunColor.rgb * pow(sunAmount, 3.0) * 0.10 * (1.0 - saturate(h));

                // 雲の層（ゆっくり流れる。上面は明るく下面は青灰色に陰る）
                if (h > 0.015)
                {
                    float2 cloudUv = dir.xz / (h + 0.18);
                    float2 drift = float2(_Time.y * 0.006, _Time.y * 0.002);
                    float clouds = Fbm(cloudUv * 1.35 + drift);
                    float cloudsHigh = Fbm(cloudUv * 1.35 + drift + float2(0.0, 0.35));
                    float cloudMask = smoothstep(0.50, 0.78, clouds)
                                      * smoothstep(0.015, 0.16, h)
                                      * (1.0 - smoothstep(0.55, 0.95, h) * 0.55);
                    // 少し上のサンプルとの差で雲の陰影を作る
                    float shade = saturate(0.5 + (clouds - cloudsHigh) * 2.4);
                    float sunGlow = pow(sunAmount, 3.0);
                    float3 cloudColor = lerp(_CloudShadowColor.rgb, _CloudColor.rgb, shade)
                                        * (0.94 + sunGlow * 0.22);
                    color = lerp(color, cloudColor, cloudMask * 0.82);
                    // 高い薄雲（巻雲風）
                    float cirrus = Fbm(cloudUv * 0.55 + drift * 2.2 + 7.0);
                    float cirrusMask = smoothstep(0.58, 0.85, cirrus)
                                       * smoothstep(0.25, 0.6, h) * 0.28;
                    color = lerp(color, _CloudColor.rgb, cirrusMask);
                }

                // 太陽本体と光の広がり
                color += _SunColor.rgb * pow(sunAmount, 350.0) * 1.8;
                color += _SunColor.rgb * pow(sunAmount, 24.0) * 0.28;
                color += _SunColor.rgb * pow(sunAmount, 6.0) * 0.10;
                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
