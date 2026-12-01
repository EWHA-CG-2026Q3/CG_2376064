// S26_ProBuilderBuilder.cs
// S26 실습 도형을 ProBuilder API로 만드는 에디터 메뉴
// Tools > S26 > Build Practice Shapes : S26_ProBuilder 씬에 피라미드, 다이아몬드, 집, 컵
// Tools > S26 > Build Fire Bowl       : S26_Landscape 씬의 Brazier에 ProBuilder 화로
// 수업의 손 편집(Collapse, Extrude, Weld, Bevel, Fill Hole, 스무딩, 면별 재질)을 같은 순서로 API 호출
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using PBMath = UnityEngine.ProBuilder.Math;

public static class S26_ProBuilderBuilder
{
    const string MatRoof = "Assets/S26/Mat_S26_Roof.mat";
    const string MatWall = "Assets/S26/Mat_S26_Wall.mat";
    const string MatInner = "Assets/S26/Mat_S26_FireBowlInner.mat";
    const string MatFireBowl = "Assets/S14/Materials/Mat_S14_FireBowl.mat";

    [MenuItem("Tools/S26/Build Practice Shapes")]
    static void BuildPracticeShapes()
    {
        if (!CheckScene("S26_ProBuilder")) return;
        // 다시 실행하면 이전 결과를 지우고 새로 만듦
        foreach (var n in new[] { "PB_Pyramid", "PB_Diamond", "PB_House", "PB_Cup" })
            for (var go = GameObject.Find(n); go != null; go = GameObject.Find(n)) Undo.DestroyObjectImmediate(go);

        // 위에서 비추는 조명 (S25 실드 씬에서 가져온 조명은 아래에서 위로 비춤)
        var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        if (sun != null) { Undo.RecordObject(sun.transform, "Sun"); Undo.RecordObject(sun, "Sun"); sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f); sun.color = Color.white; sun.intensity = 1.5f; }

