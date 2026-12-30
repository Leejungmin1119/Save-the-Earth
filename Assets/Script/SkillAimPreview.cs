using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// After mouse look, before either skill updates its cooldown.
[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public sealed class SkillAimPreview : MonoBehaviour
{
    enum Selection { None, BlackHole, Meteor, Teleport }
    Selection selected;
    BlackHoleSkill hole;
    FireMeteorSkill meteor;
    TeleportSkill teleport;
    PlayerMouseLook look;
    Health health;
    Transform marker;
    MeshFilter markerMesh;
    Mesh quad, sphere;
    Material material;
    int consumedFrame = -1;

    public bool ConsumesMouse => selected != Selection.None || consumedFrame == Time.frameCount;

    void Awake()
    {
        hole = GetComponent<BlackHoleSkill>();
        meteor = GetComponent<FireMeteorSkill>();
        teleport = GetComponent<TeleportSkill>();
        look = GetComponent<PlayerMouseLook>();
        health = GetComponent<Health>();
        marker = new GameObject("Skill Range Preview").transform;
        marker.gameObject.SetActive(false);
        markerMesh = marker.gameObject.AddComponent<MeshFilter>();
        quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        var renderer = marker.gameObject.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        material = new Material(Resources.Load<Shader>("SkillAimPreview"));
        renderer.sharedMaterial = material;
    }

    void Update()
    {
        var keys = Keyboard.current;
        if (!Application.isFocused || !look.isActiveAndEnabled || health.CurrentHealth <= 0 || keys == null)
        {
            Cancel();
            return;
        }
        if (keys.escapeKey.wasPressedThisFrame)
        {
            if (selected != Selection.None)
            {
                Cancel();
                Cursor.lockState = CursorLockMode.Locked;
            }
            return;
        }
        if ((keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) && hole.CanCast)
            selected = Selection.BlackHole;
        else if ((keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) && meteor.CanCast)
            selected = Selection.Meteor;
        else if ((keys.leftShiftKey.wasPressedThisFrame || keys.rightShiftKey.wasPressedThisFrame)
            && teleport && teleport.CanCast)
            selected = Selection.Teleport;
        if (selected == Selection.None) return;

        bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        markerMesh.sharedMesh = selected == Selection.BlackHole ? sphere : quad;
        if (selected == Selection.Teleport)
        {
            if (!teleport.CanCast)
            {
                Cancel();
                return;
            }
            bool valid = teleport.TryAim(out var destination, out var surface);
            marker.gameObject.SetActive(valid);
            if (!valid) return;
            marker.position = surface.point + surface.normal * .035f;
            marker.rotation = Quaternion.FromToRotation(Vector3.forward, surface.normal);
            marker.localScale = Vector3.one * (teleport.MarkerRadius * 2.08f);
            material.SetFloat("_Magic", 2);
            if (clicked)
            {
                teleport.CastAt(destination);
                Cancel();
            }
            return;
        }

        bool magic = selected == Selection.Meteor;
        if (!(magic ? meteor.CanCast : hole.CanCast))
        {
            Cancel();
            return;
        }
        Vector3 point = magic ? meteor.AimPoint() : hole.AimPoint();
        float radius = magic ? meteor.Radius : hole.Radius;
        if (clicked)
        {
            if (magic) meteor.CastAt(point);
            else hole.CastAt(point);
            Cancel();
            return;
        }

        if (!magic)
        {
            marker.position = point;
            marker.rotation = Quaternion.identity;
            marker.localScale = Vector3.one * (radius / sphere.bounds.extents.x);
            material.SetFloat("_Magic", -1);
            marker.gameObject.SetActive(true);
            return;
        }

        // Only the meteor warning follows the floor below its aim point.
        bool ground = Physics.Raycast(point + Vector3.up * .1f, Vector3.down, out var hit,
            radius + .1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        marker.position = ground ? hit.point + Vector3.up * .035f : point;
        marker.rotation = ground ? Quaternion.Euler(90, 0, 0) : Camera.main.transform.rotation;
        marker.localScale = Vector3.one * (radius * 2.08f);
        material.SetFloat("_Magic", 1);
        marker.gameObject.SetActive(true);
    }

    void Cancel()
    {
        if (selected == Selection.None) return;
        consumedFrame = Time.frameCount;
        selected = Selection.None;
        marker.gameObject.SetActive(false);
    }

    void OnDisable() => Cancel();

    void OnDestroy()
    {
        if (marker) Destroy(marker.gameObject);
        if (material) Destroy(material);
    }
}
