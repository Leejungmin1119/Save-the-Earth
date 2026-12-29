using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Clip each triangle against the contact plane while retaining the material atlas and smooth normals.
internal static class CharacterCut
{
    sealed class Piece
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Vector2> uv = new();
        readonly List<int> indices = new();
        int start;

        public void Begin() => start = vertices.Count;

        public void Add(Vector3 position, Vector3 normal, Vector2 tex)
        {
            int index = vertices.Count;
            if (index >= start + 2)
            {
                indices.Add(start);
                indices.Add(index - 1);
                indices.Add(index);
            }
            vertices.Add(position);
            normals.Add(normal);
            uv.Add(tex);
        }

        public Mesh Build()
        {
            var mesh = new Mesh { name = "Character cut", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }
    }

    public static void Split(Mesh source, Plane plane, out Mesh upper, out Mesh lower)
    {
        var vertices = source.vertices;
        var normals = source.normals;
        var uv = source.uv;
        var triangles = source.triangles;
        var positive = new Piece();
        var negative = new Piece();
        for (int i = 0; i < triangles.Length; i += 3)
        {
            positive.Begin();
            negative.Begin();
            int a = triangles[i + 2];
            float da = plane.GetDistanceToPoint(vertices[a]);
            for (int j = 0; j < 3; j++)
            {
                int b = triangles[i + j];
                float db = plane.GetDistanceToPoint(vertices[b]);
                if ((da >= 0) != (db >= 0))
                {
                    float t = da / (da - db);
                    var p = Vector3.Lerp(vertices[a], vertices[b], t);
                    var n = Vector3.Lerp(normals[a], normals[b], t).normalized;
                    var tex = Vector2.Lerp(uv[a], uv[b], t);
                    positive.Add(p, n, tex);
                    negative.Add(p, n, tex);
                }
                (db >= 0 ? positive : negative).Add(vertices[b], normals[b], uv[b]);
                a = b;
                da = db;
            }
        }
        upper = positive.Build();
        lower = negative.Build();
    }
}
