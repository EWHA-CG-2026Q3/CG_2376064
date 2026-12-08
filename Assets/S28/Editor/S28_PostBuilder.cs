// S28_PostBuilder.cs
// S28 슬라이드 표의 포스트프로세싱 값을 Volume Profile에 Override로 넣는 에디터 메뉴
// Tools > S28 > 1 Global Profile : S28_Profile에 Bloom, Tonemapping, Color Adjustments, Vignette + Global Volume에 연결
// Tools > S28 > 2 Local Volume   : 정자를 감싸는 Pavilion Volume + S28_Local_Profile (따뜻한 Color Adjustments)
// Tools > S28 > 3 More Effects   : S28_Profile에 Depth of Field, White Balance, Split Toning, Film Grain, Chromatic Aberration, Motion Blur
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

static class S28_PostBuilder
{
    const string ProfilePath = "Assets/S28/S28_Profile.asset";
    const string LocalProfilePath = "Assets/S28/S28_Local_Profile.asset";

    [MenuItem("Tools/S28/1 Global Profile")]
    static void GlobalProfile()
    {
        if (!CheckScene()) return;
        var p = Profile(ProfilePath);

        var bloom = Get<Bloom>(p);
        bloom.threshold.Override(1f);
        bloom.intensity.Override(1f);
        bloom.scatter.Override(0.7f);
        bloom.tint.Override(Color.white);

        Get<Tonemapping>(p).mode.Override(TonemappingMode.ACES);

        var color = Get<ColorAdjustments>(p);
        color.contrast.Override(15f);
        color.colorFilter.Override(Rgb(200, 220, 255));   // 달빛처럼 푸르스름
        color.saturation.Override(-15f);

        var vignette = Get<Vignette>(p);
        vignette.color.Override(Color.black);
        vignette.center.Override(new Vector2(0.5f, 0.5f));
        vignette.intensity.Override(0.35f);
        vignette.smoothness.Override(0.4f);
        vignette.rounded.Override(false);
        Save(p);

        // Global Volume에 S28_Profile 연결
        var gv = GameObject.Find("Global Volume")?.GetComponent<Volume>();
        if (gv != null)
        {
            Undo.RecordObject(gv, "S28 Global Volume");
            gv.enabled = true;
            gv.isGlobal = true;
            gv.weight = 1f;
            gv.sharedProfile = p;
        }
        else Debug.LogWarning("[S28] Global Volume 없음");

        // Main Camera로 보고 걷기: Post Processing 켜고, 화면을 덮는 고정 ShotCamera는 끔
        var cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            Undo.RecordObject(data, "S28 Camera");
            data.renderPostProcessing = true;
        }
        var shot = GameObject.Find("ShotCamera");
        if (shot != null) { Undo.RecordObject(shot, "S28 ShotCamera"); shot.SetActive(false); }

