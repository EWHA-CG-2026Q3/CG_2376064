using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

// 이름표(FinalLabel)를 시작하고 seconds초 뒤에 자동으로 끔: 영상의 앞 30초(채점 확인 구간)에만 보이게
// FinalLabel은 수업에서 받은 스크립트라 고치지 않고, 모든 이름표가 함께 쓰는 켜짐 값(show)만 바꿈. L 키는 그대로 동작
// R 키(시네마틱 처음부터)를 누르면 다시 켜고 시간을 처음부터 잼
public class LabelTimer : MonoBehaviour
{
    public float seconds = 30f;

    static readonly FieldInfo Show = typeof(FinalLabel).GetField("show", BindingFlags.NonPublic | BindingFlags.Static);
    float startedAt;
    bool done;

    void OnEnable() { Restart(); }

    void Restart()
    {
        startedAt = Time.time;
        done = false;
        if (Show != null) Show.SetValue(null, true);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Restart();
        if (done || Time.time - startedAt < seconds) return;
        done = true;
        if (Show != null) Show.SetValue(null, false);
    }
}
