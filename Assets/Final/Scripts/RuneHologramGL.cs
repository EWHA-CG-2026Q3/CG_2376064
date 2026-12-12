using System.Collections.Generic;
using UnityEngine;

// [중간] 추가 요소 ③ OpenGL 프로그래밍: 룬 홀로그램
// GL 클래스로 제단 위에 룬 문자 고리를 그림. 룬 하나는 3×4 격자점을 잇는 획 몇 개
// 게이트 Power가 오를수록 획이 처음부터 끝까지 순서대로 그어지고(GL.LINES), 고리(GL.LINE_STRIP)가 닫힘
public class RuneHologramGL : MonoBehaviour
{
    public Material glMaterial;                      // Final/GLNeon
    [Range(4, 32)] public int runeCount = 16;
    public float ringRadius = 4.4f;
    public float runeSize = 0.55f;
    [Range(2, 7)] public int strokesPerRune = 4;
    public int seed = 2376064;
    public float spinSpeed = 8f;                     // 고리가 도는 속도 (도/초)
    public Color idleColor = new Color(0.1f, 0.5f, 0.6f, 1f);
    public Color activeColor = new Color(0.3f, 2.2f, 2.6f, 1f);   // 1보다 큰 값 → Bloom
    [Range(0f, 1f)] public float idleReveal = 0.35f; // 휴면 상태에서 이미 그려져 있는 비율

    struct Stroke { public Vector2 a, b; }
    readonly List<Stroke[]> runes = new List<Stroke[]>();
    float angle;

    void OnEnable() { Generate(); }
    void OnValidate() { Generate(); }

    // 룬 모양: 가로 3 × 세로 4 격자점 가운데 두 점을 골라 잇는 획을 strokesPerRune개
    // 다음 획은 앞 획의 끝점에서 시작해서 한 붓으로 쓴 글자처럼 이어짐
    void Generate()
    {
        runes.Clear();
        var random = new System.Random(seed);
        for (int r = 0; r < runeCount; r++)
        {
            var strokes = new Stroke[strokesPerRune];
            Vector2 pen = GridPoint(random);
            for (int s = 0; s < strokesPerRune; s++)
            {
                Vector2 next = GridPoint(random);
                while (next == pen) next = GridPoint(random);
                strokes[s] = new Stroke { a = pen, b = next };
                pen = next;
            }
            runes.Add(strokes);
        }
    }

    static Vector2 GridPoint(System.Random random) =>
        new Vector2(random.Next(0, 3) / 2f - 0.5f, random.Next(0, 4) / 3f - 0.5f);

    void Update() { angle += spinSpeed * (1f + GateDirector.Power * 4f) * Time.deltaTime; }

    void OnRenderObject()
    {
        if (glMaterial == null || runes.Count == 0) return;
        float power = Application.isPlaying ? GateDirector.Power : 0f;
        float reveal = Mathf.Lerp(idleReveal, 1f, power);         // 전체 획 가운데 그려진 비율
        Color color = Color.Lerp(idleColor, activeColor, power);

        glMaterial.SetPass(0);
        GL.PushMatrix();
        GL.MultMatrix(transform.localToWorldMatrix * Matrix4x4.Rotate(Quaternion.Euler(0f, angle, 0f)));

        // 룬 문자: 고리 위에 세워서 바깥을 보게 배치
        GL.Begin(GL.LINES);
        for (int r = 0; r < runes.Count; r++)
        {
            float a = Mathf.PI * 2f * r / runes.Count;
            Vector3 origin = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ringRadius;
            Vector3 right = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));      // 고리의 접선 방향 = 글자의 가로
            Stroke[] strokes = runes[r];

            // 이 룬에서 그려진 획의 양: 룬마다 조금씩 늦게 시작해서 고리를 따라 차례로 써짐
            float local = Mathf.Clamp01(reveal * 1.6f - 0.6f * r / runes.Count) * strokes.Length;
            for (int s = 0; s < strokes.Length; s++)
            {
                float t = Mathf.Clamp01(local - s);                             // 이 획이 그어진 비율 0~1
                if (t <= 0f) break;
                Vector2 end = Vector2.Lerp(strokes[s].a, strokes[s].b, t);
                GL.Color(color);
                GL.Vertex(origin + (right * strokes[s].a.x + Vector3.up * strokes[s].a.y) * runeSize);
                GL.Color(color * (0.4f + 0.6f * t));
                GL.Vertex(origin + (right * end.x + Vector3.up * end.y) * runeSize);
            }
        }
        GL.End();

        // 룬 위아래의 고리 두 줄: reveal만큼만 닫힘
        DrawArc(ringRadius, runeSize * 0.75f, reveal, color);
        DrawArc(ringRadius, -runeSize * 0.75f, reveal, color * 0.7f);
        GL.PopMatrix();
    }

    void DrawArc(float radius, float y, float amount, Color color)
    {
        const int steps = 96;
        int last = Mathf.RoundToInt(steps * amount);
        if (last < 1) return;
        GL.Begin(GL.LINE_STRIP);
        for (int i = 0; i <= last; i++)
        {
            float a = Mathf.PI * 2f * i / steps;
            GL.Color(color * (0.5f + 0.5f * Mathf.Sin(a * 8f + angle * 0.2f) * 0.5f + 0.25f));
            GL.Vertex3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
        }
        GL.End();
    }
}
