using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// 워프: 가동된 게이트의 포털 막을 걸어서 지나면 짝이 되는 게이트 앞으로 이동
// 통과 판정은 게이트의 로컬 좌표에서: 링 평면까지의 거리(z)와 중심에서의 거리(x, y)를 봄
// 이동 전후로 시간을 늦추고, 시야각을 넓히고, 워프 전용 Volume(렌즈 왜곡, 색수차)을 섞음
// 이동하는 사이에는 카메라를 감싼 터널(빛줄기 셰이더)을 잠깐 보여 줌
// 시네마틱 카메라(SplineCameraRider)는 PlayCinematic으로 같은 효과를 쓰고, 위치 이동은 jump로 넘겨받아 실행
public class WarpGate : MonoBehaviour
{
    public static bool Warping { get; private set; }

    public WarpGate destination;
    public Transform exitPoint;                      // 이 게이트로 도착했을 때 서게 되는 자리
    public float radius = 5.5f;                      // 포털 막의 반지름
    public float thickness = 0.8f;                   // 링 평면에서 이 거리 안이면 통과로 봄
    public Volume warpVolume;
    public Renderer tunnel;                          // 카메라를 감싼 구 (Final/WarpTunnel)
    public ParticleSystem sparks;                    // 카메라 앞에서 튀어 지나가는 불꽃
    public float tunnelSeconds = 0.7f;               // 터널 안에 머무는 시간
    public float inSeconds = 0.9f;
    public float outSeconds = 1.2f;
    public float fovKick = 48f;

    static float cooldownUntil;

    void Update()
    {
        var walker = AstroWalker.Instance;
        if (walker == null || !AstroWalker.Walking || Warping || destination == null) return;
        if (GateDirector.Open < 0.9f || Time.unscaledTime < cooldownUntil) return;

        // 플레이어의 가슴 높이 점을 게이트 로컬 좌표로
        Vector3 local = transform.InverseTransformPoint(walker.transform.position + Vector3.up);
        bool inPlane = Mathf.Abs(local.z) < thickness;
        bool inDisc = new Vector2(local.x, local.y).magnitude < radius;
        if (inPlane && inDisc) StartCoroutine(Warp(walker));
    }

    IEnumerator Warp(AstroWalker walker)
    {
        Warping = true;

        // 빨려 들어감: 시간이 느려지고 화면이 늘어남
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / inSeconds)
        {
            float e = t * t;                                  // 갈수록 빨라지게
            Time.timeScale = Mathf.Lerp(1f, 0.2f, e);
            walker.fovKick = fovKick * e;
            SetEffect(e);
            yield return null;
        }

        Transform exit = destination.exitPoint != null ? destination.exitPoint : destination.transform;
        walker.Teleport(exit.position, exit.eulerAngles.y);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / tunnelSeconds) yield return null;   // 터널
        GateDirector.Pulse(exit.position + Vector3.up * 1.5f, 0.6f);   // 도착하는 순간 화면이 흔들림
        cooldownUntil = Time.unscaledTime + outSeconds + 1.5f; // 도착하자마자 되돌아가지 않게

        // 튀어나옴: 효과가 풀림
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / outSeconds)
        {
            float e = 1f - t;
            e *= e;
            Time.timeScale = Mathf.Lerp(1f, 0.2f, e);
            walker.fovKick = fovKick * e;
            SetEffect(e);
            yield return null;
        }

        Time.timeScale = 1f;
        walker.fovKick = 0f;
        SetEffect(0f);
        Warping = false;
    }

    // reached: 카메라가 링 평면에 닿았는지. 닿는 바로 그 순간에 건너뛰어, 링 뒤의 풍경이 비치지 않게 함
    public void PlayCinematic(System.Action jump, System.Func<bool> reached)
    {
        if (!Warping) StartCoroutine(Cinematic(jump, reached));
    }

    IEnumerator Cinematic(System.Action jump, System.Func<bool> reached)
    {
        Warping = true;
        for (float t = 0f; t < 1f && !reached(); t += Time.unscaledDeltaTime / inSeconds) { SetEffect(t); yield return null; }
        SetEffect(1f);
        while (!reached()) yield return null;
        jump();
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / tunnelSeconds) yield return null;   // 터널
        GateDirector.Pulse(transform.position, 0.6f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / outSeconds) { SetEffect((1f - t) * (1f - t)); yield return null; }
        SetEffect(0f);
        Warping = false;
    }

    void SetEffect(float e)
    {
        if (warpVolume != null) warpVolume.weight = e;
        if (tunnel != null) tunnel.enabled = e > 0.01f;
        if (sparks != null) { var emission = sparks.emission; emission.enabled = e > 0.05f; }
        Shader.SetGlobalFloat("_WarpFade", e);
    }
}
