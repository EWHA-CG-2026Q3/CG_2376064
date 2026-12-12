// [기말] ⑤ 조명 2: 수정 툰 (마력 수정)
// 확산광을 _Bands 단계로 끊는 툰 조명 + 단계로 끊은 림 + 높이에 따라 올라오는 내부 발광
// 수업의 툰에서 달라진 점: 단계 수를 계산(floor)으로 정하고, 주광과 게이트 점광원 두 빛을 더한 뒤 끊으며,
// 림도 2단계로 끊고, 게이트 Power에 따라 안쪽 빛이 아래에서 위로 차오름 (꼭대기 쪽은 남겨 둠)
// 결 텍스처(_VeinTex): R = 깎인 면마다 다른 밝기, G = 균열선. 균열은 시선에 따라 밀리게 읽어 표면 안쪽에 있는 것처럼 보이게 함
Shader "Final/CrystalToon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.25, 0.2, 0.7, 1)
        _ShadowColor ("Shadow Color", Color) = (0.07, 0.04, 0.25, 1)
        _Bands ("Bands", Range(2, 8)) = 4
        _BandSoftness ("Band Softness", Range(0.001, 0.2)) = 0.03
        _Falloff ("Gate Light Falloff", Range(0.001, 1)) = 0.05
        [HDR] _RimColor ("Rim Color", Color) = (0.9, 0.4, 2.2, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
        [HDR] _CoreColor ("Core Color", Color) = (0.3, 1.8, 2.2, 1)
        _CoreIdle ("Core Idle", Range(0, 1)) = 0.2
        _VeinTex ("Vein Texture (R facet, G crack)", 2D) = "black" {}
        _VeinTiling ("Vein Tiling", Vector) = (1.5, 2.5, 0, 0)
        _VeinStrength ("Vein Strength", Range(0, 1)) = 0.6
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _BaseColor;
            float4 _ShadowColor;
            float _Bands;
            float _BandSoftness;
            float _Falloff;
            float4 _RimColor;
            float _RimPower;
            float4 _CoreColor;
            float _CoreIdle;
            float4 _VeinTiling;
            float _VeinStrength;
            TEXTURE2D(_VeinTex);
            SAMPLER(sampler_VeinTex);

            float _GatePower;
            float3 _GateLightPos;
            float4 _GateLightColor;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            // 0~1 값을 steps 단계로 끊음. 단계 경계는 softness 폭만큼만 부드럽게
            float Quantize(float value, float steps, float softness)
            {
                float scaled = value * steps;
                float lower = floor(scaled);
                float blend = smoothstep(0.5 - softness * steps, 0.5 + softness * steps, scaled - lower);
                return (lower + blend) / steps;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float4 frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);
                Light mainLight = GetMainLight();

                // 주광과 게이트 점광원의 확산광을 더한 밝기
                float mainDiffuse = max(0, dot(N, mainLight.direction));
                float3 toLight = _GateLightPos - input.positionWS;
                float dist2 = dot(toLight, toLight);
                float attenuation = 1.0 / (1.0 + dist2 * _Falloff);
                float gateDiffuse = max(0, dot(N, toLight * rsqrt(dist2 + 0.0001))) * attenuation;

                // 밝기를 _Bands 단계로 끊고, 그 값으로 그림자 색과 기본 색 사이를 고름
                float steps = floor(_Bands);
                float toon = Quantize(saturate(mainDiffuse * 0.7 + gateDiffuse * 1.5), steps, _BandSoftness);
                float3 lightTint = mainLight.color * mainDiffuse + _GateLightColor.rgb * gateDiffuse + 0.35;
                // 결: 표면의 깎인 면 밝기와 균열, 그리고 시선 방향으로 밀어서 읽은 안쪽 균열
                float2 veinUV = input.uv * _VeinTiling.xy;
                float4 surface = SAMPLE_TEXTURE2D(_VeinTex, sampler_VeinTex, veinUV);
                float4 inner = SAMPLE_TEXTURE2D(_VeinTex, sampler_VeinTex, veinUV * 0.7 + V.xz * 0.15 + 0.37);
                float3 baseColor = _BaseColor.rgb * lerp(1.0, 0.7 + 0.6 * surface.r, _VeinStrength);

                float3 color = lerp(_ShadowColor.rgb, baseColor, toon) * saturate(lightTint + 0.4);
                color *= 1.0 - surface.g * 0.4 * _VeinStrength;                                   // 표면 균열은 어둡게
                color += _RimColor.rgb * inner.g * 0.3 * _VeinStrength * (0.5 + 0.5 * _GatePower); // 안쪽 균열은 빛남

                // 반짝임: 잘게 나눈 칸 가운데 일부가 시선과 시간에 따라 번쩍임
                float2 sparkCell = floor(veinUV * 150.0);
                float spark = Hash(sparkCell);
                float twinkle = pow(saturate(sin(spark * 80.0 + _Time.y * 2.5 + dot(V, float3(9.0, 5.0, 7.0)))), 24.0) * step(0.9, spark);
                color += twinkle * 1.2 * _VeinStrength;

                // 림: 윤곽 쪽일수록 밝음. 2단계로 끊어 선처럼 보이게
                float rim = pow(1.0 - saturate(dot(N, V)), _RimPower);
                color += _RimColor.rgb * Quantize(rim, 2.0, 0.04) * (0.5 + 0.5 * _GatePower);

                // 내부 발광: uv.y(아래 0 ~ 위 1)를 따라 Power만큼 차오름
                float fill = smoothstep(0.0, 0.25, lerp(_CoreIdle, 0.8, _GatePower) - input.uv.y);
                float flicker = 0.85 + 0.15 * sin(_Time.y * 6.0 + input.positionWS.x * 3.0);
                color += _CoreColor.rgb * fill * flicker * (0.2 + 0.35 * _GatePower);

                return float4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
