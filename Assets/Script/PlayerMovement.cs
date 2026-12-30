using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class PlayerMovement : MonoBehaviour
{
    [SerializeField, Min(0f), Tooltip("기본 이동 속도 (m/s)")]
    private float runSpeed = 9f;
    [SerializeField, Min(0f), Tooltip("점프 높이 (m)")]
    private float jumpHeight = 1.5f;
    [SerializeField, Min(0.01f), Tooltip("아래로 작용하는 중력 가속도 (m/s²)")]
    private float gravity = 20f;

    private CharacterController controller;
    private float verticalSpeed;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    public void TeleportTo(Vector3 destination)
    {
        controller.enabled = false;
        transform.position = destination;
        verticalSpeed = 0f;
        controller.enabled = true;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Vector3 velocity = Vector3.zero;
        if (controller.isGrounded && verticalSpeed < 0f)
            verticalSpeed = 0f;

        if (keyboard != null && Application.isFocused)
        {
            float x = keyboard.dKey.ReadValue() - keyboard.aKey.ReadValue();
            float z = keyboard.wKey.ReadValue() - keyboard.sKey.ReadValue();
            Vector3 direction = (transform.right * x + transform.forward * z).normalized;
            velocity = direction * runSpeed;

            if (controller.isGrounded && keyboard.spaceKey.wasPressedThisFrame)
                verticalSpeed = Mathf.Sqrt(2f * gravity * jumpHeight);
        }

        float dt = Time.deltaTime;
        velocity.y = verticalSpeed - 0.5f * gravity * dt;
        verticalSpeed -= gravity * dt;
        CollisionFlags hits = controller.Move(velocity * dt);
        if ((hits & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
            verticalSpeed = 0f;
    }
}
