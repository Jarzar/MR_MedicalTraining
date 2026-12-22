using UnityEngine;

public sealed class TrayCarryController : MonoBehaviour
{
    [Header("Tray References")]
    [SerializeField]
    private Transform trayRoot;

    [SerializeField]
    private Transform carryAnchor;

    [Header("Carried Transform")]
    [SerializeField]
    private Vector3 carriedLocalPosition =
        Vector3.zero;

    [SerializeField]
    private Vector3 carriedLocalEulerAngles =
        Vector3.zero;

    [SerializeField]
    private Vector3 carriedLocalScale =
        Vector3.one;

    [Header("Level carrying (scene 12)")]
    public bool keepLevelWhileCarrying;
    public Transform carryBody;
    public Vector3 levelCarryOffset = new Vector3(0.20f, -0.76f, 0.78f);
    private void LateUpdate()
    {
        if (!IsCarrying || !keepLevelWhileCarrying || carryAnchor == null || trayRoot == null) return;
        Transform body = carryBody != null ? carryBody : carryAnchor;
        Quaternion yaw = Quaternion.Euler(0, body.eulerAngles.y, 0);
        trayRoot.position = carryAnchor.parent.position + yaw * levelCarryOffset;
        trayRoot.rotation = yaw * Quaternion.Euler(carriedLocalEulerAngles);
    }
    private Transform initialParent;
    private Vector3 initialLocalPosition;
    private Quaternion initialLocalRotation;
    private Vector3 initialLocalScale;

    public bool IsCarrying { get; private set; }

    private void Awake()
    {
        if (trayRoot == null)
        {
            Debug.LogError(
                "Tray Root has not been assigned.");
            return;
        }

        initialParent = trayRoot.parent;
        initialLocalPosition = trayRoot.localPosition;
        initialLocalRotation = trayRoot.localRotation;
        initialLocalScale = trayRoot.localScale;
    }

    public bool TakeTray()
    {
        if (trayRoot == null || carryAnchor == null)
        {
            Debug.LogError(
                "Tray Root or Carry Anchor is missing.");
            return false;
        }

        if (IsCarrying)
        {
            return true;
        }

        trayRoot.SetParent(carryAnchor, false);
        trayRoot.localPosition = carriedLocalPosition;
        trayRoot.localRotation = Quaternion.Euler(
            carriedLocalEulerAngles);
        trayRoot.localScale = carriedLocalScale;

        IsCarrying = true;
        return true;
    }

    public bool PlaceTray(Transform destination)
    {
        if (trayRoot == null || destination == null)
        {
            Debug.LogError(
                "Cannot place tray: Tray Root or destination is missing.",
                this);

            return false;
        }

        if (!IsCarrying)
        {
            return false;
        }

        trayRoot.SetParent(destination, false);

        trayRoot.localPosition = Vector3.zero;
        trayRoot.localRotation = Quaternion.identity;
        trayRoot.localScale = initialLocalScale;

        IsCarrying = false;

        return true;
    }

    public void ResetTray()
    {
        if (trayRoot == null)
        {
            return;
        }

        trayRoot.SetParent(initialParent, false);
        trayRoot.localPosition = initialLocalPosition;
        trayRoot.localRotation = initialLocalRotation;
        trayRoot.localScale = initialLocalScale;

        IsCarrying = false;
    }
}
