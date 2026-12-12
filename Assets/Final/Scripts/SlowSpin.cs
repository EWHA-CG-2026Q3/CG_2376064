using UnityEngine;

// 원경의 고리를 움직임: 제 축 둘레로 돌고(spin), 제자리에서 구르고(tumble), 한 점 둘레를 크게 돎(orbit)
public class SlowSpin : MonoBehaviour
{
    public float speed = 2f;                         // 고리의 축(로컬 Z) 둘레로 도는 속도 (도/초)
    public Vector3 tumble;                           // 로컬 X, Y축 둘레로 구르는 속도 (도/초)
    public Vector3 orbitCenter;
    public Vector3 orbitAxis = Vector3.up;
    public float orbitSpeed;                         // orbitCenter 둘레를 도는 속도 (도/초). 0이면 제자리

    void Update()
    {
        float dt = Time.deltaTime;
        if (orbitSpeed != 0f) transform.RotateAround(orbitCenter, orbitAxis, orbitSpeed * dt);
        transform.Rotate(tumble * dt, Space.Self);
        transform.Rotate(Vector3.forward, speed * dt, Space.Self);
    }
}
