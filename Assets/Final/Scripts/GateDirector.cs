using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.VFX;

// 게이트 가동 연출: Space 키로 켜고 끔 (걷기 모드에서는 Space가 점프라서 E 키)
// Power(0 = 휴면, 1 = 가동)를 천천히 바꾸고, 그 값을 셰이더 전역 변수와 조명, VFX, 포스트프로세싱에 전달
// Power가 차오르는 동안은 입자가 포털 자리로 모여들고, 1에 닿으면 반투명한 자기장 막이 생겨 게이트를 잠깐 감쌈
// 그러다 갑자기 크게 부풀며 터져 사라짐
// 그 뒤에야 포털 막이 열림 (Open 0 → 1)
public class GateDirector : MonoBehaviour
{
    public static float Power { get; private set; }
    public static float Burst { get; private set; }  // 자기장이 생긴 직후 커졌다가 0으로 줄어듦 (파편, 카메라 흔들림이 읽음)
    public static float Open { get; private set; }   // 포털 막이 열린 정도. 자기장이 퍼진 뒤에 0 → 1

    public Transform ring;                           // 돌아가는 링
    public Light gateLight;                          // 게이트 중심의 점광원
    public VisualEffect energyVfx;
    public VisualEffect twinVfx;                     // 짝 게이트(먼 섬)의 같은 VFX
    public Volume activeVolume;                      // 가동 시에만 섞이는 포스트프로세싱
    public float rampSeconds = 4f;                   // 0 → 1에 걸리는 시간
    public float idleSpin = 4f;                      // 링 회전 (도/초)
    public float activeSpin = 70f;
    public Color idleColor = new Color(0.1f, 0.55f, 0.7f);
    public Color activeColor = new Color(0.25f, 0.9f, 1f);
    public float idleIntensity = 25f;
    public float activeIntensity = 95f;
    public ParticleSystem chargeParticles;           // 가동되는 동안 중심으로 빨려드는 입자
    public Renderer[] fieldShells;                   // 자기장: 게이트를 감싸는 플라즈마 구
    public float formSeconds = 1.4f;                 // 막이 생겨 게이트를 감쌀 때까지
    public float holdSeconds = 1.3f;                 // 감싼 채 머무는 시간
    public float shrinkSeconds = 0.7f;               // 터지기 직전에 안으로 움츠리는 시간
    public float burstSeconds = 0.9f;                // 확 퍼지며 사라지는 시간
    public float wrapRadius = 9f;                    // 게이트를 감쌌을 때의 반지름
    public float shockRadius = 60f;                  // 터지며 퍼지는 반지름
    public float openSeconds = 1.2f;                 // 포털 막이 다 열리는 데 걸리는 시간

    public bool Active { get; set; }
    public bool HoldBurst { get; set; }              // true인 동안은 막이 게이트를 감싼 채 기다림 (시네마틱 카메라가 정면에 올 때까지)

    static readonly int PowerId = Shader.PropertyToID("_GatePower");
    static readonly int LightPosId = Shader.PropertyToID("_GateLightPos");
    static readonly int LightColorId = Shader.PropertyToID("_GateLightColor");
    static readonly int FadeId = Shader.PropertyToID("_Fade");
    static readonly int OpenId = Shader.PropertyToID("_GateOpen");
    static GateDirector instance;

    bool fired;
    float fieldAge = -1f;                            // 막이 생긴 뒤 흐른 시간. 음수 = 없음
    bool burst;                                      // 막이 터졌는지 (터진 뒤에 포털이 열림)
    MaterialPropertyBlock block;

    void OnEnable() { instance = this; Power = 0f; Burst = 0f; Open = 0f; block = new MaterialPropertyBlock(); Apply(); }

