// S27_VFXBuilder.cs
// S27 슬라이드의 먼지/반딧불 표 값을 VFX Graph에 채우고 S27_Landscape에 놓는 에디터 메뉴
// Tools > S27 > Build Dust    : S27_Dust.vfx 값 채우기 + 씬에 배치
// Tools > S27 > Build Firefly : S27_Dust.vfx를 S27_Firefly.vfx로 복제해 값 바꾸기 + 씬에 배치
// VFX Graph 편집 API가 internal이라, 패키지가 허용한 friend 어셈블리 이름(asmdef)으로 접근함
// 실행 전 VFX 그래프 창은 닫아 둘 것 (열린 창이 옛 값으로 덮어쓸 수 있음)
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.VFX;
using UnityEngine;
using UnityEngine.VFX;

static class S27_VFXBuilder
{
    const string DustPath = "Assets/S27/S27_Dust.vfx";
    const string FireflyPath = "Assets/S27/S27_Firefly.vfx";
    static readonly Vector3 PavilionCenter = new Vector3(-0.3f, 0.93f, 0.5f);

    [MenuItem("Tools/S27/Build Dust")]
    static void BuildDust()
    {
        if (!CheckScene()) return;
        var g = Graph(DustPath);
        if (g == null) return;

        Set(Block(Ctx(g, "VFXBasicSpawner"), "VFXSpawnerConstantRate"), 20f, "Rate");

        var init = Ctx(g, "VFXBasicInitialize");
        var data = init.GetData();
        if (data is VFXDataParticle particles) particles.space = VFXSpace.Local;
        Setting(data, "capacity", 300u);
        Setting(data, "boundsMode", "Manual");
        Set(init, new Vector3(0f, 1.5f, 0f), "bounds", "center");
        Set(init, new Vector3(3.5f, 4f, 3.5f), "bounds", "size");

        RandomRange(Attr(init, "lifetime"), 8f, 12f);

        var pos = Block(init, "PositionShape");
        Setting(pos, "shape", "OrientedBox");
        Setting(pos, "positionMode", "Volume");
        Set(pos, new Vector3(0f, 1.5f, 0f), "Box", "center");
        Set(pos, new Vector3(3f, 3f, 3f), "Box", "size");

        var vel = Block(init, "VelocityDirection");
        Setting(vel, "speedMode", "Random");
        Set(vel, 0f, "MinSpeed");
        Set(vel, 0.02f, "MaxSpeed");

        RandomRange(Attr(init, "size"), 0.001f, 0.01f);

        var update = Ctx(g, "VFXBasicUpdate");
        Enable(Block(update, "Gravity"), false);
        var turb = Block(update, "Turbulence") ?? Add(update, "UnityEditor.VFX.Block.Turbulence");
        Set(turb, 0.1f, "Intensity");
        Set(turb, 0.5f, "frequency");
        Set(turb, 1f, "Drag");

        var output = Output(g);
        Setting(output, "blendMode", "Alpha");
        Enable(Curve(output, "size"), false);
        Set(Curve(output, "color"), AlphaGradient(new[] { 0f, 0.5f, 1f }, new[] { 0f, 80f / 255f, 0f }), "Color");

        Save(g, DustPath);
        Place("S27_Dust", DustPath);
    }

    [MenuItem("Tools/S27/Build Firefly")]
    static void BuildFirefly()
    {
        if (!CheckScene()) return;
        if (AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(FireflyPath) == null)
        {
            if (!AssetDatabase.CopyAsset(DustPath, FireflyPath)) { Debug.LogError("[S27] S27_Dust 복제 실패"); return; }
            AssetDatabase.ImportAsset(FireflyPath);
        }
        var g = Graph(FireflyPath);
        if (g == null) return;

        Set(Block(Ctx(g, "VFXBasicSpawner"), "VFXSpawnerConstantRate"), 0.5f, "Rate");

        var init = Ctx(g, "VFXBasicInitialize");
        Setting(init.GetData(), "capacity", 10u);
        RandomRange(Attr(init, "lifetime"), 4f, 6f);
        RandomRange(Attr(init, "size"), 0.03f, 0.05f);

        // HDR 노랑-초록 (91, 191, 0), Intensity 4.7 → 2^4.7 배
        var color = Attr(init, "color");
        float k = Mathf.Pow(2f, 4.7f);
        SetFirst(color, new Vector3(91f / 255f * k, 191f / 255f * k, 0f));

        var turb = Block(Ctx(g, "VFXBasicUpdate"), "Turbulence");
        Set(turb, 0.6f, "Intensity");
        Set(turb, 0.4f, "frequency");

        var output = Output(g);
        Setting(output, "blendMode", "Additive");
        Set(Curve(output, "color"),
            AlphaGradient(new[] { 0f, 1f / 6f, 2f / 6f, 3f / 6f, 4f / 6f, 5f / 6f, 1f }, new[] { 0f, 1f, 0f, 1f, 0f, 1f, 0f }), "Color");

        Save(g, FireflyPath);
        Place("S27_Firefly", FireflyPath);
    }

    // ---------- 그래프 ----------

