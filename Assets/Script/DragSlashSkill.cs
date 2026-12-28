using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[RequireComponent(typeof(PlayerMouseLook))]
public sealed class DragSlashSkill : MonoBehaviour
{
    [SerializeField] Camera view;
    [SerializeField] Text countdown;
    [SerializeField] Text cancelReason;
    [SerializeField] Outline slotBorder;
    [SerializeField] RectTransform cooldownShade;
    [SerializeField] Image keyBadge;
    [SerializeField, Min(.1f)] float duration = 5f;
    [SerializeField, Min(.01f)] float colorReturnTime = .6f;
    [SerializeField, Min(1f)] float minimumDragPixels = 50f;
    [SerializeField, Range(5f, 90f)] float maxBendAngle = 40f;
    [SerializeField, Range(.01f, 1f)] float slowMotionScale = .05f;
    [SerializeField, Min(0f)] float cooldown = 5f;
    [SerializeField] DragTrail.Settings trailSettings = new();
    [SerializeField] SwordWave.Settings waveSettings = new();
    [SerializeField] CombatEffects.Settings effectSettings = new();

    readonly List<SwordWave> waves = new();
    readonly List<Vector2> path = new(128);
    Color readyBorder, keyColor;
    Font messageFont;
    float hideReasonAt;
    PlayerMouseLook look;
    Volume monochrome;
    CombatEffects effects;
    DragTrail trail;
    Material wind;
    Vector2 origin;
    Vector2 kick;
    float kickTime;
    float endsAt;
    float readyAt;
    float previousScale, previousFixedStep;
    int displayed;
    bool active, dragging;

