using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class DesktopFirstPersonController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraTransform;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 3f;
    [SerializeField] private float sprintMultiplier = 1.6f;
    [SerializeField] private float gravity = -20f;

    [Header("Mouse Look")]
    [SerializeField] private float lookSensitivity = 2f;
    [SerializeField] private float minimumPitch = -80f;
    [SerializeField] private float maximumPitch = 80f;

    private CharacterController characterController;
    private float cameraPitch;
    private float verticalVelocity;
    private bool mouseLookCancelledUntilRelease;

    public float LookSensitivity { get => lookSensitivity; set => lookSensitivity = Mathf.Clamp(value, 0.25f, 5f); }

    private void Awake()
    {
        characterController =
            GetComponent<CharacterController>();

        if (cameraTransform == null &&
            Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    private void Start()
    {
        SetCursorLocked(false);

        if (cameraTransform != null)
        {
            cameraPitch = NormalizeAngle(
                cameraTransform.localEulerAngles.x);
        }
    }

    private void Update()
    {
        if (PatientSpeechInput.IsEditingTranscript) return;
        if (!Application.isFocused)
        {
            SetCursorLocked(false);
            return;
        }

        HandleMouseLook();
        HandleMovement();
    }

    private void HandleMouseLook()
    {
        bool rightMouseHeld = Input.GetMouseButton(1);

        if (!rightMouseHeld)
        {
            mouseLookCancelledUntilRelease = false;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            mouseLookCancelledUntilRelease = true;
        }

        bool shouldLook =
            rightMouseHeld && !mouseLookCancelledUntilRelease;

        SetCursorLocked(shouldLook);

        if (!shouldLook || cameraTransform == null)
        {
            return;
        }

        float mouseX =
            Input.GetAxis("Mouse X") * lookSensitivity;

        float mouseY =
            Input.GetAxis("Mouse Y") * lookSensitivity;

        transform.Rotate(Vector3.up * mouseX);

        cameraPitch -= mouseY;
        cameraPitch = Mathf.Clamp(
            cameraPitch,
            minimumPitch,
            maximumPitch);

        cameraTransform.localRotation =
            Quaternion.Euler(cameraPitch, 0f, 0f);
    }

    private void HandleMovement()
    {
        if (characterController == null ||
            !characterController.enabled)
        {
            return;
        }

        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        Vector3 movement =
            transform.right * horizontal +
            transform.forward * vertical;

        if (movement.sqrMagnitude > 1f)
        {
            movement.Normalize();
        }

        float currentSpeed =
            Input.GetKey(KeyCode.LeftShift)
                ? walkSpeed * sprintMultiplier
                : walkSpeed;

        if (characterController.isGrounded &&
            verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        verticalVelocity += gravity * Time.deltaTime;

        movement *= currentSpeed;
        movement.y = verticalVelocity;

        characterController.Move(
            movement * Time.deltaTime);
    }

    private static void SetCursorLocked(bool isLocked)
    {
        CursorLockMode desiredState = isLocked
            ? CursorLockMode.Locked
            : CursorLockMode.None;

        if (Cursor.lockState != desiredState)
        {
            Cursor.lockState = desiredState;
        }

        if (Cursor.visible == isLocked)
        {
            Cursor.visible = !isLocked;
        }
    }

    private void OnDisable()
    {
        mouseLookCancelledUntilRelease = true;
        SetCursorLocked(false);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            mouseLookCancelledUntilRelease = true;
            SetCursorLocked(false);
        }
    }

    private static float NormalizeAngle(float angle)
    {
        return angle > 180f
            ? angle - 360f
            : angle;
    }
}
