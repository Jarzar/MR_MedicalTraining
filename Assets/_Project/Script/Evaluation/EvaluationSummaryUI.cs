using System.Text;
using TMPro;
using UnityEngine;

public class EvaluationSummaryUI : MonoBehaviour
{
    [Header("Text References")]
    [SerializeField] private TMP_Text summaryTitleText;
    [SerializeField] private TMP_Text summaryBodyText;

    [Header("Titles")]
    [SerializeField] private string caseSummaryTitle = "CASE SUMMARY";
    [SerializeField] private string sessionSummaryTitle =
        "SESSION EVALUATION";

    public bool IsReady => summaryBodyText != null;

    public void ShowCaseSummary(
        CaseEvaluationData caseData,
        string selectedMedicine,
        bool answerWasCorrect,
        int completedCases,
        int totalCases)
    {
        SetTitle(caseSummaryTitle);
        SetBody(
            BuildCaseSummaryText(
                caseData,
                selectedMedicine,
                answerWasCorrect,
                completedCases,
                totalCases));

        if (TryGetComponent(out ClinicalSummaryPresentation presentation))
            presentation.ShowCase(caseData, selectedMedicine, answerWasCorrect, completedCases, totalCases);
    }

    public void ShowSessionSummary(EvaluationSessionData session)
    {
        SetTitle(sessionSummaryTitle);
        SetBody(BuildSessionSummaryText(session));

        if (TryGetComponent(out ClinicalSummaryPresentation presentation))
            presentation.ShowSession(session);
    }

    public static string BuildCaseSummaryText(
        CaseEvaluationData caseData,
        string selectedMedicine,
        bool answerWasCorrect,
        int completedCases,
        int totalCases)
    {
        if (caseData == null)
        {
            return "Evaluation data is not available.";
        }

        string answer = answerWasCorrect
            ? "Correct"
            : "Incorrect";

        StringBuilder builder = new StringBuilder();

        builder.AppendLine($"Case: {caseData.caseId}");
        builder.AppendLine($"Selected Medicine: {selectedMedicine}");
        builder.AppendLine($"Medicine Result: {answer}");
        builder.AppendLine(
            $"Medicine Mistakes: {caseData.medicineMistakes}");
        builder.AppendLine(
            $"Prescription Review: " +
            $"{GetReviewStatus(caseData)}");
        builder.AppendLine($"Hints Used: {caseData.hintsUsed}");
        builder.AppendLine(
            $"Completion Time: {FormatDuration(caseData.durationSeconds)}");
        builder.AppendLine($"Case Score: {caseData.finalScore:0.0} / 100");
        builder.Append(
            $"Cases Completed: {completedCases} / {totalCases}");

        return builder.ToString();
    }

    public static string BuildSessionSummaryText(
        EvaluationSessionData session)
    {
        if (session == null)
        {
            return "Evaluation data is not available.";
        }

        StringBuilder builder = new StringBuilder();

        builder.AppendLine($"Trainee: {session.traineeId}");
        builder.AppendLine($"Cases Completed: {session.completedCases}");
        builder.AppendLine($"Final Score: {session.finalScore:0.0} / 100");
        builder.AppendLine($"Total Mistakes: {session.totalMistakes}");
        builder.AppendLine($"Hints Used: {session.totalHintsUsed}");
        builder.AppendLine(
            $"Completion Time: " +
            $"{FormatDuration(session.totalDurationSeconds)}");
        builder.AppendLine($"Weakest Area: {session.weakestArea}");
        builder.Append("Recommendation: ");
        builder.Append(session.recommendation);

        return builder.ToString();
    }

    private void SetTitle(string value)
    {
        if (summaryTitleText != null)
        {
            summaryTitleText.text = value;
        }
    }

    private void SetBody(string value)
    {
        if (summaryBodyText == null)
        {
            Debug.LogWarning(
                "Summary Body Text has not been assigned.",
                this);
            return;
        }

        summaryBodyText.text = value;
    }

    private static string GetReviewStatus(CaseEvaluationData caseData)
    {
        return caseData.prescriptionAttempts > 0
            ? "Completed"
            : "Not completed";
    }

    private static string FormatDuration(double durationSeconds)
    {
        int totalSeconds = Mathf.Max(
            0,
            Mathf.FloorToInt((float)durationSeconds));

        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;

        return $"{minutes:00}:{seconds:00}";
    }
}
