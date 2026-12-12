// 워프 터널: 카메라를 감싼 구의 안쪽 면에, 정면의 한 점에서 뻗어 나오는 빛줄기를 그림
// 구가 카메라의 자식이라 오브젝트 좌표의 +Z가 곧 카메라 정면. WarpGate가 전역 값 _WarpFade로 세기를 조절
Shader "Final/WarpTunnel"
{
    Properties
    {
        [HDR] _ColorA ("Color A", Color) = (0.3, 1.6, 2.2, 1)
        [HDR] _ColorB ("Color B", Color) = (1.8, 0.4, 2.0, 1)
        _Streaks ("Streak Count", Float) = 90
        _Speed ("Speed", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Overlay" }

        Pass
        {
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _ColorA;
            float4 _ColorB;
            float _Streaks;
            float _Speed;
            float _WarpFade;

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.direction = input.positionOS;
                return output;
            }

            float Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            float4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float r = acos(clamp(dir.z, -1.0, 1.0)) / PI;              // 정면 0 ~ 뒤 1
                float around = atan2(dir.y, dir.x) / (2.0 * PI) + 0.5;     // 둘레 0~1

                // 둘레를 _Streaks 칸으로 나누고, 칸마다 난수로 색, 속도, 위상을 다르게 함
                float cell = floor(around * _Streaks);
                float h = Hash(cell);
                float inCell = frac(around * _Streaks);
                float streak = smoothstep(0.5, 0.1, abs(inCell - 0.5)) * step(0.4, h);   // 일부 칸은 비움

                // 중심에서 바깥으로 흘러가는 토막: log로 중심 쪽을 촘촘하게
                float along = frac(log(r + 0.02) * 1.5 - _Time.y * _Speed * (1.0 + h * 1.5) + h * 7.0);
                float dash = smoothstep(0.0, 0.1, along) * smoothstep(0.6, 0.1, along);

                float3 color = lerp(_ColorA.rgb, _ColorB.rgb, h) * streak * dash * smoothstep(0.02, 0.2, r);
                // 정면의 밝은 점: 워프가 절정일 때 넓게 번져, 위치가 바뀌는 순간을 가림
                float peak = _WarpFade * _WarpFade * _WarpFade;
                color += exp(-r * lerp(18.0, 5.0, peak)) * lerp(1.5, 3.0, peak);
                return float4(color * _WarpFade * 2.0, 1);
            }
            ENDHLSL
        }
    }
}
