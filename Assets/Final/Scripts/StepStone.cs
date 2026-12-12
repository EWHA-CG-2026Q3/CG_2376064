using UnityEngine;
using UnityEngine.Rendering.Universal;

// 밟으면 켜지는 디딤돌: AstroWalker가 밟는 동안 Step()을 부르고, 떠나면 빛과 룬이 서서히 꺼짐
public class StepStone : MonoBehaviour
{
    public Light glowLight;
    public DecalProjector rune;
    public float holdSeconds = 3f;                   // 다 꺼지는 데 걸리는 시간
    public float intensity = 45f;

    float glow;

    void Start() { Apply(); enabled = false; }       // 밟히기 전에는 Update를 돌리지 않음

    public void Step() { glow = 1f; enabled = true; }

    void Update()
    {
        glow = Mathf.MoveTowards(glow, 0f, Time.deltaTime / holdSeconds);
        Apply();
        if (glow <= 0f) enabled = false;
    }

    void Apply()
    {
        bool on = glow > 0f;
        if (glowLight != null) { glowLight.enabled = on; glowLight.intensity = glow * glow * intensity; }
        if (rune != null) { rune.enabled = on; rune.fadeFactor = glow; }
    }
}
