using UnityEngine;

// [기말] 코드 메시: 비틀린 계단식 제단
// sides각형 판을 tiers층 쌓음. 층이 올라갈수록 반지름이 줄고, 층마다 twist도만큼 돌아감
// 옆면과 윗면의 정점을 면마다 따로 넣어(정점 분할) 모서리가 각지게 보임
// 정점, 삼각형, UV를 같은 반복문에서 함께 만듦
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class AltarStepMesh : MonoBehaviour
{
    [Range(3, 16)] public int sides = 8;            // 몇 각형인지
    [Range(1, 8)] public int tiers = 4;             // 층 수
    public float baseRadius = 6f;
    public float topRadius = 3.2f;
    public float tierHeight = 0.35f;
    [Range(0f, 45f)] public float twist = 11.25f;   // 층마다 돌아가는 각도
    public float uvScale = 0.35f;                   // 텍스처 한 장이 덮는 크기의 역수

    Mesh mesh;

    void OnEnable() { Build(); }
    void OnValidate() { if (isActiveAndEnabled) Build(); }

    public void Build()
    {
        if (mesh == null) { mesh = new Mesh(); mesh.name = "AltarStep"; }
        var mb = new MeshBuild();
        Color white = Color.white;

        for (int t = 0; t < tiers; t++)
        {
            // 층의 반지름: 아래 baseRadius에서 위 topRadius까지 고르게 줄어듦
            float k = tiers == 1 ? 0f : (float)t / (tiers - 1);
            float r = Mathf.Lerp(baseRadius, topRadius, k);
            float y0 = t * tierHeight, y1 = y0 + tierHeight;
            float rot = t * twist * Mathf.Deg2Rad;
            float sideLength = 2f * r * Mathf.Sin(Mathf.PI / sides);   // 옆면 한 장의 가로 길이
            Vector3 top = new Vector3(0f, y1, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = rot + Mathf.PI * 2f * i / sides;
                float a1 = rot + Mathf.PI * 2f * (i + 1) / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                Vector3 outward = (p0 + p1).normalized;

                // 옆면: u는 둘레를 따라 이어지고, v는 높이
                float u0 = i * sideLength * uvScale, u1 = (i + 1) * sideLength * uvScale;
                mb.Quad(p0 + Vector3.up * y0, p0 + Vector3.up * y1, p1 + Vector3.up * y1, p1 + Vector3.up * y0,
                        new Vector2(u0, y0 * uvScale), new Vector2(u0, y1 * uvScale),
                        new Vector2(u1, y1 * uvScale), new Vector2(u1, y0 * uvScale), outward, white);

                // 윗면: 가운데 점과 모서리 두 점을 잇는 삼각형, UV는 위에서 내려다본 x, z
                Vector3 q0 = p0 + Vector3.up * y1, q1 = p1 + Vector3.up * y1;
                mb.Triangle(top, q0, q1,
                            new Vector2(0.5f, 0.5f),
                            new Vector2(q0.x, q0.z) * uvScale + new Vector2(0.5f, 0.5f),
                            new Vector2(q1.x, q1.z) * uvScale + new Vector2(0.5f, 0.5f), Vector3.up, white);
            }
        }

        mb.Apply(mesh);
        GetComponent<MeshFilter>().sharedMesh = mesh;
        var meshCollider = GetComponent<MeshCollider>();      // 걸어 올라갈 수 있게 충돌 모양도 같은 메시로
        if (meshCollider != null) meshCollider.sharedMesh = mesh;
    }

    public float TopY => tiers * tierHeight;
}
