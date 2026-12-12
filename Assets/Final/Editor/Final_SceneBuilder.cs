// Final_SceneBuilder.cs
// 기말 장면 "잠든 문"을 조립하는 에디터 메뉴
// Tools > Final > 1 Build Scene : Assets/Final/Final_Scene.unity를 새로 만들고 오브젝트, 재질, 조명, 볼륨, 데칼, 카메라 경로를 배치
// 다시 실행하면 씬을 처음부터 다시 만듦 (손으로 고친 배치는 사라짐)
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Splines;
using UnityEngine.VFX;
using PBMath = UnityEngine.ProBuilder.Math;

public static class Final_SceneBuilder
{
    const string Root = "Assets/Final";
    const string ScenePath = Root + "/Final_Scene.unity";
    const string MatDir = Root + "/Materials";
    const string TexDir = Root + "/Textures";
    const string RockAlbedo = "Assets/ThirdParty/Textures/rough-igneous-rock-albedo.png";
    const string RockNormal = "Assets/ThirdParty/Textures/rough-igneous-rock-normal-ogl.png";
    const string RockAo = "Assets/ThirdParty/Textures/rough-igneous-rock-ao.png";
    const string SkyboxMat = "Assets/ThirdParty/Space Skybox/Skybox/Skybox6.mat";
    const string AsteroidPrefab = "Assets/ThirdParty/3D_Sci-fi_asteroid_belt_group_01/URP/Prefabs_URP/asteroid_belt_group_URP_01.prefab";
    const string VfxPath = Root + "/VFX/Final_GateEnergy.vfx";

    const float AltarTop = 2.0f;                                           // 제단 5층 × 0.4
    static readonly Vector3 GateCenter = new Vector3(0f, 6.6f, 0f);        // 링 아래쪽이 제단에 잠겨, 제단 위에서 포털로 걸어 들어갈 수 있음
    static readonly Vector3 StartIsland = new Vector3(-62f, 1f, -46f);
    static readonly Vector3 FarIsland = new Vector3(80f, 26f, 150f);

    static MeshFilter[] asteroidSources;
    static readonly Color Cyan = new Color(0.7f, 1f, 1f);
    static readonly Color Rose = new Color(0.78f, 0.48f, 1f);
    static Material sGround, sCrystal, sCrystalTeal, sPylon, sRune, sParticle;

