using UnityEngine;

public sealed class MedicineShelfOption : MonoBehaviour
{
    [Header("Medicine Choice")]
    [Range(0, 2)]
    [SerializeField]
    private int choiceIndex;

    [SerializeField]
    private Transform visualRoot;

    [Header("Hover")]
    [Min(1f)]
    [SerializeField]
    private float hoverScaleMultiplier = 1.08f;

    [Header("Transform When Placed on Tray")]
    [Tooltip("Position offset relative to MedicineSlot01. Does not move the shelf model.")]
    [SerializeField]
    private Vector3 trayLocalPosition = Vector3.zero;

    [Tooltip("Extra rotation added to the model's original local rotation.")]
    [SerializeField]
    private Vector3 trayLocalEulerAngles = Vector3.zero;

    [Tooltip("Size multiplier for the tray copy: (1,1,1) keeps the original model scale; (0.5,0.5,0.5) halves it. Keep the slot and its parents at scale (1,1,1).")]
    [SerializeField]
    private Vector3 trayLocalScale = Vector3.one;

    private Vector3 originalVisualScale;
    private Quaternion originalVisualRotation;
    private bool originalTransformCached;

    public int ChoiceIndex => choiceIndex;

    private void Awake()
    {
        if (!TryCacheOriginalTransform())
        {
            Debug.LogError(
                $"Visual Root is missing on {name}.", this);
        }
    }

    private void OnDisable()
    {
        if (originalTransformCached && visualRoot != null)
        {
            visualRoot.localScale = originalVisualScale;
        }
    }

    public void SetHovered(bool hovered)
    {
        if (!TryCacheOriginalTransform())
        {
            return;
        }

        visualRoot.localScale = hovered
            ? originalVisualScale * hoverScaleMultiplier
            : originalVisualScale;
    }

    public GameObject CreateTrayCopy(Transform traySlot)
    {
        if (!TryCacheOriginalTransform())
        {
            Debug.LogError(
                $"Cannot create tray copy: Visual Root is missing on {name}.", this);
            return null;
        }

        if (traySlot == null)
        {
            Debug.LogError(
                $"Cannot create tray copy for {name}: tray slot is missing.", this);
            return null;
        }

        GameObject copy = Instantiate(
            visualRoot.gameObject,
            traySlot,
            false);

        copy.name = $"{name}_TrayVisual";

        copy.transform.localPosition = trayLocalPosition;
        copy.transform.localRotation =
            originalVisualRotation * Quaternion.Euler(trayLocalEulerAngles);

        // Use the resting scale, not the temporarily enlarged hover scale.
        copy.transform.localScale =
            Vector3.Scale(originalVisualScale, trayLocalScale);

        Collider[] colliders =
            copy.GetComponentsInChildren<Collider>(true);

        foreach (Collider item in colliders)
        {
            item.enabled = false;
            Destroy(item);
        }

        Rigidbody[] rigidbodies =
            copy.GetComponentsInChildren<Rigidbody>(true);

        foreach (Rigidbody item in rigidbodies)
        {
            item.detectCollisions = false;
            item.useGravity = false;
            item.isKinematic = true;
            Destroy(item);
        }

        return copy;
    }

    private bool TryCacheOriginalTransform()
    {
        if (visualRoot == null)
        {
            return false;
        }

        if (!originalTransformCached)
        {
            originalVisualScale = visualRoot.localScale;
            originalVisualRotation = visualRoot.localRotation;
            originalTransformCached = true;
        }

        return true;
    }
}
