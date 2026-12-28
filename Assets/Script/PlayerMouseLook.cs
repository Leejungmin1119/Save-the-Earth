using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(100)]
public sealed class PlayerMouseLook : MonoBehaviour
{
    [SerializeField] private Transform view;
    [SerializeField, Min(0f)] private float sensitivity = 0.1f;

    private float pitch;

    private void OnEnable()
    {
        pitch = Mathf.DeltaAngle(0f, view.localEulerAngles.x);
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !Application.isFocused)
            return;

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (mouse.leftButton.wasPressedThisFrame)
                Cursor.lockState = CursorLockMode.Locked;
            return;
        }

        Vector2 delta = mouse.delta.ReadValue() * sensitivity;
        transform.Rotate(Vector3.up, delta.x, Space.World);
        pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
        view.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }
}
