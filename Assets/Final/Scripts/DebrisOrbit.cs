using UnityEngine;

// [중간] ④ 변환: 게이트 둘레를 도는 파편
// Matrix4x4로 이동, 회전, 크기를 결합: M = T(중심) · R(궤도면 기울기) · Rz(공전) · T(반지름) · R(자전) · S(맥동)
// 게이트가 가동되면(Power 1) 공전이 빨라지고 궤도가 안쪽으로 당겨짐. 폭발(Burst) 순간에는 바깥으로 밀려났다 돌아옴
public class DebrisOrbit : MonoBehaviour
{
    public Transform center;                         // 게이트 중심
    public float radius = 4.5f;
    public float orbitSpeed = 12f;                   // 도/초 (휴면 상태)
    public float activeSpeedMultiplier = 5f;         // 가동 시 공전 배율
    public float pullIn = 0.8f;                      // 가동 시 반지름이 줄어드는 양
    public float burstPush = 5f;                     // 폭발 순간 반지름이 늘어나는 양
    public Vector3 orbitTilt = new Vector3(15f, 20f, 0f);   // 궤도면 기울기
    public Vector3 spinAxis = new Vector3(0.3f, 1f, 0.2f);
    public float spinSpeed = 40f;
    public float startAngle;
    public float pulseAmount = 0.15f;                // 크기가 커졌다 작아지는 폭
    public float pulseSpeed = 2f;

    Vector3 baseScale;
    float orbitAngle;
    float spinAngle;

    void Start()
    {
        baseScale = transform.localScale;
        orbitAngle = startAngle;
    }

    void Update()
    {
        if (center == null) return;
        float power = GateDirector.Power;

        orbitAngle += orbitSpeed * Mathf.Lerp(1f, activeSpeedMultiplier, power) * Time.deltaTime;
        spinAngle += spinSpeed * (1f + power * 2f) * Time.deltaTime;
        float r = radius - pullIn * power * power * power + burstPush * GateDirector.Burst;   // 세제곱: 끝에 가서 확 당겨짐
        float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed + startAngle) * pulseAmount * (0.3f + power);

        Matrix4x4 toCenter = Matrix4x4.Translate(center.position);
        Matrix4x4 tilt = Matrix4x4.Rotate(center.rotation * Quaternion.Euler(orbitTilt));
        Matrix4x4 orbit = Matrix4x4.Rotate(Quaternion.AngleAxis(orbitAngle, Vector3.forward));   // 링과 같은 Z축 둘레로 공전
        Matrix4x4 arm = Matrix4x4.Translate(new Vector3(r, 0f, 0f));
        Matrix4x4 spin = Matrix4x4.Rotate(Quaternion.AngleAxis(spinAngle, spinAxis.normalized));
        Matrix4x4 scale = Matrix4x4.Scale(baseScale * pulse);

        // 오른쪽 행렬부터 적용: 크기 → 자전 → 반지름만큼 이동 → 공전 → 궤도면 기울기 → 게이트 중심으로
        Matrix4x4 m = toCenter * tilt * orbit * arm * spin * scale;

        transform.position = m.GetColumn(3);
        transform.rotation = m.rotation;
        transform.localScale = m.lossyScale;
    }
}
