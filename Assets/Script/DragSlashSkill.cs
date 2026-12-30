using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[RequireComponent(typeof(PlayerMouseLook))]
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public sealed partial class DragSlashSkill : MonoBehaviour
{
    internal static event System.Action<Vector3> CivilianSlashed;

    [SerializeField] Camera view;
    [SerializeField] Text countdown;
    [SerializeField] RectTransform timeGauge;
    [SerializeField] RectTransform timeFill;
    [SerializeField] Text cancelReason;
    [SerializeField] Outline slotBorder;
    [SerializeField] RectTransform cooldownShade;
    [SerializeField] Image keyBadge;
    [SerializeField, Min(1)] int damage = 50;
    [SerializeField, Min(.1f)] float duration = 5f;
    [SerializeField, Min(.01f)] float colorReturnTime = .6f;
    [SerializeField, Min(1f)] float minimumDragPixels = 50f;
    [SerializeField, Range(5f, 90f)] float maxBendAngle = 20f;
    [SerializeField, Range(.01f, 1f)] float slowMotionScale = .05f;
    [SerializeField, Min(0f)] float cooldown = 5f;
    [SerializeField] DragTrail.Settings trailSettings = new();
    [SerializeField] SwordWave.Settings waveSettings = new();
    [SerializeField] CombatEffects.Settings effectSettings = new();

    readonly List<SwordWave> waves = new();
    readonly List<Vector2> path = new(128);
    readonly List<Vector2> stroke = new(64);
    Color readyBorder, keyColor;
    Font messageFont;
    float hideReasonAt;
    PlayerMouseLook look;
    PlayerProgression progression;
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
        progression = GetComponent<PlayerProgression>();
        readyBorder = slotBorder.effectColor;
        keyColor = keyBadge.color;
        messageFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic Bold", "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 24);
        cancelReason.font = messageFont;
        ShowReady();
        timeGauge.gameObject.SetActive(false);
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
            countdown.text = "";
            timeGauge.gameObject.SetActive(true);
            monochrome.weight = 1;
        }

        if (active && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            cancelReason.enabled = false;
            Finish(now);
        }
        else if (active && now >= endsAt)
        {
            Notify("사용 시간이 끝났습니다");
            Finish(now);
        }
        if (active) ReadDrag(now);
        if (active)
            timeFill.anchorMax = new Vector2(Mathf.Clamp01((endsAt - now) / duration), 1);
        if (active || now < readyAt || displayed != 0)
        {
            float dark = active ? 1f : Mathf.Clamp01((readyAt - now) / Mathf.Max(.001f, cooldown));
            cooldownShade.anchorMax = new Vector2(1, dark);
        }
        if (!active && monochrome.weight > 0)
            monochrome.weight = Mathf.SmoothStep(1, 0, (now - endsAt) / colorReturnTime);

        int remaining = active ? 0
            : Mathf.CeilToInt(Mathf.Clamp(readyAt - now, 0, cooldown));
        if (!active && displayed != remaining)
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
        // Keep the same pixel samples as the visible trail.
        bool released = mouse.leftButton.wasReleasedThisFrame;
        float distanceSquared = (point - path[path.Count - 1]).sqrMagnitude;
        if (distanceSquared >= 1f || (released && distanceSquared > 0f))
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
        LineUtility.Simplify(path, 1.5f, stroke);
        float length = 0f, minAngle = 0f, maxAngle = 0f;
        for (int i = 1; i < stroke.Count; i++)
        {
            Vector2 segment = stroke[i] - stroke[i - 1];
            float angle = Vector2.SignedAngle(direction, segment);
            length += segment.magnitude;
            minAngle = Mathf.Min(minAngle, angle);
            maxAngle = Mathf.Max(maxAngle, angle);
        }
        if (length < minimumDragPixels)
        {
            Notify($"드래그가 너무 짧습니다 ({minimumDragPixels:0}픽셀 이상)");
            return false;
        }
        if (direction.sqrMagnitude < 1f || maxAngle - minAngle >= maxBendAngle - .001f)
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
        effects.Release(end);
        int slashDamage = progression ? Mathf.RoundToInt(damage * progression.Multiplier(1)) : damage;
        bool hit = false;
        foreach (var npc in FindObjectsByType<NpcDamage>())
        {
            if (!npc.isActiveAndEnabled || !npc.Slash(view, stroke, slashDamage, out var point))
                continue;
            if (npc.TryGetComponent<CivilianBehaviour>(out _))
                CivilianSlashed?.Invoke(point);
            hit = true;
            effects.Impact(point, true, false);
        }
        foreach (var target in FindObjectsByType<SliceableBuilding>())
        {
            if (!target.isActiveAndEnabled || !target.SlicePath(view, stroke, out var point))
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
        waves.Add(new SwordWave(view, waveSettings, origin, end, wind, stroke));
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
        if (timeGauge) timeGauge.gameObject.SetActive(false);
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