    void Update()
    {
        if (Keyboard.current != null)
        {
            bool space = Keyboard.current.spaceKey.wasPressedThisFrame && !AstroWalker.Walking;
            if (space || Keyboard.current.eKey.wasPressedThisFrame) Active = !Active;
        }

        Power = Mathf.MoveTowards(Power, Active ? 1f : 0f, Time.deltaTime / rampSeconds);
        float eased = Power * Power * (3f - 2f * Power);          // 부드럽게 시작하고 끝나게

        // 내파: Power가 차오르는 동안만 빨려드는 입자를 냄
        if (chargeParticles != null)
        {
            var emission = chargeParticles.emission;
            emission.enabled = Active && Power < 1f;
            emission.rateOverTime = Mathf.Lerp(60f, 420f, Power);    // 갈수록 많이 모여듦
        }

        // 자기장: Power가 1에 닿는 순간 한 번만
        if (Active && Power >= 1f && !fired)
        {
            fired = true;
            fieldAge = 0f;
        }
        if (!Active) { fired = false; burst = false; fieldAge = -1f; }
        Open = Mathf.MoveTowards(Open, burst ? 1f : 0f, Time.deltaTime / (burst ? openSeconds : 0.5f));
        Burst = Mathf.MoveTowards(Burst, 0f, Time.deltaTime / 1.2f);
        UpdateShells();

        if (ring != null) ring.Rotate(0f, 0f, Mathf.Lerp(idleSpin, activeSpin, eased) * Time.deltaTime, Space.Self);
        Apply();
    }

    // 다른 곳(워프 도착)에서 흔들림과 빛의 출렁임만 일으킴
    public static void Pulse(Vector3 position, float strength)
    {
        Burst = Mathf.Max(Burst, strength);
    }

    // 막의 세 단계: 생겨서 게이트를 감쌈 → 잠깐 머물다 살짝 움츠림 → 갑자기 크게 부풀며 터져 사라짐
    void UpdateShells()
    {
        if (fieldShells == null) return;
        if (fieldAge >= 0f) fieldAge += Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // 끊긴 프레임은 0.1초까지만
        float burstAt = formSeconds + holdSeconds;
        if (HoldBurst) fieldAge = Mathf.Min(fieldAge, burstAt - shrinkSeconds);   // 움츠리기 직전에서 멈춰 둠
        if (fieldAge >= burstAt && !burst) { burst = true; Burst = 1f; }

        bool on = fieldAge >= 0f && fieldAge < burstAt + burstSeconds;
        float radius = 0f, fade = 0f;
        if (on && !burst)
        {
            float form = Mathf.SmoothStep(0f, 1f, fieldAge / formSeconds);
            float shrink = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(burstAt - shrinkSeconds, burstAt, fieldAge));   // 터지기 직전에 움츠림
            radius = Mathf.Lerp(1f, wrapRadius, form) * (1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.02f) * Mathf.Lerp(1f, 0.6f, shrink);
            fade = Mathf.Lerp(0.5f, 1f, form) + shrink * 0.8f;
        }
        else if (on)
        {
            float u = (fieldAge - burstAt) / burstSeconds;
            radius = Mathf.Lerp(wrapRadius * 0.6f, shockRadius, 1f - (1f - u) * (1f - u));                 // 처음에 빠르고 갈수록 느리게
            fade = (1f - u) * (1f - u) * 2.5f;                                                             // 터지는 순간 가장 밝음
        }

        foreach (var shell in fieldShells)
        {
            if (shell == null) continue;
            shell.enabled = on;
            if (!on) continue;
            shell.transform.localScale = Vector3.one * (radius * 2f);
            block.SetFloat(FadeId, fade);
            shell.SetPropertyBlock(block);
        }
    }

    void Apply()
    {
        float eased = Power * Power * (3f - 2f * Power);
        Color color = Color.Lerp(idleColor, activeColor, eased);
        float flicker = 1f + Mathf.Sin(Time.time * 17f) * 0.06f * eased;
        float intensity = Mathf.Lerp(idleIntensity, activeIntensity, eased) * flicker + Burst * activeIntensity * 3f;

        if (gateLight != null) { gateLight.color = color; gateLight.intensity = intensity; }
        if (activeVolume != null) activeVolume.weight = eased;
        if (energyVfx != null) energyVfx.playRate = Mathf.Lerp(0.35f, 2.2f, eased);   // 가동될수록 입자가 빨리 빨려듦
        if (twinVfx != null) twinVfx.playRate = Mathf.Lerp(0.35f, 2.2f, eased);

        // 직접 쓴 셰이더들이 읽는 전역 값: 게이트 점광원의 위치와 색
        Vector3 pos = gateLight != null ? gateLight.transform.position : transform.position;
        Shader.SetGlobalFloat(PowerId, eased);
        Shader.SetGlobalFloat(OpenId, Open * Open * (3f - 2f * Open));
        Shader.SetGlobalVector(LightPosId, pos);
        Shader.SetGlobalColor(LightColorId, color * Mathf.Lerp(0.6f, 1.6f, eased));
    }
}
