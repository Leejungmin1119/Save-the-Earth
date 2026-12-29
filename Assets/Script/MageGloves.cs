using UnityEngine;
using UnityEngine.Rendering;

public sealed class MageGloves : MonoBehaviour
{
    [SerializeField] Transform left, right;
    Camera view;
    CharacterController motor;
    PlayerMouseLook look;
    PlayerTelekinesis grab;
    float stride, lift, gesture;

    void Awake()
    {
        view = GetComponentInParent<Camera>();
        motor = GetComponentInParent<CharacterController>();
        look = GetComponentInParent<PlayerMouseLook>();
        grab = GetComponentInParent<PlayerTelekinesis>();
        foreach (var part in GetComponentsInChildren<Renderer>())
        {
            part.enabled = true;
            part.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    void LateUpdate()
    {
        float speed = Vector3.ProjectOnPlane(motor.velocity, Vector3.up).magnitude;
        stride += Time.deltaTime * speed * 1.7f;
        float bob = Mathf.Sin(stride) * Mathf.Min(.012f, speed * .002f);
        lift = Mathf.MoveTowards(lift, grab.IsHolding ? 1 : 0, Time.unscaledDeltaTime * 6);
        gesture = Mathf.MoveTowards(gesture, look.enabled ? 0 : 1, Time.unscaledDeltaTime * 6);
        float spread = Mathf.Min(.38f, .22f * view.aspect);
        float y = -.305f + Mathf.Sin(Time.time * 2) * .004f;
        left.localPosition = new Vector3(-spread, y + bob + lift * .09f, .49f);
        right.localPosition = new Vector3(spread, y - bob + gesture * .07f, .49f);
        left.localRotation = Quaternion.Euler(-13 - lift * 18, 20, -42);
        right.localRotation = Quaternion.Euler(-13 - gesture * 18, -20, 42);
    }
}
