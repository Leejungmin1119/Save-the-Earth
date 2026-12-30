using UnityEngine;
using UnityEngine.UI;

// Run after Outline so the outside edges line up even for narrow digits like 1.
[RequireComponent(typeof(Text))]
public sealed class ScoreWidth : BaseMeshEffect
{
    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount == 0) return;
        var vertex = UIVertex.simpleVert;
        float left = float.MaxValue, right = float.MinValue;
        for (int i = 0; i < mesh.currentVertCount; i++)
        {
            mesh.PopulateUIVertex(ref vertex, i);
            left = Mathf.Min(left, vertex.position.x);
            right = Mathf.Max(right, vertex.position.x);
        }
        if (right <= left) return;
        Rect rect = graphic.GetPixelAdjustedRect();
        float scale = rect.width / (right - left);
        for (int i = 0; i < mesh.currentVertCount; i++)
        {
            mesh.PopulateUIVertex(ref vertex, i);
            vertex.position.x = rect.xMin + (vertex.position.x - left) * scale;
            mesh.SetUIVertex(vertex, i);
        }
    }
}
