using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

// 영상 앞부분의 채점 확인 구간: 시네마틱이 시작되기 전에 채점 대상을 하나씩 찾아가 이름표와 함께 보여 줌
// 대상마다 stopSeconds초씩 머물고, 그동안에는 그 대상의 이름표만 켜 둠 (이름표끼리 겹치지 않게)
// 포털 막과 입자는 게이트가 가동돼야 보이므로, activateAt번째 대상부터는 게이트를 켜 둠
// 다 돌고 나면 이름표와 게이트를 원래대로 돌려놓고 스플라인 카메라(SplineCameraRider)를 켜서 시네마틱을 시작함
// FinalLabel은 수업에서 받은 스크립트라 고치지 않고, 컴포넌트를 켜고 끄기만 함
// R 키: 확인 구간부터 다시. Tab 키(걷기 모드): 확인 구간을 그만둠
public class LabelTour : MonoBehaviour
{
    [System.Serializable]
    public struct Stop
    {
        public FinalLabel label;      // 이 구간에서 보여 줄 이름표
        public Vector3 eye;           // 카메라가 설 자리
        public Vector3 look;          // 바라볼 곳
        public bool follow;           // 켜면 look 대신 움직이는 대상(label의 위치)을 따라 봄
    }

    public Stop[] stops;
    public float stopSeconds = 2.2f;
    public float moveSeconds = 0.9f;  // 다음 대상으로 옮겨 가는 시간 (stopSeconds에 포함)
    public int activateAt = 3;        // 이 번호의 대상부터 게이트를 가동시킴
    public SplineCameraRider rider;

    FinalLabel[] all;
    bool running;
    float time;
    int index;
    Vector3 fromPosition;
    Quaternion fromRotation;

    void OnEnable()
    {
        all = FindObjectsByType<FinalLabel>(FindObjectsSortMode.None);
        Begin();
    }

    void Begin()
    {
        running = true;
        time = 0f;
        index = -1;
        ResetGate();
    }

    // 게이트를 바로 휴면 상태로 되돌림 (GateDirector는 켜질 때 Power, Open을 0으로 맞춤)
    void ResetGate()
    {
        if (rider == null || rider.director == null) return;
        rider.director.Active = false;
        rider.director.enabled = false;
        rider.director.enabled = true;
    }

    void ShowOnly(FinalLabel one)
    {
        foreach (FinalLabel label in all) if (label != null) label.enabled = one == null || label == one;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Begin();
        if (!running) return;
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            running = false;          // 걷기 모드로 넘어감: 스플라인 카메라는 AstroWalker가 다룸
            ShowOnly(null);
            return;
        }
        if (stops == null || stops.Length == 0 || time >= stops.Length * stopSeconds)
        {
            Finish();
            return;
        }
        if (rider != null) rider.enabled = false;

        int now = (int)(time / stopSeconds);
        if (now != index)
        {
            index = now;
            fromPosition = transform.position;
            fromRotation = transform.rotation;
            ShowOnly(stops[index].label);
            if (index == activateAt && rider != null && rider.director != null) rider.director.Active = true;
        }

        Stop stop = stops[index];
        Vector3 look = stop.follow && stop.label != null ? stop.label.transform.position : stop.look;
        Quaternion rotation = Quaternion.LookRotation(look - stop.eye, Vector3.up);
        // 첫 대상은 바로 그 자리에서 시작하고, 그 뒤로는 앞 대상에서 부드럽게 옮겨 감
        float k = index == 0 ? 1f : Mathf.SmoothStep(0f, 1f, (time - index * stopSeconds) / moveSeconds);
        transform.position = Vector3.Lerp(fromPosition, stop.eye, k);
        transform.rotation = Quaternion.Slerp(fromRotation, rotation, k);

        time += Time.deltaTime;
    }

    // 시네마틱 시작: 경로의 출발점에서 게이트를 바라보게 해 두고 스플라인 카메라에 넘김
    void Finish()
    {
        running = false;
        ShowOnly(null);
        ResetGate();
        if (rider == null) return;
        if (rider.path != null && rider.lookTarget != null)
        {
            rider.path.Evaluate(0f, out float3 position, out float3 tangent, out float3 up);
            transform.position = position;
            transform.rotation = Quaternion.LookRotation(rider.lookTarget.position - (Vector3)position, Vector3.up);
        }
        rider.enabled = true;
    }
}
