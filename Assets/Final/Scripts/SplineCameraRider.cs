using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;

// [기말] ⑥ 카메라 경로: Spline 곡선을 따라 움직이는 카메라
// 경로의 앞부분은 게이트를 바라보고, 링을 지나는 구간은 진행 방향(곡선의 접선)을 바라봄
// 경로의 triggerAt 지점을 지나면 게이트를 가동시킴. R 키로 처음부터 다시
// 진행 방향을 보는 것은 포털이 열린 뒤부터: 자기장이 생겨 터지는 동안에는 게이트에서 눈을 떼지 않음
// 워프 뒤 farLookStart~farLookEnd 구간에서는 먼 섬 게이트(farTarget)를 돌아봄
// 자기장 막은 카메라가 burstAt 지점(게이트 정면)에 올 때까지 터지지 않고 기다림 (GateDirector.HoldBurst)
// pauseAt 지점(먼 섬 게이트에서 나온 직후)에서 멈춰 서서 뒤를 돌아보고, pauseSeconds 뒤에 다시 출발
// 포털이 열린 채로 warpAt 지점(본섬 게이트 앞)을 지나면 워프 효과와 함께 warpTo 지점(먼 섬 게이트 앞)으로 건너뜀
public class SplineCameraRider : MonoBehaviour
{
    public SplineContainer path;
    public Transform lookTarget;                     // 게이트 중심
    public GateDirector director;
    public float duration = 60f;                     // 경로 한 바퀴에 걸리는 시간 (초)
    [Range(0f, 1f)] public float triggerAt = 0.3f;   // 게이트를 가동시키는 지점
    [Range(0f, 1f)] public float flyStart = 0.62f;   // 이 지점부터 접선 방향을 보기 시작
    [Range(0f, 1f)] public float flyEnd = 0.8f;      // 이 지점부터 다시 게이트를 봄
    public float turnSpeed = 1.3f;
    [Range(0f, 1f)] public float burstAt;            // 이 지점을 지나야 자기장이 터짐
    [Range(0f, 1f)] public float pauseAt;            // 이 지점에서 잠깐 멈춤 (0이면 안 멈춤)
    public float pauseSeconds = 3.5f;
    [Range(0f, 1f)] public float slowFrom;           // slowFrom~slowTo 구간(자기장을 보고 포털로 들어갈 때까지)은 천천히
    [Range(0f, 1f)] public float slowTo;
    public float slowFactor = 0.5f;
    [Range(0f, 1f)] public float glanceStart;        // glanceStart~glanceEnd 구간(섬 끄트머리)에서는 아주 천천히 가며 섬 아래를 훑어봄
    [Range(0f, 1f)] public float glanceEnd;
    public Vector3 glanceFrom, glanceTo;             // 훑어보는 시선이 지나가는 두 점
    public float glanceFactor = 0.11f;
    public float flyBlend = 0.03f;                   // 보는 방향이 바뀌는 구간의 길이
    public Transform farTarget;                      // 먼 섬 게이트
    [Range(0f, 1f)] public float farLookStart;       // 이 구간에서는 farTarget을 봄
    [Range(0f, 1f)] public float farLookEnd;
    public Vector3 sideTarget;                       // sideStart~sideEnd 구간에서 천천히 가며 바라볼 곳 (세 겹 고리)
    [Range(0f, 1f)] public float sideStart;
    [Range(0f, 1f)] public float sideEnd;
    public float sideFactor = 0.4f;
    [Range(0f, 1f)] public float fastFrom = 1f;      // 이 지점(소행성대)부터 끝까지는 fastFactor배로 빠르게
    public float fastFactor = 1f;
    public WarpGate warp;                            // 본섬 게이트
    [Range(0f, 1f)] public float warpAt;             // 워프가 시작되는 지점
    [Range(0f, 1f)] public float jumpAt;             // 링 평면: 여기 닿는 순간 건너뜀
    [Range(0f, 1f)] public float warpTo;             // 워프해서 나오는 지점 (0이면 워프 안 함)
    public bool loop = true;

    float t;

    void OnDisable() { if (director != null) director.HoldBurst = false; }   // 걷기 모드에서는 기다리지 않음
    float speed = 1f;                                // 멈출 때 0으로, 다시 갈 때 1로 부드럽게
    float pauseLeft;
    float opened;                                    // 포털이 열렸는지 (0 → 1로 부드럽게)

    // 워프: 경로의 warpTo 지점으로 건너뛰고, 바로 진행 방향을 보게 함
    void Jump()
    {
        t = warpTo;
        speed = 0.12f;                               // 포털 한가운데에서 천천히 걸어 나옴
        path.Evaluate(t, out float3 position, out float3 tangent, out float3 up);
        transform.position = position;
        transform.rotation = Quaternion.LookRotation(math.normalize(tangent), Vector3.up);
    }

    void Update()
    {
        if (path == null) return;
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            t = 0f;
            if (director != null) director.Active = false;
        }

