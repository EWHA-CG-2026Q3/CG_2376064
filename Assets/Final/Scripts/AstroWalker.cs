using UnityEngine;
using UnityEngine.InputSystem;

// 걷기 모드: Tab으로 시네마틱 카메라와 1인칭 걷기를 오감
// 저중력 점프: 중력이 약해 높이 오래 뜨고, 착지하면 속도의 일부가 위로 되돌아와 통통 튐
// 점프 꼭대기 근처에서는 시간이 느려짐(Time.timeScale)
// 대시: Shift를 누르면 움직이던 방향(없으면 정면)으로 짧게 돌진. 땅에서도 공중에서도 됨
[RequireComponent(typeof(CharacterController))]
public class AstroWalker : MonoBehaviour
{
    public static bool Walking { get; private set; }
    public static AstroWalker Instance { get; private set; }

    public Camera cam;
    public SplineCameraRider rider;                  // 걷는 동안 꺼 두는 스플라인 카메라
    public Transform spawn;
    public float moveSpeed = 8f;
    public float gravity = -6f;                      // 지구(-9.8)보다 약한 중력
    public float jumpSpeed = 7.5f;
    [Range(0f, 0.9f)] public float bounce = 0.5f;    // 착지 속도 가운데 위로 되돌아오는 비율
    public float minBounceSpeed = 3f;                // 이보다 느린 착지는 튀지 않음
    [Range(0.1f, 1f)] public float apexTimeScale = 0.45f;   // 꼭대기에서의 시간 배율
    public float apexWindow = 1.8f;                  // 세로 속도가 이 값보다 작으면 꼭대기로 봄
    public float eyeHeight = 1.6f;
    public float lookSensitivity = 0.12f;
    public float baseFov = 62f;
    public float fovKick;                            // WarpGate가 워프 중에 더하는 시야각
    public float dashSpeed = 26f;                    // 대시를 시작하는 순간의 속도
    public float dashSeconds = 0.35f;                // 그 속도가 0까지 줄어드는 시간
    public float dashCooldown = 0.9f;

    CharacterController controller;
    Vector3 velocity;
    float yaw, pitch;
    float squash, squashVelocity;                    // 착지 충격으로 눈높이가 눌렸다 돌아오는 스프링
    Vector3 lastSafe;
    float safeTimer;
    float cinematicFov;
    Vector3 dash;                                    // 대시로 더해지는 수평 속도
    float dashReadyAt;

    void Awake()
    {
        Instance = this;
        Walking = false;
        controller = GetComponent<CharacterController>();
    }

    void OnDisable() { Time.timeScale = 1f; Walking = false; }

    void Update()
    {
        if (Keyboard.current == null) return;
        if (Keyboard.current.tabKey.wasPressedThisFrame) SetWalking(!Walking);
        if (!Walking) return;

        float dt = Time.deltaTime, unscaled = Time.unscaledDeltaTime;

        // 시선: 마우스 이동량 (시간 배율과 무관하게)
        if (Mouse.current != null)
        {
            Vector2 look = Mouse.current.delta.ReadValue() * lookSensitivity;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
        }

        // 이동: 바라보는 방향 기준 WASD
        float x = (Keyboard.current.dKey.isPressed ? 1f : 0f) - (Keyboard.current.aKey.isPressed ? 1f : 0f);
        float z = (Keyboard.current.wKey.isPressed ? 1f : 0f) - (Keyboard.current.sKey.isPressed ? 1f : 0f);
        Vector3 move = Quaternion.Euler(0f, yaw, 0f) * new Vector3(x, 0f, z).normalized * moveSpeed;

        if (controller.isGrounded)
        {
            if (velocity.y < 0f)
            {
                float impact = -velocity.y;
                if (impact > minBounceSpeed)
                {
                    velocity.y = impact * bounce;            // 통통: 떨어진 속도의 일부로 다시 튀어 오름
                    squashVelocity -= impact * 0.5f;         // 눈높이가 눌림
                }
                else velocity.y = -1f;                       // 바닥에 붙여 둠
            }
            if (Keyboard.current.spaceKey.wasPressedThisFrame) velocity.y = jumpSpeed;

            safeTimer += dt;
            if (safeTimer > 0.5f) { lastSafe = transform.position; safeTimer = 0f; }
        }
        velocity.y += gravity * dt;

        // 대시: 누른 순간 속도를 더하고, 그 속도가 dashSeconds에 걸쳐 0으로 줄어듦
        if (Keyboard.current.leftShiftKey.wasPressedThisFrame && Time.time >= dashReadyAt)
        {
            Vector3 direction = move.sqrMagnitude > 0.01f ? move.normalized : Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            dash = direction * dashSpeed;
            dashReadyAt = Time.time + dashCooldown;
            velocity.y = Mathf.Max(velocity.y, 1.5f);         // 떨어지던 중이면 살짝 띄워 줌
        }
        dash = Vector3.MoveTowards(dash, Vector3.zero, dashSpeed / dashSeconds * dt);

        // 꼭대기 근처(세로 속도가 거의 0)에서 시간을 늦춤
        bool atApex = !controller.isGrounded && Mathf.Abs(velocity.y) < apexWindow;
        if (!WarpGate.Warping)
            Time.timeScale = Mathf.MoveTowards(Time.timeScale, atApex ? apexTimeScale : 1f, unscaled * 2.5f);

        controller.Move((move + dash + Vector3.up * velocity.y) * dt);

        // 눈높이 스프링: 힘 = -강성 × 변위 - 감쇠 × 속도
        squashVelocity += (-90f * squash - 9f * squashVelocity) * unscaled;
        squash = Mathf.Clamp(squash + squashVelocity * unscaled, -0.8f, 0.5f);

        if (transform.position.y < -45f) Teleport(lastSafe + Vector3.up * 2f, yaw);   // 떨어지면 마지막으로 서 있던 곳으로
    }

    void LateUpdate()
    {
        if (!Walking || cam == null) return;
        cam.transform.position = transform.position + Vector3.up * (eyeHeight + squash)
                               + Random.insideUnitSphere * (GateDirector.Burst * 0.3f);   // 폭발 순간 흔들림
        cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        cam.fieldOfView = baseFov + fovKick + dash.magnitude * 0.4f;   // 대시 중에는 시야가 넓어짐
    }

    // 위에서 밟은 디딤돌을 켬
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y < 0.5f) return;
        var stone = hit.collider.GetComponent<StepStone>();
        if (stone != null) stone.Step();
    }

    void SetWalking(bool on)
    {
        Walking = on;
        if (rider != null) rider.enabled = !on;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !on;
        if (on)
        {
            cinematicFov = cam != null ? cam.fieldOfView : baseFov;
            if (spawn != null) Teleport(spawn.position, spawn.eulerAngles.y);
        }
        else
        {
            Time.timeScale = 1f;
            if (cam != null) cam.fieldOfView = cinematicFov;
        }
    }

    public void Teleport(Vector3 position, float newYaw)
    {
        controller.enabled = false;                          // 켜져 있으면 위치를 직접 바꿀 수 없음
        transform.position = position;
        controller.enabled = true;
        velocity = Vector3.zero;
        dash = Vector3.zero;
        yaw = newYaw;
        pitch = 0f;
        lastSafe = position;
    }
}
