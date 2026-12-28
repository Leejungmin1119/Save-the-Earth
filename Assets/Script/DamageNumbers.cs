using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public sealed class DamageNumbers : MonoBehaviour
{
    [SerializeField, Min(0)] float visibleSeconds = 2f;
    [SerializeField, Min(.01f)] float fadeSeconds = .6f;

    sealed class Entry
    {
        public Text label;
        public Collider target;
        public Vector3 head;
        public Vector2 offset;
        public float start;
    }

    readonly List<Entry> entries = new();
    Camera view;
    RectTransform canvas;

    void Awake()
    {
        view = Camera.main;
        canvas = GetComponent<RectTransform>();
    }

    public void Show(Collider target, int damage)
    {
        var label = new GameObject("Damage", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(canvas, false);
        label.rectTransform.sizeDelta = new Vector2(44, 26);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 19;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        label.text = damage.ToString();
        var edge = label.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color(0, 0, 0, .85f);
        edge.effectDistance = new Vector2(1, -1);
        entries.Add(new Entry {
            target = target, head = Head(target), label = label, start = Time.unscaledTime,
            offset = new Vector2(Random.Range(-48f, 48f), Random.Range(16f, 54f))
        });
    }

    static Vector3 Head(Collider target)
    {
        var bounds = target.bounds;
        return bounds.center + Vector3.up * bounds.extents.y;
    }

    void LateUpdate()
    {
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            float fade = (Time.unscaledTime - e.start - visibleSeconds) / fadeSeconds;
            if (fade >= 1)
            {
                Destroy(e.label.gameObject);
                entries.RemoveAt(i--);
                continue;
            }
            // Keep the last head position for a lethal hit.
            if (e.target && e.target.enabled && e.target.gameObject.activeInHierarchy)
                e.head = Head(e.target);
            Vector3 screen = view.WorldToScreenPoint(e.head);
            e.label.enabled = screen.z > view.nearClipPlane;
            if (!e.label.enabled) continue;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out var pos);
            pos += e.offset;
            for (int j = 0; j < i; j++)
            {
                if (!entries[j].label.enabled) continue;
                Vector2 other = entries[j].label.rectTransform.anchoredPosition;
                if (Mathf.Abs(pos.x - other.x) >= 32 || Mathf.Abs(pos.y - other.y) >= 24) continue;
                pos.y = other.y + 25;
                j = -1;
            }
            e.label.rectTransform.anchoredPosition = pos;
            e.label.canvasRenderer.SetAlpha(1f - Mathf.SmoothStep(0, 1, fade));
        }
    }
}
