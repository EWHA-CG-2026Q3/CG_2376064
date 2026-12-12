// 자기장 구: 게이트를 감싸는 반투명한 플라즈마 구
// 윤곽(림)만 은은하게 밝고, 표면에는 천천히 흐르는 노이즈로 두 색이 섞여 일렁임
// GateDirector가 구를 천천히 키우고 _Fade(MaterialPropertyBlock)로 밝기를 조절함
Shader "Final/Shockwave"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.3, 1.5, 2.2, 1)
        [HDR] _LineColor ("Second Color", Color) = (1.6, 0.5, 2.2, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.6
        _Fade ("Fade", Range(0, 1)) = 1
        _Intensity ("Intensity", Range(0, 5)) = 0.9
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

            float4 _Color;
            float4 _LineColor;
            float _RimPower;
            float _Fade;
            float _Intensity;

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS;
                return output;
            }

            float Hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }

            // 격자점의 난수를 부드럽게 이은 3차원 노이즈 (구 표면에 이음매가 생기지 않게 3차원 좌표로 읽음)
            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                               lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                               lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            float4 frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);
                float rim = pow(1.0 - abs(dot(N, V)), _RimPower);          // 구 안에서 봐도 되도록 절댓값

                // 표면을 천천히 흐르는 큰 무늬 + 작은 무늬
                float3 p = normalize(input.positionOS);
                float time = _Time.y;
                float flow = Noise(p * 2.5 + time * 0.25) * 0.65 + Noise(p * 5.0 - time * 0.4) * 0.35;

                float glow = rim * 0.9 + 0.05 + smoothstep(0.45, 0.9, flow) * 0.16;
                float3 color = lerp(_Color.rgb, _LineColor.rgb, flow) * glow;
                return float4(color * _Fade * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
