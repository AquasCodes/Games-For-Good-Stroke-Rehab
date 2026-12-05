using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class FishModelPreview : MonoBehaviour
{
    [SerializeField] private RawImage targetImage;
    [SerializeField] private Camera previewCamera;
    [SerializeField] private Transform modelRoot;
    [SerializeField] private int textureSize = 256;
    [SerializeField] private float spinDegreesPerSecond = 30f;
    [SerializeField] private float fitSize = 1f;
    [SerializeField] private float cameraDistance = 2.2f;

    private RenderTexture renderTexture;
    private GameObject stageRoot;
    private GameObject modelInstance;
    private Fish currentFish;
    private bool ownsStage;
    private bool isVisible;
    private readonly List<Material> runtimeMaterials = new List<Material>();

    private void Awake()
    {
        EnsureSetup();
    }

    private void OnDestroy()
    {
        ClearModel();

        if (previewCamera != null) previewCamera.targetTexture = null;
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
        if (ownsStage && stageRoot != null) Destroy(stageRoot);
    }

    private void Update()
    {
        if (modelInstance == null || modelRoot == null) return;
        modelRoot.Rotate(0f, spinDegreesPerSecond * Time.unscaledDeltaTime, 0f, Space.Self);
    }

    public void Show(Fish fish)
    {
        EnsureSetup();

        if (fish == null || fish.modelPrefab == null)
        {
            Clear();
            return;
        }

        if (modelInstance != null && currentFish == fish)
        {
            SetVisible(true);
            return;
        }

        ClearModel();
        currentFish = fish;

        if (stageRoot != null) stageRoot.SetActive(true);

        modelInstance = Instantiate(fish.modelPrefab, modelRoot, false);
        modelInstance.name = "Preview_" + fish.fishName;
        modelInstance.transform.localPosition = Vector3.zero;
        modelInstance.transform.localRotation = Quaternion.identity;
        modelInstance.transform.localScale = Vector3.one;

        ApplyLook(fish);
        DisableBehaviours(modelInstance);

        if (!NormalizeModel())
        {
            Clear();
            return;
        }

        SetupAnimator(fish);
        modelRoot.localRotation = Quaternion.Euler(0f, 25f, 0f);
        SetVisible(true);
    }

    public void Clear()
    {
        ClearModel();
        currentFish = null;
        SetVisible(false);
    }

    private void EnsureSetup()
    {
        if (targetImage == null) targetImage = GetComponent<RawImage>();
        if (targetImage == null)
        {
            enabled = false;
            return;
        }

        int size = Mathf.Max(64, textureSize);
        if (renderTexture == null || renderTexture.width != size)
        {
            if (renderTexture != null)
            {
                renderTexture.Release();
                Destroy(renderTexture);
            }

            renderTexture = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32);
            renderTexture.name = "FishPreviewRT";
            renderTexture.Create();
        }

        targetImage.texture = renderTexture;
        targetImage.raycastTarget = false;

        if (previewCamera == null || modelRoot == null)
        {
            CreateStage();
        }

        if (previewCamera != null)
        {
            previewCamera.targetTexture = renderTexture;
            previewCamera.enabled = isVisible;
        }

        targetImage.enabled = isVisible;
    }

    private void CreateStage()
    {
        int layer = LayerMask.NameToLayer("UI");
        if (layer < 0) layer = 0;
        int mask = 1 << layer;

        stageRoot = new GameObject("FishPreviewStage");
        stageRoot.transform.position = new Vector3(10000f, 10000f, 0f);
        stageRoot.layer = layer;
        ownsStage = true;

        GameObject root = new GameObject("ModelRoot");
        root.transform.SetParent(stageRoot.transform, false);
        root.layer = layer;
        modelRoot = root.transform;

        GameObject cameraObject = new GameObject("PreviewCamera");
        cameraObject.transform.SetParent(stageRoot.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 0.12f, -cameraDistance);
        cameraObject.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);

        previewCamera = cameraObject.AddComponent<Camera>();
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        previewCamera.cullingMask = mask;
        previewCamera.orthographic = false;
        previewCamera.fieldOfView = 30f;
        previewCamera.nearClipPlane = 0.01f;
        previewCamera.farClipPlane = 10f;
        previewCamera.allowHDR = false;
        previewCamera.allowMSAA = false;
        previewCamera.enabled = false;

        Type urpCameraData = Type.GetType(
            "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        if (urpCameraData != null && cameraObject.GetComponent(urpCameraData) == null)
        {
            cameraObject.AddComponent(urpCameraData);
        }

        CreateLight("PreviewKeyLight", stageRoot.transform, new Vector3(1.6f, 1.8f, -1.6f), 10f, 10f, mask);
        CreateLight("PreviewFillLight", stageRoot.transform, new Vector3(-1.8f, 0.8f, 1.4f), 3.5f, 10f, mask);
        stageRoot.SetActive(false);
    }

    private static void CreateLight(string name, Transform parent, Vector3 localPosition, float intensity,
        float range, int cullingMask)
    {
        GameObject lightObject = new GameObject(name);
        lightObject.layer = parent.gameObject.layer;
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.localPosition = localPosition;

        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.intensity = intensity;
        light.range = range;
        light.cullingMask = cullingMask;
        light.shadows = LightShadows.None;
    }

    private void ApplyLook(Fish fish)
    {
        Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (fish.materialOverride != null)
                {
                    materials[i] = fish.materialOverride;
                }
                else if (fish.texture != null && materials[i] != null)
                {
                    Material material = new Material(materials[i]);
                    material.mainTexture = fish.texture;
                    runtimeMaterials.Add(material);
                    materials[i] = material;
                }
            }

            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }

    private static void DisableBehaviours(GameObject model)
    {
        foreach (SwimmingFish swimming in model.GetComponentsInChildren<SwimmingFish>(true))
        {
            swimming.enabled = false;
        }

        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        foreach (Rigidbody body in model.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }

        foreach (Camera camera in model.GetComponentsInChildren<Camera>(true))
        {
            camera.enabled = false;
        }
    }

    private bool NormalizeModel()
    {
        Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return false;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        modelRoot.localScale = Vector3.one;
        modelRoot.localRotation = Quaternion.identity;

        Vector3 center = modelRoot.InverseTransformPoint(bounds.center);
        modelInstance.transform.localPosition = -center;

        float extent = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        float scale = extent > 0.0001f ? Mathf.Max(0.01f, fitSize) / extent : 1f;
        modelRoot.localScale = Vector3.one * scale;

        int layer = LayerMask.NameToLayer("UI");
        if (layer < 0) layer = 0;
        SetLayerRecursively(modelInstance, layer);
        return true;
    }

    private void SetupAnimator(Fish fish)
    {
        if (fish.swimController == null) return;

        Animator animator = modelInstance.GetComponent<Animator>();
        if (animator == null) animator = modelInstance.AddComponent<Animator>();
        animator.runtimeAnimatorController = fish.swimController;
        animator.applyRootMotion = false;
        animator.enabled = true;
        animator.Play(0, 0, 0f);
    }

    private static void SetLayerRecursively(GameObject target, int layer)
    {
        target.layer = layer;
        foreach (Transform child in target.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }

    private void SetVisible(bool visible)
    {
        isVisible = visible;
        if (stageRoot != null) stageRoot.SetActive(visible);
        if (previewCamera != null) previewCamera.enabled = visible;
        if (targetImage != null) targetImage.enabled = visible;
    }

    private void ClearModel()
    {
        if (modelInstance != null)
        {
            Destroy(modelInstance);
            modelInstance = null;
        }

        foreach (Material material in runtimeMaterials)
        {
            if (material != null) Destroy(material);
        }
        runtimeMaterials.Clear();

        if (modelRoot != null)
        {
            modelRoot.localScale = Vector3.one;
            modelRoot.localRotation = Quaternion.identity;
        }
    }
}