        var wall = AssetDatabase.LoadAssetAtPath<Material>(MatWall);
        var roof = AssetDatabase.LoadAssetAtPath<Material>(MatRoof);
        Paint(Pyramid(new Vector3(-3f, 0.5f, 0f)), wall);
        Paint(Diamond(new Vector3(-1.5f, 1.3f, 0f)), roof);
        House(new Vector3(0.5f, 0.5f, 0f));
        Paint(Cup(new Vector3(2.5f, 0.45f, 0f)), wall);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("Tools/S26/Build Fire Bowl")]
    static void BuildFireBowl()
    {
        if (!CheckScene("S26_Landscape")) return;
        FireBowl();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    static bool CheckScene(string name)
    {
        if (EditorSceneManager.GetActiveScene().name == name) return true;
        EditorUtility.DisplayDialog("S26", $"{name} 씬을 연 상태에서 실행하세요.", "OK");
        return false;
    }

    // ---------- 도형 ----------

    // Cube + Collapse
    static ProBuilderMesh Pyramid(Vector3 pos)
    {
        var pb = NewMesh(ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one), "PB_Pyramid", pos);
        Collapse(pb, FacesFacing(pb, Vector3.up));
        Finish(pb);
        return pb;
    }

    // Cube + Extrude + Collapse
    static ProBuilderMesh Diamond(Vector3 pos)
    {
        var pb = NewMesh(ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one), "PB_Diamond", pos);
        var top = FacesFacing(pb, Vector3.up);
        Move(pb, top, p => p + Vector3.down * 0.8f);          // 두께 0.2인 판
        pb.Extrude(top, ExtrudeMethod.FaceNormal, 0.5f);       // 위로 0.5
        Collapse(pb, top);
        var bottom = FacesFacing(pb, Vector3.down);
        pb.Extrude(bottom, ExtrudeMethod.FaceNormal, 0.8f);    // 아래로 0.8
        Collapse(pb, bottom);
        Finish(pb);
        return pb;
    }

    // Cube + Extrude + Weld + 면별 재질
    static void House(Vector3 pos)
    {
        var pb = NewMesh(ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one), "PB_House", pos);
        var top = FacesFacing(pb, Vector3.up);
        pb.Extrude(top, ExtrudeMethod.FaceNormal, 0.6f);       // 지붕 높이
        Move(pb, top, p => new Vector3(p.x * 0.02f, p.y, p.z)); // X 폭을 0에 가깝게
        pb.WeldVertices(pb.GetCoincidentVertices(top.SelectMany(f => f.distinctIndexes)), 0.05f);
        Finish(pb);

        var roofMat = AssetDatabase.LoadAssetAtPath<Material>(MatRoof);
        var wallMat = AssetDatabase.LoadAssetAtPath<Material>(MatWall);
        var roof = pb.faces.Where(f => Mathf.Abs(PBMath.Normal(pb, f).x) > 0.3f && Centroid(pb, f).y > 0.5f).ToList();
        pb.SetMaterial(pb.faces.Except(roof).ToList(), wallMat);
        pb.SetMaterial(roof, roofMat);
        Finish(pb);
    }

    // Cylinder + Extrude(inset, 안쪽, 굽) + Bevel + Delete/Fill Hole + 스무딩
    static ProBuilderMesh Cup(Vector3 pos)
    {
        const float r = 0.3f, h = 0.8f;
        var pb = NewMesh(ShapeGenerator.GenerateCylinder(PivotLocation.Center, 16, r, h, 0), "PB_Cup", pos);
        float yTop = TopY(pb), yBot = BottomY(pb);

        var top = FacesFacing(pb, Vector3.up);
        Inset(pb, top, 0.8f);                                   // 테두리
        pb.Extrude(top, ExtrudeMethod.FaceNormal, 0f);
        Move(pb, top, p => p + Vector3.down * 0.65f);           // 컵 안쪽

        var bottom = FacesFacing(pb, Vector3.down);
        Inset(pb, bottom, 0.85f);
        pb.Extrude(bottom, ExtrudeMethod.FaceNormal, 0f);
        Move(pb, bottom, p => p + Vector3.down * 0.05f);        // 굽
        Finish(pb);

        BevelRing(pb, yTop, r, 0.01f);                          // 테두리 바깥
        BevelRing(pb, yTop, r * 0.8f, 0.01f);                   // 테두리 안쪽
        BevelRing(pb, yBot, r, 0.01f);                          // 굽 위 모서리

        // 굽 바닥을 지우고 Fill Hole
        float yFoot = BottomY(pb);
        var foot = pb.faces.Where(f => PBMath.Normal(pb, f).y < -0.9f && Mathf.Abs(Centroid(pb, f).y - yFoot) < 1e-3f).ToList();
        pb.DeleteFaces(foot);
        Finish(pb);
        var rim = new List<int>();
        var seen = new HashSet<int>();
        var handle = SharedLookup(pb);
        for (int i = 0; i < pb.positions.Count; i++)
            if (Mathf.Abs(pb.positions[i].y - yFoot) < 1e-3f && seen.Add(handle[i])) rim.Add(i);
        if (rim.Count >= 3) pb.CreatePolygon(rim, true);
        Finish(pb);

        SetSmoothing(pb, r);
        Finish(pb);
        return pb;
    }

    // 화로: 불룩한 몸체, 파인 그릇, 테두리 Bevel, 다리 3개 Merge, 안쪽 재질, 스무딩
    static void FireBowl()
    {
        var brazier = GameObject.Find("Brazier");
        if (brazier == null) { Debug.LogError("Brazier를 찾지 못함"); return; }
        var old = brazier.transform.Find("FireBowl");
        if (brazier.transform.Find("PB_FireBowl") != null) { Debug.LogWarning("PB_FireBowl이 이미 있음"); return; }

        const float r = 0.15f, h = 0.12f, legH = 0.08f;
        var pb = NewMesh(ShapeGenerator.GenerateCylinder(PivotLocation.Center, 16, r, h, 1), "PB_FireBowl", Vector3.zero);
        float yTop = TopY(pb), yBot = BottomY(pb), yMid = (yTop + yBot) * 0.5f;

        // 가운데 고리를 1.15배로 (Insert Edge Loop로 넣은 고리를 키운 것과 같은 모양)
        var mid = Enumerable.Range(0, pb.positions.Count).Where(i => Mathf.Abs(pb.positions[i].y - yMid) < 1e-3f).ToList();
        MoveIdx(pb, mid, p => new Vector3(p.x * 1.15f, p.y, p.z * 1.15f));

        var top = FacesFacing(pb, Vector3.up);
        Inset(pb, top, 0.85f);
        pb.Extrude(top, ExtrudeMethod.FaceNormal, 0f);
        Move(pb, top, p => p + Vector3.down * 0.08f);           // 그릇 안쪽
        Finish(pb);
        BevelRing(pb, yTop, r, 0.005f);

        // 다리 3개를 만들어 Merge Objects
        var parts = new List<ProBuilderMesh> { pb };
        for (int k = 0; k < 3; k++)
        {
            float a = (90f + 120f * k) * Mathf.Deg2Rad;
            var leg = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(0.03f, legH, 0.03f));
            leg.transform.position = pb.transform.TransformPoint(new Vector3(Mathf.Cos(a) * 0.1f, yBot - legH * 0.5f, Mathf.Sin(a) * 0.1f));
            parts.Add(leg);
        }
        CombineMeshes.Combine(parts, pb);
        foreach (var leg in parts.Skip(1)) Object.DestroyImmediate(leg.gameObject);
        Finish(pb);

        // 재질: 전체 금속, 그릇 안쪽만 어둡게
        var metal = AssetDatabase.LoadAssetAtPath<Material>(MatFireBowl);
        var inner = AssetDatabase.LoadAssetAtPath<Material>(MatInner);
        var innerFaces = pb.faces.Where(f =>
        {
            var c = Centroid(pb, f); var n = PBMath.Normal(pb, f);
            bool floor = n.y > 0.9f && c.y < yTop - 0.01f && c.y > yBot + 0.01f;
            bool wall = Mathf.Abs(n.y) < 0.3f && Vector3.Dot(new Vector3(n.x, 0, n.z), new Vector3(c.x, 0, c.z)) < 0f;
            return floor || wall;
        }).ToList();
        pb.SetMaterial(pb.faces.Except(innerFaces).ToList(), metal);
        pb.SetMaterial(innerFaces, inner);
        SetSmoothing(pb, r * 1.15f);
        Finish(pb);

        // Brazier 밑에 두고 다리가 상판(월드 y ≈ 1.804)에 닿게
        pb.transform.SetParent(brazier.transform, false);
        float feet = yBot - legH;
        pb.transform.localPosition = new Vector3(0f, (1.804f - brazier.transform.position.y) - feet, 0f);

        if (old != null) { Undo.RecordObject(old.gameObject, "Hide old FireBowl"); old.gameObject.SetActive(false); }
        var coals = brazier.transform.Find("Coals");
        if (coals != null)
        {
            Undo.RecordObject(coals, "Move Coals");
            float innerBottom = pb.transform.localPosition.y + yTop - 0.08f;
            coals.localPosition = new Vector3(coals.localPosition.x, innerBottom + 0.035f, coals.localPosition.z);
        }
    }

    // ---------- 도우미 ----------

    static ProBuilderMesh NewMesh(ProBuilderMesh pb, string name, Vector3 pos)
    {
        pb.gameObject.name = name;
        pb.transform.position = pos;
        Undo.RegisterCreatedObjectUndo(pb.gameObject, "Create " + name);
        return pb;
    }

    // 모든 면에 재질 하나 (ProBuilder 기본 재질은 URP에서 분홍색)
    static void Paint(ProBuilderMesh pb, Material mat)
    {
        pb.SetMaterial(pb.faces, mat);
        Finish(pb);
    }

    static void Finish(ProBuilderMesh pb)
    {
        pb.ToMesh();
        pb.Refresh();
    }

    static List<Face> FacesFacing(ProBuilderMesh pb, Vector3 dir) =>
        pb.faces.Where(f => Vector3.Dot(PBMath.Normal(pb, f), dir) > 0.9f).ToList();

    static Vector3 Centroid(ProBuilderMesh pb, Face f)
    {
        var s = Vector3.zero;
        foreach (var i in f.distinctIndexes) s += pb.positions[i];
        return s / f.distinctIndexes.Count;
    }

    // 정점 인덱스 -> 같은 자리 정점 묶음(shared vertex) 번호
    static Dictionary<int, int> SharedLookup(ProBuilderMesh pb)
    {
        var map = new Dictionary<int, int>();
        var shared = pb.sharedVertices;
        for (int h = 0; h < shared.Count; h++)
            foreach (var v in shared[h]) map[v] = h;
        return map;
    }

    static float TopY(ProBuilderMesh pb) => pb.positions.Max(p => p.y);
    static float BottomY(ProBuilderMesh pb) => pb.positions.Min(p => p.y);

    static void MoveIdx(ProBuilderMesh pb, IEnumerable<int> idx, System.Func<Vector3, Vector3> f)
    {
        var p = pb.positions.ToArray();
        foreach (var i in pb.GetCoincidentVertices(idx).Distinct()) p[i] = f(p[i]);
        pb.positions = p;
        Finish(pb);
    }

    static void Move(ProBuilderMesh pb, IEnumerable<Face> faces, System.Func<Vector3, Vector3> f) =>
        MoveIdx(pb, faces.SelectMany(x => x.distinctIndexes), f);

    // Shift+스케일: 면을 0 거리로 Extrude한 뒤 가운데 쪽으로 줄여 안쪽 면을 만듦
    static void Inset(ProBuilderMesh pb, List<Face> faces, float scale)
    {
        pb.Extrude(faces, ExtrudeMethod.FaceNormal, 0f);
        Finish(pb);
        Move(pb, faces, p => new Vector3(p.x * scale, p.y, p.z * scale));
    }

    static void Collapse(ProBuilderMesh pb, IEnumerable<Face> faces)
    {
        var idx = pb.GetCoincidentVertices(faces.SelectMany(f => f.distinctIndexes)).Distinct().ToArray();
        pb.MergeVertices(idx);
        Finish(pb);
    }

    // 높이 y, 반지름 radius인 고리 모서리를 Bevel
    static void BevelRing(ProBuilderMesh pb, float y, float radius, float amount)
    {
        var pos = pb.positions;
        bool On(int i) => Mathf.Abs(pos[i].y - y) < 1e-3f && Mathf.Abs(new Vector2(pos[i].x, pos[i].z).magnitude - radius) < radius * 0.05f;
        var edges = new List<Edge>();
        var seen = new HashSet<(int, int)>();
        var handle = SharedLookup(pb);
        foreach (var f in pb.faces)
            foreach (var e in f.edges)
                if (On(e.a) && On(e.b))
                {
                    int a = handle[e.a], b = handle[e.b];
                    if (seen.Add((Mathf.Min(a, b), Mathf.Max(a, b)))) edges.Add(e);
                }
        if (edges.Count == 0) { Debug.LogWarning($"Bevel: y={y} r={radius} 모서리 없음"); return; }
        Bevel.BevelEdges(pb, edges, amount);
        Finish(pb);
    }

    // 바깥 몸체 옆면 = 그룹 1, 안쪽 벽 = 그룹 2, 나머지는 그룹 없음
    static void SetSmoothing(ProBuilderMesh pb, float outerRadius)
    {
        foreach (var f in pb.faces)
        {
            var n = PBMath.Normal(pb, f);
            var c = Centroid(pb, f);
            if (Mathf.Abs(n.y) > 0.5f) { f.smoothingGroup = 0; continue; }
            float out_ = Vector3.Dot(new Vector3(n.x, 0, n.z), new Vector3(c.x, 0, c.z));
            f.smoothingGroup = out_ > 0f && new Vector2(c.x, c.z).magnitude > outerRadius * 0.85f ? 1 : out_ < 0f ? 2 : 0;
        }
    }
}
