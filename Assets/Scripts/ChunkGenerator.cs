using UnityEngine;

public class ChunkGenerator : MonoBehaviour
{
    public GameObject plane;
    public float chunkSize = 10f;

    public ComputeShader computeShader;
    public Material grassMaterial;

    public float bladeSpacing = 0.08f;
    public float maxBladeHeight = 1f;

    public Color grassColor = Color.green;
    public Color tipColor = new Color(0.5f, 0.5f, 0.1f);

    [Range(0.5f, 8f)]
    public float tipPower = 4f;

    [Header("Wind")]

    public Texture2D windMap;
    public Vector2 windDirection = new Vector2(1f, 0.3f);

    [Min(0f)]
    public float windSpeed = 4f;

    [Range(0f, 1f)]
    public float windStrength = 0.65f;

    [Min(0.01f)]
    public float windWorldSize = 64f;

    [Header("LOD")]

    public Camera lodCamera;

    [Min(0f)]
    public float lodDistance = 5f;

    [Min(0f)]
    public float lodHysteresis = 0.5f;

    public bool showLOD;

    [Header("Frustum Culling")]

    public bool frustumCulling = true;

    MaterialPropertyBlock nearProperties;
    MaterialPropertyBlock farProperties;

    Vector2 windOffset;

    UnityEngine.Plane[] frustumPlanes = new UnityEngine.Plane[6];

    ComputeBuffer chunkBuffer;
    public ComputeBuffer bladeBuffer { get; private set; }

    ComputeBuffer nearChunkBuffer;
    ComputeBuffer farChunkBuffer;

    GraphicsBuffer nearArgsBuffer;
    GraphicsBuffer farArgsBuffer;

    GraphicsBuffer.IndirectDrawIndexedArgs[] nearArgs;
    GraphicsBuffer.IndirectDrawIndexedArgs[] farArgs;

    Mesh nearMesh;
    Mesh farMesh;

    int[] nearChunks;
    int[] farChunks;

    int nearCount;
    int farCount;
    int bladesPerChunk;

    Bounds fieldBounds;
    Bounds planeBounds;
    int kernel;

    public int totalBlades { get; private set; }

    struct ChunkData
    {
        public Vector2 origin;
        public Vector2 size;
    }

    public struct Chunk
    {
        public int index;
        public Vector2Int coord;
        public Bounds bounds;
        public Bounds cullingBounds;
        public int lod;
        public bool visible;
    }

    public int chunkX { get; private set; }
    public int chunkZ { get; private set; }
    public Chunk[] chunks { get; private set; }

    Vector3 fieldmin;

    void Update()
    {
        if (chunks == null)
        {
            build();
        }

        if (nearArgsBuffer == null || farArgsBuffer == null || grassMaterial == null)
        {
            return;
        }

        updateLOD();

        Vector2 direction = windDirection.normalized;
        windOffset += direction * (windSpeed * Time.deltaTime);

        if (nearCount > 0)
        {
            draw(nearMesh, nearArgsBuffer, nearChunkBuffer, nearProperties, direction, 0);
        }

        if (farCount > 0)
        {
            draw(farMesh, farArgsBuffer, farChunkBuffer, farProperties, direction, 1);
        }
    }

    void updateLOD()
    {
        Camera cam = lodCamera != null ? lodCamera : Camera.main;
        Vector3 cameraPos = cam != null ? cam.transform.position : Vector3.zero;

        float nearDistance = Mathf.Max(0f, lodDistance - lodHysteresis);
        float farDistance = lodDistance + lodHysteresis;

        float nearDistanceSq = nearDistance * nearDistance;
        float farDistanceSq = farDistance * farDistance;
        float lodDistanceSq = lodDistance * lodDistance;

        if (frustumCulling && cam != null)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
        }

        float h = Mathf.Max(maxBladeHeight, 1.2f * Mathf.Abs(grassMaterial.GetFloat("_Height")));
        float bladeWidth = Mathf.Abs(grassMaterial.GetFloat("_Width"));
        float padding = h * (0.4f + Mathf.Clamp01(windStrength)) + bladeWidth;

        Vector3 expansion = new Vector3(padding * 2f, h + bladeWidth * 2f, padding * 2f);
        Vector3 offset = Vector3.up * (h * 0.5f);

        fieldBounds = planeBounds;
        fieldBounds.center += offset;
        fieldBounds.Expand(expansion);

        bool changed = false;

