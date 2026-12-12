// 입자용: 정점 색을 더하기 혼합으로 그리고, 가운데가 밝고 가장자리로 갈수록 사라지는 둥근 점으로 만듦
// 입자의 정점 색은 0~1로 잘리므로 _Boost를 곱해 Bloom이 걸릴 만큼 밝게 함
Shader "Final/SoftParticle"
{
    Properties
    {
        _Boost ("Boost", Float) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _Boost;

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 c = input.uv * 2.0 - 1.0;
                float glow = saturate(1.0 - dot(c, c));            // 중심 1, 원의 가장자리 0
                return float4(input.color.rgb * input.color.a * glow * glow * _Boost, 1);
            }
            ENDHLSL
        }
    }
}
