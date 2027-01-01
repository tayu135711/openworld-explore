Shader "Kuutabi/Waterfall"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.78, 0.93, 1.0, 0.62)
        _ScrollSpeed ("Scroll Speed", Float) = 1.6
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
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            float4 _BaseColor;
            float _ScrollSpeed;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                // 落ちる筋
                float streaks = sin(uv.x * 42.0 + sin(uv.y * 9.0 - _Time.y * _ScrollSpeed * 2.0) * 1.5);
                streaks = smoothstep(-0.2, 0.9, streaks);
                float flow = frac(uv.y * 2.2 - _Time.y * _ScrollSpeed);
                float pulses = smoothstep(0.0, 0.35, flow) * smoothstep(1.0, 0.55, flow);
                // 左右の縁と上下を柔らかく消す
                float edge = smoothstep(0.0, 0.22, uv.x) * smoothstep(1.0, 0.78, uv.x);
                float ends = smoothstep(0.0, 0.08, uv.y) * smoothstep(1.0, 0.9, uv.y);

                // 細い筋の第二層と、下部ほど白く泡立つ感じ
                float fine = sin(uv.x * 95.0 + sin(uv.y * 14.0 - _Time.y * _ScrollSpeed * 3.0) * 2.0);
                fine = smoothstep(0.1, 1.0, fine);
                float foamBottom = smoothstep(0.55, 1.0, uv.y);
                float4 color = _BaseColor;
                color.rgb = lerp(color.rgb, float3(1.0, 1.0, 1.0),
                                 streaks * 0.35 + pulses * 0.25 + fine * 0.18 + foamBottom * 0.3);
                color.a *= edge * ends * (0.5 + streaks * 0.4 + foamBottom * 0.25);
                color.rgb = MixFog(color.rgb, input.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
