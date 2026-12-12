// 포털 막: 중심을 도는 소용돌이 무늬 + 가장자리 림 (투명, 더하기 혼합)
// 조명 계산은 없고, UV를 극좌표로 바꿔 각도에 반지름과 시간을 더해 소용돌이를 만듦
Shader "Final/PortalSwirl"
{
    Properties
    {
        [HDR] _ColorA ("Color A", Color) = (0.1, 1.4, 2.0, 1)
        [HDR] _ColorB ("Color B", Color) = (1.6, 0.3, 2.0, 1)
        _Arms ("Arms", Range(1, 9)) = 5
        _Twist ("Twist", Range(0, 20)) = 9
        _Speed ("Speed", Float) = 1.2
        _Opacity ("Opacity", Range(0, 1)) = 0.85
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _ColorA;
            float4 _ColorB;
            float _Arms;
            float _Twist;
            float _Speed;
            float _Opacity;
            float _GateOpen;

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                // 메시가 정사각형 UV를 원판으로 눌러 담았으므로, 같은 식으로 UV도 원판 좌표로 바꿈
                float2 p = input.uv * 2.0 - 1.0;
                float2 disc = float2(p.x * sqrt(1.0 - p.y * p.y * 0.5), p.y * sqrt(1.0 - p.x * p.x * 0.5));
                float radius = length(disc);
                float angle = atan2(disc.y, disc.x);

                // 소용돌이: 각도에 (반지름 × 비틀림)을 더하면 팔이 휘고, 시간을 빼면 돌아감
                float swirl = sin(angle * floor(_Arms) + radius * _Twist - _Time.y * _Speed * 3.0);
                float rings = sin(radius * 22.0 - _Time.y * _Speed * 5.0);
                float pattern = saturate(0.55 + 0.35 * swirl + 0.2 * rings);

                float edge = smoothstep(0.75, 1.0, radius);                  // 가장자리에서 밝은 테
                float core = 1.0 - smoothstep(0.0, 0.35, radius);            // 가운데의 밝은 점
                float3 color = lerp(_ColorA.rgb, _ColorB.rgb, saturate(radius + 0.25 * swirl)) * pattern;
                color += _ColorA.rgb * edge * 1.2 + float3(1, 1, 1) * core * 0.5;

                // 비스듬히 보면 막이 더 진하게 보임
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);
                float facing = abs(dot(normalize(input.normalWS), V));
                float alpha = _Opacity * _GateOpen * lerp(1.0, 0.65, facing) * (1.0 - smoothstep(0.98, 1.0, radius));
                return float4(color, alpha);
            }
            ENDHLSL
        }
    }
}
