using UnityEngine;

public static class GrassBladeMesh
{
    public static Mesh create(int segments = 6)
    {
        int rungs = segments + 1;
        Vector3[] vertices = new Vector3[rungs * 2 + 1];
        Vector2[] uv = new Vector2[rungs * 2 + 1];
        Vector3[] normals = new Vector3[rungs * 2 + 1];
        int[] triangles = new int[segments * 6 + 3];

        for (int i = 0; i < rungs; i++)
        {
            float t = i / (float)rungs;

            vertices[i * 2] = new Vector3(-0.5f, t, 0);
            vertices[i * 2 + 1] = new Vector3(0.5f, t, 0);

            uv[i * 2] = new Vector2(0, t);
            uv[i * 2 + 1] = new Vector2(1.0f, t);

            normals[i * 2] = normals[i * 2 + 1] = Vector3.back;
        }

        int tip = rungs * 2;

        vertices[tip] = new Vector3(0, 1, 0);
        uv[tip] = new Vector2(0.5f, 1.0f);
        normals[tip] = Vector3.back;

        for (int i = 0; i < segments; i++)
        {
            int v = i * 2;
            int t = i * 6;

            triangles[t]     = v;
            triangles[t + 1] = v + 2;
            triangles[t + 2] = v + 1;
            triangles[t + 3] = v + 2;
            triangles[t + 4] = v + 3;
            triangles[t + 5] = v + 1;
        }

        int last = segments * 6;
        triangles[last] = tip - 2;
        triangles[last + 1] = tip;
        triangles[last + 2] = tip - 1;

        Mesh mesh = new Mesh{name = "GrassBlade"};
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }
}