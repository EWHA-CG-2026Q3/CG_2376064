// 별빛: 스카이박스의 밝은 별 자리에 세운 큰 사각형에 빛무리와 사방으로 뻗는 빛살을 더하기 혼합으로 그림
// 행성보다 멀리 두어서 행성에 가려진 부분은 보이지 않고, 가장자리 너머로 빛살만 삐져나옴
Shader "Final/StarGlow"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1.6, 1.45, 1.2, 1)
        _Rays ("Ray Count", Float) = 6
        _Intensity ("Intensity", Range(0, 5)) = 1.2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-150" }

        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Color;
            float _Rays;
            float _Intensity;

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 c = input.uv * 2.0 - 1.0;
                float r = length(c);
                float angle = atan2(c.y, c.x);

                float halo = exp(-r * 5.0) * 0.9 + exp(-r * r * 60.0) * 3.0;                 // 넓은 빛무리 + 밝은 중심
                float sharp = pow(abs(cos(angle * _Rays * 0.5 + _Time.y * 0.03)), 60.0);      // 가늘고 긴 빛살
                float soft = pow(abs(cos(angle * _Rays + 0.4 - _Time.y * 0.02)), 12.0) * 0.35; // 굵고 짧은 빛살
                float rays = sharp * exp(-r * 2.2) + soft * exp(-r * 5.0);
                float shimmer = 0.9 + 0.1 * sin(_Time.y * 1.7);

                float edge = saturate(1.0 - r);                                               // 사각형 가장자리에서 0
                return float4(_Color.rgb * (halo + rays * 1.4) * edge * shimmer * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
