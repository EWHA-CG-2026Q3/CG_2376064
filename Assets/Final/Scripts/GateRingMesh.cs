using UnityEngine;

// [중간] ① 반복문 메시: 게이트 링
// 링을 segments개의 조각으로 나누고, 조각마다 반복문으로 블록(면 6개)을 만듦
// 짝수 조각은 바깥으로 튀어나온 톱니, 홀수 조각은 얇은 연결부 → 톱니바퀴 같은 고대 기계 링
// 링은 로컬 XY 평면에 서 있고, 축은 Z
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GateRingMesh : MonoBehaviour
{
    [Range(6, 64)] public int segments = 24;        // 조각 수
    public float innerRadius = 2.6f;
    public float outerRadius = 3.1f;
    public float toothHeight = 0.35f;               // 톱니가 바깥으로 더 나오는 길이
    public float depth = 0.6f;                      // 링의 두께 (Z 방향)
    [Range(0f, 0.4f)] public float gap = 0.12f;     // 조각 사이 틈 (조각 각도에 대한 비율)
    [Range(1, 6)] public int arcSteps = 3;          // 조각 하나를 호 방향으로 나누는 칸 수 (둥글게 보이게)

    Mesh mesh;

    void OnEnable() { Build(); }
    void OnValidate() { if (isActiveAndEnabled) Build(); }

    public void Build()
    {
        if (mesh == null) { mesh = new Mesh(); mesh.name = "GateRing"; }
        var mb = new MeshBuild();
        float segAngle = Mathf.PI * 2f / segments;

        for (int s = 0; s < segments; s++)
        {
            bool tooth = s % 2 == 0;
            float rIn = innerRadius + (tooth ? 0f : 0.08f);
            float rOut = outerRadius + (tooth ? toothHeight : 0f);
            float half = depth * (tooth ? 0.5f : 0.36f);          // 연결부는 두께도 얇게
            float a0 = segAngle * (s + gap * 0.5f);
            float a1 = segAngle * (s + 1 - gap * 0.5f);

            // 앞뒤 면의 빨강 채널 = 1 → 셰이더가 이 면에만 빛나는 홈을 그림
            Color face = new Color(1f, tooth ? 1f : 0f, (float)s / segments, 1f);
            Color side = new Color(0f, tooth ? 1f : 0f, (float)s / segments, 1f);

            for (int k = 0; k < arcSteps; k++)
            {
                float t0 = (float)k / arcSteps, t1 = (float)(k + 1) / arcSteps;
                float b0 = Mathf.Lerp(a0, a1, t0), b1 = Mathf.Lerp(a0, a1, t1);
                Vector3 d0 = new Vector3(Mathf.Cos(b0), Mathf.Sin(b0), 0f);
                Vector3 d1 = new Vector3(Mathf.Cos(b1), Mathf.Sin(b1), 0f);
                Vector3 zf = Vector3.back * half, zb = Vector3.forward * half;
                Vector3 mid = (d0 + d1).normalized;

                // 앞면(-Z)과 뒷면(+Z): u = 조각 안에서의 호 위치, v = 안쪽 0 ~ 바깥 1
                mb.Quad(d0 * rIn + zf, d0 * rOut + zf, d1 * rOut + zf, d1 * rIn + zf,
                        new Vector2(t0, 0), new Vector2(t0, 1), new Vector2(t1, 1), new Vector2(t1, 0), Vector3.back, face);
                mb.Quad(d0 * rIn + zb, d0 * rOut + zb, d1 * rOut + zb, d1 * rIn + zb,
                        new Vector2(t0, 0), new Vector2(t0, 1), new Vector2(t1, 1), new Vector2(t1, 0), Vector3.forward, face);
                // 바깥 면과 안쪽 면
                mb.Quad(d0 * rOut + zf, d0 * rOut + zb, d1 * rOut + zb, d1 * rOut + zf,
                        new Vector2(t0, 0), new Vector2(t0, 1), new Vector2(t1, 1), new Vector2(t1, 0), mid, side);
                mb.Quad(d0 * rIn + zf, d0 * rIn + zb, d1 * rIn + zb, d1 * rIn + zf,
                        new Vector2(t0, 0), new Vector2(t0, 1), new Vector2(t1, 1), new Vector2(t1, 0), -mid, side);
            }

            // 조각의 양 끝을 막는 면 (틈 사이로 보임)
            Vector3 e0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
            Vector3 e1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
            Vector3 hz = Vector3.forward * half;
            mb.Quad(e0 * rIn - hz, e0 * rOut - hz, e0 * rOut + hz, e0 * rIn + hz,
                    new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector3(e0.y, -e0.x, 0f), side);
            mb.Quad(e1 * rIn - hz, e1 * rOut - hz, e1 * rOut + hz, e1 * rIn + hz,
                    new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector3(-e1.y, e1.x, 0f), side);
        }

        mb.Apply(mesh);
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }
}
