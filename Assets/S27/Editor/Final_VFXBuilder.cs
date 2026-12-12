// Final_VFXBuilder.cs
// 기말 장면의 VFX Graph를 만드는 에디터 메뉴 (VFX 편집 API가 internal이라 S27과 같은 asmdef 폴더에 둠)
// Tools > Final > 2 Build VFX : S27_Dust.vfx를 Assets/Final/VFX/Final_GateEnergy.vfx로 복제한 뒤 블록 구성을 바꿈
//   - 생성 위치: 상자 → 구 껍질 (게이트를 둘러싼 넓은 구)
//   - Update에 Conform to Sphere 블록 추가: 입자가 게이트 중심의 작은 구로 빨려듦
//   - Turbulence 세기와 수명, 크기, 색(HDR 청록), 혼합 방식(Additive) 변경
//   같은 구성에 색만 자줏빛인 Final_GateEnergy_Far.vfx도 함께 만듦 (먼 섬 게이트용)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.VFX;
using UnityEngine;
using UnityEngine.VFX;

static class Final_VFXBuilder
{
    const string SourcePath = "Assets/S27/S27_Dust.vfx";
    const string TargetPath = "Assets/Final/VFX/Final_GateEnergy.vfx";
    const string FarTargetPath = "Assets/Final/VFX/Final_GateEnergy_Far.vfx";

    [MenuItem("Tools/Final/2 Build VFX")]
    public static void Build()
    {
        // 본섬 게이트: 청록에서 보라로
        BuildOne(TargetPath, new Vector3(0.35f, 2.6f, 3.4f), new Color(0.4f, 1f, 1f), new Color(0.6f, 0.5f, 1f), new Color(1f, 0.3f, 0.9f));
        // 먼 섬(자주섬) 게이트: 같은 구성에 색만 자줏빛
        BuildOne(FarTargetPath, new Vector3(2.2f, 0.7f, 3.2f), new Color(0.85f, 0.5f, 1f), new Color(0.7f, 0.3f, 1f), new Color(0.4f, 0.25f, 0.9f));
    }

