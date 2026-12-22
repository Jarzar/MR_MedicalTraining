using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class MultiCaseTrainingController : MonoBehaviour
{
    public enum AppState
    {
        Home,
        Prepare,
        Scan,
        Analyzing,
        Result,
        Medicine,
        Feedback,
        Summary
    }

    [System.Serializable]
    private sealed class UiTextSettings
    {
        [Header("HUD Labels")]
        public string hudCaseLabel = "CASE";
        public string hudStepLabel = "STEP";
        public string hudOfLabel = "OF";

        [Header("HUD Status Indicator")]
        [Tooltip("Kosongkan jika ikon titik status tidak ingin ditampilkan.")]
        public string hudStatusIndicator = "<color=#58E89B>●</color>";

        [Header("HUD Status Text")]
        public string homeStatus = "SYSTEM READY";
        public string prepareStatus = "CASE LOADED";
        public string scanStatus = "CHECK PRESCRIPTION";
        public string analyzingStatus = "PREPARING CASE";
        public string resultStatus = "PRESCRIPTION VERIFIED";
        public string medicineStatus = "SELECT MEDICINE";
        public string feedbackStatus = "ANSWER RECORDED";
        public string summaryStatus = "CASE COMPLETE";

        [Header("Prepare and Prescription Check")]
        public string prepareCaseLabel = "Case";
        public string prepareOfLabel = "of";

        [TextArea(2, 4)]
        public string initialScanInstruction =
            "Review the prescription, then press Confirm Prescription.";

        [TextArea(2, 4)]
        public string retryScanInstruction =
            "Review the prescription again, then confirm when finished.";

        [Header("Prescription Labels")]
        public string patientLabel = "Patient";
        public string diagnosisLabel = "Diagnosis";
        public string medicineLabel = "Prescribed Medicine";
        public string strengthLabel = "Strength";
        public string dosageFormLabel = "Dosage Form";
        public string quantityLabel = "Quantity";
        public string directionsLabel = "Directions";

        [Header("Medicine Stage")]
        public string notSelectedText = "Not selected";

        [Header("VR Objective Guide")]
        public string homeObjective =
            "Start the training";

        public string patientStationObjective =
            "Approach the patient and prescription counter";

        public string patientReviewObjective =
            "Review the patient information";

        public string prescriptionReviewObjective =
            "Review and confirm the prescription";

        public string analyzingObjective =
            "Checking prescription...";

        public string resultObjective =
            "Review the prescription result";

        public string medicineTravelObjective =
            "Take the tray and go to the medicine shelf";

        [TextArea(2, 3)]
        public string medicineSelectionObjective =
            "Select the prescribed medicine from the shelf";

        public string dispensingTravelObjective =
            "Take the selected medicine to the dispensing counter";

        [Header("Dispensing Objectives")]

        [TextArea(1, 3)]
        public string dispensingFeedbackObjective =
            "Review the dispensing feedback";

        [TextArea(1, 3)]
        public string dispensingSummaryObjective =
            "Review your training results";

        [Header("Feedback Stage")]
        public string correctSelectionTitle = "Correct Selection";
        public string incorrectSelectionTitle = "Incorrect Selection";

    }

    private const int TotalUserSteps = 5;
    private const string PrescriptionReviewedDecision =
        "PRESCRIPTION_REVIEWED";

    [Header("Stages")]
    [SerializeField] private GameObject homePanel;
    [SerializeField] private GameObject preparePanel;
    [SerializeField] private GameObject scanPanel;
    [SerializeField] private GameObject analyzingPanel;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private GameObject medicinePanel;
    [SerializeField] private GameObject feedbackPanel;
    [SerializeField] private GameObject summaryPanel;

    [Header("HUD")]
    [SerializeField] private TMP_Text caseIndicatorText;
    [SerializeField] private TMP_Text stepIndicatorText;
    [SerializeField] private TMP_Text systemStatusText;

    [Header("VR Contextual Interaction")]
    [SerializeField]
    private TMP_Text objectiveText;

    [SerializeField]
    private PatientPrescriptionInteractionPoint
        patientPrescriptionPoint;

    [SerializeField]
    private PharmacyInteractionPoint pharmacyPoint;

    [SerializeField]
    private DesktopInteractionModeController
        desktopInteractionMode;

    [SerializeField] private JanTrainingAi janTrainingAi;

    [Header("VR Training Tray")]
    [SerializeField]
    private TrayCarryController trayCarryController;

    [SerializeField]
    private GameObject trayPrescriptionCardCanvas;

    [SerializeField]
    private TMP_Text trayPrescriptionDetailsText;

    [Header("Tray Medicine Slot")]
    [SerializeField] private Transform medicineSlot01;

    [Header("Desktop Dispensing")]
    [SerializeField]
    private DispensingInteractionPoint dispensingPoint;

    [SerializeField]
    private Transform trayPlaceAnchor;

    private bool awaitingDispensing;

    [Header("UI Text Settings")]
    [SerializeField] private UiTextSettings uiText =
        new UiTextSettings();

    [Header("Services")]
    [SerializeField] private SessionLogger sessionLogger;
    [SerializeField] private Phase3MetricsLogger metricsLogger;
    [SerializeField] private EvaluationManager evaluationManager;

    [Header("Evaluation Identity")]
    [SerializeField] private string traineeId = "Trainee-001";

    [Header("Case Data")]
    [SerializeField] private TrainingCaseLibrary caseLibrary;

    [Range(3, 5)]
    [SerializeField] private int targetCaseCount = 3;

    [Header("Prepare Texts")]
    [SerializeField] private TMP_Text caseCounterText;
    [SerializeField] private TMP_Text caseTitleText;
    [SerializeField] private TMP_Text instructionText;

    [Header("Scan - Prescription Check")]
    [SerializeField] private TMP_Text prescriptionCheckText;
    [SerializeField] private TMP_Text scanStatusText;
    [FormerlySerializedAs("prescriptionValidButton")]
    [SerializeField] private Button confirmPrescriptionButton;

    [SerializeField] private Color neutralScanStatusColor = Color.white;
    [SerializeField] private Color correctScanStatusColor =
        new Color(0.35f, 1f, 0.55f);

    [Min(0f)]
    [SerializeField] private float prescriptionFeedbackDelaySeconds = 0.6f;

    [Min(0f)]
    [SerializeField] private float prescriptionCheckDelaySeconds = 0.8f;

    [Header("Result Stage")]
    [FormerlySerializedAs("confidenceText")]
    [SerializeField] private TMP_Text prescriptionDetailsText;

    [SerializeField] private Button continueToMedicineButton;
    [SerializeField] private Button retryScanButton;

    [Header("Medicine")]
    [SerializeField] private TMP_Text medicineAText;
    [SerializeField] private TMP_Text medicineBText;
    [SerializeField] private TMP_Text medicineCText;
    [SerializeField] private TMP_Text hintText;
    [SerializeField] private Button hintButton;

    [Header("Feedback and Summary")]
    [SerializeField] private TMP_Text feedbackTitleText;
    [SerializeField] private TMP_Text feedbackBodyText;
    [SerializeField] private TMP_Text summaryText;
    [SerializeField] private EvaluationSummaryUI evaluationSummaryUI;
    [SerializeField] private Button nextCaseButton;
    [SerializeField] private Button finishSessionButton;

    public AppState CurrentState => currentState;
    public bool IsStagePanelVisible => stagePanelVisible;
    public string ActiveCaseId => currentCase != null ? currentCase.caseId : "";
    public string CurrentPrescription => currentCase != null ? BuildPrescriptionDetails() : "";

    private AppState currentState;
    private TrainingCaseDefinition currentCase;
    private bool stagePanelVisible;

    private int currentCaseIndex;
    private int sessionCaseCount;
    private int nextHintIndex;
    private int caseHintsUsed;
    private int correctCount;

    private string selectedMedicine = string.Empty;
    private bool answerWasCorrect;
    private bool scanInProgress;
    private bool prescriptionDecisionLocked;
    private bool medicineSelectionLocked;
    private bool caseEvaluationFinished;
    private GameObject trayMedicineInstance;

    private void Start()
    {
        ResetDispensingState();

        selectedMedicine = uiText.notSelectedText;

        ResetTrainingTray();
        SetActive(trayPrescriptionCardCanvas, false);
        SetObjective(uiText.homeObjective);

        if (desktopInteractionMode != null)
        {
            desktopInteractionMode.EnterUiMode();
        }

        SetState(AppState.Home);
    }

    public void StartSession()
    {
        if (caseLibrary == null || caseLibrary.Count == 0)
        {
            Debug.LogError("Case Library is empty or has not been assigned.");
            return;
        }

        sessionCaseCount = Mathf.Min(targetCaseCount, caseLibrary.Count);
        currentCaseIndex = 0;
        correctCount = 0;

        if (metricsLogger != null)
        {
            metricsLogger.BeginSession();
        }

        if (evaluationManager != null)
        {
            evaluationManager.StartSession(traineeId);
        }

        LogEvent("SESSION_START", "PRESCRIPTION_TRAINING", sessionCaseCount);
        PrepareCurrentCase();
    }

    public bool CanOpenPatientPrescriptionStation()
    {
        return currentCase != null &&
               currentState == AppState.Prepare &&
               !stagePanelVisible;
    }

    public bool TryOpenPatientPrescriptionStation()
    {
        if (!CanOpenPatientPrescriptionStation())
        {
            return false;
        }

        stagePanelVisible = true;
        ApplyStageVisibility();

        if (patientPrescriptionPoint != null)
        {
            patientPrescriptionPoint.SetAvailable(false);
        }

        if (desktopInteractionMode != null)
        {
            desktopInteractionMode.EnterUiMode();
        }

        SetObjective(
            uiText.patientReviewObjective);

        LogEvent(
            "PATIENT_PRESCRIPTION_STATION_OPENED",
            currentCase.caseId,
            1f);

        if (janTrainingAi != null) janTrainingAi.OpenPatientChat(currentCase.caseId);

        return true;
    }

    public bool CanOpenPharmacyStation()
    {
        return currentCase != null &&
               currentState == AppState.Medicine &&
               !stagePanelVisible &&
               !medicineSelectionLocked &&
               trayCarryController != null &&
               trayCarryController.IsCarrying;
    }

    public bool TryOpenPharmacyStation()
    {
        if (!CanOpenPharmacyStation())
        {
            return false;
        }

        stagePanelVisible = true;
        ApplyStageVisibility();

        if (pharmacyPoint != null)
        {
            pharmacyPoint.SetAvailable(false);
        }

        if (desktopInteractionMode != null)
        {
            desktopInteractionMode.EnterNavigationMode();
        }

        SetObjective(uiText.medicineSelectionObjective);

        LogEvent(
            "PHARMACY_STATION_OPENED",
            currentCase.caseId,
            1f);

        return true;
    }

    private void PrepareCurrentCase()
    {
        if (janTrainingAi != null) janTrainingAi.ResetPanels();

        ResetDispensingState();

        currentCase = caseLibrary.GetCase(currentCaseIndex);

        if (!TryValidateCurrentCase())
        {
            SetState(AppState.Home);
            return;
        }

        nextHintIndex = 0;
        caseHintsUsed = 0;
        selectedMedicine = uiText.notSelectedText;
        answerWasCorrect = false;
        scanInProgress = false;
        prescriptionDecisionLocked = false;
        medicineSelectionLocked = false;
        caseEvaluationFinished = false;

        caseCounterText.text =
            $"{uiText.prepareCaseLabel} {currentCaseIndex + 1} " +
            $"{uiText.prepareOfLabel} {sessionCaseCount}";

        caseTitleText.text = currentCase.caseTitle;
        instructionText.text = currentCase.preparationInstruction;

        PreparePrescriptionCheckUi(false);

        prescriptionDetailsText.text = string.Empty;
        hintText.text = string.Empty;

        continueToMedicineButton.gameObject.SetActive(false);
        retryScanButton.gameObject.SetActive(false);

        ClearTrayMedicine();
        ResetTrainingTray();
        SetActive(trayPrescriptionCardCanvas, false);

        if (pharmacyPoint != null)
        {
            pharmacyPoint.SetAvailable(false);
        }

        if (evaluationManager != null)
        {
            if (!evaluationManager.IsSessionActive)
            {
                evaluationManager.StartSession(traineeId);
            }

            evaluationManager.StartCase(currentCase.caseId);
        }

        SetState(AppState.Prepare, false);

        if (patientPrescriptionPoint != null)
        {
            patientPrescriptionPoint.SetAvailable(true);
        }

        if (desktopInteractionMode != null)
        {
            desktopInteractionMode.EnterNavigationMode();
        }

        SetObjective(uiText.patientStationObjective);
    }

    public void ContinueToScan()
    {
        if (!TryValidateCurrentCase())
        {
            return;
        }

        PreparePrescriptionCheckUi(false);
        LogEvent("PRESCRIPTION_CHECK_START", currentCase.caseId, 0f);
        SetObjective(uiText.prescriptionReviewObjective);
        SetState(AppState.Scan);
    }

    // Wrapper untuk menjaga referensi On Click lama tetap berfungsi.
    public void Scan()
    {
        ConfirmPrescriptionReview();
    }

    // Wrapper untuk menjaga referensi tombol lama tetap berfungsi.
    public void ChoosePrescriptionValid()
    {
        ConfirmPrescriptionReview();
    }

    public void ConfirmPrescriptionReview()
    {
        if (scanInProgress || prescriptionDecisionLocked)
        {
            return;
        }

        if (!TryValidateCurrentCase())
        {
            return;
        }

        prescriptionDecisionLocked = true;
        SetConfirmPrescriptionButtonInteractable(false);

        if (evaluationManager != null)
        {
            evaluationManager.RecordPrescriptionCheck(
                PrescriptionReviewedDecision,
                true);
        }

        LogEvent(
            "PRESCRIPTION_REVIEW_COMPLETED",
            currentCase.caseId,
            1f);

        if (scanStatusText != null)
        {
            scanStatusText.text = "Prescription review completed.";
            scanStatusText.color = correctScanStatusColor;
        }

        StartCoroutine(PrescriptionCheckRoutine());
    }

    private IEnumerator PrescriptionCheckRoutine()
    {
        scanInProgress = true;

        if (prescriptionFeedbackDelaySeconds > 0f)
        {
            yield return new WaitForSecondsRealtime(
                prescriptionFeedbackDelaySeconds);
        }

        SetObjective(uiText.analyzingObjective);
        SetState(AppState.Analyzing);

        if (prescriptionCheckDelaySeconds > 0f)
        {
            yield return new WaitForSecondsRealtime(
                prescriptionCheckDelaySeconds);
        }

        ShowPreparedPrescriptionResult();
    }

    private void ShowPreparedPrescriptionResult()
    {
        scanInProgress = false;

        if (!TryValidateCurrentCase())
        {
            prescriptionDecisionLocked = false;
            SetConfirmPrescriptionButtonInteractable(true);
            SetState(AppState.Scan);
            return;
        }

        prescriptionDetailsText.text = BuildPrescriptionDetails();

        continueToMedicineButton.gameObject.SetActive(true);
        retryScanButton.gameObject.SetActive(true);

        LogEvent("PRESCRIPTION_READY", currentCase.caseId, 1f);
        SetObjective(uiText.resultObjective);
        SetState(AppState.Result);
    }

    public void RetryScan()
    {
        scanInProgress = false;
        prescriptionDecisionLocked = false;

        continueToMedicineButton.gameObject.SetActive(false);
        retryScanButton.gameObject.SetActive(false);

        PreparePrescriptionCheckUi(true);
        SetObjective(uiText.prescriptionReviewObjective);
        SetState(AppState.Scan);
    }

    public void ContinueToMedicine()
    {
        if (!TryValidateCurrentCase())
        {
            return;
        }

        if (trayCarryController == null)
        {
            Debug.LogError(
                "Tray Carry Controller has not been assigned.");
            return;
        }

        if (!trayCarryController.TakeTray())
        {
            return;
        }

        if (trayPrescriptionDetailsText != null)
        {
            trayPrescriptionDetailsText.text =
                BuildPrescriptionDetails();
        }

        SetActive(trayPrescriptionCardCanvas, true);

        SetText(
            medicineAText,
            currentCase.medicineChoices[0].displayName);

        SetText(
            medicineBText,
            currentCase.medicineChoices[1].displayName);

        SetText(
            medicineCText,
            currentCase.medicineChoices[2].displayName);

        nextHintIndex = 0;
        caseHintsUsed = 0;
        SetText(hintText, string.Empty);

        if (hintButton != null)
        {
            hintButton.interactable = HasAvailableHint();
        }

        SetState(AppState.Medicine, false);

        if (pharmacyPoint != null)
        {
            pharmacyPoint.SetAvailable(true);
        }

        if (desktopInteractionMode != null)
        {
            desktopInteractionMode.EnterNavigationMode();
        }

        SetObjective(uiText.medicineTravelObjective);

        if (evaluationManager != null)
        {
            evaluationManager.RecordTrayActivity("TRAINING_TRAY_TAKEN");
        }

        LogEvent("TRAINING_TRAY_TAKEN", currentCase.caseId, 1f);
    }

    public void ShowHint()
    {
        if (!TryTakeNextHint(out string nextHint))
        {
            hintButton.interactable = false;
            return;
        }

        hintText.text = nextHint;
        caseHintsUsed++;

        hintButton.interactable = HasAvailableHint();

        if (evaluationManager != null)
        {
            evaluationManager.RecordHint("MedicineStage");
        }

        LogEvent("HINT_USED", currentCase.caseId, caseHintsUsed);
    }

    public bool CanSelectMedicineFromShelf()
    {
        return currentCase != null &&
               currentState == AppState.Medicine &&
               stagePanelVisible &&
               !medicineSelectionLocked &&
               trayCarryController != null &&
               trayCarryController.IsCarrying;
    }

    public string GetMedicineChoiceDisplayName(
        int choiceIndex)
    {
        if (currentCase == null ||
            currentCase.medicineChoices == null ||
            choiceIndex < 0 ||
            choiceIndex >= currentCase.medicineChoices.Length)
        {
            return "Medicine";
        }

        return currentCase
            .medicineChoices[choiceIndex]
            .displayName;
    }

    public bool TrySelectMedicineFromShelf(
        MedicineShelfOption option)
    {
        if (!CanSelectMedicineFromShelf() ||
            option == null)
        {
            return false;
        }

        if (medicineSlot01 == null)
        {
            Debug.LogError(
                "Medicine Slot 01 has not been assigned.");
            return false;
        }

        int selectedIndex = option.ChoiceIndex;

        ClearTrayMedicine();

        GameObject trayCopy =
            option.CreateTrayCopy(medicineSlot01);

        if (trayCopy == null)
        {
            Debug.LogError(
                "Failed to create medicine copy for tray.");
            return false;
        }

        if (!TryRecordMedicineSelection(selectedIndex))
        {
            Destroy(trayCopy);
            return false;
        }

        trayMedicineInstance = trayCopy;

        stagePanelVisible = false;
        ApplyStageVisibility();

        if (desktopInteractionMode != null)
        {
            desktopInteractionMode.EnterNavigationMode();
        }

        SetObjective(uiText.dispensingTravelObjective);

        awaitingDispensing = true;

        if (dispensingPoint != null)
        {
            dispensingPoint.SetAvailable(true);
        }

        if (evaluationManager != null)
        {
            evaluationManager.RecordTrayActivity(
                "MEDICINE_PLACED_ON_TRAY",
                currentCase.medicineChoices[selectedIndex].optionId);
        }

        LogEvent(
            "MEDICINE_PLACED_ON_TRAY",
            selectedMedicine,
            answerWasCorrect ? 1f : 0f);

        return true;
    }

    public void ChooseMedicineA()
    {
        EvaluateMedicine(0);
    }

    public void ChooseMedicineB()
    {
        EvaluateMedicine(1);
    }

    public void ChooseMedicineC()
    {
        EvaluateMedicine(2);
    }

    private void EvaluateMedicine(int selectedIndex)
    {
        if (!TryRecordMedicineSelection(selectedIndex))
        {
            return;
        }

        SetState(AppState.Feedback);
    }

    private bool TryRecordMedicineSelection(
        int selectedIndex)
    {
        if (medicineSelectionLocked)
        {
            return false;
        }

        if (!TryValidateCurrentCase())
        {
            return false;
        }

        if (selectedIndex < 0 ||
            selectedIndex >= currentCase.medicineChoices.Length)
        {
            Debug.LogError(
                $"Invalid medicine index: {selectedIndex}");
            return false;
        }

        medicineSelectionLocked = true;

        MedicineChoice selectedChoice =
            currentCase.medicineChoices[selectedIndex];

        selectedMedicine = selectedChoice.displayName;

        answerWasCorrect =
            selectedIndex == currentCase.correctChoiceIndex;

        if (answerWasCorrect)
        {
            correctCount++;
        }

        feedbackTitleText.text = answerWasCorrect
            ? uiText.correctSelectionTitle
            : uiText.incorrectSelectionTitle;

        feedbackBodyText.text = answerWasCorrect
            ? currentCase.correctFeedback
            : currentCase.incorrectFeedback;

        if (evaluationManager != null)
        {
            evaluationManager.RecordMedicineSelection(
                selectedChoice.optionId,
                answerWasCorrect);
        }

        if (metricsLogger != null)
        {
            metricsLogger.RecordDecision(
                currentCase.caseId,
                selectedMedicine,
                answerWasCorrect,
                caseHintsUsed);
        }

        LogEvent(
            "MEDICINE_SELECTED",
            selectedMedicine,
            answerWasCorrect ? 1f : 0f);

        return true;
    }

    public bool CanDispenseTray()
    {
        return currentCase != null &&
               currentState == AppState.Medicine &&
               awaitingDispensing &&
               trayCarryController != null &&
               trayCarryController.IsCarrying;
    }

    public bool TryDispenseTray()
    {
        if (!CanDispenseTray())
        {
            return false;
        }

        if (trayPlaceAnchor == null)
        {
            Debug.LogError(
                "Tray Place Anchor has not been assigned.",
                this);

            return false;
        }

        if (!trayCarryController.PlaceTray(trayPlaceAnchor))
        {
            return false;
        }

        awaitingDispensing = false;

        if (dispensingPoint != null)
        {
            dispensingPoint.SetAvailable(false);
        }

        if (evaluationManager != null)
        {
            evaluationManager.RecordTrayActivity("TRAINING_TRAY_DISPENSED");
        }

        LogEvent(
            "TRAINING_TRAY_DISPENSED",
            currentCase.caseId,
            1f);

        // Finish the evaluated task at delivery,
        // before the user spends time reading feedback.
        if (!caseEvaluationFinished)
        {
            if (evaluationManager != null &&
                evaluationManager.IsCaseActive)
            {
                evaluationManager.FinishCase();
            }

            caseEvaluationFinished = true;
        }

        SetState(AppState.Feedback);

        if (desktopInteractionMode != null)
        {
            desktopInteractionMode.EnterUiMode();
        }

        SetObjective(uiText.dispensingFeedbackObjective);

        return true;
    }

    private void ResetDispensingState()
    {
        awaitingDispensing = false;

        if (dispensingPoint != null)
        {
            dispensingPoint.SetAvailable(false);
        }
    }

    public void ShowSummary()
    {
        if (!TryValidateCurrentCase())
        {
            return;
        }

        if (!caseEvaluationFinished && evaluationManager != null)
        {
            evaluationManager.FinishCase();
            caseEvaluationFinished = true;
        }

        CaseEvaluationData finishedCaseResult =
            GetLatestCaseEvaluation();

        int completedCases = currentCaseIndex + 1;
        bool hasNextCase =
            currentCaseIndex + 1 < sessionCaseCount;

        if (hasNextCase)
        {
            ShowCurrentCaseEvaluation(completedCases);
        }
        else
        {
            ShowFinalSessionEvaluation();
        }

        if (nextCaseButton != null)
        {
            nextCaseButton.gameObject.SetActive(hasNextCase);
        }

        if (finishSessionButton != null)
        {
            finishSessionButton.gameObject.SetActive(!hasNextCase);
        }

        SetState(AppState.Summary);

        if (janTrainingAi != null)
        {
            janTrainingAi.ShowCaseSummary(
                finishedCaseResult,
                selectedMedicine,
                answerWasCorrect);
        }

        SetObjective(uiText.dispensingSummaryObjective);
    }

    public void NextCase()
    {
        if (currentCaseIndex + 1 >= sessionCaseCount)
        {
            return;
        }

        if (!caseEvaluationFinished && evaluationManager != null)
        {
            evaluationManager.FinishCase();
        }

        currentCaseIndex++;
        PrepareCurrentCase();
    }

    public void FinishSession()
    {
        ResetDispensingState();

        string exportedPath = string.Empty;

        if (evaluationManager != null &&
            evaluationManager.IsSessionActive)
        {
            evaluationManager.FinishSession();
        }

        if (metricsLogger != null)
        {
            exportedPath = metricsLogger.ExportCsv();
        }

        LogEvent("SESSION_END", exportedPath, correctCount);

        currentCase = null;
        sessionCaseCount = 0;
        scanInProgress = false;
        prescriptionDecisionLocked = false;
        medicineSelectionLocked = false;

        ClearTrayMedicine();
        ResetTrainingTray();
        SetActive(trayPrescriptionCardCanvas, false);

        if (pharmacyPoint != null)
        {
            pharmacyPoint.SetAvailable(false);
        }

        SetObjective(uiText.homeObjective);

        if (desktopInteractionMode != null)
        {
            desktopInteractionMode.EnterUiMode();
        }

        SetState(AppState.Home);
    }

    private void ShowCurrentCaseEvaluation(int completedCases)
    {
        CaseEvaluationData caseResult = GetLatestCaseEvaluation();

        if (evaluationSummaryUI != null &&
            evaluationSummaryUI.IsReady)
        {
            evaluationSummaryUI.ShowCaseSummary(
                caseResult,
                selectedMedicine,
                answerWasCorrect,
                completedCases,
                sessionCaseCount);

            return;
        }

        if (summaryText != null)
        {
            summaryText.text =
                EvaluationSummaryUI.BuildCaseSummaryText(
                    caseResult,
                    selectedMedicine,
                    answerWasCorrect,
                    completedCases,
                    sessionCaseCount);
        }
    }

    private void ShowFinalSessionEvaluation()
    {
        EvaluationSessionData session = null;

        if (evaluationManager != null)
        {
            session = evaluationManager.FinishSession();
        }

        if (session == null)
        {
            ShowCurrentCaseEvaluation(currentCaseIndex + 1);
            return;
        }

        if (evaluationSummaryUI != null &&
            evaluationSummaryUI.IsReady)
        {
            evaluationSummaryUI.ShowSessionSummary(session);
            return;
        }

        if (summaryText != null)
        {
            summaryText.text =
                EvaluationSummaryUI.BuildSessionSummaryText(session);
        }
    }

    private CaseEvaluationData GetLatestCaseEvaluation()
    {
        if (evaluationManager == null ||
            evaluationManager.CurrentSession == null ||
            evaluationManager.CurrentSession.cases == null ||
            evaluationManager.CurrentSession.cases.Count == 0)
        {
            return null;
        }

        int lastIndex =
            evaluationManager.CurrentSession.cases.Count - 1;

        return evaluationManager.CurrentSession.cases[lastIndex];
    }

    private void PreparePrescriptionCheckUi(bool isRetry)
    {
        if (currentCase == null)
        {
            return;
        }

        if (prescriptionCheckText != null)
        {
            prescriptionCheckText.text = BuildPrescriptionDetails();
        }

        if (scanStatusText != null)
        {
            scanStatusText.text = isRetry
                ? uiText.retryScanInstruction
                : uiText.initialScanInstruction;

            scanStatusText.color = neutralScanStatusColor;
        }

        SetConfirmPrescriptionButtonInteractable(true);
    }

    private string BuildPrescriptionDetails()
    {
        PrescriptionData prescription = currentCase.prescription;

        return
            $"{uiText.patientLabel}: {prescription.simulatedPatientId}\n" +
            $"{uiText.diagnosisLabel}: {prescription.diagnosis}\n" +
            $"{uiText.medicineLabel}: {prescription.medicineName}\n" +
            $"{uiText.strengthLabel}: {prescription.strength}\n" +
            $"{uiText.dosageFormLabel}: {prescription.dosageForm}\n" +
            $"{uiText.quantityLabel}: {prescription.quantity}\n" +
            $"{uiText.directionsLabel}: {prescription.directions}";
    }

    private void SetConfirmPrescriptionButtonInteractable(bool interactable)
    {
        if (confirmPrescriptionButton != null)
        {
            confirmPrescriptionButton.interactable = interactable;
        }
    }

    private bool TryValidateCurrentCase()
    {
        if (currentCase == null)
        {
            Debug.LogError("Current case has not been assigned.");
            return false;
        }

        if (!currentCase.TryValidate(out string validationMessage))
        {
            Debug.LogError(validationMessage);
            return false;
        }

        return true;
    }

    private bool HasAvailableHint()
    {
        if (currentCase == null || currentCase.progressiveHints == null)
        {
            return false;
        }

        for (int index = nextHintIndex;
             index < currentCase.progressiveHints.Length;
             index++)
        {
            if (!string.IsNullOrWhiteSpace(
                    currentCase.progressiveHints[index]))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryTakeNextHint(out string nextHint)
    {
        nextHint = string.Empty;

        if (currentCase == null || currentCase.progressiveHints == null)
        {
            return false;
        }

        while (nextHintIndex < currentCase.progressiveHints.Length)
        {
            string candidate =
                currentCase.progressiveHints[nextHintIndex];

            nextHintIndex++;

            if (!string.IsNullOrWhiteSpace(candidate))
            {
                nextHint = candidate;
                return true;
            }
        }

        return false;
    }

    private void UpdateHud()
    {
        bool showCaseProgress =
            currentState != AppState.Home &&
            currentCase != null &&
            sessionCaseCount > 0;

        SetTextVisible(caseIndicatorText, showCaseProgress);
        SetTextVisible(stepIndicatorText, showCaseProgress);

        if (showCaseProgress)
        {
            caseIndicatorText.text =
                $"{uiText.hudCaseLabel} {currentCaseIndex + 1:00} / " +
                $"{sessionCaseCount:00}";

            int userStep = GetUserStep(currentState);

            stepIndicatorText.text =
                $"{uiText.hudStepLabel} {userStep} " +
                $"{uiText.hudOfLabel} {TotalUserSteps}";
        }

        if (systemStatusText != null)
        {
            systemStatusText.text = GetSystemStatus(currentState);
        }
    }

    private static int GetUserStep(AppState state)
    {
        switch (state)
        {
            case AppState.Prepare:
                return 1;

            case AppState.Scan:
            case AppState.Analyzing:
                return 2;

            case AppState.Result:
                return 3;

            case AppState.Medicine:
                return 4;

            case AppState.Feedback:
            case AppState.Summary:
                return 5;

            default:
                return 1;
        }
    }

    private string GetSystemStatus(AppState state)
    {
        string status;

        switch (state)
        {
            case AppState.Home:
                status = uiText.homeStatus;
                break;

            case AppState.Prepare:
                status = uiText.prepareStatus;
                break;

            case AppState.Scan:
                status = uiText.scanStatus;
                break;

            case AppState.Analyzing:
                status = uiText.analyzingStatus;
                break;

            case AppState.Result:
                status = uiText.resultStatus;
                break;

            case AppState.Medicine:
                status = uiText.medicineStatus;
                break;

            case AppState.Feedback:
                status = uiText.feedbackStatus;
                break;

            case AppState.Summary:
                status = uiText.summaryStatus;
                break;

            default:
                status = uiText.homeStatus;
                break;
        }

        if (string.IsNullOrWhiteSpace(uiText.hudStatusIndicator))
        {
            return status;
        }

        return $"{uiText.hudStatusIndicator} {status}";
    }

    private void LogEvent(
        string eventName,
        string details,
        float value)
    {
        if (sessionLogger != null)
        {
            sessionLogger.LogEvent(eventName, details, value);
        }
    }

    private void SetState(
        AppState nextState,
        bool showPanel = true)
    {
        currentState = nextState;
        stagePanelVisible = showPanel;

        // Any screen change hides the case tip and drops late replies.
        if (janTrainingAi != null) janTrainingAi.HideCaseFeedback();

        ApplyStageVisibility();

        if (evaluationManager != null &&
            evaluationManager.IsSessionActive &&
            evaluationManager.IsCaseActive)
        {
            evaluationManager.EnterStage(
                nextState.ToString());
        }

        UpdateHud();
    }

    private void ApplyStageVisibility()
    {
        SetActive(
            homePanel,
            stagePanelVisible &&
            currentState == AppState.Home);

        SetActive(
            preparePanel,
            stagePanelVisible &&
            currentState == AppState.Prepare);

        SetActive(
            scanPanel,
            stagePanelVisible &&
            currentState == AppState.Scan);

        SetActive(
            analyzingPanel,
            stagePanelVisible &&
            currentState == AppState.Analyzing);

        SetActive(
            resultPanel,
            stagePanelVisible &&
            currentState == AppState.Result);

        SetActive(
            medicinePanel,
            stagePanelVisible &&
            currentState == AppState.Medicine);

        SetActive(
            feedbackPanel,
            stagePanelVisible &&
            currentState == AppState.Feedback);

        SetActive(
            summaryPanel,
            stagePanelVisible &&
            currentState == AppState.Summary);
    }

    private void SetObjective(string message)
    {
        if (objectiveText != null)
        {
            objectiveText.text = message;
        }
    }

    private void ResetTrainingTray()
    {
        if (trayCarryController != null)
        {
            trayCarryController.ResetTray();
        }
    }

    private void ClearTrayMedicine()
    {
        if (trayMedicineInstance == null)
        {
            return;
        }

        Destroy(trayMedicineInstance);
        trayMedicineInstance = null;
    }

    private static void SetActive(GameObject target, bool isActive)
    {
        if (target != null)
        {
            target.SetActive(isActive);
        }
    }

    private static void SetTextVisible(TMP_Text target, bool isVisible)
    {
        if (target != null)
        {
            target.gameObject.SetActive(isVisible);
        }
    }

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null)
        {
            target.text = value;
        }
    }
}
