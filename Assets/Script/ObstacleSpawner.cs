using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ObstacleSpawner : MonoBehaviour
{
    [SerializeField] Camera playerCamera;
    [SerializeField] SliceableBuilding[] buildings = new SliceableBuilding[0];
    float homeFov;
    [Header("Spawn area (viewport coordinates)")]
    [SerializeField, Range(0, 1)] float widthFraction = .64f;
    [SerializeField, Range(0, .5f)] float heightFraction = .22f;
    [SerializeField, Min(.05f)] float interval = 1.25f;
    [SerializeField, Min(.1f)] float speed = 4;
    [SerializeField, Min(.1f)] float cubeSize = 1;
    [SerializeField, Min(0)] float arrivalDistance = .65f;
    [SerializeField] Color smallMeteorTint = Color.white;
    [Header("Slice")]
    [SerializeField, Range(1, 99)] float breakPercent = 30f;
    [SerializeField, Min(1)] float minimumDragPixels = 5;
    [SerializeField, Min(0)] float separationSpeed = 2.5f;
    [SerializeField, Min(.1f)] float fragmentLifetime = 3;
    [Header("Final meteor")]
    [SerializeField, Min(0)] int cubesBeforeMeteor = 5;
    [SerializeField] LargeMeteor.Settings meteorSettings = new();

    int spawned;
    LargeMeteor meteor;
    GameObject clearCanvas;
    Vector3 cameraHome;
    float pullback;
    [Header("Wind Slash")]
    [SerializeField] SwordWave.Settings windSlash = new();
    [SerializeField] DragTrail.Settings dragTrail = new();
    [SerializeField] CombatEffects.Settings combatEffects = new();
    CombatEffects effects;
    DragTrail trail;
    [Header("Camera Shake (degrees)")]
    [SerializeField, Range(0, 5)] float cubeHitShake = .45f;
    [SerializeField, Range(0, 5)] float meteorHitShake = 1.1f;
    [SerializeField, Range(0, 8)] float meteorPassShake = 2.6f;
    [SerializeField, Min(.01f)] float hitDuration = .16f;
    Quaternion cameraRotation;
    Vector2 hitKick;
    float hitTimeLeft;
    bool cameraShaking;
    Material windMaterial;
    readonly List<SwordWave> waves = new();
    bool cleared;

    readonly List<CubeCut> flying = new();
    float remaining;
    Vector2 dragStart;
    bool dragging;

    void OnEnable()
    {
        if (!playerCamera) return;
        cameraHome = playerCamera.transform.localPosition;
        cameraRotation = playerCamera.transform.localRotation;
        homeFov = playerCamera.fieldOfView;
        effects = new CombatEffects(playerCamera, combatEffects);
    }

    void Update()
    {
        // Keep spawns and flight paths independent of the previous frame's shake.
        RestoreRotation();
        if (meteor != null || pullback > 0)
        {
            float duration = Mathf.Max(.01f, meteorSettings.cameraDuration);
            pullback = Mathf.MoveTowards(pullback, meteor != null ? 1 : 0, Time.deltaTime / duration);
            float retreat = Mathf.SmoothStep(0, 1, pullback) * meteorSettings.cameraDistance;
            Vector3 back = cameraRotation * Vector3.back;
            // Limit the dolly at street level and widen the framing for the rest.
            float clearance = playerCamera.transform.parent.TransformPoint(cameraHome).y - .45f;
            float travel = Mathf.Min(retreat, Mathf.Max(0, clearance) / Mathf.Max(.01f,-back.y));
            playerCamera.transform.localPosition = cameraHome + back * travel;
            playerCamera.fieldOfView = Mathf.Min(108, homeFov + (retreat - travel) * 4);
        }
        for (int i = 0; i < waves.Count;)
        {
            if (!waves[i].Advance(Time.deltaTime)) { i++; continue; }
            waves[i].Dispose();
            waves.RemoveAt(i);
        }
        trail?.Advance(Time.deltaTime);
        effects.Advance(Time.deltaTime, meteor);
        if (cleared) return;
        remaining -= Time.deltaTime;
        if (remaining <= 0 && meteor == null)
        {
            if (spawned < cubesBeforeMeteor)
            {
                Spawn();
                spawned++;
                remaining = interval;
            }
            else if (flying.Count == 0 && pullback == 0)
            {
                meteor = new LargeMeteor(playerCamera, meteorSettings);
                EndDrag();
            }
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 point = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                dragStart = point;
                dragging = true;
                trail ??= new DragTrail(playerCamera, dragTrail);
                trail.Begin(point);
                effects.Begin(point);
            }
            if (dragging)
            {
                trail.Append(point);
                effects.Trace(point);
            }
            if (dragging && mouse.leftButton.wasReleasedThisFrame)
            {
                EndDrag();
                if ((point - dragStart).sqrMagnitude >= minimumDragPixels * minimumDragPixels)
                    Slash(dragStart, point);
            }
            if (!mouse.leftButton.isPressed) EndDrag();
        }
        else EndDrag();

        if (meteor != null)
        {
            if (meteor.Advance(Time.deltaTime))
            {
                cleared = meteor.Split;
                meteor.Dispose();
                meteor = null;
                remaining = interval;
                if (cleared)
                {
                    EndDrag();
                    ShowClear();
                }
            }
            return;
        }

        Vector3 target = playerCamera.transform.position;
        for (int i = flying.Count - 1; i >= 0; i--)
        {
            Transform cube = flying[i].Body.transform;
            cube.position = Vector3.MoveTowards(cube.position, target, speed * Time.deltaTime);
            if (playerCamera.WorldToViewportPoint(cube.position).z <=
                Mathf.Max(arrivalDistance, cube.localScale.z / 2 + playerCamera.nearClipPlane))
                Remove(i);
        }
    }

    Vector3 SpawnPosition(Vector2 sample)
    {
        // Keep even the nearest corners of the cube inside the camera frustum.
        float half = cubeSize / 2;
        Vector3 origin = playerCamera.transform.InverseTransformPoint(transform.position);
        float distance = Mathf.Max(origin.z, arrivalDistance + cubeSize,
            half + cubeSize * Mathf.Max(2, 1 / playerCamera.aspect) /
            (2 * Mathf.Tan(playerCamera.fieldOfView * Mathf.Deg2Rad / 2)) + .1f);
        float depth = distance - half;
        float height = 2 * depth * Mathf.Tan(playerCamera.fieldOfView * Mathf.Deg2Rad / 2);
        float width = height * playerCamera.aspect;
        float x = origin.x + (sample.x - .5f) * widthFraction * Mathf.Min(width, height);
        float y = origin.y + (sample.y - .5f) * heightFraction * height;
        float limit = Mathf.Max(0, width / 2 - half);
        float top = Mathf.Max(0, height / 2 - half);
        return playerCamera.transform.TransformPoint(
            Mathf.Clamp(x, -limit, limit),
            Mathf.Clamp(y, half, top), distance);
    }

    void Spawn()
    {
        var cube = new GameObject("Small Meteor", typeof(MeshFilter), typeof(MeshRenderer));
        cube.transform.SetPositionAndRotation(SpawnPosition(new Vector2(Random.value, Random.value)),
            playerCamera.transform.rotation);
        cube.transform.localScale = Vector3.one * cubeSize;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", smallMeteorTint);
        var renderer = cube.GetComponent<Renderer>();
        renderer.sharedMaterial = Resources.Load<Material>("SmallMeteorRock");
        renderer.SetPropertyBlock(properties);
        flying.Add(new CubeCut(cube));
    }

    void Slash(Vector2 from, Vector2 to)
    {
        Vector3 a = playerCamera.ScreenPointToRay(from).direction;
        Vector3 b = playerCamera.ScreenPointToRay(to).direction;
        Vector3 normal = Vector3.Cross(a, b).normalized;
        if (normal == Vector3.zero) return;
        Plane plane = new Plane(normal, playerCamera.transform.position);
        effects.Release(to);
        bool strike = false, broken = false;
        if (meteor != null)
        {
            if (meteor.Aim(plane, from, to, out var point))
            {
                Vector3 world = meteor.Target.TransformPoint(point);
                meteor.Impact(to - from);
                strike = true;
                broken = meteor.Split;
                effects.Impact(world, broken, false);
                Kick(to - from, meteorHitShake);
            }
        }
        else
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var cube = flying[i];
                if (!cube.Aim(plane, playerCamera, from, to, out var point, out var cut)) continue;
                Kick(to - from, cubeHitShake);
                bool split = cut(separationSpeed, fragmentLifetime, breakPercent);
                strike = true;
                broken |= split;
                effects.Impact(cube.Body.transform.TransformPoint(point), split, false);
                if (split) Remove(i);
            }
        }
        bool cutBuilding = false;
        foreach (var building in buildings)
            if (building && building.isActiveAndEnabled &&
                building.Slice(plane, playerCamera, from, to, out var hit))
            {
                cutBuilding = true;
                effects.Impact(hit, false, true);
            }
        effects.FinishStroke(strike, broken, cutBuilding);
        if (cutBuilding && hitTimeLeft <= 0) Kick(to - from, cubeHitShake);

        if (!windMaterial)
        {
            var shader = Resources.Load<Shader>("WindSlash");
            if (!shader) return;
            windMaterial = new Material(shader);
        }
        waves.Add(new SwordWave(playerCamera, windSlash, from, to, windMaterial));
    }

    void Kick(Vector2 stroke, float degrees)
    {
        hitKick = stroke.normalized * degrees;
        hitTimeLeft = hitDuration;
    }

    void LateUpdate()
    {
        ApplyShake(Time.deltaTime, Time.time);
        effects?.Render();
    }

    void ApplyShake(float dt, float time)
    {
        float pass = (meteor?.PassIntensity ?? 0) * meteorPassShake;
        if (hitTimeLeft <= 0 && pass <= 0) return;

        float weight = Mathf.Clamp01(hitTimeLeft / Mathf.Max(.01f, hitDuration));
        float phase = (1 - weight) * Mathf.PI * 3;
        Vector2 kick = hitKick * (weight * weight * Mathf.Cos(phase));
        hitTimeLeft = Mathf.Max(0, hitTimeLeft - dt);

        // Layer different frequencies so the close pass feels less regular.
        float rumble = time * 2 * Mathf.PI;
        Vector3 angles = new Vector3(kick.y, -kick.x, -.35f * kick.x);
        if (pass > 0)
        {
            angles += pass * new Vector3(
                .65f * Mathf.Sin(rumble * 8) + .25f * Mathf.Sin(rumble * 13),
                .55f * Mathf.Cos(rumble * 6.7f) + .3f * Mathf.Sin(rumble * 11),
                .45f * Mathf.Sin(rumble * 5.3f));
        }
        playerCamera.transform.localRotation = cameraRotation * Quaternion.Euler(angles);
        cameraShaking = true;
    }

    void RestoreRotation()
    {
        if (cameraShaking && playerCamera) playerCamera.transform.localRotation = cameraRotation;
        cameraShaking = false;
    }

    void Remove(int index)
    {
        flying[index].Dispose();
        flying.RemoveAt(index);
    }

    void ShowClear()
    {
        clearCanvas = new GameObject("Game Clear", typeof(Canvas), typeof(CanvasScaler));
        clearCanvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = clearCanvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .5f;
        var label = new GameObject("GAME CLEAR", typeof(RectTransform), typeof(Text), typeof(Outline))
            .GetComponent<Text>();
        label.transform.SetParent(clearCanvas.transform, false);
        label.rectTransform.sizeDelta = new Vector2(640, 130);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 76;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        label.text = "GAME CLEAR";
        label.GetComponent<Outline>().effectDistance = new Vector2(3, -3);
    }

    void EndDrag()
    {
        if (dragging) trail?.Release();
        dragging = false;
    }

    void OnApplicationFocus(bool focus)
    {
        if (!focus) EndDrag();
    }

    void OnDisable()
    {
        effects?.Dispose();
        effects = null;
        trail?.Dispose();
        trail = null;
        RestoreRotation();
        hitTimeLeft = 0;
        foreach (var wave in waves) wave.Dispose();
        waves.Clear();
        if (windMaterial) Destroy(windMaterial);
        if (pullback > 0 && playerCamera)
        {
            playerCamera.transform.localPosition = cameraHome;
            playerCamera.fieldOfView = homeFov;
        }
        meteor?.Dispose();
        meteor = null;
        if (clearCanvas) Destroy(clearCanvas);
        cleared = false;
        spawned = 0;
        pullback = 0;
        dragging = false;
        foreach (var cube in flying) cube.Dispose();
        flying.Clear();
        remaining = 0;
    }

    void OnDrawGizmosSelected()
    {
        if (!playerCamera) return;
        Gizmos.color = Color.yellow;
        Vector3 left = SpawnPosition(Vector2.zero), right = SpawnPosition(Vector2.one);
        Vector3 bottom = SpawnPosition(Vector2.right), top = SpawnPosition(Vector2.up);
        Gizmos.DrawLine(left, bottom);
        Gizmos.DrawLine(bottom, right);
        Gizmos.DrawLine(right, top);
        Gizmos.DrawLine(top, left);
    }
}