    [MenuItem("Tools/Final/1 Build Scene")]
    public static void BuildScene()
    {
        foreach (var d in new[] { MatDir, TexDir, Root + "/VFX" }) Directory.CreateDirectory(d);
        AssetDatabase.Refresh();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var asteroidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AsteroidPrefab);
        asteroidSources = asteroidPrefab != null
            ? asteroidPrefab.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh.bounds.size.x > 0.5f).ToArray()
            : new MeshFilter[0];

        // ---------- 환경 ----------
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMat);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.22f, 0.28f, 0.52f);
        RenderSettings.ambientEquatorColor = new Color(0.17f, 0.18f, 0.34f);
        RenderSettings.ambientGroundColor = new Color(0.07f, 0.08f, 0.15f);
        RenderSettings.fog = false;

        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(0.75f, 0.85f, 1f);
        sun.intensity = 1.6f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(38f, -140f, 0f);

        // 일렁이는 오로라: 장면을 감싼 큰 구의 안쪽 면
        var aurora = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        aurora.name = "AuroraSky";
        Object.DestroyImmediate(aurora.GetComponent<Collider>());
        aurora.transform.localScale = Vector3.one * 1800f;
        var auroraRenderer = aurora.GetComponent<MeshRenderer>();
        var matAurora = ShaderMat("Mat_Final_Aurora", "Final/AuroraSky");
        matAurora.SetFloat("_Intensity", 0.42f);
        matAurora.SetColor("_ColorLow", new Color(0.35f, 0.95f, 0.9f));
        matAurora.SetColor("_ColorHigh", new Color(0.15f, 0.22f, 0.95f));
        matAurora.SetFloat("_Speed", 0.25f);
        matAurora.SetFloat("_Scale", 0.5f);
        auroraRenderer.sharedMaterial = matAurora;
        auroraRenderer.shadowCastingMode = ShadowCastingMode.Off;

        // ---------- 재질 ----------
        var matGround = LitRock("Mat_Final_Ground", new Color(0.42f, 0.45f, 0.58f), new Vector2(12f, 12f), 0.35f);
        var matAltar = LitRock("Mat_Final_Altar", new Color(0.62f, 0.66f, 0.80f), Vector2.one, 0.45f);
        var matRing = ShaderMat("Mat_Final_NeonMetal", "Final/NeonMetal");
        matRing.SetColor("_BaseColor", new Color(0.12f, 0.14f, 0.22f));
        matRing.SetFloat("_F0", 0.22f);
        matRing.SetFloat("_GlowIdle", 0.5f);
        matRing.SetFloat("_Falloff", 0.012f);
        var matCrystal = ShaderMat("Mat_Final_CrystalToon", "Final/CrystalToon");
        matCrystal.SetColor("_BaseColor", new Color(0.25f, 0.45f, 1.0f));
        matCrystal.SetColor("_ShadowColor", new Color(0.06f, 0.1f, 0.4f));
        matCrystal.SetColor("_RimColor", new Color(0.4f, 1.2f, 2.2f));
        matCrystal.SetColor("_CoreColor", new Color(0.5f, 0.8f, 2.2f));
        matCrystal.SetFloat("_CoreIdle", 0.4f);
        matCrystal.SetFloat("_Falloff", 0.015f);
        var matCrystalTeal = ShaderMat("Mat_Final_CrystalToon_Teal", "Final/CrystalToon");
        matCrystalTeal.SetColor("_BaseColor", new Color(0.72f, 0.95f, 1.0f));
        matCrystalTeal.SetColor("_ShadowColor", new Color(0.2f, 0.4f, 0.55f));
        matCrystalTeal.SetColor("_RimColor", new Color(1.4f, 2.0f, 2.2f));
        matCrystalTeal.SetColor("_CoreColor", new Color(1.2f, 1.8f, 2.0f));
        matCrystalTeal.SetFloat("_CoreIdle", 0.4f);
        matCrystalTeal.SetFloat("_Falloff", 0.015f);
        var matCrystalAmber = ShaderMat("Mat_Final_CrystalToon_Amber", "Final/CrystalToon");
        matCrystalAmber.SetColor("_BaseColor", new Color(0.62f, 0.3f, 0.82f));   // 형광 느낌을 덜어 낸 자주
        matCrystalAmber.SetColor("_ShadowColor", new Color(0.14f, 0.08f, 0.42f));
        matCrystalAmber.SetColor("_RimColor", new Color(1.15f, 0.5f, 1.55f));
        matCrystalAmber.SetColor("_CoreColor", new Color(1.05f, 0.32f, 1.3f));
        matCrystalAmber.SetFloat("_VeinStrength", 0.3f);
        matCrystalAmber.SetFloat("_CoreIdle", 0.18f);
        matCrystalAmber.SetFloat("_Falloff", 0.015f);
        var matPortal = ShaderMat("Mat_Final_Portal", "Final/PortalSwirl");
        matPortal.SetColor("_ColorA", new Color(0.05f, 0.75f, 1.1f));
        matPortal.SetColor("_ColorB", new Color(0.45f, 0.25f, 1.2f));
        matPortal.SetFloat("_Opacity", 0.7f);
        var matGL = ShaderMat("Mat_Final_GLNeon", "Final/GLNeon");
        var matPylon = PanelMetal("Mat_Final_Pylon");
        var matPylonGlow = LitMetal("Mat_Final_PylonGlow", new Color(0.05f, 0.08f, 0.1f), 0.2f, 0.6f, new Color(0.08f, 0.7f, 0.9f));

        // 수정의 결 텍스처 (코드로 그림)
        var veinTex = CrystalVeinTexture(TexDir + "/Final_CrystalVein.png");
        // 동쪽 섬: 자주섬과 같은 자주색 계열, 빛만 더 약하게
        var matCrystalViolet = ShaderMat("Mat_Final_CrystalToon_Violet", "Final/CrystalToon");
        matCrystalViolet.SetColor("_BaseColor", new Color(0.6f, 0.36f, 0.85f));
        matCrystalViolet.SetColor("_ShadowColor", new Color(0.14f, 0.09f, 0.4f));
        matCrystalViolet.SetColor("_RimColor", new Color(0.95f, 0.5f, 1.35f));
        matCrystalViolet.SetColor("_CoreColor", new Color(0.8f, 0.3f, 1.05f));
        matCrystalViolet.SetFloat("_CoreIdle", 0.2f);
        matCrystalViolet.SetFloat("_Falloff", 0.015f);
        matCrystalViolet.SetTexture("_VeinTex", veinTex);
        // 북쪽 섬: 파란빛이 강하고 자줏빛은 아주 살짝
        var matCrystalIndigo = ShaderMat("Mat_Final_CrystalToon_Indigo", "Final/CrystalToon");
        matCrystalIndigo.SetColor("_BaseColor", new Color(0.33f, 0.43f, 1.0f));
        matCrystalIndigo.SetColor("_ShadowColor", new Color(0.07f, 0.09f, 0.42f));
        matCrystalIndigo.SetColor("_RimColor", new Color(0.6f, 1.1f, 2.2f));
        matCrystalIndigo.SetColor("_CoreColor", new Color(0.7f, 0.7f, 2.2f));
        matCrystalIndigo.SetFloat("_CoreIdle", 0.4f);
        matCrystalIndigo.SetFloat("_Falloff", 0.015f);
        matCrystalIndigo.SetTexture("_VeinTex", veinTex);
        matCrystal.SetTexture("_VeinTex", veinTex);
        matCrystalTeal.SetTexture("_VeinTex", veinTex);
        matCrystalAmber.SetTexture("_VeinTex", veinTex);

        sSideFall = 0;
        sGround = matGround; sCrystal = matCrystal; sCrystalTeal = matCrystalTeal; sPylon = matPylon;
        sParticle = ShaderMat("Mat_Final_Particle", "Final/SoftParticle");

        // ---------- 섬 ----------
        Island("Island", new Vector3(0f, 0f, 0f), 26f, matGround, 7);
        Island("StartIsland", StartIsland, 7f, matGround, 11);
        Island("FarIsland", FarIsland, 13f, matGround, 23);

        // ---------- [기말] 코드 메시: 제단 ----------
        var altar = New("Altar", Vector3.zero);
        var altarMesh = altar.AddComponent<AltarStepMesh>();
        altarMesh.tiers = 5;
        altarMesh.baseRadius = 11f;
        altarMesh.topRadius = 6.5f;
        altarMesh.tierHeight = 0.4f;
        altarMesh.twist = 9f;
        altarMesh.uvScale = 0.22f;
        altar.GetComponent<MeshRenderer>().sharedMaterial = matAltar;
        altar.AddComponent<MeshCollider>();
        altarMesh.Build();
        Label(altar, "[기말] 코드 메시: 비틀린 계단식 제단", new Vector3(-8.5f, 1.6f, -6.5f));

        // ---------- 게이트 ----------
        var gate = New("Gate", GateCenter);
        var ring = Ring("GateRing", gate.transform, GateCenter, 6f, 7.1f, 0.7f, 1.4f, 32, matRing);
        Label(ring, "[중간] ① 반복문 메시: 게이트 링", new Vector3(0f, 8.9f, 0f));

        var ringShaderTag = New("NeonMetalShader_Label", GateCenter + new Vector3(0f, 8.0f, 0f), gate.transform);
        Label(ringShaderTag, "[기말] ⑤ 조명 1: 네온 금속 (Blinn-Phong + 점광원 + 프레넬)", Vector3.zero);

        var portal = Portal("PortalSurface", gate.transform, GateCenter, 5.9f, matPortal);
        Label(portal, "[기말] ⑥ 곡면 메시: 베지어 포털 막", new Vector3(0f, 1.5f, 0f));

        var gateLight = New("GateLight", GateCenter, gate.transform).AddComponent<Light>();
        gateLight.type = LightType.Point;
        gateLight.range = 60f;
        gateLight.shadows = LightShadows.None;

        // 가동 연출: 중심으로 빨려드는 입자(내파) → 다 모이면 반투명한 자기장 구가 천천히 부풀어 게이트를 감싸고, 포털이 열림
        var charge = Particles("Gate_Charge", GateCenter, gate.transform, true, 170f, 0, 2.6f, 3.2f, -6f, -4.5f, 0.1f, 0.3f, new Color(0.5f, 1f, 1f), 17f, 0f, 0f, true);
        var chargeEmission = charge.emission;
        chargeEmission.enabled = false;
        var shells = new Renderer[1];
        var matField = ShaderMat("Mat_Final_Shockwave", "Final/Shockwave");
        matField.SetFloat("_Intensity", 0.9f);
        matField.SetColor("_LineColor", new Color(0.5f, 0.6f, 2.2f));
        matField.SetFloat("_RimPower", 2.6f);
        for (int i = 0; i < shells.Length; i++)
        {
            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "Gate_FieldShell_" + i;
            Object.DestroyImmediate(shell.GetComponent<Collider>());
            shell.transform.SetParent(gate.transform);
            shell.transform.position = GateCenter;
            shells[i] = shell.GetComponent<MeshRenderer>();
            shells[i].sharedMaterial = matField;
            shells[i].shadowCastingMode = ShadowCastingMode.Off;
            shells[i].enabled = false;
        }

        // ---------- [기말] ProBuilder 메시: 받침 기둥 ----------
        var pylons = New("Pylons", Vector3.zero);
        var left = Pylon("PB_Pylon_L", new Vector3(-9.8f, 0f, 0f), 2.2f, matPylon, matPylonGlow);
        var right = Pylon("PB_Pylon_R", new Vector3(9.8f, 0f, 0f), 2.2f, matPylon, matPylonGlow);
        right.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        left.transform.SetParent(pylons.transform, true);
        right.transform.SetParent(pylons.transform, true);
        Label(left.gameObject, "[기말] ProBuilder 메시: 게이트 받침 기둥", new Vector3(-1.5f, 18.5f, 0f));

        var console = Console("PB_Console", new Vector3(4.2f, AltarTop, -4.4f), matPylon, matPylonGlow);
        console.transform.rotation = Quaternion.Euler(0f, -35f, 0f);
        console.transform.SetParent(pylons.transform, true);

        // ---------- 수정 ----------
        var crystals = New("Crystals", Vector3.zero);
        var rng = new System.Random(64);
        for (int i = 0; i < 13; i++)
        {
            float a = (i * 27.7f + 15f) * Mathf.Deg2Rad;
            float r = 14.5f + (float)rng.NextDouble() * 8.5f;
            float size = 3f + (float)rng.NextDouble() * 4.5f;
            var c = Crystal("Crystal_" + i, new Vector3(Mathf.Cos(a) * r, size * 0.28f, Mathf.Sin(a) * r), i % 3 == 1 ? matCrystalTeal : matCrystal, rng, size);
            c.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 24f - 12f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 24f - 12f);
            c.transform.SetParent(crystals.transform, true);
            if (i == 10) Label(c, "[기말] ⑤ 조명 2: 수정 툰 (단계 계산 + 림)", new Vector3(0f, 1.7f, 0f));
        }

        // ---------- [중간] ④ 변환: 공전하는 파편 ----------
        var shards = New("OrbitShards", GateCenter);
        for (int i = 0; i < 9; i++)
        {
            var s = Crystal("Shard_" + i, GateCenter, i % 2 == 1 ? matCrystalTeal : matCrystal, rng, 1.0f + (float)rng.NextDouble() * 1.1f);
            s.transform.SetParent(shards.transform, true);
            var orbit = s.AddComponent<DebrisOrbit>();
            orbit.center = gate.transform;
            orbit.radius = 9.2f + (i % 3) * 1.3f;
            orbit.pullIn = 1.2f;
            orbit.startAngle = i * 360f / 9f;
            orbit.orbitSpeed = 8f + i * 2f;
            orbit.orbitTilt = new Vector3(8f + i * 5f, i * 22f, 0f);
            orbit.spinAxis = new Vector3((float)rng.NextDouble(), 1f, (float)rng.NextDouble());
            orbit.spinSpeed = 30f + i * 10f;
            s.transform.position = GateCenter + Quaternion.Euler(orbit.orbitTilt) * Quaternion.AngleAxis(orbit.startAngle, Vector3.forward) * new Vector3(orbit.radius, 0f, 0f);
            if (i == 0) Label(s, "[중간] ④ 변환: 공전하는 수정 파편", new Vector3(0f, 1.3f, 0f));
        }

        // ---------- [중간] 추가 요소 ③: GL 룬 홀로그램 ----------
        var runes = New("RuneHologram", new Vector3(0f, AltarTop + 1.6f, 0f));
        var runeGL = runes.AddComponent<RuneHologramGL>();
        runeGL.glMaterial = matGL;
        runeGL.runeCount = 24;
        runeGL.ringRadius = 8.8f;
        runeGL.runeSize = 1.15f;
        Label(runes, "[중간] 추가 요소: GL 룬 홀로그램 (③ OpenGL 프로그래밍)", new Vector3(8.8f, 1.4f, -2.5f));

        // ---------- 원경 (외부 에셋 소행성 + 행성) ----------
        var backdrop = New("Backdrop", Vector3.zero);
        if (asteroidPrefab != null)
        {
            PlacePrefab(asteroidPrefab, backdrop.transform, new Vector3(-90f, 30f, 110f), new Vector3(6f, 40f, 0f), 16f);
            PlacePrefab(asteroidPrefab, backdrop.transform, new Vector3(110f, -20f, 40f), new Vector3(-8f, 130f, 6f), 13f);
            PlacePrefab(asteroidPrefab, backdrop.transform, new Vector3(20f, 60f, -120f), new Vector3(8f, 75f, 10f), 14f);
            PlacePrefab(asteroidPrefab, backdrop.transform, new Vector3(-120f, -30f, -60f), new Vector3(0f, 200f, 8f), 18f);
        }

        // 스카이박스의 밝은 별을 반쯤 가리는 행성: 별빛이 행성 가장자리 위로 떠오르는 모습
        var planet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        planet.name = "Planet";
        Object.DestroyImmediate(planet.GetComponent<Collider>());
        planet.transform.SetParent(backdrop.transform);
        planet.transform.position = new Vector3(1062f, -727f, 771f);
        planet.transform.localScale = Vector3.one * 476f;
        var planetRenderer = planet.GetComponent<MeshRenderer>();
        planetRenderer.sharedMaterial = LitRock("Mat_Final_Planet", new Color(0.30f, 0.26f, 0.48f), new Vector2(5f, 3f), 0.15f);
        planetRenderer.shadowCastingMode = ShadowCastingMode.Off;

        // 행성의 대기: 조금 큰 구에 윤곽만 그림. 별 쪽 가장자리가 밝아 공처럼 둥글게 읽힘
        Vector3 starDirection = new Vector3(0.750f, -0.375f, 0.545f).normalized;
        Vector3 planetDirection = planet.transform.position.normalized;
        Vector3 sunSide = (starDirection - planetDirection * Vector3.Dot(starDirection, planetDirection)).normalized;
        var air = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        air.name = "Planet_Atmosphere";
        Object.DestroyImmediate(air.GetComponent<Collider>());
        air.transform.SetParent(backdrop.transform);
        air.transform.position = planet.transform.position;
        air.transform.localScale = planet.transform.localScale * 1.04f;
        var matAir = ShaderMat("Mat_Final_Atmosphere", "Final/Atmosphere");
        matAir.SetVector("_SunDir", sunSide);
        air.GetComponent<MeshRenderer>().sharedMaterial = matAir;
        air.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // 아주 먼 곳의 큰 소행성 무리: 공간이 넓어 보이게
        if (asteroidPrefab != null)
        {
            PlacePrefab(asteroidPrefab, backdrop.transform, new Vector3(-520f, 120f, 380f), new Vector3(8f, 70f, 5f), 60f);
            PlacePrefab(asteroidPrefab, backdrop.transform, new Vector3(480f, 200f, 520f), new Vector3(-10f, 160f, 8f), 75f);
            PlacePrefab(asteroidPrefab, backdrop.transform, new Vector3(620f, -150f, -260f), new Vector3(6f, 250f, -8f), 70f);
            PlacePrefab(asteroidPrefab, backdrop.transform, new Vector3(-380f, -220f, -480f), new Vector3(10f, 20f, 8f), 55f);
            PlacePrefab(asteroidPrefab, backdrop.transform, new Vector3(-100f, 330f, -420f), new Vector3(8f, 110f, 0f), 50f);
        }

        // 떠 있는 고대의 고리들 (GateRingMesh를 다른 값으로 다시 씀). 크기와 움직임이 제각각
        BackRing("Ring_Planet", backdrop.transform, planet.transform.position, 300f, 345f, 0f, 6f, 48, new Vector3(68f, 20f, 0f), 2f, matRing);
        // 섬 전체를 두르는 거대한 고리
        BackRing("Ring_Colossal", backdrop.transform, new Vector3(150f, -140f, 260f), 640f, 672f, 10f, 16f, 64, new Vector3(52f, 30f, 0f), 1.2f, matRing);
        // 같은 자리에서 서로 다른 축으로 구르는 세 겹 (자이로스코프처럼 겹쳐 보임)
        Vector3 gyro = new Vector3(-290f, 70f, 210f);
        BackRing("Ring_Gyro_A", backdrop.transform, gyro, 82f, 92f, 6f, 9f, 36, new Vector3(10f, 30f, 0f), 2f, matRing).tumble = new Vector3(9f, 0f, 0f);
        BackRing("Ring_Gyro_B", backdrop.transform, gyro, 64f, 72f, 5f, 8f, 30, new Vector3(60f, 0f, 20f), -3f, matRing).tumble = new Vector3(0f, 13f, 0f);
        BackRing("Ring_Gyro_C", backdrop.transform, gyro, 46f, 53f, 4f, 7f, 24, new Vector3(0f, 80f, 45f), 4f, matRing).tumble = new Vector3(11f, 7f, 0f);
        // 제자리에서 구르는 고리
        BackRing("Ring_Roll", backdrop.transform, new Vector3(260f, -40f, -150f), 34f, 40f, 3f, 5f, 24, new Vector3(0f, 40f, 0f), 6f, matRing).tumble = new Vector3(22f, 0f, 0f);
        // 별빛: 스카이박스의 밝은 별 자리(행성 뒤)에 빛무리와 빛살을 더함
        Vector3 starDir = starDirection;
        var star = GameObject.CreatePrimitive(PrimitiveType.Quad);
        star.name = "StarGlow";
        Object.DestroyImmediate(star.GetComponent<Collider>());
        star.transform.SetParent(backdrop.transform);
        star.transform.position = starDir * 1700f;
        star.transform.rotation = Quaternion.LookRotation(starDir);
        star.transform.localScale = Vector3.one * 1100f;
        var starRenderer = star.GetComponent<MeshRenderer>();
        starRenderer.sharedMaterial = ShaderMat("Mat_Final_StarGlow", "Final/StarGlow");
        starRenderer.shadowCastingMode = ShadowCastingMode.Off;

        // ---------- 네온 보조 조명 ----------
        NeonLight("Neon_Magenta", new Vector3(-17f, 6f, 12f), new Color(0.4f, 0.35f, 1f), 220f, 42f);
        NeonLight("Neon_Cyan", new Vector3(17f, 5f, -14f), new Color(0.6f, 0.92f, 1f), 200f, 42f);
        NeonLight("Neon_Violet", new Vector3(-14f, 4f, -17f), new Color(0.5f, 0.3f, 1f), 170f, 38f);
        NeonLight("Neon_Start", StartIsland + Vector3.up * 4f, new Color(0.2f, 0.9f, 1f), 60f, 20f);
        NeonLight("Neon_Far", FarIsland + new Vector3(0f, 7f, 0f), new Color(0.78f, 0.4f, 1f), 100f, 44f);

        // ---------- [심화] 데칼 ----------
        // 자주섬에도 같은 룬 고리를 자줏빛으로
        var farRunes = New("FarRuneHologram", FarIsland + Vector3.up * 1.4f);
        var farRuneGL = farRunes.AddComponent<RuneHologramGL>();
        farRuneGL.glMaterial = matGL;
        farRuneGL.runeCount = 18;
        farRuneGL.ringRadius = 6.2f;
        farRuneGL.runeSize = 0.9f;
        farRuneGL.seed = 64;
        farRuneGL.spinSpeed = -8f;
        farRuneGL.idleColor = new Color(0.3f, 0.12f, 0.5f, 1f);
        farRuneGL.activeColor = new Color(1.5f, 0.5f, 2.4f, 1f);

        // 마법진은 제단을 중심에 둔 큰 원 하나(땅), 제단 윗면의 작은 원 하나, 각 섬의 도착 지점에 하나씩
        var runeTex = RuneCircleTexture(TexDir + "/Final_RuneCircle.png", new Color(0.35f, 1f, 1f, 1f));
        var matRuneFar = DecalMat("Mat_Final_Decal_Rune_Far", RuneCircleTexture(TexDir + "/Final_RuneCircle_Far.png", new Color(0.62f, 0.3f, 0.95f, 1f)));   // 자주섬: 가라앉힌 자줏빛
        var scorchTex = ScorchTexture(TexDir + "/Final_Scorch.png");
        var matRune = DecalMat("Mat_Final_Decal_Rune", runeTex);
        var matScorch = DecalMat("Mat_Final_Decal_Scorch", scorchTex);
        var decals = New("Decals", Vector3.zero);
        var d1 = Decal("Decal_RuneCircle_Ground", new Vector3(0f, 0.25f, 0f), new Vector3(44f, 44f, 0.6f), matRune, decals.transform);
        Decal("Decal_RuneCircle_Altar", new Vector3(0f, AltarTop + 0.3f, 0f), new Vector3(12f, 12f, 0.6f), matRune, decals.transform);
        // 뜨는 섬의 데칼은 섬 묶음(FloatIsland)에 같이 들어가도록 최상위에 둠
        Decal("Decal_RuneCircle_Start", StartIsland + Vector3.up * 0.3f, new Vector3(8f, 8f, 0.8f), matRune, null);
        Decal("Decal_RuneCircle_Far", FarIsland + Vector3.up * 0.3f, new Vector3(22f, 22f, 0.8f), matRuneFar, null);   // 본섬처럼 포털 아래 정중앙, 섬 크기에 맞춤
        Decal("Decal_Scorch_A", new Vector3(15f, 0.3f, 16f), new Vector3(11f, 11f, 1f), matScorch, decals.transform);
        Decal("Decal_Scorch_B", new Vector3(-19f, 0.3f, 6f), new Vector3(9f, 9f, 1f), matScorch, decals.transform);
        Label(d1.gameObject, "[기말] 심화: 데칼: 룬 문양", new Vector3(-15f, 0.6f, -12f));

        // ---------- 주변 섬과 소행성 길 ----------
        sRune = matRune;
        var west = new Vector3(-95f, 14f, 60f);
        var north = new Vector3(-10f, 34f, 150f);
        var east = new Vector3(95f, -10f, -30f);
        var southEast = new Vector3(125f, 8f, 60f);
        Outpost("WestIsland", west, 14f, 31, new Color(0.3f, 0.5f, 1f));
        Outpost("NorthIsland", north, 10f, 37, new Color(0.4f, 0.5f, 1f), new Color(0.6f, 0.75f, 1f), matCrystalIndigo, sRune);                    // 파랑에 자줏빛 살짝
        Outpost("EastIsland", east, 12f, 41, new Color(0.72f, 0.36f, 0.95f), new Color(0.8f, 0.52f, 0.95f), matCrystalViolet, matRuneFar);            // 옅은 자주섬
        Outpost("SouthEastIsland", southEast, 8f, 43, new Color(0.3f, 1f, 0.7f));
        var field = New("AsteroidField (ThirdParty)", Vector3.zero);
        var fieldRng = new System.Random(71);
        for (int i = 0; i < 110; i++)
        {
            Vector3 p = new Vector3(-170f + (float)fieldRng.NextDouble() * 350f, -22f - (float)fieldRng.NextDouble() * 70f, -100f + (float)fieldRng.NextDouble() * 320f);
            float size = 2f + (float)fieldRng.NextDouble() * (float)fieldRng.NextDouble() * 12f;    // 대부분 작고 가끔 큼
            Floating(Rock(p, new Vector3(size, size * (0.7f + (float)fieldRng.NextDouble() * 0.6f), size), field.transform, fieldRng, false), 0.6f);
        }

        Decorate("Island", Vector3.zero, 26f, 53, 0, 7, 0.55f, 0.7f, Cyan, 4);
        Decorate("StartIsland", StartIsland, 7f, 47, 3, 2, 0.45f, 0.85f, Cyan, 1);
        Decorate("FarIsland", FarIsland, 13f, 59, 0, 0, 0.6f, 0.85f, Rose, 0);
        // 자주섬은 폭포를 조금 더: 굵기와 길이가 다른 세 줄기 (섬 묶음에 같이 들어가도록 최상위에 둠)
        Waterfall("FarIsland_Fall_A", FarIsland, 13f, 0.6f, 2.4f, 0.7f, 0.85f, Rose, null);
        Waterfall("FarIsland_Fall_B", FarIsland, 13f, 2.7f, 1.3f, 0.5f, 0.6f, Rose, null);
        Waterfall("FarIsland_Fall_C", FarIsland, 13f, 4.5f, 3.2f, 0.8f, 1f, Rose, null);

        // 섬 사이를 잇는 길 (외부 에셋 메시): 좌우로 굽이치고 위아래로 출렁이며, 돌마다 조금씩 기울어 있음
        Link("Path_Start_Main", StartIsland, 7f, Vector3.zero, 26f, 5, 5f, 1f, 3);
        Link("Path_Main_Far", Vector3.zero, 26f, FarIsland, 13f, 20, 16f, 1.5f, 5);
        Link("Path_Main_West", Vector3.zero, 26f, west, 14f, 9, 8f, 1f, 9);
        Link("Path_West_North", west, 14f, north, 10f, 13, 10f, 1.5f, 13);
        Link("Path_North_Far", north, 10f, FarIsland, 13f, 8, 6f, 1f, 17);
        Link("Path_Main_East", Vector3.zero, 26f, east, 12f, 8, 7f, 1f, 19);
        Link("Path_East_SouthEast", east, 12f, southEast, 8f, 9, 8f, 1f, 21);
        Link("Path_SouthEast_Far", southEast, 8f, FarIsland, 13f, 10, 8f, 1.5f, 25);

        // ---------- [심화] 반사 ----------
        var probe = New("Reflection Probe", new Vector3(0f, 8f, 0f)).AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.EveryFrame;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
        probe.size = new Vector3(70f, 44f, 70f);
        probe.boxProjection = true;
        probe.resolution = 256;
        probe.hdr = true;
        Label(probe.gameObject, "[기말] 심화: 반사 또는 VFX: Reflection Probe 반사", new Vector3(9.8f, 1.5f, -2f));

        // ---------- [심화] 포스트프로세싱 ----------
        var global = New("Global Volume", Vector3.zero).AddComponent<Volume>();
        global.isGlobal = true;
        global.sharedProfile = GlobalProfile();
        Label(global.gameObject, "[기말] 심화: 포스트프로세싱: 색 보정, 비네트, 색수차", new Vector3(0f, 17.5f, 0f));

        var active = New("Active Volume", Vector3.zero).AddComponent<Volume>();
        active.isGlobal = true;
        active.priority = 1f;
        active.weight = 0f;
        active.sharedProfile = ActiveProfile();

        var warp = New("Warp Volume", Vector3.zero).AddComponent<Volume>();
        warp.isGlobal = true;
        warp.priority = 2f;
        warp.weight = 0f;
        warp.sharedProfile = WarpProfile();

        // ---------- [심화] VFX ----------
        VisualEffect vfx = null;
        var vfxAsset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(VfxPath);
        if (vfxAsset != null)
        {
            var vfxGo = New("GateEnergy_VFX", GateCenter, gate.transform);
            vfxGo.transform.localScale = Vector3.one * 1.9f;
            vfx = vfxGo.AddComponent<VisualEffect>();
            vfx.visualEffectAsset = vfxAsset;
            Label(vfxGo, "[기말] 심화: 반사 또는 VFX: 에너지 입자 VFX", new Vector3(-4.2f, 2.6f, 0f));
        }
        else Debug.LogWarning("[Final] " + VfxPath + " 없음 — Tools > Final > 2 Build VFX 를 먼저 실행한 뒤 다시 빌드");

        // ---------- 연출 ----------
        var director = gate.AddComponent<GateDirector>();
        director.ring = ring.transform;
        director.gateLight = gateLight;
        director.activeVolume = active;
        director.energyVfx = vfx;
        director.idleIntensity = 90f;
        director.activeIntensity = 330f;
        director.activeSpin = 55f;
        director.chargeParticles = charge;
        director.fieldShells = shells;

        // ---------- 먼 섬의 짝 게이트 ----------
        Vector3 farGateCenter = FarIsland + new Vector3(0f, 3.4f, 0f);
        var farGate = New("FarGate", farGateCenter);
        Ring("FarGateRing", farGate.transform, farGateCenter, 4.2f, 5.0f, 0.5f, 1.0f, 24, matRing);
        Portal("FarPortalSurface", farGate.transform, farGateCenter, 4.1f, matPortal);
        // 본섬 게이트와 짝이라는 것이 보이게, 같은 구성의 에너지 VFX를 자줏빛으로 링 크기에 맞춰 하나 더 둠
        var farVfxAsset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(Root + "/VFX/Final_GateEnergy_Far.vfx") ?? vfxAsset;   // 자줏빛. 없으면 본섬 것
        if (farVfxAsset != null)
        {
            var farVfxGo = New("FarGateEnergy_VFX", farGateCenter, farGate.transform);
            farVfxGo.transform.localScale = Vector3.one * 1.3f;
            director.twinVfx = farVfxGo.AddComponent<VisualEffect>();
            director.twinVfx.visualEffectAsset = farVfxAsset;
        }
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f + 45f) * Mathf.Deg2Rad;
            float size = 4f + (float)rng.NextDouble() * 3.5f;
            var c = Crystal("FarCrystal_" + i, FarIsland + new Vector3(Mathf.Cos(a) * 8.2f, size * 0.28f, Mathf.Sin(a) * 8.2f), matCrystalAmber, rng, size);
            c.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 12f - 6f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 12f - 6f);
            c.transform.SetParent(farGate.transform, true);
        }

        // 먼 섬은 자줏빛 섬: 본섬의 파랑·분홍과 이어지는 색으로 수정, 폭포, 빛 먼지를 맞추고, 섬 둘레에서만 옅게 섞이는 색 보정(Local Volume)
        var spire = Crystal("FarSpire", FarIsland + new Vector3(-5.5f, 3f, 6.5f), matCrystalAmber, rng, 10f);
        spire.transform.SetParent(farGate.transform, true);
        var farZone = New("Far Volume", FarIsland + Vector3.up * 8f);
        var farBox = farZone.AddComponent<BoxCollider>();
        farBox.isTrigger = true;
        farBox.size = new Vector3(110f, 70f, 110f);
        var farVolume = farZone.AddComponent<Volume>();
        farVolume.isGlobal = false;
        farVolume.blendDistance = 30f;
        farVolume.priority = 0.5f;
        farVolume.sharedProfile = FarProfile();

        // 워프: 두 게이트를 서로의 목적지로 연결. 도착 지점은 각 게이트 앞(-Z 쪽), 게이트를 등지고 섬
        var mainExit = New("ExitPoint", new Vector3(0f, AltarTop + 0.2f, -4.6f), gate.transform);
        mainExit.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        var farExit = New("ExitPoint", FarIsland + new Vector3(0f, 0.3f, -6f), farGate.transform);
        farExit.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        var mainWarp = gate.AddComponent<WarpGate>();
        var farWarp = farGate.AddComponent<WarpGate>();
        mainWarp.destination = farWarp; mainWarp.exitPoint = mainExit.transform; mainWarp.radius = 5.7f; mainWarp.warpVolume = warp;
        farWarp.destination = mainWarp; farWarp.exitPoint = farExit.transform; farWarp.radius = 4.0f; farWarp.warpVolume = warp;

        // ---------- [기말] ⑥ 카메라 경로 ----------
        var path = New("CameraPath", Vector3.zero);
        var container = path.AddComponent<SplineContainer>();
        var knots = new[]
        {
            new Vector3(-70f, 22f, -95f),     // 0  전경
            new Vector3(-55f, 9f, -62f),      // 1  시작 섬 옆
            new Vector3(-30f, 6f, -38f),      // 2  시작 섬 길 위
            new Vector3(-13f, 4.6f, -22f),    // 3  본섬 낮게
            new Vector3(7f, 4.8f, -21f),          // 4  게이트 가동
            new Vector3(24f, 9f, -12f),       // 5  둘레를 돌며 자기장을 지켜봄
            new Vector3(27f, 19f, 9f),
            new Vector3(5f, 15f, -24f),       // 7  게이트 정면: 여기 와야 자기장이 터짐
            new Vector3(-2f, 10.5f, -26.5f),  // 8  섬 끄트머리: 7~8 사이에서 섬 아래를 훑어보고, 여기부터 진행 방향을 봄
            new Vector3(0f, 6.6f, -14f),
            new Vector3(0f, 6.6f, 6f),        // 10 본섬 게이트 통과 (이 앞에서 워프가 시작되어 11~12로 건너뜀)
            new Vector3(80f, 29.4f, 158f),    // 11 먼 섬 게이트 뒤
            new Vector3(80f, 29.4f, 145.5f),  // 12 먼 섬 게이트에서 나옴: 여기서 멈춰 뒤를 돌아봄
            new Vector3(82f, 31f, 128f),
            new Vector3(96f, 37f, 112f),      // 먼 섬을 돌아감
            new Vector3(118f, 42f, 140f),
            new Vector3(108f, 44f, 172f),
            new Vector3(70f, 48f, 188f),
            new Vector3(20f, 52f, 176f),      // 북쪽 섬 위
            new Vector3(-50f, 42f, 122f),     // 19 여기부터 다시 게이트를 봄
            new Vector3(-112f, 36f, 82f),     // 서쪽 섬 옆
            new Vector3(-124f, 32f, 0f),
            new Vector3(-104f, 28f, -60f),
        };
        var spline = container.Spline;
        spline.Clear();
        foreach (var k in knots) spline.Add(new BezierKnot((float3)k), TangentMode.AutoSmooth);
        spline.Closed = true;
        // 먼 섬 게이트 뒤의 매듭(11)은 접선을 링의 축(Z)에 맞춰, 경로가 포털의 정중앙을 곧게 지나가게 함
        spline.SetTangentMode(11, TangentMode.Broken);
        var behindFarGate = spline[11];
        behindFarGate.Rotation = quaternion.identity;
        behindFarGate.TangentIn = new float3(0f, 0f, 5f);
        behindFarGate.TangentOut = new float3(0f, 0f, -5f);
        spline[11] = behindFarGate;
        spline.SetTangentMode(12, TangentMode.Broken);   // 12도 들어오는 쪽을 축에 맞춰 11~12 사이가 곧은 선이 되게
        var farExitKnot = spline[12];
        farExitKnot.Rotation = quaternion.identity;
        farExitKnot.TangentIn = new float3(0f, 0f, 3f);
        farExitKnot.TangentOut = new float3(0.6f, 0.5f, -5f);
        spline[12] = farExitKnot;
        Label(path, "[기말] ⑥ 카메라 경로: Spline 카메라", knots[8]);

        var camGo = New("Main Camera", knots[0]);
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 58f;
        cam.farClipPlane = 2500f;
        cam.allowHDR = true;
        camGo.AddComponent<AudioListener>();
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camGo.transform.LookAt(GateCenter);

        var rider = camGo.AddComponent<SplineCameraRider>();
        rider.path = container;
        rider.lookTarget = gate.transform;
        rider.director = director;
        rider.duration = 105f;                                     // 멈춤과 느린 구간을 합쳐 한 바퀴 약 1분 50초
        camGo.AddComponent<LabelTimer>();                          // 이름표는 앞 30초만
        rider.triggerAt = NearestT(container, knots[4]);
        rider.flyStart = NearestT(container, knots[8]);
        rider.flyEnd = NearestT(container, knots[19]);
        rider.warp = mainWarp;
        rider.burstAt = NearestT(container, knots[7]) - 0.02f;   // 정면 위쪽에 다다를 즈음
        rider.farTarget = farGate.transform;
        rider.farLookEnd = NearestT(container, knots[17]);
        rider.warpAt = NearestT(container, new Vector3(0f, 6.6f, -9f));   // 워프 효과가 시작되는 곳
        rider.jumpAt = NearestT(container, new Vector3(0f, 6.6f, -0.5f)); // 링 평면에 닿는 순간 건너뜀
        rider.sideTarget = new Vector3(-290f, 70f, 210f);          // 세 겹 고리 (Ring_Gyro)
        rider.sideStart = NearestT(container, knots[19]) - 0.02f;   // 북쪽 섬을 지나 서쪽으로 가는 길, 고리가 오른쪽에 보이는 구간
        rider.sideEnd = NearestT(container, knots[19]) + 0.02f;
        rider.sideFactor = 0.55f;                                  // 약 8초
        rider.glanceStart = NearestT(container, knots[7]) + 0.002f;
        rider.glanceEnd = NearestT(container, knots[8]);
        rider.glanceFrom = new Vector3(-16f, -3f, -40f);
        rider.glanceTo = new Vector3(12f, -3f, -40f);
        rider.slowFrom = rider.burstAt;
        rider.slowTo = rider.jumpAt;
        rider.slowFactor = 0.35f;
        rider.warpTo = NearestT(container, farGateCenter);        // 먼 섬 포털의 정중앙으로 나옴
        rider.farLookStart = NearestT(container, knots[12]) - 0.003f;   // 포털에서 곧장 나와, 멈출 즈음 돌아봄
        rider.pauseAt = NearestT(container, knots[12]);           // 조금 미끄러지다 멈춤
        rider.pauseSeconds = 4.5f;                                // 워프 빛이 걷히는 시간 포함

        // ---------- 걷기 모드 (Tab) ----------
        var spawn = New("PlayerSpawn", StartIsland + Vector3.up * 1.2f);
        spawn.transform.LookAt(new Vector3(0f, spawn.transform.position.y, 0f));
        var player = New("Player", spawn.transform.position);
        var controller = player.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.4f;
        controller.center = new Vector3(0f, 0.9f, 0f);
        controller.stepOffset = 0.55f;
        controller.slopeLimit = 55f;
        var walker = player.AddComponent<AstroWalker>();
        walker.cam = cam;
        walker.rider = rider;
        walker.spawn = spawn.transform;

        // 워프 터널: 카메라를 감싼 구. 워프하는 동안만 켜짐
        var tunnel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        tunnel.name = "WarpTunnel";
        Object.DestroyImmediate(tunnel.GetComponent<Collider>());
        tunnel.transform.SetParent(camGo.transform, false);
        tunnel.transform.localScale = Vector3.one * 4f;
        var tunnelRenderer = tunnel.GetComponent<MeshRenderer>();
        tunnelRenderer.sharedMaterial = ShaderMat("Mat_Final_WarpTunnel", "Final/WarpTunnel");
        tunnelRenderer.shadowCastingMode = ShadowCastingMode.Off;
        tunnelRenderer.enabled = false;
        mainWarp.tunnel = tunnelRenderer;
        farWarp.tunnel = tunnelRenderer;
        var sparks = Particles("WarpSparks", camGo.transform.position, camGo.transform, true, 380f, 0, 0.4f, 0.9f, 5f, 16f, 0.05f, 0.22f, new Color(0.75f, 0.95f, 1f), 0.5f, 1f, 0f, false);   // 늘이지 않은 둥근 불꽃
        sparks.transform.localPosition = new Vector3(0f, 0f, 5f);
        sparks.transform.localRotation = Quaternion.identity;
        var sparksMain = sparks.main;
        sparksMain.simulationSpace = ParticleSystemSimulationSpace.Local;   // 카메라가 순간 이동해도 따라오게
        sparksMain.useUnscaledTime = true;                                  // 워프 중 느려진 시간과 무관하게
        var sparksEmission = sparks.emission;
        sparksEmission.enabled = false;
        mainWarp.sparks = sparks;
        farWarp.sparks = sparks;

        FloatIsland(scene, "StartIsland", StartIsland, 7f);
        FloatIsland(scene, "FarIsland", FarIsland, 13f);
        FloatIsland(scene, "WestIsland", west, 14f);
        FloatIsland(scene, "NorthIsland", north, 10f);
        FloatIsland(scene, "EastIsland", east, 12f);
        FloatIsland(scene, "SouthEastIsland", southEast, 8f);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Final] scene built: trigger {rider.triggerAt:F2}, fly {rider.flyStart:F2}~{rider.flyEnd:F2}, far exit off-center {Vector3.Distance(container.EvaluatePosition(rider.warpTo), farGateCenter):F2}");
    }

    // ---------- 오브젝트 도우미 ----------

    static GameObject New(string name, Vector3 position, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        if (parent != null) go.transform.SetParent(parent, true);
        return go;
    }

    static void Label(GameObject go, string text, Vector3 offset)
    {
        var label = go.AddComponent<FinalLabel>();
        var so = new SerializedObject(label);
        so.FindProperty("label").stringValue = text;
        so.FindProperty("offset").vector3Value = offset;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject Ring(string name, Transform parent, Vector3 position, float inner, float outer, float tooth, float depth, int segments, Material mat)
    {
        var go = New(name, position, parent);
        var mesh = go.AddComponent<GateRingMesh>();
        mesh.segments = segments;
        mesh.innerRadius = inner;
        mesh.outerRadius = outer;
        mesh.toothHeight = tooth;
        mesh.depth = depth;
        mesh.Build();
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // 원경의 고리: 기울여 놓고 제 축 둘레로 천천히 돌림. 구르기와 공전은 돌려받은 SlowSpin에 따로 넣음
    static SlowSpin BackRing(string name, Transform parent, Vector3 position, float inner, float outer, float tooth, float depth, int segments, Vector3 euler, float spin, Material mat)
    {
        var go = Ring(name, parent, position, inner, outer, tooth, depth, segments, mat);
        go.transform.rotation = Quaternion.Euler(euler);
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var mover = go.AddComponent<SlowSpin>();
        mover.speed = spin;
        return mover;
    }

    static GameObject Portal(string name, Transform parent, Vector3 position, float radius, Material mat)
    {
        var go = New(name, position, parent);
        go.AddComponent<PortalSurfaceMesh>().radius = radius;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static GameObject Crystal(string name, Vector3 position, Material mat, System.Random rng, float size)
    {
        var go = New(name, position);
        var mesh = go.AddComponent<CrystalShardMesh>();
        mesh.sides = 5 + rng.Next(0, 3);
        mesh.radius = 0.22f + (float)rng.NextDouble() * 0.12f;
        mesh.bodyHeight = 0.6f + (float)rng.NextDouble() * 0.5f;
        mesh.topTip = 0.4f + (float)rng.NextDouble() * 0.4f;
        mesh.skew = new Vector2((float)rng.NextDouble() * 0.16f - 0.08f, (float)rng.NextDouble() * 0.16f - 0.08f);
        mesh.Build();
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        go.transform.localScale = Vector3.one * size;
        return go;
    }

    // 섬: 평평한 윗면(원기둥) + 가장자리와 아랫면을 두른 외부 에셋 소행성
    static void Island(string name, Vector3 center, float radius, Material ground, int seed)
    {
        var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        top.name = name;
        top.transform.position = center + Vector3.down * 0.6f;
        top.transform.localScale = new Vector3(radius * 2f, 0.6f, radius * 2f);
        top.GetComponent<MeshRenderer>().sharedMaterial = ground;
        Object.DestroyImmediate(top.GetComponent<Collider>());       // 원기둥 기본 충돌체는 캡슐이라 바닥으로 못 씀
        top.AddComponent<MeshCollider>();

        var rocks = New(name + "_Rocks (ThirdParty)", center);
        var rng = new System.Random(seed);
        float k = radius / 15f;
        int rim = Mathf.RoundToInt(26 * Mathf.Sqrt(k)) + 4;
        for (int i = 0; i < rim; i++)
        {
            float a = Mathf.PI * 2f * i / rim + (float)rng.NextDouble() * 0.15f;
            float r = radius * 0.985f + (float)rng.NextDouble() * 1.2f * k;
            float size = (4.5f + (float)rng.NextDouble() * 3.5f) * Mathf.Sqrt(k);
            Rock(center + new Vector3(Mathf.Cos(a) * r, -0.45f * size - (float)rng.NextDouble() * 0.8f, Mathf.Sin(a) * r),
                 new Vector3(size, size * (0.7f + (float)rng.NextDouble() * 0.5f), size), rocks.transform, rng, false);
        }
        for (int i = 0; i < 9; i++)
        {
            float a = Mathf.PI * 2f * i / 9f;
            float r = i == 0 ? 0f : radius * (0.45f + (float)rng.NextDouble() * 0.2f);
            float size = (11f + (float)rng.NextDouble() * 6f) * k;
            Rock(center + new Vector3(Mathf.Cos(a) * r, -0.5f * size - (float)rng.NextDouble() * 2f, Mathf.Sin(a) * r),
                 new Vector3(size, size, size), rocks.transform, rng, false);
        }

        // 아랫면을 더 채움: 아래로 갈수록 좁아지는 세 층 (거꾸로 선 봉우리 모양)
        for (int layer = 1; layer <= 3; layer++)
        {
            int count = 8 - layer * 2;
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.PI * 2f * i / count + (float)rng.NextDouble();
                float r = radius * (0.45f - layer * 0.12f) * (0.4f + (float)rng.NextDouble() * 0.6f);
                float size = (12f - layer * 2.5f + (float)rng.NextDouble() * 3f) * k;
                Rock(center + new Vector3(Mathf.Cos(a) * r, -(8f + layer * 7f + (float)rng.NextDouble() * 2f) * k, Mathf.Sin(a) * r),
                     new Vector3(size, size * (1f + (float)rng.NextDouble() * 0.4f), size), rocks.transform, rng, false);
            }
        }

        // 섬 아래와 둘레에 떨어져 나와 떠다니는 돌
        for (int i = 0; i < 14; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = radius * (0.3f + (float)rng.NextDouble() * 1.3f);
            float size = (1.5f + (float)rng.NextDouble() * 4f) * Mathf.Sqrt(k);
            Floating(Rock(center + new Vector3(Mathf.Cos(a) * r, -(6f + (float)rng.NextDouble() * 34f) * k, Mathf.Sin(a) * r),
                          new Vector3(size, size * (0.7f + (float)rng.NextDouble() * 0.6f), size), rocks.transform, rng, false), 0.5f);
        }
    }

    // 섬 하나를 통째로 위아래로 흔듦: 섬 둘레에 놓인 최상위 오브젝트(땅, 돌, 소품, 조명, 데칼, 게이트)를 한 묶음 아래로 옮김
    // 길의 돌은 묶음이 원점에 있어 걸리지 않고, 카메라와 플레이어는 이름으로 뺌
    static void FloatIsland(UnityEngine.SceneManagement.Scene scene, string name, Vector3 center, float radius)
    {
        var group = New(name + "_Float", center);
        foreach (var go in scene.GetRootGameObjects())
        {
            if (go == group || go.name == "Main Camera" || go.name == "Player" || go.name == "PlayerSpawn") continue;
            Vector3 d = go.transform.position - center;
            if (new Vector2(d.x, d.z).magnitude < radius * 1.25f && Mathf.Abs(d.y) < 25f) go.transform.SetParent(group.transform, true);
        }
        var drift = group.AddComponent<Drift>();
        drift.amplitude = 0.35f;
        drift.speed = 0.3f;
        drift.axes = Vector3.up;
    }

    // 제자리에서 아주 조금씩 흔들리게 함
    static void Floating(GameObject rock, float amplitude)
    {
        if (rock == null) return;
        var drift = rock.AddComponent<Drift>();
        drift.amplitude = amplitude;
        drift.speed = 0.25f + Mathf.Abs(rock.transform.position.x * 0.37f % 0.3f);
    }

    // a에서 b까지 count개의 밟는 돌을 놓음. swing = 좌우로 굽이치는 폭, waves = 굽이 횟수
    static void StonePath(string name, Vector3 a, Vector3 b, int count, float swing, float waves, int seed)
    {
        var root = New(name + " (ThirdParty)", Vector3.zero);
        var rng = new System.Random(seed);
        Vector3 flat = b - a; flat.y = 0f;
        Vector3 side = Vector3.Cross(Vector3.up, flat.normalized);
        for (int i = 1; i <= count; i++)
        {
            float t = i / (count + 1f);
            // 양 끝(섬에 닿는 곳)에서는 굽이가 0이 되도록 sin(t·π)를 곱함
            Vector3 p = Vector3.Lerp(a, b, t)
                      + side * (Mathf.Sin(t * Mathf.PI * 2f * waves) * swing * Mathf.Sin(t * Mathf.PI))
                      + Vector3.up * (Mathf.Sin(t * Mathf.PI * 2f * waves * 1.7f) * 1.5f);
            float width = 6f + (float)rng.NextDouble() * 4f;
            // 납작하지 않게 두께를 폭의 0.6~0.9배로 하고, 윗면이 길의 높이에 오도록 내림
            var stone = Rock(p, new Vector3(width, width * (0.6f + (float)rng.NextDouble() * 0.3f), width), root.transform, rng, true);
            if (stone != null)
            {
                stone.transform.position += Vector3.up * (p.y - stone.GetComponent<MeshRenderer>().bounds.max.y);
                Glow(stone);
                Floating(stone, 0.1f);
            }

            // 길 주변에 흩어진 작은 돌 (밟지 않는 장식)
            for (int j = 0; j < 2; j++)
            {
                float sign = rng.Next(2) == 0 ? -1f : 1f;
                Vector3 offset = side * (sign * (7f + (float)rng.NextDouble() * 9f)) + Vector3.up * ((float)rng.NextDouble() * 14f - 7f);
                Floating(Rock(p + offset, Vector3.one * (1f + (float)rng.NextDouble() * 3f), root.transform, rng, false), 0.45f);
            }
        }
    }

    static GameObject Rock(Vector3 position, Vector3 scale, Transform parent, System.Random rng, bool walkable)
    {
        if (asteroidSources.Length == 0) return null;
        var src = asteroidSources[rng.Next(asteroidSources.Length)];
        var go = New(src.name, position, parent);
        go.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = src.GetComponent<MeshRenderer>().sharedMaterials;
        // 밟는 돌은 조금만 기울여 윗면이 거의 평평하게 남게 함
        go.transform.rotation = walkable ? Quaternion.Euler(rng.Next(-7, 8), rng.Next(360), rng.Next(-7, 8)) : Quaternion.Euler(rng.Next(360), rng.Next(360), rng.Next(360));
        go.transform.localScale = scale;
        if (walkable) go.AddComponent<MeshCollider>().sharedMesh = src.sharedMesh;
        return go;
    }

    static void PlacePrefab(GameObject prefab, Transform parent, Vector3 position, Vector3 euler, float scale)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(euler);
        go.transform.localScale = Vector3.one * scale;
        foreach (var l in go.GetComponentsInChildren<Light>()) l.enabled = false;
        foreach (var p in go.GetComponentsInChildren<ReflectionProbe>()) p.enabled = false;
    }

    // 두 섬의 가장자리끼리 길로 이음
    static void Link(string name, Vector3 centerA, float radiusA, Vector3 centerB, float radiusB, int count, float swing, float waves, int seed)
    {
        Vector3 dir = centerB - centerA; dir.y = 0f; dir.Normalize();
        StonePath(name, centerA + dir * radiusA, centerB - dir * radiusB, count, swing, waves, seed);
    }

    // 밟으면 켜지는 빛과 룬: 돌 윗면 바로 위에 점광원과 아래로 투영하는 데칼을 달아 둠 (StepStone이 켜고 끔)
    static void Glow(GameObject stone)
    {
        Bounds b = stone.GetComponent<MeshRenderer>().bounds;
        float size = Mathf.Min(b.size.x, b.size.z) * 0.7f;
        var step = stone.AddComponent<StepStone>();
        var light = New("Glow", new Vector3(b.center.x, b.max.y + 1.2f, b.center.z), stone.transform.parent).AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.3f, 0.95f, 1f);
        light.range = size * 2f + 4f;
        light.shadows = LightShadows.None;
        light.enabled = false;
        step.glowLight = light;
        step.rune = Decal("Rune", new Vector3(b.center.x, b.max.y + 0.6f, b.center.z), new Vector3(size, size, 2.5f), sRune, stone.transform.parent);
        step.rune.enabled = false;
    }

    // 작은 섬 하나: 땅 + 소품 + 조명 + 룬 데칼
    // accent = 폭포와 빛 먼지 색, crystal = 수정 재질 (null이면 기본 파랑과 창백한 색을 번갈아), rune = 바닥 문양
    static void Outpost(string name, Vector3 center, float radius, int seed, Color lightColor, Color? accent = null, Material crystal = null, Material rune = null)
    {
        Island(name, center, radius, sGround, seed);
        Decorate(name, center, radius, seed + 1, Mathf.RoundToInt(radius * 0.5f), Mathf.RoundToInt(radius * 0.3f), 0.4f, 0.85f, accent ?? Cyan, new[] { 3, 0, 2, 1 }[sSideFall++ % 4], crystal);   // 섬마다 폭포 모양이 다름
        NeonLight(name + "_Light", center + Vector3.up * 5f, lightColor, radius * 12f, radius * 2.6f);
        Decal(name + "_Rune", center + Vector3.up * 0.3f, new Vector3(radius * 1.1f, radius * 1.1f, 0.8f), rune ?? sRune, null);
    }

    // 섬 위의 소품: 수정, 부러진 기둥, 가장자리에서 흘러내리는 빛, 떠다니는 빛 먼지
    // inner, outer = 소품을 놓는 고리의 안팎 반지름 (섬 반지름에 대한 비율)
    static int sSideFall;   // 주변 섬에 폭포 모양을 차례로 나눠 주는 번호

    // fallStyle: 0 = 폭포 없음, 1 = 가는 줄기 몇 개, 2 = 넓은 장막(둘레의 일부), 3 = 섬을 한 바퀴 두른 장막, 4 = 장막 하나와 줄기 몇 개
    static void Decorate(string name, Vector3 center, float radius, int seed, int crystals, int ruins, float inner, float outer, Color accent, int fallStyle, Material crystal = null)
    {
        var root = New(name + "_Props", center);
        var rng = new System.Random(seed);
        for (int i = 0; i < crystals; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = radius * Mathf.Lerp(inner, outer, (float)rng.NextDouble());
            float size = 2f + (float)rng.NextDouble() * 4f;
            var c = Crystal(name + "_Crystal_" + i, center + new Vector3(Mathf.Cos(a) * r, size * 0.28f, Mathf.Sin(a) * r), crystal != null ? crystal : i % 2 == 0 ? sCrystal : sCrystalTeal, rng, size);
            c.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 30f - 15f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 30f - 15f);
            c.transform.SetParent(root.transform, true);
        }
        for (int i = 0; i < ruins; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = radius * Mathf.Lerp(inner, outer, (float)rng.NextDouble());
            var ruin = Ruin(name + "_Ruin_" + i, center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), 3f + (float)rng.NextDouble() * 6f, rng);
            ruin.transform.SetParent(root.transform, true);
        }
        // 폭포: 섬마다 개수, 세기, 너비, 길이를 따로 뽑고 줄기마다 그 둘레에서 조금씩 달라짐
        int falls = fallStyle == 1 ? 1 + rng.Next(0, 3) : fallStyle == 4 ? 2 + rng.Next(0, 2) : 0;
        float islandStrength = (float)rng.NextDouble();
        float islandWidth = Mathf.Lerp(0.5f, 4.5f, (float)rng.NextDouble() * (float)rng.NextDouble());
        float islandLength = (float)rng.NextDouble();
        for (int i = 0; i < falls; i++)
        {
            float a = (i + (float)rng.NextDouble() * 0.8f) / falls * Mathf.PI * 2f;
            float width = islandWidth * (0.5f + (float)rng.NextDouble());
            float strength = Mathf.Clamp01(islandStrength + (float)rng.NextDouble() * 0.5f - 0.25f);
            float length = Mathf.Clamp01(islandLength + (float)rng.NextDouble() * 0.4f - 0.2f);
            Waterfall(name + "_Fall_" + i, center, radius, a, width, strength, length, accent, root.transform);
        }
        if (fallStyle >= 2)
        {
            float arc = fallStyle == 3 ? 360f : Mathf.Lerp(50f, 150f, (float)rng.NextDouble());
            WaterfallArc(name + "_Curtain", center, radius, (float)rng.NextDouble() * 360f, arc, Mathf.Lerp(0.25f, 0.6f, islandStrength), Mathf.Lerp(0.4f, 1f, islandLength), accent, root.transform);
        }
        Particles(name + "_Motes", center + Vector3.up * 3f, root.transform, true, radius * 1.2f, 0, 5f, 9f, 0.1f, 0.5f, 0.05f, 0.14f, Color.Lerp(accent, Color.white, 0.4f), radius, 1f, -0.01f, false);
    }

    // 빛의 폭포: 섬 옆구리(윗면 바로 아래, 가장자리 밖)에 놓은 긴 상자에서 바깥으로 밀려 나온 입자가 중력으로 가늘게 떨어짐
    // strength(0~1) = 입자 수와 밝기, length(0~1) = 떨어지는 길이(수명과 중력). 폭이 넓을수록 입자도 그만큼 많이 냄
    static void Waterfall(string name, Vector3 center, float radius, float angle, float width, float strength, float length, Color color, Transform parent)
    {
        Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Vector3 lip = center + outward * (radius * 1.05f) + Vector3.down * 0.8f;   // 윗면보다 낮은 섬 옆구리에서 나옴: 위에서는 안 보임
        float rate = Mathf.Lerp(14f, 45f, strength) * Mathf.Max(width, 0.6f);
        var ps = Particles(name, lip, parent, true, rate, 0, Mathf.Lerp(2.2f, 5f, length), Mathf.Lerp(3.2f, 7.5f, length), 0.8f, Mathf.Lerp(1.3f, 2.2f, strength),
                           0.07f, Mathf.Lerp(0.14f, 0.26f, strength), color, 1f, 1f, Mathf.Lerp(0.6f, 1.3f, length), true);
        ps.transform.rotation = Quaternion.LookRotation(outward);   // 상자의 앞(Z)이 섬 바깥을 향하게
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(width, 0.15f, 0.4f);
        ps.GetComponent<ParticleSystemRenderer>().lengthScale = Mathf.Lerp(1.8f, 3.2f, length);
        NeonLight(name + "_Light", lip + outward + Vector3.down * 2f, color, Mathf.Lerp(3f, 11f, strength), width * 2f + 3f);
    }

    // 빛의 장막: 섬 둘레를 따라 arc도만큼 이어진 폭포. 원 모양의 테두리에서 입자가 바깥으로 밀려 나와 떨어짐
    static void WaterfallArc(string name, Vector3 center, float radius, float startDegrees, float arc, float strength, float length, Color color, Transform parent)
    {
        float rim = radius * 1.05f;
        float rate = Mathf.Min(Mathf.Lerp(8f, 22f, strength) * rim * arc * Mathf.Deg2Rad, 700f);
        var ps = Particles(name, center + Vector3.down * 0.8f, parent, true, rate, 0, Mathf.Lerp(2.2f, 5f, length), Mathf.Lerp(3.2f, 7.5f, length), 0.8f, Mathf.Lerp(1.3f, 2.2f, strength),
                           0.07f, Mathf.Lerp(0.14f, 0.24f, strength), color, 1f, 1f, Mathf.Lerp(0.6f, 1.3f, length), true);
        ps.transform.rotation = Quaternion.Euler(0f, -startDegrees, 0f) * Quaternion.Euler(90f, 0f, 0f);   // 원을 눕히고 시작 각도만큼 돌림
        var main = ps.main;
        main.maxParticles = 5000;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = rim;
        shape.radiusThickness = 0f;
        shape.arc = arc;
        ps.GetComponent<ParticleSystemRenderer>().lengthScale = Mathf.Lerp(1.8f, 3.2f, length);
        int lights = Mathf.CeilToInt(arc / 90f);
        for (int i = 0; i < lights; i++)
        {
            float a = (startDegrees + arc * (i + 0.5f) / lights) * Mathf.Deg2Rad;
            NeonLight(name + "_Light_" + i, center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (rim + 1f) + Vector3.down * 2f, color, Mathf.Lerp(3f, 8f, strength), 9f);
        }
    }

    // 입자 (Shuriken): 구 모양에서 나옴. speed가 음수면 중심 쪽으로 움직임. shell 0 = 구의 껍질에서만, 1 = 구 전체에서
    static ParticleSystem Particles(string name, Vector3 position, Transform parent, bool loop, float rate, int burst,
        float lifeMin, float lifeMax, float speedMin, float speedMax, float sizeMin, float sizeMax, Color color,
        float radius, float shell, float gravity, bool stretch)
    {
        var go = New(name, position, parent);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = loop;
        main.playOnAwake = loop;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 2000;

        var emission = ps.emission;
        emission.rateOverTime = rate;
        if (burst > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        shape.radiusThickness = shell;

        // 나타났다가 서서히 사라지게
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sParticle;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        if (stretch)
        {
            renderer.renderMode = ParticleSystemRenderMode.Stretch;   // 움직이는 방향으로 길게
            renderer.velocityScale = 0.12f;
            renderer.lengthScale = 2f;
        }
        return ps;
    }

    static void NeonLight(string name, Vector3 position, Color color, float intensity, float range)
    {
        var l = New(name, position).AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    static DecalProjector Decal(string name, Vector3 position, Vector3 size, Material mat, Transform parent)
    {
        var go = New(name, position, parent);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);    // 아래로 투영
        var d = go.AddComponent<DecalProjector>();
        d.material = mat;
        d.size = size;
        d.pivot = new Vector3(0f, 0f, size.z * 0.5f);
        return d;
    }

    static float NearestT(SplineContainer container, Vector3 point)
    {
        float best = 0f, bestDist = float.MaxValue;
        for (int i = 0; i <= 1000; i++)
        {
            float t = i / 1000f;
            float d = Vector3.Distance(container.EvaluatePosition(t), point);
            if (d < bestDist) { bestDist = d; best = t; }
        }
        return best;
    }

    // ---------- ProBuilder ----------

    // Cube에서 윗면을 세 번 밀어내고(Extrude), 밀어낸 면의 정점을 옮겨 가늘어졌다 벌어지는 기둥으로
    static ProBuilderMesh Pylon(string name, Vector3 position, float scale, Material body, Material glow)
    {
        var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(2.0f, 1.4f, 2.4f));
        pb.gameObject.name = name;

        var top = FacesFacing(pb, Vector3.up);
        pb.Extrude(top, ExtrudeMethod.FaceNormal, 3.9f);                                  // 몸통
        Move(pb, top, p => new Vector3(p.x * 0.55f, p.y, p.z * 0.6f));                    // 위로 갈수록 가늘게
        pb.Extrude(top, ExtrudeMethod.FaceNormal, 0.5f);                                  // 목
        Move(pb, top, p => new Vector3(p.x * 1.5f + 0.35f, p.y, p.z * 1.35f));            // 링 쪽으로 벌어짐
        pb.Extrude(top, ExtrudeMethod.FaceNormal, 1.9f);                                  // 머리
        Move(pb, top, p => new Vector3(p.x * 0.7f + 0.55f, p.y, p.z * 0.75f));            // 링을 향해 기울어진 끝
        Finish(pb);

        // 링을 바라보는 면(+X 쪽)만 빛나는 재질
        var inner = pb.faces.Where(f => PBMath.Normal(pb, f).x > 0.6f && Centroid(pb, f).y > 0.2f).ToList();
        pb.SetMaterial(pb.faces.Except(inner).ToList(), body);
        pb.SetMaterial(inner, glow);
        Finish(pb);

        pb.transform.localScale = Vector3.one * scale;
        pb.transform.position = position + Vector3.up * 0.7f * scale;
        pb.gameObject.AddComponent<MeshCollider>();
        return pb;
    }

    // Cube에서 윗면을 밀어내고 앞쪽 정점을 낮춰 비스듬한 조작판으로
    static ProBuilderMesh Console(string name, Vector3 position, Material body, Material glow)
    {
        var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(1.6f, 0.5f, 0.7f));
        pb.gameObject.name = name;
        var top = FacesFacing(pb, Vector3.up);
        pb.Extrude(top, ExtrudeMethod.FaceNormal, 0.45f);
        Move(pb, top, p => new Vector3(p.x * 1.15f, p.y + (p.z > 0f ? 0.25f : -0.15f), p.z * 1.2f));
        Finish(pb);
        pb.SetMaterial(pb.faces.Except(top).ToList(), body);
        pb.SetMaterial(top, glow);
        Finish(pb);
        pb.transform.localScale = Vector3.one * 1.5f;
        pb.transform.position = position + Vector3.up * 0.25f * 1.5f;
        pb.gameObject.AddComponent<MeshCollider>();
        return pb;
    }

    // 부러진 기둥: Cube에서 윗면을 두 번 밀어내고, 끝 면의 정점을 비스듬히 옮겨 부러진 단면으로
    static ProBuilderMesh Ruin(string name, Vector3 position, float height, System.Random rng)
    {
        var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(1.6f, 1f, 1.6f));
        pb.gameObject.name = name;
        var top = FacesFacing(pb, Vector3.up);
        pb.Extrude(top, ExtrudeMethod.FaceNormal, height * 0.6f);
        Move(pb, top, p => new Vector3(p.x * 0.8f, p.y, p.z * 0.8f));
        pb.Extrude(top, ExtrudeMethod.FaceNormal, height * 0.4f);
        float slant = 0.5f + (float)rng.NextDouble();
        Move(pb, top, p => new Vector3(p.x * 0.9f, p.y + p.x * slant, p.z * 0.9f));
        Finish(pb);
        pb.SetMaterial(pb.faces, sPylon);
        Finish(pb);
        pb.transform.position = position + Vector3.up * 0.5f;
        pb.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 16f - 8f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 16f - 8f);
        pb.gameObject.AddComponent<MeshCollider>();
        return pb;
    }

    static void Finish(ProBuilderMesh pb) { pb.ToMesh(); pb.Refresh(); }

    static List<Face> FacesFacing(ProBuilderMesh pb, Vector3 dir) =>
        pb.faces.Where(f => Vector3.Dot(PBMath.Normal(pb, f), dir) > 0.9f).ToList();

    static Vector3 Centroid(ProBuilderMesh pb, Face f)
    {
        var s = Vector3.zero;
        foreach (var i in f.distinctIndexes) s += pb.positions[i];
        return s / f.distinctIndexes.Count;
    }

    static void Move(ProBuilderMesh pb, IEnumerable<Face> faces, System.Func<Vector3, Vector3> f)
    {
        var p = pb.positions.ToArray();
        foreach (var i in pb.GetCoincidentVertices(faces.SelectMany(x => x.distinctIndexes)).Distinct()) p[i] = f(p[i]);
        pb.positions = p;
        Finish(pb);
    }

    // ---------- 재질 ----------

    static Material Asset(string name, Shader shader)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != shader) m.shader = shader;
        return m;
    }

    static Material ShaderMat(string name, string shaderName)
    {
        var shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogError("[Final] 셰이더 없음: " + shaderName); shader = Shader.Find("Universal Render Pipeline/Unlit"); }
        var m = Asset(name, shader);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void RockMaps(Material m)
    {
        var normalImporter = AssetImporter.GetAtPath(RockNormal) as TextureImporter;
        if (normalImporter != null && normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
        }
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RockNormal));
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RockAo));
        m.SetFloat("_OcclusionStrength", 1f);
        m.EnableKeyword("_OCCLUSIONMAP");
    }

    static Material LitRock(string name, Color tint, Vector2 tiling, float smoothness)
    {
        var m = Asset(name, Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", tint);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RockAlbedo));
        RockMaps(m);
        m.SetFloat("_BumpScale", 1.2f);
        m.SetTextureScale("_BaseMap", tiling);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // 기둥 재질: 코드로 그린 패널 무늬(Base Map)와 회로 무늬(Emission Map) + 돌 텍스처의 Normal, Occlusion으로 낡은 금속 느낌
    static Material PanelMetal(string name)
    {
        PanelTextures(TexDir + "/Final_Panel_Albedo.png", TexDir + "/Final_Panel_Emission.png", out var albedo, out var emission);
        var m = Asset(name, Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BaseMap", albedo);
        m.SetTextureScale("_BaseMap", new Vector2(0.22f, 0.22f));
        RockMaps(m);
        m.SetFloat("_BumpScale", 0.8f);
        m.SetFloat("_Metallic", 0.85f);
        m.SetFloat("_Smoothness", 0.68f);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetTexture("_EmissionMap", emission);
        m.SetColor("_EmissionColor", new Color(0.08f, 0.85f, 1.1f));
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material LitMetal(string name, Color color, float metallic, float smoothness, Color emission)
    {
        var m = Asset(name, Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", emission);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material DecalMat(string name, Texture2D tex)
    {
        var m = Asset(name, Shader.Find("Shader Graphs/Decal"));
        m.SetTexture("Base_Map", tex);
        m.SetFloat("Normal_Blend", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------- 코드로 그린 텍스처 ----------

    // 패널: 사각 판을 이어 붙인 무늬(이음매는 어둡게, 모서리에 리벳) + 판 위를 지나는 회로 선(발광)
    static void PanelTextures(string albedoPath, string emissionPath, out Texture2D albedo, out Texture2D emission)
    {
        const int size = 512, cell = 64;
        var a = new Color[size * size];
        var e = new Color[size * size];
        var rng = new System.Random(11);
        var shade = new float[8, 8];
        for (int j = 0; j < 8; j++) for (int i = 0; i < 8; i++) shade[i, j] = 0.75f + (float)rng.NextDouble() * 0.5f;

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int lx = x % cell, ly = y % cell;
                bool seam = lx < 2 || ly < 2;
                bool rivet = (lx - 8) * (lx - 8) + (ly - 8) * (ly - 8) < 7;
                float v = shade[x / cell, y / cell] * (seam ? 0.35f : 1f) * (rivet ? 1.5f : 1f);
                a[y * size + x] = new Color(0.20f * v, 0.23f * v, 0.31f * v, 1f);
                e[y * size + x] = Color.black;
            }

        // 회로 선: 칸의 가운데에서 출발해 가로와 세로로 번갈아 몇 칸씩 이어지는 선
        for (int n = 0; n < 9; n++)
        {
            int x = rng.Next(0, 8) * cell + cell / 2, y = rng.Next(0, 8) * cell + cell / 2;
            for (int seg = 0; seg < 3; seg++)
            {
                bool horizontal = (n + seg) % 2 == 0;
                int length = rng.Next(1, 4) * cell;
                int dir = rng.Next(0, 2) == 0 ? 1 : -1;
                for (int s = 0; s <= length; s++)
                    for (int w = -1; w <= 1; w++)
                    {
                        int qx = Wrap(horizontal ? x + s * dir : x + w, size);
                        int qy = Wrap(horizontal ? y + w : y + s * dir, size);
                        float value = w == 0 ? 1f : 0.45f;
                        if (e[qy * size + qx].r < value) e[qy * size + qx] = new Color(value, value, value, 1f);
                    }
                if (horizontal) x += length * dir; else y += length * dir;
            }
        }
        albedo = SaveTexture(albedoPath, a, size, false);
        emission = SaveTexture(emissionPath, e, size, false);
    }

    static int Wrap(int v, int size) => ((v % size) + size) % size;

    // 룬 문양: 동심원 세 줄 + 바퀴살 + 안쪽 다각형. 투명 배경에 청록색 선
    static Texture2D RuneCircleTexture(string path, Color line)
    {
        const int size = 1024;
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / size * 2f - Vector2.one;
                float r = p.magnitude, a = Mathf.Atan2(p.y, p.x);
                float v = 0f;
                v = Mathf.Max(v, Ring(r, 0.93f, 0.008f));
                v = Mathf.Max(v, Ring(r, 0.80f, 0.004f));
                v = Mathf.Max(v, Ring(r, 0.42f, 0.006f));
                // 바깥 두 원 사이의 눈금 32개
                float spoke = Mathf.Abs(Mathf.Repeat(a / (Mathf.PI * 2f) * 32f, 1f) - 0.5f);
                if (r > 0.80f && r < 0.93f) v = Mathf.Max(v, 1f - Smooth(0.03f, 0.07f, spoke));
                // 가운데에서 뻗는 살 8개
                float ray = Mathf.Abs(Mathf.Repeat(a / (Mathf.PI * 2f) * 8f + 0.5f, 1f) - 0.5f);
                if (r > 0.1f && r < 0.42f) v = Mathf.Max(v, 1f - Smooth(0.006f, 0.02f, ray * r * 4f));
                px[y * size + x] = new Color(line.r, line.g, line.b, v * 0.9f);
            }
        return SaveTexture(path, px, size, true);
    }

    // 그을음: 가운데가 진하고 가장자리로 갈수록 불규칙하게 옅어지는 어두운 얼룩
    static Texture2D ScorchTexture(string path)
    {
        const int size = 256;
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / size * 2f - Vector2.one;
                float r = p.magnitude, a = Mathf.Atan2(p.y, p.x);
                float edge = 0.7f + 0.12f * Mathf.Sin(a * 7f) + 0.08f * Mathf.Sin(a * 13f + 1.3f);
                float noise = Mathf.PerlinNoise(x * 0.06f, y * 0.06f);
                float alpha = (1f - Smooth(edge * 0.35f, edge, r)) * (0.55f + 0.45f * noise);
                px[y * size + x] = new Color(0.02f, 0.02f, 0.05f, alpha * 0.85f);
            }
        return SaveTexture(path, px, size, true);
    }

    // 수정의 결: 보로노이 칸마다 다른 밝기(R, 깎인 면)와 칸의 경계선(G, 균열). 칸 번호를 되감아 가장자리가 이어지게 함
    static Texture2D CrystalVeinTexture(string path)
    {
        const int size = 256, cells = 6;
        var rng = new System.Random(5);
        var points = new Vector2[cells, cells];
        var shade = new float[cells, cells];
        for (int j = 0; j < cells; j++)
            for (int i = 0; i < cells; i++)
            {
                points[i, j] = new Vector2(i + (float)rng.NextDouble(), j + (float)rng.NextDouble());
                shade[i, j] = (float)rng.NextDouble();
            }

        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / size * cells;
                int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y);
                float nearest = 99f, second = 99f, value = 0f;   // 가장 가까운 점과 두 번째로 가까운 점까지의 거리
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int ix = cx + di, iy = cy + dj;
                        int wx = Wrap(ix, cells), wy = Wrap(iy, cells);
                        float d = Vector2.Distance(p, points[wx, wy] + new Vector2(ix - wx, iy - wy));
                        if (d < nearest) { second = nearest; nearest = d; value = shade[wx, wy]; }
                        else if (d < second) second = d;
                    }
                float crack = 1f - Smooth(0.02f, 0.12f, second - nearest);   // 두 거리가 비슷한 곳이 칸의 경계
                px[y * size + x] = new Color(value, crack, 0f, 1f);
            }
        return SaveTexture(path, px, size, false);
    }

    // GLSL의 smoothstep과 같은 함수 (Mathf.SmoothStep은 인자 뜻이 다름)
    static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    static float Ring(float r, float radius, float width) => 1f - Smooth(width, width * 2.2f, Mathf.Abs(r - radius));

    static Texture2D SaveTexture(string path, Color[] px, int size, bool decal)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = decal;
        importer.wrapMode = decal ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- 포스트프로세싱 ----------

    static VolumeProfile GlobalProfile()
    {
        var p = Profile(Root + "/Final_Profile.asset");
        var bloom = Get<Bloom>(p);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(1.1f);
        bloom.scatter.Override(0.72f);
        Get<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
        var color = Get<ColorAdjustments>(p);
        color.postExposure.Override(0.35f);
        color.contrast.Override(14f);
        color.saturation.Override(6f);
        var vignette = Get<Vignette>(p);
        vignette.intensity.Override(0.28f);
        vignette.smoothness.Override(0.45f);
        var split = Get<SplitToning>(p);
        split.shadows.Override(new Color(0.26f, 0.33f, 0.66f));
        split.highlights.Override(new Color(0.82f, 0.92f, 1f));
        split.balance.Override(-10f);
        Get<ChromaticAberration>(p).intensity.Override(0.05f);
        var grain = Get<FilmGrain>(p);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.22f);
        grain.response.Override(0.8f);
        var dof = Get<DepthOfField>(p);                       // 먼 곳만 흐리게
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(150f);
        dof.gaussianEnd.Override(420f);
        dof.gaussianMaxRadius.Override(1f);
        Save(p);
        return p;
    }

    // 게이트가 가동될 때만 섞이는 효과: GateDirector가 Volume의 weight를 0~1로 바꿈
    static VolumeProfile ActiveProfile()
    {
        var p = Profile(Root + "/Final_ActiveProfile.asset");
        var bloom = Get<Bloom>(p);
        bloom.intensity.Override(1.45f);
        bloom.scatter.Override(0.8f);
        Get<ChromaticAberration>(p).intensity.Override(0.2f);
        Get<LensDistortion>(p).intensity.Override(-0.15f);
        var color = Get<ColorAdjustments>(p);
        color.postExposure.Override(0.1f);
        color.contrast.Override(20f);
        color.saturation.Override(32f);
        Get<Vignette>(p).intensity.Override(0.36f);
        Save(p);
        return p;
    }

    // 워프하는 순간에만 섞이는 효과: WarpGate가 weight를 바꿈
    static VolumeProfile WarpProfile()
    {
        var p = Profile(Root + "/Final_WarpProfile.asset");
        var lens = Get<LensDistortion>(p);
        lens.intensity.Override(-0.75f);
        lens.scale.Override(1.15f);
        Get<ChromaticAberration>(p).intensity.Override(1f);
        var bloom = Get<Bloom>(p);
        bloom.intensity.Override(2f);
        bloom.scatter.Override(0.9f);
        var color = Get<ColorAdjustments>(p);
        color.postExposure.Override(0.5f);
        color.saturation.Override(45f);
        color.colorFilter.Override(new Color(0.75f, 0.9f, 1f));
        Get<Vignette>(p).intensity.Override(0.5f);
        Save(p);
        return p;
    }

    // 먼 섬 둘레에서만 섞이는 효과: 청보라에서 자줏빛 쪽으로 조금만
    static VolumeProfile FarProfile()
    {
        var p = Profile(Root + "/Final_FarProfile.asset");
        var color = Get<ColorAdjustments>(p);
        color.colorFilter.Override(new Color(1.03f, 0.93f, 1.08f));
        color.saturation.Override(8f);
        color.postExposure.Override(0.2f);
        Get<WhiteBalance>(p).temperature.Override(0f);
        var split = Get<SplitToning>(p);
        split.shadows.Override(new Color(0.54f, 0.42f, 0.62f));
        split.highlights.Override(new Color(0.9f, 0.82f, 1f));
        Save(p);
        return p;
    }

    static VolumeProfile Profile(string path)
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p != null) return p;
        p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);
        return p;
    }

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
}
