using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

[RequireComponent(typeof(PlayerMouseLook))]
[DefaultExecutionOrder(50)]
public sealed class PlayerTelekinesis : MonoBehaviour
{
    [SerializeField] Camera view;
    [SerializeField] Shader outlineShader;
    [Header("Targeting")]
    [SerializeField] Image aimDot;
    [SerializeField, Min(.1f), InspectorName("Max Grab Distance (m)"), Tooltip("카메라에서 대상 표면까지의 최대 거리")] float range = 15f;
    [SerializeField, Range(0f, 1f)] float availableAlpha = 1f;
    [SerializeField, Range(0f, 1f)] float unavailableAlpha = .3f;
    [Header("Hold")]
    [SerializeField, Min(0)] float liftHeight = 1.5f;
    [SerializeField, Min(1)] float followSpeed = 10f;
    [SerializeField, Min(.1f)] float maxFollowSpeed = 16f;
    [SerializeField] Color outlineColor = new(.05f, .55f, 1f);
    [Header("Throw")]
    [SerializeField, Min(1)] float minimumDragPixels = 30f;
    [SerializeField, Min(1), InspectorName("Max Throw Speed (m/s)")] float throwSpeed = 18f;
    [SerializeField, Min(1), Tooltip("최대 투척 속도에 도달하는 마우스 속도 (픽셀/초)")]
    float fullSpeedPixelsPerSecond = 1500f;
    [SerializeField, Range(.04f, .3f), Tooltip("놓기 직전 방향과 속도를 측정하는 시간 (초)")]
    float sampleWindow = .12f;

    PlayerMouseLook look;
    SkillAimPreview preview;
    Rigidbody held;
    public bool IsHolding => held;
    Material outlineMaterial;
    GameObject outline;
    readonly Queue<(double time, Vector2 position)> samples = new();
    Vector2 dragPosition;
    Vector3 heldLocalPosition;
    bool hadGravity;
    RigidbodyConstraints oldConstraints;

    void Awake()
    {
        look = GetComponent<PlayerMouseLook>();
        preview = GetComponent<SkillAimPreview>();
        outlineMaterial = new Material(outlineShader);
    }

    // Resolve the reticle and click together after mouse look has rotated the camera.
    void LateUpdate()
    {
        var mouse = Mouse.current;
        // The slash skill disables mouse look and releases the cursor while aiming.
        if (!look.isActiveAndEnabled || (preview && preview.ConsumesMouse) || !Application.isFocused || mouse == null ||
            Cursor.lockState != CursorLockMode.Locked)
        {
            Release(false);
            SetAimAlpha(unavailableAlpha);
            return;
        }

        if (outline && (!held || !held.gameObject.activeInHierarchy))
            Release(false);
        if (!held)
        {
            bool available = TryGetTarget(out var target, out var filter);
            SetAimAlpha(available ? availableAlpha : unavailableAlpha);
            if (available && mouse.leftButton.wasPressedThisFrame)
                Grab(target, filter);
        }
        else
        {
            SetAimAlpha(availableAlpha);
            RecordDrag(mouse.delta.ReadValue(), Time.unscaledTimeAsDouble);
        }

        if (held && !mouse.leftButton.isPressed)
            Release(mouse.leftButton.wasReleasedThisFrame);
    }

    void SetAimAlpha(float alpha)
    {
        if (aimDot) aimDot.canvasRenderer.SetAlpha(alpha);
    }

