using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class WantedStars : Graphic
{
    int level;

    public void SetLevel(int value)
    {
        level = value;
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
            Star(vh, center, radius, new Color32(19, 22, 31, 235));
            Star(vh, center, radius * .83f, i < level
                ? new Color32(255, 202, 60, 255) : new Color32(169, 179, 193, 255));
            if (i >= level) Star(vh, center, radius * .57f, new Color32(40, 45, 58, 255));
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
