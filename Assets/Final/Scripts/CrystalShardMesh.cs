using UnityEngine;

// 마력 수정 조각: sides각 기둥의 위아래 끝을 뾰족하게 모은 형태 (반복문 메시 하나 더)
// 위쪽 끝은 길고 아래쪽 끝은 짧으며, 꼭짓점이 축에서 skew만큼 비껴나 있어 조각마다 다르게 보임
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CrystalShardMesh : MonoBehaviour
{
    [Range(3, 10)] public int sides = 6;
    public float radius = 0.25f;
    public float bodyHeight = 0.7f;
    public float topTip = 0.55f;
    public float bottomTip = 0.25f;
    public Vector2 skew = new Vector2(0.06f, 0.03f);   // 위 꼭짓점이 축에서 벗어난 정도
    [Range(0f, 1f)] public float taper = 0.25f;        // 몸통 위쪽이 좁아지는 비율

    Mesh mesh;

    void OnEnable() { Build(); }
    void OnValidate() { if (isActiveAndEnabled) Build(); }

    public void Build()
    {
        if (mesh == null) { mesh = new Mesh(); mesh.name = "CrystalShard"; }
        var mb = new MeshBuild();
        float h = bodyHeight * 0.5f;
        Vector3 apex = new Vector3(skew.x, h + topTip, skew.y);
        Vector3 nadir = new Vector3(-skew.x, -h - bottomTip, -skew.y);
        float rTop = radius * (1f - taper);

        for (int i = 0; i < sides; i++)
        {
            float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Vector3 outward = (d0 + d1).normalized;
            float u0 = (float)i / sides, u1 = (float)(i + 1) / sides;
            Vector3 b0 = d0 * radius - Vector3.up * h, b1 = d1 * radius - Vector3.up * h;
            Vector3 t0 = d0 * rTop + Vector3.up * h, t1 = d1 * rTop + Vector3.up * h;

            // v는 아래 꼭짓점 0 ~ 위 꼭짓점 1 (셰이더가 높이에 따라 빛을 바꿀 때 씀)
            mb.Quad(b0, t0, t1, b1, new Vector2(u0, 0.25f), new Vector2(u0, 0.7f), new Vector2(u1, 0.7f), new Vector2(u1, 0.25f), outward, Color.white);
            mb.Triangle(t0, apex, t1, new Vector2(u0, 0.7f), new Vector2((u0 + u1) * 0.5f, 1f), new Vector2(u1, 0.7f), outward + Vector3.up, Color.white);
            mb.Triangle(b0, nadir, b1, new Vector2(u0, 0.25f), new Vector2((u0 + u1) * 0.5f, 0f), new Vector2(u1, 0.25f), outward + Vector3.down, Color.white);
        }

        mb.Apply(mesh);
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }
}
