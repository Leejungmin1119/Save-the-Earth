using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class WantedStars : Graphic
{
    int level;
    const float FlashDuration = .45f;
    float flash;

    public void SetLevel(int value)
    {
        if (level == value) return;
        flash = value > level ? FlashDuration : 0;
        level = value;
        SetVerticesDirty();
    }

    void Update()
    {
        if (flash <= 0) return;
        flash = Mathf.Max(0, flash - Time.unscaledDeltaTime);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float step = rect.width / WantedLevel.MaxStars;
        float radius = Mathf.Min(step, rect.height) * .46f;
        for (int i = 0; i < WantedLevel.MaxStars; i++)
        {
            Vector2 center = new(rect.xMin + (i + .5f) * step, rect.center.y);
            bool active = i >= WantedLevel.MaxStars - level;
            float pulse = i == WantedLevel.MaxStars - level
                ? Mathf.Sin(Mathf.PI * flash / FlashDuration) : 0;
            Star(vh, center, radius, Color32.Lerp(new Color32(5, 5, 8, 255),
                new Color32(245, 249, 255, 255), pulse));
            if (active) Star(vh, center, radius * .83f, Color.white);
            else Star(vh, center, radius * .83f, new Color32(54, 58, 65, 185));
        }
    }

    static void Star(VertexHelper vh, Vector2 center, float radius, Color32 tint)
    {
        int first = vh.currentVertCount;
        vh.AddVert(center, tint, Vector2.zero);
        for (int j = 0; j < 10; j++)
        {
            float a = j * Mathf.PI / 5;
            float r = (j & 1) == 0 ? radius : radius * .47f;
            vh.AddVert(center + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r, tint, Vector2.zero);
        }
        for (int j = 0; j < 10; j++)
            vh.AddTriangle(first, first + 1 + j, first + 1 + (j + 1) % 10);
    }
}
