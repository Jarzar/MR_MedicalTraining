using TMPro;
using UnityEngine;

public sealed class DesktopMedicineMouseInteractor :
    MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private Camera interactionCamera;

    [SerializeField]
    private MultiCaseTrainingController trainingController;

    [SerializeField]
    private TMP_Text hoveredMedicineText;

    [Header("Raycast")]
    [Min(0.5f)]
    [SerializeField]
    private float maximumDistance = 3f;

    [SerializeField]
    private LayerMask raycastMask = ~0;

    [Header("Text")]
    [SerializeField]
    private string defaultHoverText =
        "Point at a medicine";

    public ClinicalTrainingWorkspace workspace;
    private MedicineShelfOption hoveredOption;

    private void Start()
    {
        SetHoverText(defaultHoverText);
    }

    private void Update()
    {
        if (interactionCamera == null ||
            trainingController == null)
        {
            ClearHoveredOption();
            return;
        }

        if ((workspace != null && workspace.IsReadingPrescription) || !trainingController.CanSelectMedicineFromShelf())
        {
            ClearHoveredOption();
            return;
        }

        Ray ray = interactionCamera.ScreenPointToRay(
            Input.mousePosition);

        if (!Physics.Raycast(
                ray,
                out RaycastHit hit,
                maximumDistance,
                raycastMask,
                QueryTriggerInteraction.Ignore))
        {
            ClearHoveredOption();
            return;
        }

        MedicineShelfOption option =
            hit.collider.GetComponentInParent<
                MedicineShelfOption>();

        if (option == null)
        {
            ClearHoveredOption();
            return;
        }

        SetHoveredOption(option);

        if (Input.GetMouseButtonDown(0) && (UnityEngine.EventSystems.EventSystem.current == null || !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))
        {
            TrySelectHoveredOption();
        }
    }

    private void SetHoveredOption(
        MedicineShelfOption nextOption)
    {
        if (hoveredOption == nextOption)
        {
            return;
        }

        ClearHoveredOption();

        hoveredOption = nextOption;
        hoveredOption.SetHovered(true);

        string displayName =
            trainingController.GetMedicineChoiceDisplayName(
                hoveredOption.ChoiceIndex);

        SetHoverText(
            $"{displayName}\nLeft-click to select");
    }

    private void TrySelectHoveredOption()
    {
        if (hoveredOption == null)
        {
            return;
        }

        if (trainingController.TrySelectMedicineFromShelf(
                hoveredOption))
        {
            ClearHoveredOption();
        }
    }

    private void ClearHoveredOption()
    {
        if (hoveredOption != null)
        {
            hoveredOption.SetHovered(false);
            hoveredOption = null;
        }

        SetHoverText(defaultHoverText);
    }

    private void SetHoverText(string message)
    {
        if (hoveredMedicineText == null)
        {
            return;
        }

        bool shouldShow =
            !string.IsNullOrWhiteSpace(message);

        hoveredMedicineText.gameObject.SetActive(shouldShow);

        if (shouldShow)
        {
            hoveredMedicineText.text = message;
        }
    }
}