        for (int i = 0; i < chunks.Length; i++)
        {
            Bounds bounds = chunks[i].bounds;
            bounds.center += offset;
            bounds.Expand(expansion);

            chunks[i].cullingBounds = bounds;

            bool visible = true;

            if (frustumCulling && cam != null)
            {
                visible = GeometryUtility.TestPlanesAABB(frustumPlanes, bounds);
            }

            if (chunks[i].visible != visible)
            {
                chunks[i].visible = visible;
                changed = true;
            }

            if (!visible)
            {
                continue;
            }

            float distanceSq = chunks[i].bounds.SqrDistance(cameraPos);

            int lod = chunks[i].lod;

            if (cam == null)
            {
                lod = 0;
            }
            else if (lod == -1)
            {
                lod = distanceSq <= lodDistanceSq ? 0 : 1;
            }
            else if (lod == 0 && distanceSq > farDistanceSq)
            {
                lod = 1;
            }
            else if (lod == 1 && distanceSq <= nearDistanceSq)
            {
                lod = 0;
            }

            if (chunks[i].lod != lod)
            {
                chunks[i].lod = lod;
                changed = true;
            }
        }

        if (!changed)
        {
            return;
        }

        nearCount = 0;
        farCount = 0;

        for (int i = 0; i < chunks.Length; i++)
        {
            if (!chunks[i].visible)
            {
                continue;
            }

            if (chunks[i].lod == 0)
            {
                nearChunks[nearCount++] = chunks[i].index;
            }
            else
            {
                farChunks[farCount++] = chunks[i].index;
            }
        }

        if (nearCount > 0)
        {
            nearChunkBuffer.SetData(nearChunks, 0, 0, nearCount);
        }

        if (farCount > 0)
        {
            farChunkBuffer.SetData(farChunks, 0, 0, farCount);
        }

        nearArgs[0].instanceCount = (uint)(nearCount * bladesPerChunk);
        farArgs[0].instanceCount = (uint)(farCount * bladesPerChunk);