    static VFXGraph Graph(string path)
    {
        var res = VisualEffectResource.GetResourceAtPath(path);
        if (res == null) { Debug.LogError($"[S27] {path} 없음"); return null; }
        var g = res.GetOrCreateGraph();
        Debug.Log("[S27] " + path + " blocks: " + string.Join(" | ", g.children.OfType<VFXContext>()
            .Select(c => c.GetType().Name + "[" + string.Join(",", c.children.Select(b => b.GetType().Name + (b.enabled ? "" : "(off)"))) + "]")));
        return g;
    }

    static void Save(VFXGraph g, string path)
    {
        g.SetExpressionGraphDirty();
        g.GetResource().WriteAssetWithSubAssets();
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        Debug.Log("[S27] saved " + path);
    }

    static VFXContext Ctx(VFXGraph g, string typeName)
    {
        var c = g.children.OfType<VFXContext>().FirstOrDefault(x => x.GetType().Name == typeName);
        if (c == null) Debug.LogWarning("[S27] context 없음: " + typeName);
        return c;
    }

    static VFXContext Output(VFXGraph g) =>
        g.children.OfType<VFXContext>().FirstOrDefault(x => x.contextType == VFXContextType.Output);

    static VFXBlock Block(VFXContext c, string typeName)
    {
        var b = c?.children.FirstOrDefault(x => x.GetType().Name == typeName);
        if (b == null) Debug.LogWarning($"[S27] block 없음: {c?.GetType().Name}.{typeName}");
        return b;
    }

    static VFXBlock Add(VFXContext c, string fullType)
    {
        var t = typeof(VFXBlock).Assembly.GetType(fullType);
        var b = (VFXBlock)ScriptableObject.CreateInstance(t);
        c.AddChild(b);
        Debug.Log("[S27] added " + fullType);
        return b;
    }

    // Set Attribute 블록 (없으면 추가)
    static VFXBlock Attr(VFXContext c, string attribute)
    {
        var b = c.children.FirstOrDefault(x => x.GetType().Name == "SetAttribute" && (string)Field(x, "attribute") == attribute);
        if (b != null) return b;
        b = Add(c, "UnityEditor.VFX.Block.SetAttribute");
        Setting(b, "attribute", attribute);
        return b;
    }

    // Multiply ... Over Life 블록
    static VFXBlock Curve(VFXContext c, string attribute)
    {
        var b = c.children.FirstOrDefault(x => x.GetType().Name == "AttributeFromCurve" && (string)Field(x, "attribute") == attribute);
        if (b == null) Debug.LogWarning("[S27] curve 블록 없음: " + attribute);
        return b;
    }

    static void RandomRange(VFXBlock b, float min, float max)
    {
        Setting(b, "Random", "Uniform");
        Set(b, min, "A");
        Set(b, max, "B");
    }

    static void Enable(VFXBlock b, bool on) { if (b != null && b.activationSlot != null) b.activationSlot.value = on; }  // 블록 제목 왼쪽 체크박스 = activation slot

    static object Field(object o, string name) =>
        o.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(o);

    static void Setting(VFXModel m, string name, object v)
    {
        if (m == null) return;
        var s = m.GetSetting(name);
        if (s.field == null) { Debug.LogWarning($"[S27] setting 없음: {m.GetType().Name}.{name}"); return; }
        var t = s.field.FieldType;
        object val = v is string str && t.IsEnum ? Enum.Parse(t, str) : Convert.ChangeType(v, t);
        m.SetSettingValue(name, val);
    }

    static VFXSlot Slot(VFXModel m, params string[] path)
    {
        if (m == null) return null;
        IEnumerable<VFXSlot> cur = ((IVFXSlotContainer)m).inputSlots;
        VFXSlot s = null;
        foreach (var p in path)
        {
            s = cur.FirstOrDefault(x => string.Equals(x.property.name, p, StringComparison.OrdinalIgnoreCase));
            if (s == null)
            {
                Debug.LogWarning($"[S27] slot 없음: {m.GetType().Name}.{string.Join("/", path)} (있는 것: {string.Join(",", cur.Select(x => x.property.name))})");
                return null;
            }
            cur = s.children;
        }
        return s;
    }

    static void Set(VFXModel m, object v, params string[] path)
    {
        var s = Slot(m, path);
        if (s != null) s.value = v;
    }

    static void SetFirst(VFXModel m, object v)
    {
        var s = ((IVFXSlotContainer)m)?.inputSlots.FirstOrDefault();
        if (s != null) s.value = v; else Debug.LogWarning("[S27] 첫 slot 없음");
    }

    static Gradient AlphaGradient(float[] t, float[] a)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  t.Select((x, i) => new GradientAlphaKey(a[i], x)).ToArray());
        return g;
    }

    // ---------- 장면 ----------

    static bool CheckScene()
    {
        if (EditorSceneManager.GetActiveScene().name == "S27_Landscape") return true;
        EditorUtility.DisplayDialog("S27", "S27_Landscape 씬을 연 상태에서 실행하세요.", "OK");
        return false;
    }

    static void Place(string name, string path)
    {
        var go = GameObject.Find(name);
        if (go == null)
        {
            go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.AddComponent<VisualEffect>();
        }
        go.transform.position = PavilionCenter;
        go.GetComponent<VisualEffect>().visualEffectAsset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(path);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log("[S27] placed " + name);
    }
}
