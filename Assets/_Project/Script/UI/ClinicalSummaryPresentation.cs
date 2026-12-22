using System.Globalization;
using TMPro;
using UnityEngine;

// Optional view for Clinical Workspace. Consumes recorded results without changing them.
[DisallowMultipleComponent]
public sealed class ClinicalSummaryPresentation : MonoBehaviour
{
    [SerializeField] private TMP_Text heading;
    [SerializeField] private TMP_Text score;
    [SerializeField] private TMP_Text outcome;
    [SerializeField] private TMP_Text details;
    [SerializeField] private TMP_Text aiScope;
    [SerializeField] private TMP_Text progress;

    public void ShowCase(CaseEvaluationData data, string selection, bool correct,
        int completed, int total)
    {
        if (data == null) { Unavailable(); return; }
        heading.text = $"Case {completed:00} complete";
        score.text = DisplayScore(data.finalScore);
        outcome.text = correct ? "Selection matched" : "Selection did not match";
        outcome.color = correct ? new Color32(38, 113, 76, 255) : new Color32(153, 67, 40, 255);
        details.text = $"Selected medicine: {selection}\n" +
            $"Medicine mistakes: {data.medicineMistakes}\n" +
            $"Prescription review: {(data.prescriptionAttempts > 0 ? "Completed" : "Not completed")}\n" +
            $"Hints used: {data.hintsUsed}\n" +
            $"Time: {Duration(data.durationSeconds)}\n" +
            $"Cases completed: {completed} / {total}";
        aiScope.text = "This case";
        if (progress != null) progress.text = $"Case {completed} of {total}";
    }

    public void ShowSession(EvaluationSessionData session)
    {
        if (session == null) { Unavailable(); return; }
        heading.text = "Training complete";
        score.text = DisplayScore(session.finalScore);
        outcome.text = "Session result recorded";
        outcome.color = new Color32(38, 113, 76, 255);
        details.text = $"Trainee: {session.traineeId}\n" +
            $"Cases completed: {session.completedCases}\n" +
            $"Total mistakes: {session.totalMistakes}\n" +
            $"Hints used: {session.totalHintsUsed}\n" +
            $"Time: {Duration(session.totalDurationSeconds)}\n" +
            $"Focus area: {session.weakestArea}\n\n{session.recommendation}";
        aiScope.text = "Latest case";
        if (progress != null) progress.text = $"{session.completedCases} cases completed";
    }

    private void Unavailable()
    {
        score.text = "--";
        outcome.text = "Result unavailable";
        details.text = "Evaluation data is not available.";
    }

    // Only the displayed value is rounded. Evaluation/export data remains untouched.
    private static string DisplayScore(float value) => value.ToString("0", CultureInfo.InvariantCulture) + " / 100";

    private static string Duration(double seconds)
    {
        int value = Mathf.Max(0, Mathf.FloorToInt((float)seconds));
        return $"{value / 60:00}:{value % 60:00}";
    }
}