        Dirty();
        Debug.Log("[S28] Global Profile done");
    }

    [MenuItem("Tools/S28/2 Local Volume")]
    static void LocalVolume()
    {
        if (!CheckScene()) return;
        var p = Profile(LocalProfilePath);
        var color = Get<ColorAdjustments>(p);
        color.colorFilter.Override(Rgb(255, 210, 170));   // 등불을 켠 것처럼 따뜻하게
        color.postExposure.Override(0.3f);
        Save(p);

        var go = GameObject.Find("Pavilion Volume");
        if (go == null)
        {
            go = new GameObject("Pavilion Volume");
            Undo.RegisterCreatedObjectUndo(go, "Pavilion Volume");
            go.AddComponent<BoxCollider>();
            go.AddComponent<Volume>();
        }
        // 정자 전체를 감싸는 상자: 정자(지붕 포함) 렌더러들의 경계를 재서 맞춤
        go.layer = 2;   // Ignore Raycast: 바닥 클릭(데칼) 광선이 이 상자에 막히지 않게
        var pb = PavilionBounds();
        go.transform.position = pb.center;
        var box = go.GetComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = Vector3.zero;
        box.size = pb.size;
        Debug.Log($"[S28] Pavilion bounds center {pb.center} size {pb.size}");

        var v = go.GetComponent<Volume>();
        v.isGlobal = false;
        v.blendDistance = 3f;
        v.priority = 1f;
        v.weight = 1f;
        v.sharedProfile = p;

        Dirty();
        Debug.Log("[S28] Local Volume done");
    }

    [MenuItem("Tools/S28/3 More Effects")]
    static void MoreEffects()
    {
        if (!CheckScene()) return;
        var p = Profile(ProfilePath);

        var dof = Get<DepthOfField>(p);
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(8f);
        dof.gaussianEnd.Override(20f);
        dof.gaussianMaxRadius.Override(1f);

        var wb = Get<WhiteBalance>(p);
        wb.temperature.Override(-20f);
        wb.tint.Override(0f);

        var split = Get<SplitToning>(p);
        split.shadows.Override(Rgb(70, 110, 160));
        split.highlights.Override(Rgb(255, 170, 90));
        split.balance.Override(0f);

        var grain = Get<FilmGrain>(p);
        grain.type.Override(FilmGrainLookup.Medium1);
        grain.intensity.Override(0.3f);
        grain.response.Override(0.8f);

        Get<ChromaticAberration>(p).intensity.Override(0.2f);

        var blur = Get<MotionBlur>(p);
        blur.mode.Override(MotionBlurMode.CameraOnly);
        blur.intensity.Override(0.4f);
        blur.clamp.Override(0.05f);
        Save(p);

        Dirty();
        Debug.Log("[S28] More Effects done");
    }

    // 영상용: Player를 정자 남쪽 바깥(상자 + Blend Distance 3 밖)에 세우고 정자를 바라보게
    [MenuItem("Tools/S28/4 Start Outside Pavilion")]
    static void StartOutside()
    {
        if (!CheckScene()) return;
        var player = GameObject.Find("Player");
        if (player == null) { Debug.LogWarning("[S28] Player 없음"); return; }
        var pb = PavilionBounds();
        Undo.RecordObject(player.transform, "S28 Player start");
        player.transform.position = new Vector3(pb.center.x, player.transform.position.y, pb.min.z - 4f);
        player.transform.rotation = Quaternion.identity;   // +z(정자 쪽)를 바라봄
        Dirty();
        Debug.Log($"[S28] Player start {player.transform.position} (pavilion z {pb.min.z:F2}~{pb.max.z:F2})");
    }

    // 장면이 너무 어두울 때 (슬라이드: Post Exposure 0.5). 정자 안은 Global보다 0.3 밝게 유지
    [MenuItem("Tools/S28/5 Brighter (Post Exposure)")]
    static void Brighter()
    {
        if (!CheckScene()) return;
        var g = Profile(ProfilePath);
        Get<ColorAdjustments>(g).postExposure.Override(0.5f);
        Save(g);
        var l = Profile(LocalProfilePath);
        Get<ColorAdjustments>(l).postExposure.Override(0.8f);
        Save(l);
        Debug.Log("[S28] Post Exposure global 0.5 / local 0.8");
    }

    static Bounds PavilionBounds()
    {
        var pav = GameObject.Find("Pavilion");
        var rs = pav != null ? pav.GetComponentsInChildren<Renderer>() : new Renderer[0];
        if (rs.Length == 0) { Debug.LogWarning("[S28] Pavilion 렌더러 없음"); return new Bounds(new Vector3(-0.4f, 1.9f, 0.5f), new Vector3(6f, 3.5f, 6f)); }
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // ---------- 도우미 ----------

    static bool CheckScene()
    {
        if (EditorSceneManager.GetActiveScene().name == "S28_Landscape") return true;
        EditorUtility.DisplayDialog("S28", "S28_Landscape 씬을 연 상태에서 실행하세요.", "OK");
        return false;
    }

    static VolumeProfile Profile(string path)
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p != null) return p;
        p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);
        return p;
    }

    // Profile에 Override 하나 (없으면 Add Override와 같이 추가)
    static T Get<T>(VolumeProfile p) where T : VolumeComponent
    {
        if (!p.TryGet(out T c))
        {
            c = p.Add<T>(false);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
        }
        c.active = true;
        return c;
    }

    static void Save(VolumeProfile p)
    {
        EditorUtility.SetDirty(p);
        foreach (var c in p.components) EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
    }

    static void Dirty() => EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

    static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
}
