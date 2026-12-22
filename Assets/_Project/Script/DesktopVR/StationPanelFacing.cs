using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attach to HomeUIAnchor, PatientPrescriptionUIAnchor or DispensingUIAnchor.
/// Rotates each root World Space Canvas below the anchor around its own pivot.
/// Never rotates the anchor or writes any position, scale, size, or stage state.
/// Inactive stages are cached but are only rotated when shown during Play.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(1000)]
public sealed class StationPanelFacing : MonoBehaviour
{
    [Header("Player Camera")]
    [Tooltip("Assign DesktopCamera, not the legacy MoverioCamera.")]
    [SerializeField] private Camera viewCamera;

    [Header("Y Rotation Only")]
    [Tooltip("Degrees per second. Zero means instant facing.")]
    [Min(0f)]
    [SerializeField] private float rotationSpeed = 180f;

    [Tooltip("Immediately face the player when a Canvas becomes active.")]
    [SerializeField] private bool snapOnShow = true;

    [Tooltip("Normally zero. Use 180 only if the Canvas faces backwards.")]
    [Range(-180f, 180f)]
    [SerializeField] private float yawOffset = 0f;

    private sealed class PanelState
    {
        public Canvas Canvas;
        public float WorldPitch;
        public float WorldRoll;
        public bool WasVisible;
    }

    private readonly List<PanelState> panels = new List<PanelState>();

    private void OnEnable()
    {
        RefreshCanvasList();
    }

    private void Start()
    {
        if (viewCamera == null)
        {
            Debug.LogWarning("StationPanelFacing: assign DesktopCamera to View Camera.", this);
        }

        if (panels.Count == 0)
        {
            Debug.LogWarning("StationPanelFacing: no root World Space Canvas found " +
                "under this anchor. Check the Canvas Render Mode and hierarchy.", this);
        }
    }

    [ContextMenu("Refresh Canvas List")]
    public void RefreshCanvasList()
    {
        panels.Clear();
        Canvas[] found = GetComponentsInChildren<Canvas>(true);

        foreach (Canvas canvas in found)
        {
            // A nested Canvas inherits rotation from its root Canvas.
            // Skipping it prevents the same UI hierarchy being rotated twice.
            if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.WorldSpace)
                continue;

            Vector3 angles = canvas.transform.eulerAngles;
            panels.Add(new PanelState
            {
                Canvas = canvas,
                WorldPitch = angles.x,
                WorldRoll = angles.z,
                WasVisible = false
            });
        }
    }

    private void OnTransformChildrenChanged()
    {
        if (Application.isPlaying)
            RefreshCanvasList();
    }

    private void LateUpdate()
    {
        if (viewCamera == null)
            return;

        Vector3 cameraPosition = viewCamera.transform.position;
        float maxStep = Mathf.Max(0f, rotationSpeed) * Time.unscaledDeltaTime;

        foreach (PanelState panel in panels)
        {
            Canvas canvas = panel.Canvas;
            if (canvas == null || !canvas.isActiveAndEnabled ||
                canvas.renderMode != RenderMode.WorldSpace)
            {
                panel.WasVisible = false;
                continue;
            }

            Transform panelTransform = canvas.transform;

            // Unity UI is readable from its local -Z side, so its +Z points
            // away from the camera. Ignore height to change yaw only.
            Vector3 forward = panelTransform.position - cameraPosition;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                panel.WasVisible = false;
                continue;
            }

            float targetYaw = Mathf.Atan2(forward.x, forward.z) *
                              Mathf.Rad2Deg + yawOffset;
            bool snap = (snapOnShow && !panel.WasVisible) || rotationSpeed <= 0f;
            float yaw = snap ? targetYaw : Mathf.MoveTowardsAngle(
                panelTransform.eulerAngles.y, targetYaw, maxStep);

            // Keep the Canvas pivot at its existing world position.
            // Preserve its original X/Z tilt; only the world Y angle changes.
            panelTransform.rotation = Quaternion.Euler(panel.WorldPitch, yaw, panel.WorldRoll);
            panel.WasVisible = true;
        }
    }
}
