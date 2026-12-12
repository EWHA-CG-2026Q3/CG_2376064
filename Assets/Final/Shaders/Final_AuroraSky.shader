// 일렁이는 밤하늘: 장면을 감싼 큰 구의 안쪽 면에 오로라를 더하기 혼합으로 그림
// 하늘 위에 구불구불한 띠(리본)를 두고, 높이가 다른 층을 여러 장 겹쳐 읽어서 세로로 드리운 빛의 커튼처럼 보이게 함
Shader "Final/AuroraSky"
{
    Properties
    {
        [HDR] _ColorLow ("Color Low", Color) = (0.1, 1.2, 0.8, 1)
        [HDR] _ColorHigh ("Color High", Color) = (0.9, 0.2, 1.4, 1)
        _Intensity ("Intensity", Range(0, 4)) = 1.0
        _Speed ("Speed", Float) = 0.25
        _Scale ("Scale", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _ColorLow;
            float4 _ColorHigh;
            float _Intensity;
            float _Speed;
            float _Scale;
            float _GatePower;

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.direction = input.positionOS;          // 구의 중심에서 본 방향
                return output;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // 격자점의 난수를 부드럽게 이은 노이즈
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            #define LAYERS 20

            float4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float time = _Time.y * _Speed;
                float up = max(dir.y, 0.04);
                float3 sum = 0;

                // 아래층에서 위층으로: 층마다 시선이 그 높이의 수평면과 만나는 점을 구해 리본을 읽음
                for (int i = 0; i < LAYERS; i++)
                {
                    float t = i / (LAYERS - 1.0);
                    float height = 1.0 + t * 0.9;
                    float2 q = dir.xz / up * height * _Scale;

                    // 리본의 중심선: 사인 두 개와 노이즈로 구불거리며 시간에 따라 흐름
                    float wave = q.y + sin(q.x * 0.8 + time) * 0.9 + sin(q.x * 2.1 - time * 1.6) * 0.3
                               + (Noise(q * 0.6 + time * 0.3) - 0.5) * 1.4;
                    float ribbon = pow(saturate(1.0 - abs(sin(wave * 0.8))), 1.7);        // 중심선에서 멀어질수록 천천히 옅어짐 (넓고 부드러운 띠)
                    float mask = smoothstep(0.1, 0.9, Noise(q * 0.22 + float2(7.3, 1.9) + time * 0.1));   // 군데군데 끊김
                    float streak = 0.85 + 0.25 * Noise(float2((q.x + q.y) * 4.0, time * 2.0));              // 세로 결
                    float fade = exp(-t * 2.2);                                             // 위로 갈수록 옅어짐

                    sum += lerp(_ColorLow.rgb, _ColorHigh.rgb, t) * ribbon * mask * streak * fade;
                }

                float horizon = smoothstep(0.03, 0.3, dir.y);
                return float4(sum * (4.0 / LAYERS) * _Intensity * horizon * (1.0 + _GatePower * 0.8), 1);
            }
            ENDHLSL
        }
    }
}
