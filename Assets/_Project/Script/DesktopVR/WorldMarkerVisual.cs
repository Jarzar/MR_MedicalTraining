using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Visuals only. The existing station script still controls SetActive.
/// Keep the working FloorRing transform: rotation (90, 0, 0), scale one.
/// Assign a white material using Sprites/Default to FloorRing.
/// Soft glow is a local feathered halo, not a camera Bloom effect.
/// Label Root is the MarkerCanvas; only its yaw changes during Play.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class WorldMarkerVisual : MonoBehaviour
{
    [Header("Visual References")]
    [SerializeField] private LineRenderer groundRing;
    [SerializeField] private Transform labelRoot;
    [SerializeField] private Camera viewCamera;

    [Header("Ring Size (Meters, With Unit Parent Scale)")]
    [Min(0.05f)]
    [SerializeField] private float radius = 0.4f;

    [Min(0.005f)]
    [SerializeField] private float thickness = 0.04f;

    [Range(16, 128)]
    [SerializeField] private int segments = 64;

    [Header("Ring Color")]
    [SerializeField] private Color ringColor =
        new Color(0.114f, 0.741f, 0.710f, 1f);

    [Header("Slow Brightness Pulse (Play Mode Only)")]
    [SerializeField] private bool enablePulse = true;
    [Min(1f)]
    [SerializeField] private float pulsePeriod = 3f;
    [Range(0f, 0.3f)]
    [SerializeField] private float pulseDepth = 0.15f;

    [Header("Local Soft Glow (Play Mode Only)")]
    [SerializeField] private bool enableSoftGlow = true;
    [Min(0.01f)]
    [SerializeField] private float glowWidth = 0.10f;
    [Range(0f, 0.35f)]
    [SerializeField] private float glowOpacity = 0.18f;

    private bool rebuildPending = true;
    private float pulseStartTime;
    private Vector3[] ringPoints;
    private GameObject glowObject;
    private LineRenderer glowRenderer;
    private LineRenderer glowOwner;
    private Material glowSource;
    private Material glowMaterial;
    private Texture2D glowTexture;
    private bool materialWarningShown;

    private void OnEnable()
    {
        rebuildPending = true;
        pulseStartTime = Time.unscaledTime;
        materialWarningShown = false;
    }

    private void OnValidate()
    {
        radius = Mathf.Max(0.05f, radius);
        thickness = Mathf.Clamp(thickness, 0.005f, radius);
        segments = Mathf.Clamp(segments, 16, 128);
        ringColor.a = 1f;
        pulsePeriod = Mathf.Max(1f, pulsePeriod);
        pulseDepth = Mathf.Clamp(pulseDepth, 0f, 0.3f);
        glowWidth = Mathf.Max(thickness + 0.01f, glowWidth);
        glowOpacity = Mathf.Clamp(glowOpacity, 0f, 0.35f);
        rebuildPending = true;
    }

    private void Update()
    {
        if (rebuildPending && groundRing != null)
        {
            RebuildRing();
        }

        if (groundRing == null)
        {
            ReleaseGlow();
            return;
        }

        if (Application.isPlaying && enableSoftGlow)
            EnsureGlow();
        else if (glowObject != null || glowMaterial != null || glowTexture != null)
            ReleaseGlow();

        float brightness = 1f;
        if (Application.isPlaying && enablePulse)
        {
            float phase = (Time.unscaledTime - pulseStartTime) *
                          Mathf.PI * 2f / Mathf.Max(1f, pulsePeriod);
            float wave = 0.5f - 0.5f * Mathf.Cos(phase);
            brightness = Mathf.Lerp(1f - Mathf.Clamp(pulseDepth, 0f, 0.3f),
                                    1f, wave);
        }

        Color color = new Color(ringColor.r * brightness,
                                ringColor.g * brightness,
                                ringColor.b * brightness, 1f);
        groundRing.startColor = color;
        groundRing.endColor = color;
        if (glowRenderer != null)
        {
            color.a = Mathf.Clamp(glowOpacity, 0f, 0.35f);
            glowRenderer.startColor = color;
            glowRenderer.endColor = color;
        }
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || labelRoot == null || viewCamera == null)
        {
            return;
        }

        // A Canvas is readable from its local -Z side. Aim its +Z away
        // from the camera, while keeping the label upright.
        Vector3 forward = labelRoot.position - viewCamera.transform.position;
        forward.y = 0f;

        if (forward.sqrMagnitude > 0.0001f)
        {
            labelRoot.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
    }

    [ContextMenu("Rebuild Ring")]
    private void RebuildRing()
    {
        if (groundRing == null)
        {
            return;
        }

        int pointCount = Mathf.Clamp(segments, 16, 128);
        float safeRadius = Mathf.Max(0.05f, radius);
        float safeThickness = Mathf.Clamp(thickness, 0.005f, safeRadius);
        ringPoints = new Vector3[pointCount];

        for (int i = 0; i < pointCount; i++)
        {
            float angle = (Mathf.PI * 2f * i) / pointCount;
            ringPoints[i] = new Vector3(
                Mathf.Cos(angle) * safeRadius,
                Mathf.Sin(angle) * safeRadius,
                0f);
        }

        ConfigureLine(groundRing, safeThickness);
        if (glowRenderer != null)
            ConfigureLine(glowRenderer, Mathf.Max(safeThickness + 0.01f, glowWidth));
        rebuildPending = false;
    }

    private void ConfigureLine(LineRenderer line, float width)
    {
        line.useWorldSpace = false;
        line.loop = true;
        line.alignment = LineAlignment.TransformZ;
        line.textureMode = LineTextureMode.Stretch;
        line.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        line.widthMultiplier = width;
        line.numCornerVertices = 2;
        line.numCapVertices = 0;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = ringPoints.Length;
        line.SetPositions(ringPoints);
    }

    private void EnsureGlow()
    {
        Material source = groundRing.sharedMaterial;
        if (glowRenderer != null && glowOwner == groundRing && glowSource == source)
            return;

        ReleaseGlow();
        if (source == null || source.shader == null ||
            source.shader.name != "Sprites/Default")
        {
            if (!materialWarningShown)
            {
                Debug.LogWarning("WorldMarkerVisual: assign a white material " +
                    "using Sprites/Default to FloorRing for pulse and soft glow.", this);
                materialWarningShown = true;
            }
            return;
        }

        if (ringPoints == null || ringPoints.Length < 3)
            RebuildRing();

        // Fade across the line width, with transparent outer edges.
        const int textureHeight = 64;
        glowTexture = new Texture2D(2, textureHeight, TextureFormat.RGBA32, false);
        glowTexture.name = "WorldMarkerSoftEdge_Runtime";
        glowTexture.hideFlags = HideFlags.DontSave;
        glowTexture.wrapMode = TextureWrapMode.Clamp;
        glowTexture.filterMode = FilterMode.Bilinear;
        Color32[] pixels = new Color32[2 * textureHeight];
        for (int y = 0; y < textureHeight; y++)
        {
            float distance = Mathf.Abs(2f * y / (textureHeight - 1f) - 1f);
            float falloff = 1f - Mathf.SmoothStep(0f, 1f, distance);
            byte alpha = (byte)Mathf.RoundToInt(falloff * 255f);
            pixels[y * 2] = pixels[y * 2 + 1] = new Color32(255, 255, 255, alpha);
        }
        glowTexture.SetPixels32(pixels);
        glowTexture.Apply(false, true);

        // Clone only for the halo; never modify the shared material asset.
        glowMaterial = new Material(source);
        glowMaterial.name = "WorldMarkerGlow_Runtime";
        glowMaterial.hideFlags = HideFlags.DontSave;
        glowMaterial.color = Color.white;
        glowMaterial.mainTexture = glowTexture;
        glowMaterial.mainTextureScale = Vector2.one;
        glowMaterial.mainTextureOffset = Vector2.zero;

        glowObject = new GameObject("WorldMarkerGlow_Runtime");
        glowObject.hideFlags = HideFlags.DontSave;
        glowObject.layer = groundRing.gameObject.layer;
        glowObject.transform.SetParent(groundRing.transform, false);
        glowRenderer = glowObject.AddComponent<LineRenderer>();
        glowRenderer.sharedMaterial = glowMaterial;
        glowRenderer.sortingLayerID = groundRing.sortingLayerID;
        glowRenderer.sortingOrder = groundRing.sortingOrder - 1;
        glowOwner = groundRing;
        glowSource = source;
        ConfigureLine(glowRenderer, Mathf.Max(thickness + 0.01f, glowWidth));
    }

    private void OnDisable()
    {
        ReleaseGlow();
        if (groundRing != null)
        {
            Color color = new Color(ringColor.r, ringColor.g, ringColor.b, 1f);
            groundRing.startColor = color;
            groundRing.endColor = color;
        }
    }

    private void OnDestroy()
    {
        ReleaseGlow();
    }

    private void ReleaseGlow()
    {
        if (glowObject != null)
        {
            glowObject.SetActive(false);
            DestroyOwned(glowObject);
        }
        DestroyOwned(glowMaterial);
        DestroyOwned(glowTexture);
        glowObject = null;
        glowRenderer = null;
        glowOwner = null;
        glowSource = null;
        glowMaterial = null;
        glowTexture = null;
    }

    private static void DestroyOwned(Object ownedObject)
    {
        if (ownedObject == null) return;
        if (Application.isPlaying) Destroy(ownedObject);
        else DestroyImmediate(ownedObject);
    }
}