        float before = t;
        pauseLeft -= Time.deltaTime;
        float wantSpeed = pauseLeft > 0f ? 0f : (t >= glanceStart && t < glanceEnd ? glanceFactor : (t >= slowFrom && t < slowTo ? slowFactor : (t >= sideStart && t < sideEnd ? sideFactor : 1f)));
        if (t >= fastFrom) wantSpeed *= fastFactor;
        speed = Mathf.MoveTowards(speed, wantSpeed, Time.deltaTime / 0.8f);
        t += Time.deltaTime / duration * speed;
        if (pauseAt > 0f && before < pauseAt && t >= pauseAt) pauseLeft = pauseSeconds;
        if (director != null) director.HoldBurst = t < burstAt;
        if (warp != null && warpTo > 0f && before < warpAt && t >= warpAt && GateDirector.Open >= 0.9f) warp.PlayCinematic(Jump, () => t >= jumpAt);
        if (t > 1f)
        {
            t = loop ? t - 1f : 1f;
            if (loop && director != null) director.Active = false;   // 다음 바퀴에서도 가동과 자기장 연출이 처음부터 나오게
        }
        if (director != null && t >= triggerAt && t < triggerAt + 0.05f) director.Active = true;

        // 곡선 위의 위치와 접선 (월드 좌표)
        path.Evaluate(t, out float3 position, out float3 tangent, out float3 up);
        transform.position = (Vector3)position + UnityEngine.Random.insideUnitSphere * (GateDirector.Burst * 0.35f);   // 폭발 순간 흔들림

        // 게이트를 보는 방향과 진행 방향 사이를 구간에 따라 섞음
        Vector3 toTarget = lookTarget != null ? (lookTarget.position - transform.position).normalized : (Vector3)math.normalize(tangent);
        Vector3 along = math.normalize(tangent);
        opened = Mathf.MoveTowards(opened, GateDirector.Open >= 0.99f ? 1f : 0f, Time.deltaTime / 1.2f);
        float fly = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(flyStart - flyBlend, flyStart, t))
                  * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(flyEnd, flyEnd + 0.06f, t)))
                  * Mathf.SmoothStep(0f, 1f, opened);
        Vector3 forward = Vector3.Slerp(toTarget, along, fly);
        if (glanceEnd > glanceStart)
        {
            // 게이트와 거의 반대쪽을 보게 되므로, 방향을 Slerp로 섞으면 도는 방향이 프레임마다 바뀌어 흔들림
            // 좌우 각(yaw)과 위아래 각(pitch)을 따로, 한쪽으로만 돌게 이어 붙임: 게이트 → glanceFrom → glanceTo → 게이트 (한 바퀴)
            float g = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(glanceStart, glanceEnd, t));
            if (g > 0f && g < 1f)
            {
                Vector3 eye = position;
                Vector3 a = (glanceFrom - eye).normalized, b = (glanceTo - eye).normalized;
                float yaw0 = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, pitch0 = Mathf.Asin(forward.y) * Mathf.Rad2Deg;
                float yawA = yaw0 + Mathf.DeltaAngle(yaw0, Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg);
                float yawB = yawA + Mathf.DeltaAngle(yawA, Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg);
                float yawEnd = yawB + Mathf.DeltaAngle(yawB, yaw0);
                float pitchA = Mathf.Asin(a.y) * Mathf.Rad2Deg, pitchB = Mathf.Asin(b.y) * Mathf.Rad2Deg;
                float yaw, pitch;
                if (g < 0.3f) { float k = g / 0.3f; yaw = Mathf.Lerp(yaw0, yawA, k); pitch = Mathf.Lerp(pitch0, pitchA, k); }
                else if (g < 0.7f) { float k = (g - 0.3f) / 0.4f; yaw = Mathf.Lerp(yawA, yawB, k); pitch = Mathf.Lerp(pitchA, pitchB, k); }
                else { float k = (g - 0.7f) / 0.3f; yaw = Mathf.Lerp(yawB, yawEnd, k); pitch = Mathf.Lerp(pitchB, pitch0, k); }
                forward = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            }
        }
        if (farTarget != null)
        {
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(farLookStart, farLookStart + 0.002f, t))
                       * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(farLookEnd, farLookEnd + 0.03f, t)));
            forward = Vector3.Slerp(forward, (farTarget.position - transform.position).normalized, back);
        }
        if (sideEnd > sideStart && t > sideStart && t < sideEnd)
        {
            float s = Mathf.InverseLerp(sideStart, sideEnd, t);
            float side = Mathf.SmoothStep(0f, 1f, s / 0.3f) * Mathf.SmoothStep(0f, 1f, (1f - s) / 0.3f);
            forward = Vector3.Slerp(forward, (sideTarget - (Vector3)position).normalized, side);
        }

        Quaternion want = Quaternion.LookRotation(forward, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
    }
}
