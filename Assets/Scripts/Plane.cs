using UnityEngine;

public class PlaneCreator : MonoBehaviour
{
    public float width = 10;
    public float length = 10;
    public int xSegments = 10;
    public int zSegments = 10;

    public void Start()
    {
        MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = new Material(Shader.Find("Standard"));

        MeshFilter meshFilter = gameObject.AddComponent<MeshFilter>();

        int vertsX = xSegments + 1;
        int vertsZ = zSegments + 1;

        Vector3[] vertices = new Vector3[vertsX * vertsZ];
        Vector3[] normals = new Vector3[vertices.Length];
        Vector2[] uv = new Vector2[vertices.Length];

        for (int z = 0; z < vertsZ; z++)
        {
            for (int x = 0; x < vertsX; x++)
            {
                int i = z * vertsX + x;
                float u = (float)x / xSegments;
                float v = (float)z / zSegments;

                vertices[i] = new Vector3((u - 0.5f) * width, 0, (v - 0.5f) * length);
                normals[i] = Vector3.up;
                uv[i] = new Vector2(u, v);
            }
        }

        int[] tris = new int[xSegments * zSegments * 6];
        int t = 0;
        for (int z = 0; z < zSegments; z++)
        {
            for (int x = 0; x < xSegments; x++)
            {
                int i = z * vertsX + x;

                tris[t++] = i;
                tris[t++] = i + vertsX;
                tris[t++] = i + 1;
                tris[t++] = i + vertsX;
                tris[t++] = i + vertsX + 1;
                tris[t++] = i + 1;
            }
        }

        Mesh mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.triangles = tris;
        mesh.normals = normals;
        mesh.uv = uv;
        meshFilter.mesh = mesh;
    }
}