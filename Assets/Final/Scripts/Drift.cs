using UnityEngine;

// 떠 있는 소행성이 제자리에서 아주 조금씩 흔들리게 함 (회전은 하지 않음)
// 돌마다 위치에서 뽑은 phase가 달라서 서로 다른 박자로 움직임
public class Drift : MonoBehaviour
{
    public float amplitude = 0.3f;                   // 제자리에서 벗어나는 최대 거리
    public float speed = 0.4f;
    public Vector3 axes = new Vector3(0.6f, 1f, 0.6f);   // 축마다 움직이는 비율. 섬은 위아래로만 (0, 1, 0)

    Vector3 home;
    float phase;

    void Start()
    {
        home = transform.localPosition;
        phase = home.x * 1.3f + home.y * 2.1f + home.z * 0.7f;
    }

    void Update()
    {
        float t = Time.time * speed + phase;
        transform.localPosition = home + Vector3.Scale(new Vector3(Mathf.Sin(t * 0.7f), Mathf.Sin(t), Mathf.Cos(t * 0.6f)), axes) * amplitude;
    }
}