    // target이 없으면 S27_Dust.vfx를 복제해서 만들고, 블록 구성과 색을 바꿈
    static void BuildOne(string target, Vector3 hdrColor, Color born, Color middle, Color fade)
    {
        Directory.CreateDirectory("Assets/Final/VFX");
        AssetDatabase.Refresh();
        if (AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(target) == null)
        {
            if (!AssetDatabase.CopyAsset(SourcePath, target)) { Debug.LogError("[Final] VFX 복제 실패"); return; }
            AssetDatabase.ImportAsset(target);
        }
        var res = VisualEffectResource.GetResourceAtPath(target);
        var g = res.GetOrCreateGraph();

        Set(Block(Ctx(g, "VFXBasicSpawner"), "VFXSpawnerConstantRate"), 140f, "Rate");

        var init = Ctx(g, "VFXBasicInitialize");
        var data = init.GetData();
        if (data is VFXDataParticle particles) particles.space = VFXSpace.Local;
        Setting(data, "capacity", 1600u);
        Setting(data, "boundsMode", "Manual");
        Set(init, Vector3.zero, "bounds", "center");
        Set(init, new Vector3(26f, 26f, 26f), "bounds", "size");

        RandomRange(Attr(init, "lifetime"), 4f, 8f);
        RandomRange(Attr(init, "size"), 0.03f, 0.11f);

        // HDR 색: Bloom에 걸리도록 1보다 큰 값
        SetFirst(Attr(init, "color"), hdrColor);

        // 생성 위치를 상자에서 구 껍질로
        var pos = Block(init, "PositionShape");
        Setting(pos, "shape", "Sphere");
        Setting(pos, "positionMode", "Surface");
        Set(pos, Vector3.zero, "arcSphere", "sphere", "transform", "position");
        Set(pos, 9.5f, "arcSphere", "sphere", "radius");

        var vel = Block(init, "VelocityDirection");
        Setting(vel, "speedMode", "Random");
        Set(vel, 0f, "MinSpeed");
        Set(vel, 0.4f, "MaxSpeed");

        var update = Ctx(g, "VFXBasicUpdate");
        Enable(Block(update, "Gravity"), false);
        var turb = Block(update, "Turbulence") ?? Add(update, "UnityEditor.VFX.Block.Turbulence");
        Set(turb, 1.4f, "Intensity");
        Set(turb, 0.35f, "frequency");
        Set(turb, 1.2f, "Drag");

        // 새 블록: 게이트 중심의 구로 끌어당김
        var conform = Block(update, "ConformToSphere") ?? Add(update, "UnityEditor.VFX.Block.ConformToSphere");
        Set(conform, Vector3.zero, "Sphere", "center");
        Set(conform, 0.6f, "Sphere", "radius");
        Set(conform, 4.5f, "attractionSpeed");
        Set(conform, 12f, "attractionForce");
        Set(conform, 0.3f, "stickDistance");
        Set(conform, 30f, "stickForce");

        var output = g.children.OfType<VFXContext>().FirstOrDefault(x => x.contextType == VFXContextType.Output);
        Setting(output, "blendMode", "Additive");
        var colorCurve = Curve(output, "color");
        if (colorCurve != null)
        {
            // 수명에 따라 born → middle → fade 색으로 바뀌며 처음과 끝에서 투명
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(born, 0f), new GradientColorKey(middle, 0.6f), new GradientColorKey(fade, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.9f, 0.8f), new GradientAlphaKey(0f, 1f) });
            Enable(colorCurve, true);
            Set(colorCurve, gradient, "Color");
        }
        Enable(Curve(output, "size"), true);

        g.SetExpressionGraphDirty();
        g.GetResource().WriteAssetWithSubAssets();
        AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceUpdate);
        Debug.Log("[Final] VFX saved: " + target + " " + string.Join(" | ", g.children.OfType<VFXContext>()
            .Select(c => c.GetType().Name + "[" + string.Join(",", c.children.Select(b => b.GetType().Name)) + "]")));
    }

    // ---------- 도우미 ----------

    static VFXContext Ctx(VFXGraph g, string typeName) =>
        g.children.OfType<VFXContext>().FirstOrDefault(x => x.GetType().Name == typeName);

    static VFXBlock Block(VFXContext c, string typeName) =>
        c?.children.FirstOrDefault(x => x.GetType().Name == typeName);

    static VFXBlock Add(VFXContext c, string fullType)
    {
        var b = (VFXBlock)ScriptableObject.CreateInstance(typeof(VFXBlock).Assembly.GetType(fullType));
        c.AddChild(b);
        return b;
    }

    static VFXBlock Attr(VFXContext c, string attribute)
    {
        var b = c.children.FirstOrDefault(x => x.GetType().Name == "SetAttribute" && (string)Field(x, "attribute") == attribute);
        if (b != null) return b;
        b = Add(c, "UnityEditor.VFX.Block.SetAttribute");
        Setting(b, "attribute", attribute);
        return b;
    }

    static VFXBlock Curve(VFXContext c, string attribute) =>
        c.children.FirstOrDefault(x => x.GetType().Name == "AttributeFromCurve" && (string)Field(x, "attribute") == attribute);

    static void RandomRange(VFXBlock b, float min, float max)
    {
        Setting(b, "Random", "Uniform");
        Set(b, min, "A");
        Set(b, max, "B");
    }

    static void Enable(VFXBlock b, bool on) { if (b != null && b.activationSlot != null) b.activationSlot.value = on; }

    static object Field(object o, string name) =>
        o.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(o);

    static void Setting(VFXModel m, string name, object v)
    {
        if (m == null) return;
        var s = m.GetSetting(name);
        if (s.field == null) { Debug.LogWarning($"[Final] setting 없음: {m.GetType().Name}.{name}"); return; }
        var t = s.field.FieldType;
        object val = v is string str && t.IsEnum ? Enum.Parse(t, str) : Convert.ChangeType(v, t);
        m.SetSettingValue(name, val);
    }

    static void Set(VFXModel m, object v, params string[] path)
    {
        if (m == null) return;
        IEnumerable<VFXSlot> cur = ((IVFXSlotContainer)m).inputSlots;
        VFXSlot s = null;
        foreach (var p in path)
        {
            s = cur.FirstOrDefault(x => string.Equals(x.property.name, p, StringComparison.OrdinalIgnoreCase));
            if (s == null)
            {
                Debug.LogWarning($"[Final] slot 없음: {m.GetType().Name}.{string.Join("/", path)} (있는 것: {string.Join(",", cur.Select(x => x.property.name))})");
                return;
            }
            cur = s.children;
        }
        s.value = v;
    }

    static void SetFirst(VFXModel m, object v)
    {
        var s = ((IVFXSlotContainer)m)?.inputSlots.FirstOrDefault();
        if (s != null) s.value = v;
    }
}