        nearArgsBuffer.SetData(nearArgs);
        farArgsBuffer.SetData(farArgs);
    }

    void draw(Mesh mesh, GraphicsBuffer argsBuffer, ComputeBuffer chunkIndices, MaterialPropertyBlock properties, Vector2 direction, int lod)
    {
        properties.SetBuffer("_Blades", bladeBuffer);
        properties.SetBuffer("_ChunkIndices", chunkIndices);
        properties.SetInteger("_BladesPerChunk", bladesPerChunk);
        properties.SetColor("_Color", grassColor);
        properties.SetColor("_TipColor", tipColor);
        properties.SetFloat("_TipPower", tipPower);
        properties.SetTexture("_WindMap", windMap != null ? windMap : Texture2D.blackTexture);
        properties.SetFloat("_WindStrength", windStrength);
        properties.SetFloat("_WindWorldSize", windWorldSize);
        properties.SetVector("_WindDirection", new Vector4(direction.x, direction.y, 0f, 0f));
        properties.SetVector("_WindOffset", new Vector4(windOffset.x, windOffset.y, 0f, 0f));
        properties.SetFloat("_ShowLOD", showLOD ? 1f : 0f);
        properties.SetFloat("_LOD", lod);

        RenderParams rp = new RenderParams(grassMaterial);
        rp.matProps = properties;
        rp.worldBounds = fieldBounds;
        Graphics.RenderMeshIndirect(rp, mesh, argsBuffer);
    }

    void build()
    {
        if (plane == null || computeShader == null || grassMaterial == null)
        {
            return;
        }

        if (chunkSize <= 0f || bladeSpacing <= 0f)
        {
            return;
        }

        Renderer r = plane.GetComponent<Renderer>();
        if (r == null)
        {
            return;
        }

        Bounds pb = r.bounds;
        if (pb.size.x <= 0f || pb.size.z <= 0f)
        {
            return;
        }

        planeBounds = pb;
        fieldmin = pb.min;
        chunkX = Mathf.CeilToInt(pb.size.x / chunkSize);
        chunkZ = Mathf.CeilToInt(pb.size.z / chunkSize);
        chunks = new Chunk[chunkX * chunkZ];

        for (int z = 0; z < chunkZ; z++)
        {
            for (int x = 0; x < chunkX; x++)
            {
                float minX = fieldmin.x + x * chunkSize;
                float minZ = fieldmin.z + z * chunkSize;

                float w = Mathf.Min(chunkSize, pb.max.x - minX);
                float d = Mathf.Min(chunkSize, pb.max.z - minZ);

                int index = z * chunkX + x;
                chunks[index] = new Chunk
                {
                    index = index,
                    coord = new Vector2Int(x, z),
                    bounds = new Bounds(new Vector3(minX + w * 0.5f, pb.center.y, minZ + d * 0.5f), new Vector3(w, pb.size.y, d)),
                    lod = -1,
                    visible = false
                };
            }
        }

        kernel = computeShader.FindKernel("CSMain");
        ChunkData[] info = new ChunkData[chunks.Length];

        for (int i = 0; i < chunks.Length; i++)
        {
            Bounds b = chunks[i].bounds;
            info[i].origin = new Vector2(b.min.x, b.min.z);
            info[i].size = new Vector2(b.size.x, b.size.z);
        }

        chunkBuffer = new ComputeBuffer(info.Length, 16);
        chunkBuffer.SetData(info);
        computeShader.SetBuffer(kernel, "_Chunks", chunkBuffer);

        int bladesPerSide = Mathf.CeilToInt(chunkSize / bladeSpacing);
        bladesPerChunk = bladesPerSide * bladesPerSide;
        totalBlades = chunks.Length * bladesPerChunk;
        bladeBuffer = new ComputeBuffer(totalBlades, 24);

        computeShader.SetBuffer(kernel, "_Blades", bladeBuffer);
        computeShader.SetInt("_BladesPerSide", bladesPerSide);
        computeShader.SetFloat("_Spacing", bladeSpacing);
        computeShader.SetFloat("_PlaneY", pb.max.y);
        computeShader.SetVector("_PlaneMin", new Vector2(pb.min.x, pb.min.z));
        computeShader.SetVector("_PlaneMax", new Vector2(pb.max.x, pb.max.z));

        int groups = Mathf.CeilToInt(bladesPerSide / 8f);
        computeShader.Dispatch(kernel, groups, groups, chunks.Length);

        nearMesh = GrassBladeMesh.create(6);
        farMesh = GrassBladeMesh.create(2);

        nearChunks = new int[chunks.Length];
        farChunks = new int[chunks.Length];

        nearChunkBuffer = new ComputeBuffer(chunks.Length, sizeof(int));
        farChunkBuffer = new ComputeBuffer(chunks.Length, sizeof(int));

        nearArgsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
        farArgsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);

        nearArgs = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
        farArgs = new GraphicsBuffer.IndirectDrawIndexedArgs[1];

        nearArgs[0].indexCountPerInstance = nearMesh.GetIndexCount(0);
        farArgs[0].indexCountPerInstance = farMesh.GetIndexCount(0);

        nearArgsBuffer.SetData(nearArgs);
        farArgsBuffer.SetData(farArgs);

        nearProperties = new MaterialPropertyBlock();
        farProperties = new MaterialPropertyBlock();

        fieldBounds = pb;
    }

    void OnDisable()
    {
        if (chunkBuffer != null)
        {
            chunkBuffer.Release();
            chunkBuffer = null;
        }

        if (bladeBuffer != null)
        {
            bladeBuffer.Release();
            bladeBuffer = null;
        }

        if (nearChunkBuffer != null)
        {
            nearChunkBuffer.Release();
            nearChunkBuffer = null;
        }

        if (farChunkBuffer != null)
        {
            farChunkBuffer.Release();
            farChunkBuffer = null;
        }

        if (nearArgsBuffer != null)
        {
            nearArgsBuffer.Release();
            nearArgsBuffer = null;
        }

        if (farArgsBuffer != null)
        {
            farArgsBuffer.Release();
            farArgsBuffer = null;
        }

        if (nearMesh != null)
        {
            Destroy(nearMesh);
        }

        if (farMesh != null)
        {
            Destroy(farMesh);
        }

        nearProperties = null;
        farProperties = null;
        nearChunks = null;
        farChunks = null;
        nearCount = 0;
        farCount = 0;
        chunks = null;
    }

    void OnDrawGizmos()
    {
        if (chunks == null)
        {
            return;
        }

        foreach (Chunk c in chunks)
        {
            if (!c.visible)
            {
                Gizmos.color = Color.red;
            }
            else
            {
                Gizmos.color = c.lod == 0 ? Color.green : Color.yellow;
            }

            Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
        }
    }
}