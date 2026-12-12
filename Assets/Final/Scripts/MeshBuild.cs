using System.Collections.Generic;
using UnityEngine;

// 기말 프로젝트 - 코드 메시들이 함께 쓰는 면 추가 도우미
// 면마다 정점을 새로 넣으므로(정점 분할) 모서리가 각지게 보임
public class MeshBuild
{
    public readonly List<Vector3> vertices = new List<Vector3>();
    public readonly List<Vector2> uvs = new List<Vector2>();
    public readonly List<Color> colors = new List<Color>();
    public readonly List<int> triangles = new List<int>();

    // 사각형 면 하나: a→b→c→d 순서로 둘레를 돎, outward = 면이 바라봐야 하는 쪽
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                     Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 outward, Color color)
    {
        int i = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
        for (int k = 0; k < 4; k++) colors.Add(color);

        // Unity는 시계 방향이 앞면: cross(b-a, c-a)가 outward와 같은 쪽이면 그대로, 아니면 뒤집음
        bool facing = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) > 0f;
        if (facing) { Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3); }
        else        { Tri(i, i + 2, i + 1); Tri(i, i + 3, i + 2); }
    }

    // 삼각형 면 하나
    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward, Color color)
    {
        int i = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
        for (int k = 0; k < 3; k++) colors.Add(color);

        if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) > 0f) Tri(i, i + 1, i + 2);
        else Tri(i, i + 2, i + 1);
    }

    void Tri(int a, int b, int c) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }

    public void Apply(Mesh mesh)
    {
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();   // Normal Map이 제대로 보이려면 필요
        mesh.RecalculateBounds();
    }
}
