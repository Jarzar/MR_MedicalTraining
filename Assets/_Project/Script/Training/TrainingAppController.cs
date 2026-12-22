using System.Collections;
using TMPro;
using UnityEngine;

public class TrainingAppController : MonoBehaviour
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

    [Header("Panels")]
    [SerializeField] private GameObject homePanel;
    [SerializeField] private GameObject preparePanel;
    [SerializeField] private GameObject scanPanel;
    [SerializeField] private GameObject analyzingPanel;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private GameObject medicinePanel;
    [SerializeField] private GameObject feedbackPanel;
    [SerializeField] private GameObject summaryPanel;

    [Header("Services")]
    [SerializeField] private RenderTextureCapture frameCapture;
    [SerializeField] private MediaPipeVisionService visionService;
    [SerializeField] private SessionLogger sessionLogger;

    [Header("Texts")]
    [SerializeField] private TMP_Text resultLabelText;
    [SerializeField] private TMP_Text confidenceText;
    [SerializeField] private TMP_Text feedbackTitleText;
    [SerializeField] private TMP_Text feedbackBodyText;
    [SerializeField] private TMP_Text summaryText;

    [Header("Development")]
    [SerializeField] private bool useMockResult = true;
    [SerializeField] private float unknownThreshold = 0.60f;

    private AppState currentState;
    private VisionResult lastResult;
    private bool answerWasCorrect;

    private void Start()
    {
        SetState(AppState.Home);
    }

    public void StartSession()
    {
        sessionLogger.LogEvent("SESSION_START", "CASE_DEMO_01", 0f);
        SetState(AppState.Prepare);
    }

    public void ContinueToScan()
    {
        SetState(AppState.Scan);
    }

    public void Scan()
    {
        StartCoroutine(ScanRoutine());
    }

    private IEnumerator ScanRoutine()
    {
        SetState(AppState.Analyzing);
        yield return new WaitForEndOfFrame();

        byte[] jpgBytes = frameCapture.CaptureJpg();

        if (jpgBytes == null || jpgBytes.Length == 0)
        {
            HandleVisionError("Failed to capture an image from the camera.");
            yield break;
        }

        string imagePath = frameCapture.SaveJpg(jpgBytes);
        sessionLogger.LogEvent("SCAN", imagePath, jpgBytes.Length);

        if (useMockResult)
        {
            yield return new WaitForSeconds(0.8f);

            HandleVisionResult(new VisionResult
            {
                label = "Demo Condition A",
                confidence = 0.92f,
                latency_ms = 800f,
                is_unknown = false
            });
        }
        else
        {
            yield return visionService.Classify(
                jpgBytes,
                HandleVisionResult,
                HandleVisionError);
        }
    }

    private void HandleVisionResult(VisionResult result)
    {
        lastResult = result;

        bool unknown = result.is_unknown ||
                       result.confidence < unknownThreshold;

        resultLabelText.text = unknown
            ? "Unknown Condition"
            : result.label;

        confidenceText.text =
            "Confidence: " +
            (result.confidence * 100f).ToString("0.0") +
            "%";

        sessionLogger.LogEvent(
            unknown ? "VISION_UNKNOWN" : "VISION_RESULT",
            result.label,
            result.confidence);

        SetState(AppState.Result);
    }

    private void HandleVisionError(string errorMessage)
    {
        resultLabelText.text = "Vision Service Failed";
        confidenceText.text = errorMessage;

        sessionLogger.LogEvent(
            "VISION_ERROR",
            errorMessage,
            0f);

        SetState(AppState.Result);
    }

    public void ContinueToMedicine()
    {
        SetState(AppState.Medicine);
    }

    public void ChooseMedicineA()
    {
        EvaluateMedicine("Medicine A", true);
    }

    public void ChooseMedicineB()
    {
        EvaluateMedicine("Medicine B", false);
    }

    public void ChooseMedicineC()
    {
        EvaluateMedicine("Medicine C", false);
    }

    private void EvaluateMedicine(
        string medicineName,
        bool isCorrect)
    {
        answerWasCorrect = isCorrect;

        feedbackTitleText.text = isCorrect
            ? "Correct Answer"
            : "Incorrect Answer";

        feedbackBodyText.text = isCorrect
            ? "The selected medicine matches the correct answer for this case."
            : "Review the visual symptoms and reconsider your medicine selection.";

        sessionLogger.LogEvent(
            "MEDICINE_SELECTED",
            medicineName,
            isCorrect ? 1f : 0f);

        SetState(AppState.Feedback);
    }

    public void ShowSummary()
    {
        string label = lastResult == null
            ? "Not Available"
            : lastResult.label;

        summaryText.text =
            "Case: CASE_DEMO_01\n" +
            "Vision Result: " + label + "\n" +
            "Answer: " +
            (answerWasCorrect ? "Correct" : "Incorrect");

        SetState(AppState.Summary);
    }

    public void FinishSession()
    {
        sessionLogger.LogEvent(
            "SESSION_END",
            "CASE_DEMO_01",
            0f);

        SetState(AppState.Home);
    }

    private void SetState(AppState nextState)
    {
        currentState = nextState;

        homePanel.SetActive(currentState == AppState.Home);
        preparePanel.SetActive(currentState == AppState.Prepare);
        scanPanel.SetActive(currentState == AppState.Scan);
        analyzingPanel.SetActive(currentState == AppState.Analyzing);
        resultPanel.SetActive(currentState == AppState.Result);
        medicinePanel.SetActive(currentState == AppState.Medicine);
        feedbackPanel.SetActive(currentState == AppState.Feedback);
        summaryPanel.SetActive(currentState == AppState.Summary);
    }
}