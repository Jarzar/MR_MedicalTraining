using TMPro;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class PatientPrescriptionInteractionPoint :
    MonoBehaviour
{
    [Header("Main Controller")]
    [SerializeField]
    private MultiCaseTrainingController trainingController;

    [Header("HUD Prompt")]
    [SerializeField]
    private GameObject interactionPrompt;

    [SerializeField]
    private TMP_Text promptText;

    [SerializeField]
    private string promptMessage =
        "Press E to review the patient and prescription";

    [Header("World Guidance")]
    [SerializeField]
    private GameObject worldMarker;

    [Header("Player")]
    [SerializeField]
    private string playerTag = "Player";

    private bool isAvailable;
    private bool playerInside;

    private void Awake()
    {
        BoxCollider trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;

        SharedStationPrompt.Initialize(interactionPrompt);

        if (worldMarker != null)
        {
            worldMarker.SetActive(false);
        }
    }

    private void Update()
    {
        if (!isAvailable ||
            !playerInside ||
            trainingController == null ||
            !trainingController
                .CanOpenPatientPrescriptionStation())
        {
            HidePrompt();
            return;
        }

        ShowPrompt();

        if (Input.GetKeyDown(KeyCode.E))
        {
            bool opened = trainingController
                .TryOpenPatientPrescriptionStation();

            if (opened)
            {
                SetAvailable(false);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag))
        {
            return;
        }

        playerInside = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag))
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

    public void SetAvailable(bool value)
    {
        isAvailable = value;

        if (worldMarker != null)
        {
            worldMarker.SetActive(value);
        }

        if (!value)
        {
            HidePrompt();
        }
    }

    private void ShowPrompt()
    {
        SharedStationPrompt.Show(
            interactionPrompt, promptText, this, promptMessage);
    }

    private void HidePrompt()
    {
        SharedStationPrompt.Hide(interactionPrompt, this);
    }
}
