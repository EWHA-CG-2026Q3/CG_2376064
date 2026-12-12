// [기말] ⑤ 조명 1: 네온 금속 (게이트 링)
// Blinn-Phong(주광) + 직접 계산한 게이트 점광원(거리 감쇠) + Schlick 프레넬로 섞은 주변 반사 + 맥동하는 발광 홈
// 수업의 Blinn-Phong에서 달라진 점: 점광원을 하나 더 계산하고, 프레넬 값으로 Reflection Probe 반사를 섞고,
// 정점 색과 UV로 링 앞뒤 면에만 빛나는 홈을 그림
Shader "Final/NeonMetal"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.16, 0.19, 0.26, 1)
        _Ambient ("Ambient", Range(0, 1)) = 0.25
        _SpecularColor ("Specular Color", Color) = (0.9, 0.95, 1, 1)
        _Shininess ("Shininess", Range(1, 256)) = 64
        _F0 ("Fresnel F0", Range(0, 1)) = 0.35
        _Roughness ("Reflection Roughness", Range(0, 1)) = 0.25
        _Falloff ("Gate Light Falloff", Range(0.001, 1)) = 0.04
        [HDR] _GlowColor ("Glow Color", Color) = (0.2, 1.6, 2.0, 1)
        _GlowWidth ("Glow Width", Range(0.01, 0.4)) = 0.09
        _GlowIdle ("Glow Idle", Range(0, 1)) = 0.25
        _PulseSpeed ("Pulse Speed", Float) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _BaseColor;
            float _Ambient;
            float4 _SpecularColor;
            float _Shininess;
            float _F0;
            float _Roughness;
            float _Falloff;
            float4 _GlowColor;
            float _GlowWidth;
            float _GlowIdle;
            float _PulseSpeed;

            // GateDirector가 넣어 주는 전역 값
            float _GatePower;
            float3 _GateLightPos;
            float4 _GateLightColor;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 color      : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            // 빛 하나의 Blinn-Phong: 확산광은 dot(N, L), 반사광은 N과 half vector 사이 각도로 계산
            float3 BlinnPhong(float3 N, float3 V, float3 L, float3 lightColor)
            {
                float diffuse = max(0, dot(N, L));
                float3 H = normalize(L + V);                             // 빛 방향과 시선 방향의 중간
                float specular = pow(max(0, dot(N, H)), _Shininess) * step(0.0001, diffuse);
                return _BaseColor.rgb * diffuse * lightColor + _SpecularColor.rgb * specular * lightColor;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);

                // 1) 주광 (Directional Light)
                Light mainLight = GetMainLight();
                float3 color = _BaseColor.rgb * _Ambient + BlinnPhong(N, V, mainLight.direction, mainLight.color);

                // 2) 게이트 점광원: 방향은 표면에서 광원 쪽, 세기는 거리 제곱에 반비례해 줄어듦
                float3 toLight = _GateLightPos - input.positionWS;
                float dist2 = dot(toLight, toLight);
                float attenuation = 1.0 / (1.0 + dist2 * _Falloff);
                color += BlinnPhong(N, V, toLight * rsqrt(dist2 + 0.0001), _GateLightColor.rgb * attenuation);

                // 3) 프레넬: 비스듬히 볼수록 반사가 강해짐 (Schlick 근사)
                float NdotV = saturate(dot(N, V));
                float fresnel = _F0 + (1.0 - _F0) * pow(1.0 - NdotV, 5.0);
                float3 R = reflect(-V, N);
                float3 environment = GlossyEnvironmentReflection(R, input.positionWS, _Roughness, 1.0,
                                                                 GetNormalizedScreenSpaceUV(input.positionCS));
                color = lerp(color, environment * _SpecularColor.rgb, fresnel);

                // 4) 발광 홈: 링 앞뒤 면(정점 색 r = 1)의 가운데 띠 + 톱니(g = 1)의 세로 눈금
                float band = 1.0 - smoothstep(0.0, _GlowWidth, abs(input.uv.y - 0.5));
                float tick = (1.0 - smoothstep(0.0, _GlowWidth * 0.6, abs(input.uv.x - 0.5))) * step(0.5, input.uv.y) * input.color.g;
                float groove = saturate(band + tick) * input.color.r;
                // 조각 번호(b)를 위상으로 써서 빛이 링을 따라 한 방향으로 흐름
                float wave = 0.5 + 0.5 * sin(input.color.b * 6.2831853 * 3.0 - _Time.y * _PulseSpeed * (0.4 + _GatePower));
                float glow = groove * lerp(_GlowIdle, 0.6 + 0.9 * wave, _GatePower);
                color += _GlowColor.rgb * glow;

                return float4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
