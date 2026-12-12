// 행성의 대기: 행성보다 조금 큰 구의 윤곽만 밝게 그려 둥근 테두리를 만듦
// 별이 있는 쪽(_SunDir) 가장자리는 훨씬 밝게 해서, 뒤에서 빛을 받는 초승달 모양으로 보이게 함
Shader "Final/Atmosphere"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.5, 0.9, 1.8, 1)
        [HDR] _SunColor ("Sun Side Color", Color) = (2.2, 1.8, 1.3, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _SunDir ("Sun Side Direction", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-120" }

        Pass
        {
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Color;
            float4 _SunColor;
            float _RimPower;
            float4 _SunDir;

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);
                float rim = pow(1.0 - saturate(dot(N, V)), _RimPower);
                float sunSide = saturate(dot(N, normalize(_SunDir.xyz)));          // 별 쪽을 향한 가장자리일수록 1
                float3 color = _Color.rgb * rim * 0.35 + _SunColor.rgb * rim * sunSide * sunSide * 1.6;
                return float4(color, 1);
            }
            ENDHLSL
        }
    }
}
