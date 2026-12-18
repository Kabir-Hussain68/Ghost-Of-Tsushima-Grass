using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(Camera))]
[ImageEffectAllowedInSceneView]
public class DistanceFog : MonoBehaviour
{
    public Shader fogShader;

    public Color fogColor = new Color(0.65f, 0.68f, 0.67f);

    [Min(0f)]
    public float fogStart = 3f;

    [Min(0.01f)]
    public float fogEnd = 15f;

    [Range(0.1f, 4f)]
    public float fogPower = 1f;

    [Range(0f, 1f)]
    public float fogStrength = 1f;

    Material fogMaterial;
    Camera cam;

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        cam.depthTextureMode |= DepthTextureMode.Depth;
    }

    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (fogShader == null || !fogShader.isSupported)
        {
            Graphics.Blit(source, destination);
            return;
        }

        if (fogMaterial == null || fogMaterial.shader != fogShader)
        {
            releaseMaterial();

            fogMaterial = new Material(fogShader);
            fogMaterial.hideFlags = HideFlags.HideAndDontSave;
        }

        fogMaterial.SetColor("_FogColor", fogColor);
        fogMaterial.SetFloat("_FogStart", fogStart);
        fogMaterial.SetFloat("_FogEnd", Mathf.Max(fogStart + 0.01f, fogEnd));
        fogMaterial.SetFloat("_FogPower", fogPower);
        fogMaterial.SetFloat("_FogStrength", fogStrength);
        Graphics.Blit(source, destination, fogMaterial);
    }

    void releaseMaterial()
    {
        if (fogMaterial == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(fogMaterial);
        }
        else
        {
            DestroyImmediate(fogMaterial);
        }

        fogMaterial = null;
    }

    void OnDisable()
    {
        releaseMaterial();
    }
}