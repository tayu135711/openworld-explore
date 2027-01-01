Shader "Kuutabi/SkyGradient"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.20, 0.48, 0.92, 1)
        _HorizonColor ("Horizon Color", Color) = (0.78, 0.90, 0.98, 1)
        _BottomColor ("Bottom Color", Color) = (0.05, 0.38, 0.72, 1)
        _SunDirection ("Sun Direction", Vector) = (0.4, 0.7, 0.3, 0)
        _SunColor ("Sun Color", Color) = (1, 0.94, 0.82, 1)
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