    bool TryGetTarget(out Collider target, out MeshFilter filter)
    {
        target = null;
        filter = null;
        if (!Physics.Raycast(view.transform.position, view.transform.forward, out var hit,
            range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        target = hit.collider;
        if (!target.TryGetComponent(out filter) || !filter.sharedMesh) return false;
        if (hit.rigidbody)
            return !hit.rigidbody.isKinematic && hit.rigidbody.transform == target.transform;
        return target is MeshCollider && target.TryGetComponent<SliceableBuilding>(out _);
    }

    void Grab(Collider target, MeshFilter filter)
    {
        var body = target.attachedRigidbody;
        if (!body)
        {
            // Leave static scenery alone. Only turn a sliceable target into a
            // dynamic body once it is actually picked up.
            ((MeshCollider)target).convex = true;
            body = target.gameObject.AddComponent<Rigidbody>();
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }
        held = body;
        if (!body.TryGetComponent<TelekineticObject>(out var affected))
            affected = body.gameObject.AddComponent<TelekineticObject>();
        affected.IsHeld = true;
        if (body.TryGetComponent<SoldierAttack>(out var soldier)) soldier.SetHeld(true);
        hadGravity = body.useGravity;
        oldConstraints = body.constraints;
        body.useGravity = false;
        body.angularVelocity = Vector3.zero;
        body.constraints |= RigidbodyConstraints.FreezeRotation;
        dragPosition = Vector2.zero;
        samples.Clear();
        samples.Enqueue((Time.unscaledTimeAsDouble, dragPosition));
        heldLocalPosition = view.transform.InverseTransformPoint(body.position);

        outline = new GameObject("Telekinesis Outline");
        outline.transform.SetParent(target.transform, false);
        if (target.TryGetComponent<NpcDamage>(out var npc) && npc.Appearance)
            filter = npc.Appearance;
        outline.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
        var visual = outline.AddComponent<MeshRenderer>();
        visual.shadowCastingMode = ShadowCastingMode.Off;
        visual.receiveShadows = false;
        outlineMaterial.SetColor("_Color", outlineColor);
        outlineMaterial.SetVector("_Center", filter.sharedMesh.bounds.center);
        visual.sharedMaterial = outlineMaterial;
    }

    void FixedUpdate()
    {
        if (!held) return;
        // Mouse look already moves the target while the button is held.
        Vector3 goal = view.transform.TransformPoint(heldLocalPosition) + Vector3.up * liftHeight;
        held.linearVelocity = Vector3.ClampMagnitude((goal - held.position) * followSpeed, maxFollowSpeed);
    }

    void RecordDrag(Vector2 delta, double now)
    {
        // Keep stationary frames too, so a pause clears the previous flick.
        dragPosition += delta;
        samples.Enqueue((now, dragPosition));
        while (samples.Count > 1 && now - samples.Peek().time > sampleWindow)
            samples.Dequeue();
    }

    Vector3 ThrowVelocity(double now)
    {
        var first = samples.Peek();
        float seconds = (float)(now - first.time);
        Vector2 motion = dragPosition - first.position;
        float pixels = motion.magnitude;
        if (seconds <= 0 || pixels < minimumDragPixels) return Vector3.zero;

        float speed = throwSpeed * Mathf.Clamp01(pixels / seconds / fullSpeedPixelsPerSecond);
        Vector3 direction = view.transform.right * motion.x + view.transform.up * motion.y;
        return direction.normalized * speed;
    }

    void Release(bool throwing)
    {
        if (outline)
        {
            outline.SetActive(false);
            Destroy(outline);
        }
        if (!held) return;
        if (held.TryGetComponent<TelekineticObject>(out var affected)) affected.IsHeld = false;
        if (held.TryGetComponent<SoldierAttack>(out var soldier)) soldier.SetHeld(false);
        held.useGravity = hadGravity;
        held.constraints = oldConstraints;
        held.linearVelocity = throwing ? ThrowVelocity(Time.unscaledTimeAsDouble) : Vector3.zero;
        if (affected)
            affected.SetThrower(held.linearVelocity.sqrMagnitude > 0f ? GetComponent<WantedLevel>() : null);
        held = null;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) Release(false);
    }

    void OnDisable()
    {
        Release(false);
        SetAimAlpha(unavailableAlpha);
    }
    void OnDestroy() => Destroy(outlineMaterial);
}