    void Awake()
    {
        look = GetComponent<PlayerMouseLook>();
        readyBorder = slotBorder.effectColor;
        keyColor = keyBadge.color;
        messageFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic Bold", "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 24);
        cancelReason.font = messageFont;
        ShowReady();
        monochrome = new GameObject("Slash Monochrome").AddComponent<Volume>();
        monochrome.transform.SetParent(transform, false);
        monochrome.isGlobal = true;
        monochrome.priority = 100;
        monochrome.weight = 0;
        monochrome.profile.Add<ColorAdjustments>().saturation.Override(-100f);
        effects = new CombatEffects(view, effectSettings);
        trail = new DragTrail(view, trailSettings);
        wind = new Material(Resources.Load<Shader>("WindSlash"));
    }

    void Update()
    {
        float now = Time.unscaledTime;
        var keyboard = Keyboard.current;
        bool keyHeld = keyboard != null && (keyboard.digit1Key.isPressed || keyboard.numpad1Key.isPressed);
        keyBadge.color = keyHeld ? new Color32(255, 203, 104, 255) : keyColor;
        if (cancelReason.enabled && now >= hideReasonAt) cancelReason.enabled = false;
        if (!active && now >= readyAt && Application.isFocused && keyboard != null &&
            (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame))
        {
            active = true;
            cancelReason.enabled = false;
            slotBorder.effectColor = new Color32(49, 53, 62, 255);
            endsAt = now + duration;
            previousScale = Time.timeScale;
            previousFixedStep = Time.fixedDeltaTime;
            Time.timeScale = previousScale * slowMotionScale;
            Time.fixedDeltaTime = previousFixedStep * slowMotionScale;
            look.enabled = false;
            Cursor.visible = true;
            countdown.color = Color.white;
            countdown.fontSize = 32;
            monochrome.weight = 1;
        }

        if (active && now >= endsAt)
        {
            Notify("사용 시간이 끝났습니다");
            Finish(now);
        }
        if (active) ReadDrag(now);
        if (active || now < readyAt || displayed != 0)
        {
            float dark = active ? 1f : Mathf.Clamp01((readyAt - now) / Mathf.Max(.001f, cooldown));
            cooldownShade.anchorMax = new Vector2(1, dark);
        }
        if (!active && monochrome.weight > 0)
            monochrome.weight = Mathf.SmoothStep(1, 0, (now - endsAt) / colorReturnTime);

        int remaining = active ? Mathf.CeilToInt(Mathf.Min(duration, endsAt - now))
            : Mathf.CeilToInt(Mathf.Clamp(readyAt - now, 0, cooldown));
        if (displayed != remaining)
        {
            displayed = remaining;
            if (remaining > 0) countdown.text = remaining.ToString();
            else ShowReady();
        }

        float dt = Time.unscaledDeltaTime;
        trail.Advance(dt);
        effects.Advance(dt, null);
        for (int i = waves.Count - 1; i >= 0; i--)
        {
            if (!waves[i].Advance(dt)) continue;
            waves[i].Dispose();
            waves.RemoveAt(i);
        }
    }

    void ReadDrag(float now)
    {
        var mouse = Mouse.current;
        if (!Application.isFocused || mouse == null)
        {
            CancelDrag();
            return;
        }
        Vector2 point = mouse.position.ReadValue();
        if (mouse.leftButton.wasPressedThisFrame)
        {
            origin = point;
            path.Clear();
            path.Add(origin);
            cancelReason.enabled = false;
            dragging = true;
            trail.Begin(point);
            effects.Begin(point);
        }
        if (!dragging) return;
        trail.Append(point);
        effects.Trace(point);
        // Ignore tiny pointer jitter, but always include the release point.
        bool released = mouse.leftButton.wasReleasedThisFrame;
        float distanceSquared = (point - path[path.Count - 1]).sqrMagnitude;
        if (distanceSquared >= 64f || (released && distanceSquared > 0f))
            path.Add(point);
        if (released)
        {
            if (ValidStroke(point))
            {
                Slash(point);
                Finish(now);
            }
            else CancelDrag();
            return;
        }
        if (!mouse.leftButton.isPressed) CancelDrag();
    }

    bool ValidStroke(Vector2 end)
    {
        Vector2 direction = end - origin;
        float length = 0f, squaredAngles = 0f;
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 segment = path[i] - path[i - 1];
            float distance = segment.magnitude;
            float angle = Vector2.Angle(direction, segment);
            length += distance;
            squaredAngles += distance * angle * angle;
        }
        if (length < minimumDragPixels)
        {
            Notify($"드래그가 너무 짧습니다 ({minimumDragPixels:0}픽셀 이상)");
            return false;
        }
        // Length-weighted RMS keeps brief wobbles small and penalizes backtracking.
        if (direction.sqrMagnitude < 1f || squaredAngles > length * maxBendAngle * maxBendAngle)
        {
            Notify("드래그가 너무 꺾였습니다");
            return false;
        }
        return true;
    }

    void Notify(string reason)
    {
        cancelReason.text = reason;
        cancelReason.enabled = true;
        hideReasonAt = Time.unscaledTime + 1.6f;
    }

    void Slash(Vector2 end)
    {
        Vector3 normal = Vector3.Cross(view.ScreenPointToRay(origin).direction,
            view.ScreenPointToRay(end).direction).normalized;
        if (normal == Vector3.zero) return;
        var plane = new Plane(normal, view.transform.position);
        effects.Release(end);
        bool hit = false;
        foreach (var target in FindObjectsByType<SliceableBuilding>())
        {
            if (!target.isActiveAndEnabled || !target.Slice(plane, view, origin, end, out var point))
                continue;
            hit = true;
            effects.Impact(point, false, true);
        }
        effects.FinishStroke(false, false, hit);
        if (hit)
        {
            kick = (end - origin).normalized * .45f;
            kickTime = .16f;
        }
        waves.Add(new SwordWave(view, waveSettings, origin, end, wind));
    }

    void LateUpdate()
    {
        if (kickTime > 0)
        {
            kickTime = Mathf.Max(0, kickTime - Time.unscaledDeltaTime);
            float t = kickTime / .16f;
            Vector2 offset = kick * (t * t * Mathf.Cos((1 - t) * Mathf.PI * 3));
            view.transform.localRotation *= Quaternion.Euler(offset.y, -offset.x, -.35f * offset.x);
        }
        effects.Render();
    }

    void CancelDrag()
    {
        if (dragging) trail.Release();
        dragging = false;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && dragging)
        {
            Notify("게임 창을 벗어나 드래그가 취소되었습니다");
            CancelDrag();
        }
    }

    void Finish(float now)
    {
        CancelDrag();
        active = false;
        endsAt = now;
        readyAt = now + cooldown;
        Time.timeScale = previousScale;
        Time.fixedDeltaTime = previousFixedStep;
        if (look) look.enabled = true;
        displayed = -1;
        if (countdown)
        {
            countdown.color = new Color32(226, 234, 248, 255);
            countdown.fontSize = 24;
        }
    }

    void ShowReady()
    {
        countdown.text = "";
        slotBorder.effectColor = readyBorder;
        cooldownShade.anchorMax = Vector2.right;
        cancelReason.enabled = false;
    }

    void OnDisable()
    {
        if (active) Finish(Time.unscaledTime);
        kickTime = 0;
        if (monochrome) monochrome.weight = 0;
    }

    void OnDestroy()
    {
        if (messageFont) Destroy(messageFont);
        effects?.Dispose();
        trail?.Dispose();
        foreach (var wave in waves) wave.Dispose();
        if (wind) Destroy(wind);
        if (monochrome) Destroy(monochrome.gameObject);
    }
}
