using TMPro;
using UnityEngine;

[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class DispensingInteractionPoint : MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private MultiCaseTrainingController trainingController;

    [SerializeField]
    private GameObject interactionPrompt;

    [SerializeField]
    private TMP_Text promptText;

    [SerializeField]
    private GameObject worldMarker;

    [Header("Interaction")]
    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private KeyCode interactionKey = KeyCode.E;

    [SerializeField]
    private string promptMessage =
        "Press E to place the tray";

    private bool isAvailable;
    private bool playerInside;

    private void Awake()
    {
        BoxCollider trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;

        Rigidbody body = GetComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;

        SharedStationPrompt.Initialize(interactionPrompt);
        SetAvailable(false);
    }

    private void Update()
    {
        bool canInteract =
            isAvailable &&
            playerInside &&
            trainingController != null &&
            trainingController.CanDispenseTray();

        if (!canInteract)
        {
            HidePrompt();
            return;
        }

        SharedStationPrompt.Show(
            interactionPrompt,
            promptText,
            this,
            promptMessage);

        if (Input.GetKeyDown(interactionKey) &&
            trainingController.TryDispenseTray())
        {
            SetAvailable(false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other))
        {
            playerInside = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        playerInside = false;
        HidePrompt();
    }

    private void OnDisable()
    {
        playerInside = false;
        HidePrompt();
    }

    public void SetAvailable(bool available)
    {
        isAvailable = available;

        if (worldMarker != null)
        {
            worldMarker.SetActive(available);
        }

        if (!available)
        {
            HidePrompt();
        }
    }

    private bool IsPlayer(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            return true;
        }

        Transform root = other.transform.root;

        return root != null &&
               root.CompareTag(playerTag);
    }

    private void HidePrompt()
    {
        SharedStationPrompt.Hide(interactionPrompt, this);
    }
}