using UnityEngine;

// [기말] ⑥ 곡면 메시: 포털 막
// 4×4 제어점의 쌍삼차(bicubic) 베지어 곡면. 수업의 bilinear patch(네 모서리를 1차로 섞음)와 달리
// Bernstein 3차 식으로 16개 제어점을 섞고, 제어점의 깊이(z)를 시간에 따라 움직여 막이 출렁임
// 정사각 곡면을 원판으로 눌러 담아 링 안에 꼭 맞게 함
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class PortalSurfaceMesh : MonoBehaviour
{
    public float radius = 2.55f;
    [Range(4, 48)] public int resolution = 28;      // u, v 방향 칸 수
    public float waveHeight = 0.55f;                // 제어점이 앞뒤로 움직이는 폭
    public float waveSpeed = 1.3f;
    [Range(0f, 1f)] public float open = 1f;         // 0 = 닫힘(점), 1 = 완전히 열림. GateDirector가 바꿈

    readonly Vector3[,] control = new Vector3[4, 4];
    Mesh mesh;
    Vector3[] vertices;
    Vector2[] uvs;
    int[] triangles;
    int builtResolution = -1;

    void OnEnable()
    {
        mesh = new Mesh();
        mesh.name = "PortalSurface";
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        builtResolution = -1;
    }

    void Update()
    {
        if (Application.isPlaying) open = GateDirector.Open;
        MoveControlPoints(Application.isPlaying ? Time.time : 0f);
        Build();
    }

    // 제어점 16개: x, y는 -1~1 격자에 고정, z만 시간에 따라 움직임
    // 가장자리 12개는 링에 붙어 있어야 하므로 z = 0, 안쪽 4개만 서로 다른 위상으로 출렁임
    void MoveControlPoints(float time)
    {
        for (int j = 0; j < 4; j++)
        {
            for (int i = 0; i < 4; i++)
            {
                float x = -1f + 2f * i / 3f;
                float y = -1f + 2f * j / 3f;
                bool inner = i > 0 && i < 3 && j > 0 && j < 3;
                float phase = i * 1.7f + j * 2.3f;
                float z = inner ? Mathf.Sin(time * waveSpeed + phase) * waveHeight * open : 0f;
                control[i, j] = new Vector3(x, y, z);
            }
        }
    }

    // 3차 Bernstein 다항식: B0=(1-t)^3, B1=3t(1-t)^2, B2=3t^2(1-t), B3=t^3
    static float Bernstein(int i, float t)
    {
        float s = 1f - t;
        switch (i)
        {
            case 0: return s * s * s;
            case 1: return 3f * t * s * s;
            case 2: return 3f * t * t * s;
            default: return t * t * t;
        }
    }

    Vector3 Evaluate(float u, float v)
    {
        Vector3 p = Vector3.zero;
        for (int j = 0; j < 4; j++)
            for (int i = 0; i < 4; i++)
                p += Bernstein(i, u) * Bernstein(j, v) * control[i, j];

        // 정사각형(-1~1)을 원판으로: 모서리 쪽일수록 안으로 당김
        float dx = p.x * Mathf.Sqrt(1f - p.y * p.y * 0.5f);
        float dy = p.y * Mathf.Sqrt(1f - p.x * p.x * 0.5f);
        float r = radius * open;
        return new Vector3(dx * r, dy * r, p.z);
    }

    void Build()
    {
        int n = resolution, count = n + 1;
        if (builtResolution != n)
        {
            vertices = new Vector3[count * count];
            uvs = new Vector2[count * count];
            triangles = new int[n * n * 6];
            int t = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * count + i, b = a + 1, c = a + count, d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
        }

        for (int j = 0; j < count; j++)
            for (int i = 0; i < count; i++)
            {
                float u = (float)i / n, v = (float)j / n;
                vertices[j * count + i] = Evaluate(u, v);
                uvs[j * count + i] = new Vector2(u, v);
            }

        if (builtResolution != n) { mesh.Clear(); mesh.vertices = vertices; mesh.uv = uvs; mesh.triangles = triangles; builtResolution = n; }
        else mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }
}
