using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class JanTrainingAi : MonoBehaviour
{
    [Header("Local bridge")]
    [SerializeField] private string bridgeUrl = "http://127.0.0.1:5002";

    [System.Serializable]
    private sealed class PatientProfile
    {
        public string caseId;

        [TextArea(3, 6)]
        public string facts;
    }

    [Header("Patient dialogue")]
    [SerializeField] private PatientProfile[] patientProfiles = new PatientProfile[0];

    private string activePatientFacts;
    [SerializeField] private GameObject patientAiPanel;
    [SerializeField] private TMP_InputField questionInput;
    [SerializeField] private Button sendButton;
    [SerializeField] private TMP_Text patientReplyText;

    [Header("Case feedback (wrong answers only)")]
    [SerializeField] private GameObject caseAiPanel;
    [SerializeField] private TMP_Text caseAiTipText;

    [Header("Final session only")]
    [SerializeField] private GameObject summaryAiPanel;
    [SerializeField] private TMP_Text summaryAiText;

    public event Action<string, bool> PatientReplyChanged;
    public event Action<string> PatientAnswerReceived;
    public event Action<bool> PatientRequestCompleted;
    public bool IsPatientBusy => patientBusy;
    public int PatientConversationVersion => revision;
    public string PatientCaseId => activePatientCase;
    public string LastPatientReply { get; private set; } = "";
    private void PresentPatientReply(string text, bool busy)
    {
        LastPatientReply = text;
        if (patientReplyText != null) patientReplyText.text = text;
        PatientReplyChanged?.Invoke(text, busy);
    }

    private int revision;
    private int caseFeedbackRequest;
    private bool patientBusy;
    private int patientRequestTicket;
    private UnityWebRequest activePatientRequest;
    private Coroutine patientCoroutine;
    private string activePatientCase;
    private string requestedSummaryId;
    private readonly List<PatientTurn> patientHistory = new List<PatientTurn>();

    [Serializable]
    private sealed class PatientTurn
    {
        public string role;
        public string content;
    }

    [Serializable]
    private sealed class PatientQuestion
    {
        public string caseId;
        public string patientFacts;
        public string question;
        public List<PatientTurn> history;
    }

    [Serializable]
    private sealed class WrongSelection
    {
        public string caseId;
        public string selectedValue;
    }

    [Serializable]
    private sealed class CaseFeedbackRequest
    {
        public string caseId;
        public string selectedMedicine;
        public string incorrectFeedback;
    }

    [Serializable]
    private sealed class CaseSummaryPayload
    {
        public string caseId;
        public float finalScore;
        public int totalMistakes;
        public int prescriptionMistakes;
        public int medicineMistakes;
        public int procedureMistakes;
        public int hintsUsed;
        public string selectedMedicine;
        public bool answerWasCorrect;
        public string weakestArea;
        public List<WrongSelection> wrongSelections = new List<WrongSelection>();
    }

    [Serializable]
    private sealed class SummaryRequest
    {
        public string sessionId;
        public float finalScore;
        public int completedCases;
        public int totalMistakes;
        public string weakestArea;
        public List<WrongSelection> wrongSelections = new List<WrongSelection>();
    }

    [Serializable]
    private sealed class Reply
    {
        public string text;
    }

    private void Awake()
    {
        if (patientReplyText != null) patientReplyText.richText = false;
        if (caseAiTipText != null) caseAiTipText.richText = false;
        if (summaryAiText != null) summaryAiText.richText = false;
        if (questionInput != null) questionInput.characterLimit = 300;
        ResetPanels();
    }

    public void ResetPanels()
    {
        CancelPatientTurn();
        revision++;
        LastPatientReply = "";
        patientHistory.Clear();
        patientBusy = false;
        activePatientCase = null;
        activePatientFacts = null;
        requestedSummaryId = null;
        if (patientAiPanel != null) patientAiPanel.SetActive(false);
        HideCaseFeedback();
        if (summaryAiPanel != null) summaryAiPanel.SetActive(false);
        if (summaryAiText != null) summaryAiText.text = string.Empty;
        if (caseAiTipText != null) caseAiTipText.text = string.Empty;
        if (questionInput != null) questionInput.text = string.Empty;
        if (sendButton != null) sendButton.interactable = true;
    }

    // Called on every screen change; a reply that arrives later is ignored.
    public void HideCaseFeedback()
    {
        caseFeedbackRequest++;
        if (caseAiPanel != null) caseAiPanel.SetActive(false);
    }

    public void OpenPatientChat(string caseId)
    {
        if (patientAiPanel == null || questionInput == null ||
            sendButton == null || patientReplyText == null)
        {
            return;
        }

        var profile = System.Array.Find(
            patientProfiles,
            item => item != null && item.caseId == caseId
        );

        if (profile == null || string.IsNullOrWhiteSpace(profile.facts))
        {
            Debug.LogWarning($"Patient facts belum diisi untuk {caseId}.", this);
            return;
        }

        bool sameCase = activePatientCase == caseId;
        if (!sameCase) patientHistory.Clear();
        activePatientFacts = profile.facts;
        activePatientCase = caseId;
        if (!sameCase) PresentPatientReply("Choose a question to ask the patient.", false);
        patientAiPanel.SetActive(true);
    }

    // Bind this to the AI panel Send button's On Click.
    public void AskPatient()
    {
        if (questionInput != null) AskPatient(questionInput.text);
    }

    // Both typed legacy input and the guided choices use the same Jan request.
    public bool AskPatient(string question)
    {
        if (patientBusy || string.IsNullOrEmpty(activePatientCase) || string.IsNullOrWhiteSpace(question)) return false;
        question = question.Trim();
        if (question.Length > 300) question = question.Substring(0, 300);
        int currentRevision = revision;
        int ticket = ++patientRequestTicket;
        patientBusy = true;
        if (sendButton != null) sendButton.interactable = false;
        PresentPatientReply("Patient is responding...", true);
        var payload = new PatientQuestion { caseId = activePatientCase, patientFacts = activePatientFacts, question = question, history = new List<PatientTurn>(patientHistory) };
        patientCoroutine = StartCoroutine(Post("/patient-chat", JsonUtility.ToJson(payload), reply =>
        {
            if (currentRevision != revision || ticket != patientRequestTicket) return;
            activePatientRequest = null; patientCoroutine = null;
            patientBusy = false;
            if (sendButton != null) sendButton.interactable = true;
            if (!string.IsNullOrWhiteSpace(reply))
            {
                patientHistory.Add(new PatientTurn { role = "user", content = question });
                patientHistory.Add(new PatientTurn { role = "assistant", content = reply });
                while (patientHistory.Count > 16) patientHistory.RemoveRange(0, 2);
            }
            PresentPatientReply(reply ?? "Patient chat unavailable. You can continue with the prescription.", false);
            if (!string.IsNullOrWhiteSpace(reply))
                PatientAnswerReceived?.Invoke(reply);
            PatientRequestCompleted?.Invoke(!string.IsNullOrWhiteSpace(reply));
        }));
        return true;
    }

    public void CancelPatientTurn(string discardQuestion = null)
    {
        bool wasBusy = patientBusy;
        patientRequestTicket++;
        if (activePatientRequest != null) activePatientRequest.Abort();
        if (patientCoroutine != null) StopCoroutine(patientCoroutine);
        if (activePatientRequest != null) activePatientRequest.Dispose();
        activePatientRequest = null; patientCoroutine = null; patientBusy = false;
        if (sendButton != null) sendButton.interactable = true;
        if (!wasBusy && !string.IsNullOrEmpty(discardQuestion) && patientHistory.Count >= 2 &&
            patientHistory[patientHistory.Count - 2].content == discardQuestion)
            patientHistory.RemoveRange(patientHistory.Count - 2, 2);
        PresentPatientReply("", false);
    }

    public void ShowCaseSummary(CaseEvaluationData caseData)
    {
        ShowCaseSummary(caseData, string.Empty, true);
    }

    public void ShowCaseSummary(
        CaseEvaluationData caseData,
        string selectedMedicine,
        bool answerWasCorrect)
    {
        if (caseData == null || summaryAiPanel == null || summaryAiText == null)
        {
            return;
        }

        string requestId = $"{caseData.caseId}_{revision}";
        if (requestedSummaryId == requestId)
        {
            return;
        }

        requestedSummaryId = requestId;
        int currentRevision = revision;

        int totalMistakes = caseData.prescriptionMistakes +
                            caseData.medicineMistakes +
                            caseData.procedureMistakes;

        string weakestArea = caseData.medicineMistakes > 0
            ? "Medicine Selection"
            : (caseData.prescriptionMistakes > 0 ? "Prescription Review" : "None");

        var payload = new CaseSummaryPayload
        {
            caseId = string.IsNullOrEmpty(caseData.caseId) ? "CASE_SUMMARY" : caseData.caseId,
            finalScore = caseData.finalScore,
            totalMistakes = totalMistakes,
            prescriptionMistakes = caseData.prescriptionMistakes,
            medicineMistakes = caseData.medicineMistakes,
            procedureMistakes = caseData.procedureMistakes,
            hintsUsed = caseData.hintsUsed,
            selectedMedicine = selectedMedicine,
            answerWasCorrect = answerWasCorrect,
            weakestArea = weakestArea
        };

        if ((!answerWasCorrect || caseData.medicineMistakes > 0) && !string.IsNullOrEmpty(selectedMedicine))
        {
            payload.wrongSelections.Add(new WrongSelection
            {
                caseId = caseData.caseId,
                selectedValue = selectedMedicine
            });
        }

        summaryAiText.text = "Generating AI feedback...";
        summaryAiPanel.SetActive(true);
        StartCoroutine(Post("/case-summary", JsonUtility.ToJson(payload), reply =>
        {
            if (currentRevision != revision || !summaryAiPanel.activeInHierarchy) return;
            summaryAiText.text = reply ??
                "AI feedback unavailable. Your training results are still saved.";
        }));
    }

    public void ShowSessionFeedback(EvaluationSessionData session)
    {
        if (session == null || summaryAiPanel == null || summaryAiText == null ||
            requestedSummaryId == session.sessionId)
        {
            return;
        }

        requestedSummaryId = session.sessionId;
        int currentRevision = revision;
        var payload = new SummaryRequest
        {
            sessionId = session.sessionId,
            finalScore = session.finalScore,
            completedCases = session.completedCases,
            totalMistakes = session.totalMistakes,
            weakestArea = session.weakestArea
        };
        foreach (TrainingEventData item in session.events)
        {
            if (item.action == "SelectMedicine" && item.evaluated && !item.isCorrect)
            {
                payload.wrongSelections.Add(new WrongSelection
                {
                    caseId = item.caseId,
                    selectedValue = item.selectedValue
                });
            }
        }

        summaryAiText.text = "Generating AI feedback...";
        summaryAiPanel.SetActive(true);
        StartCoroutine(Post("/session-feedback", JsonUtility.ToJson(payload), reply =>
        {
            if (currentRevision != revision || !summaryAiPanel.activeInHierarchy) return;
            summaryAiText.text = reply ??
                "AI feedback unavailable. Your training results are still saved.";
        }));
    }

    private IEnumerator Post(string path, string json, Action<string> onReply)
    {
        using (var request = new UnityWebRequest(bridgeUrl.TrimEnd('/') + path, "POST"))
        {
            if (path == "/patient-chat") activePatientRequest = request;
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 40;
            request.redirectLimit = 0;
            request.SetRequestHeader("Content-Type", "application/json");
            UnityWebRequestAsyncOperation operation = null;
            try
            {
                operation = request.SendWebRequest();
            }
            catch (InvalidOperationException ex)
            {
                Debug.LogWarning($"Jan bridge: {ex.Message}", this);
            }
            if (operation == null)
            {
                onReply(null);
                yield break;
            }
            yield return operation;

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"Jan bridge {path}: {request.error}", this);
                onReply(null);
                yield break;
            }

            Reply result;
            try
            {
                result = JsonUtility.FromJson<Reply>(request.downloadHandler.text);
            }
            catch (ArgumentException)
            {
                result = null;
            }
            onReply(string.IsNullOrWhiteSpace(result?.text) ? null : result.text);
        }
    }
}
