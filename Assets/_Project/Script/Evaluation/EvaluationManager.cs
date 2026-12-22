using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class EvaluationManager : MonoBehaviour
{
    [Header("Session")]
    [SerializeField] private string platformName =
        "Moverio Assisted Reality";

    [SerializeField] private string defaultTraineeId =
        "Trainee-001";

    [Header("Score Weights")]
    [SerializeField] private float prescriptionMaxScore = 30f;
    [SerializeField] private float medicineMaxScore = 40f;
    [SerializeField] private float procedureMaxScore = 20f;
    [SerializeField] private float timeMaxScore = 10f;

    [Header("Penalties")]
    [SerializeField] private float prescriptionMistakePenalty = 10f;
    [SerializeField] private float medicineMistakePenalty = 15f;
    [SerializeField] private float procedureMistakePenalty = 5f;
    [SerializeField] private float hintPenaltyPerUse = 5f;
    [SerializeField] private float maximumHintPenalty = 15f;

    [Header("Time")]
    [Tooltip("Target waktu penyelesaian satu case dalam detik.")]
    [SerializeField] private float targetCaseTimeSeconds = 120f;

    public EvaluationSessionData CurrentSession { get; private set; }

    public string LastJsonPath { get; private set; }
    public string LastCsvPath { get; private set; }

    public bool IsSessionActive => sessionActive;
    public bool IsCaseActive => caseActive;

    public float PrescriptionMaxScore => prescriptionMaxScore;
    public float MedicineMaxScore => medicineMaxScore;
    public float ProcedureMaxScore => procedureMaxScore;
    public float TimeMaxScore => timeMaxScore;

    private CaseEvaluationData currentCase;

    private double sessionStartedAt;
    private double caseStartedAt;
    private double stageStartedAt;

    private string currentStage = "";

    private bool sessionActive;
    private bool caseActive;

    public void StartSessionWithDefaultTrainee()
    {
        StartSession(defaultTraineeId);
    }

    public void StartSession(string traineeId)
    {
        if (sessionActive)
        {
            Debug.LogWarning(
                "Evaluation session masih aktif. Session lama akan diselesaikan."
            );

            FinishSession();
        }

        CurrentSession = new EvaluationSessionData
        {
            sessionId = DateTime.UtcNow.ToString(
                "yyyyMMdd_HHmmss_fff"
            ),

            traineeId = string.IsNullOrWhiteSpace(traineeId)
                ? defaultTraineeId
                : traineeId,

            platform = platformName,
            startedAtUtc = DateTime.UtcNow.ToString("o")
        };

        sessionStartedAt = Time.realtimeSinceStartupAsDouble;

        sessionActive = true;
        caseActive = false;
        currentCase = null;
        currentStage = "";

        AddEvent(
            "Session",
            "SessionStart",
            "",
            false,
            true,
            0,
            false
        );

        Debug.Log(
            $"Evaluation session dimulai: {CurrentSession.sessionId}"
        );
    }

    public void StartCase(string caseId)
    {
        if (!sessionActive)
        {
            StartSession(defaultTraineeId);
        }

        if (caseActive)
        {
            FinishCase();
        }

        currentCase = new CaseEvaluationData
        {
            caseId = string.IsNullOrWhiteSpace(caseId)
                ? "UnknownCase"
                : caseId
        };

        CurrentSession.cases.Add(currentCase);

        caseStartedAt = Time.realtimeSinceStartupAsDouble;

        caseActive = true;
        currentStage = "";

        AddEvent(
            "Case",
            "CaseStart",
            currentCase.caseId,
            false,
            true,
            0,
            false
        );

        Debug.Log($"Evaluation case dimulai: {currentCase.caseId}");
    }

    public void EnterStage(string stageName)
    {
        if (!sessionActive)
        {
            return;
        }

        CloseCurrentStageTiming();

        currentStage = string.IsNullOrWhiteSpace(stageName)
            ? "UnknownStage"
            : stageName;

        stageStartedAt = Time.realtimeSinceStartupAsDouble;

        AddEvent(
            "Stage",
            "StageEnter",
            currentStage,
            false,
            true,
            0,
            false
        );
    }

    public void RecordPrescriptionCheck(
        string selectedValue,
        bool isCorrect
    )
    {
        if (!EnsureCaseIsActive())
        {
            return;
        }

        currentCase.prescriptionAttempts++;

        if (!isCorrect)
        {
            currentCase.prescriptionMistakes++;
        }

        AddEvent(
            "PrescriptionCheck",
            "SelectPrescriptionStatus",
            selectedValue,
            true,
            isCorrect,
            currentCase.prescriptionAttempts,
            false
        );

        Debug.Log(
            $"Prescription check: {selectedValue}, correct: {isCorrect}"
        );
    }

    public void RecordMedicineSelection(
        string selectedValue,
        bool isCorrect
    )
    {
        if (!EnsureCaseIsActive())
        {
            return;
        }

        currentCase.medicineAttempts++;

        if (!isCorrect)
        {
            currentCase.medicineMistakes++;
        }

        AddEvent(
            "MedicineSelection",
            "SelectMedicine",
            selectedValue,
            true,
            isCorrect,
            currentCase.medicineAttempts,
            false
        );

        Debug.Log(
            $"Medicine selected: {selectedValue}, correct: {isCorrect}"
        );
    }

    public void RecordTrayActivity(string action, string selectedValue = "")
    {
        if (!EnsureCaseIsActive())
        {
            return;
        }

        AddEvent(
            "TrayActivity",
            action,
            selectedValue,
            evaluated: false,
            isCorrect: true,
            attemptNumber: 0,
            hintUsed: false
        );
    }

    public void RecordHint(string sourceStage)
    {
        if (!EnsureCaseIsActive())
        {
            return;
        }

        currentCase.hintsUsed++;

        AddEvent(
            "Hint",
            "ShowHint",
            sourceStage,
            false,
            true,
            currentCase.hintsUsed,
            true
        );

        Debug.Log($"Hint digunakan di {sourceStage}");
    }

    public void RecordProcedureMistake(string action)
    {
        if (!EnsureCaseIsActive())
        {
            return;
        }

        currentCase.procedureMistakes++;

        AddEvent(
            "Procedure",
            action,
            "",
            true,
            false,
            currentCase.procedureMistakes,
            false
        );

        Debug.Log($"Procedure mistake: {action}");
    }

    public void FinishCase()
    {
        if (!caseActive || currentCase == null)
        {
            return;
        }

        CloseCurrentStageTiming();

        currentCase.durationSeconds =
            Time.realtimeSinceStartupAsDouble - caseStartedAt;

        CalculateCaseScore(currentCase);

        currentCase.completed = true;

        AddEvent(
            "Case",
            "CaseFinish",
            currentCase.caseId,
            false,
            true,
            0,
            false
        );

        Debug.Log(
            $"Case selesai: {currentCase.caseId}, " +
            $"score: {currentCase.finalScore:F1}"
        );

        caseActive = false;
        currentCase = null;
        currentStage = "";
    }

    public EvaluationSessionData FinishSession()
    {
        if (CurrentSession == null)
        {
            Debug.LogWarning("Belum ada evaluation session.");
            return null;
        }

        if (!sessionActive)
        {
            return CurrentSession;
        }

        if (caseActive)
        {
            FinishCase();
        }

        CurrentSession.totalDurationSeconds =
            Time.realtimeSinceStartupAsDouble - sessionStartedAt;

        CurrentSession.finishedAtUtc =
            DateTime.UtcNow.ToString("o");

        CalculateSessionResult();

        AddEvent(
            "Session",
            "SessionFinish",
            "",
            false,
            true,
            0,
            false
        );

        SaveEvaluationFiles();

        sessionActive = false;

        Debug.Log(
            $"Evaluation selesai. Final score: " +
            $"{CurrentSession.finalScore:F1}"
        );

        return CurrentSession;
    }

    private bool EnsureCaseIsActive()
    {
        if (!sessionActive || !caseActive || currentCase == null)
        {
            Debug.LogWarning(
                "Evaluation event tidak direkam karena case belum aktif."
            );

            return false;
        }

        return true;
    }

    private void CloseCurrentStageTiming()
    {
        if (string.IsNullOrWhiteSpace(currentStage))
        {
            return;
        }

        double duration =
            Time.realtimeSinceStartupAsDouble - stageStartedAt;

        CurrentSession.stageTimings.Add(
            new StageTimingData
            {
                caseId = currentCase != null
                    ? currentCase.caseId
                    : "",

                stageName = currentStage,
                durationSeconds = duration
            }
        );

        AddEvent(
            "Stage",
            "StageExit",
            currentStage,
            false,
            true,
            0,
            false
        );

        currentStage = "";
    }

    private void CalculateCaseScore(CaseEvaluationData data)
    {
        data.prescriptionScore =
            data.prescriptionAttempts == 0
                ? 0f
                : Mathf.Clamp(
                    prescriptionMaxScore -
                    data.prescriptionMistakes *
                    prescriptionMistakePenalty,
                    0f,
                    prescriptionMaxScore
                );

        data.medicineScore =
            data.medicineAttempts == 0
                ? 0f
                : Mathf.Clamp(
                    medicineMaxScore -
                    data.medicineMistakes *
                    medicineMistakePenalty,
                    0f,
                    medicineMaxScore
                );

        data.procedureScore = Mathf.Clamp(
            procedureMaxScore -
            data.procedureMistakes *
            procedureMistakePenalty,
            0f,
            procedureMaxScore
        );

        if (targetCaseTimeSeconds <= 0f ||
            data.durationSeconds <= targetCaseTimeSeconds)
        {
            data.timeScore = timeMaxScore;
        }
        else
        {
            float overtimeRatio = (float)(
                (data.durationSeconds - targetCaseTimeSeconds) /
                targetCaseTimeSeconds
            );

            data.timeScore = Mathf.Clamp(
                timeMaxScore * (1f - overtimeRatio),
                0f,
                timeMaxScore
            );
        }

        data.hintPenalty = Mathf.Min(
            data.hintsUsed * hintPenaltyPerUse,
            maximumHintPenalty
        );

        float rawScore =
            data.prescriptionScore +
            data.medicineScore +
            data.procedureScore +
            data.timeScore -
            data.hintPenalty;

        float maximumScore =
            prescriptionMaxScore +
            medicineMaxScore +
            procedureMaxScore +
            timeMaxScore;

        data.finalScore = maximumScore <= 0f
            ? 0f
            : Mathf.Clamp(
                rawScore / maximumScore * 100f,
                0f,
                100f
            );
    }

    private void CalculateSessionResult()
    {
        CurrentSession.totalMistakes = 0;
        CurrentSession.totalHintsUsed = 0;
        CurrentSession.completedCases = 0;

        int caseCount = CurrentSession.cases.Count;

        if (caseCount == 0)
        {
            CurrentSession.finalScore = 0f;
            CurrentSession.weakestArea = "No completed case";
            CurrentSession.recommendation =
                "Complete at least one training case.";

            return;
        }

        float totalScore = 0f;
        float prescriptionRatio = 0f;
        float medicineRatio = 0f;
        float procedureRatio = 0f;
        float timeRatio = 0f;

        foreach (CaseEvaluationData data in CurrentSession.cases)
        {
            totalScore += data.finalScore;

            CurrentSession.totalMistakes +=
                data.prescriptionMistakes +
                data.medicineMistakes +
                data.procedureMistakes;

            CurrentSession.totalHintsUsed += data.hintsUsed;

            if (data.completed)
            {
                CurrentSession.completedCases++;
            }

            prescriptionRatio += DivideSafely(
                data.prescriptionScore,
                prescriptionMaxScore
            );

            medicineRatio += DivideSafely(
                data.medicineScore,
                medicineMaxScore
            );

            procedureRatio += DivideSafely(
                data.procedureScore,
                procedureMaxScore
            );

            timeRatio += DivideSafely(
                data.timeScore,
                timeMaxScore
            );
        }

        CurrentSession.finalScore = totalScore / caseCount;

        prescriptionRatio /= caseCount;
        medicineRatio /= caseCount;
        procedureRatio /= caseCount;
        timeRatio /= caseCount;

        SetWeakestArea(
            prescriptionRatio,
            medicineRatio,
            procedureRatio,
            timeRatio
        );
    }

    private float DivideSafely(float value, float maximum)
    {
        return maximum <= 0f ? 1f : value / maximum;
    }

    private void SetWeakestArea(
        float prescription,
        float medicine,
        float procedure,
        float time
    )
    {
        // Full scores in all four areas do not identify a weakest area.
        // If hints were used, address that separately instead of blaming
        // prescription checking solely because it is the default category.
        if (prescription >= 1f &&
            medicine >= 1f &&
            procedure >= 1f &&
            time >= 1f)
        {
            if (CurrentSession.totalHintsUsed > 0)
            {
                CurrentSession.weakestArea = "Hint Usage";
                CurrentSession.recommendation =
                    "Repeat the cases with fewer hints to practise independent decisions.";
            }
            else
            {
                CurrentSession.weakestArea = "None";
                CurrentSession.recommendation =
                    "Maintain accuracy and practise with different cases.";
            }

            return;
        }

        float lowest = prescription;

        CurrentSession.weakestArea = "Prescription Check";
        CurrentSession.recommendation =
            "Review patient and prescription information more carefully.";

        if (medicine < lowest)
        {
            lowest = medicine;

            CurrentSession.weakestArea = "Medicine Selection";
            CurrentSession.recommendation =
                "Review medicine names, labels, and prescription matching.";
        }

        if (procedure < lowest)
        {
            lowest = procedure;

            CurrentSession.weakestArea = "Training Procedure";
            CurrentSession.recommendation =
                "Follow the required training sequence without skipping steps.";
        }

        if (time < lowest)
        {
            CurrentSession.weakestArea = "Completion Time";
            CurrentSession.recommendation =
                "Repeat the case to improve speed while maintaining accuracy.";
        }
    }

    private void AddEvent(
        string eventType,
        string action,
        string selectedValue,
        bool evaluated,
        bool isCorrect,
        int attemptNumber,
        bool hintUsed
    )
    {
        if (CurrentSession == null)
        {
            return;
        }

        CurrentSession.events.Add(
            new TrainingEventData
            {
                eventType = eventType,
                action = action,
                selectedValue = selectedValue,

                caseId = currentCase != null
                    ? currentCase.caseId
                    : "",

                stageName = currentStage,

                evaluated = evaluated,
                isCorrect = isCorrect,
                attemptNumber = attemptNumber,
                hintUsed = hintUsed,

                sessionTimeSeconds = sessionActive
                    ? Time.realtimeSinceStartupAsDouble -
                      sessionStartedAt
                    : 0d,

                utcTimestamp = DateTime.UtcNow.ToString("o")
            }
        );
    }

    private void SaveEvaluationFiles()
    {
        string outputDirectory = Path.Combine(
            Application.persistentDataPath,
            "EvaluationResults"
        );

        Directory.CreateDirectory(outputDirectory);

        string baseFileName =
            $"Evaluation_{CurrentSession.sessionId}";

        LastJsonPath = Path.Combine(
            outputDirectory,
            baseFileName + ".json"
        );

        LastCsvPath = Path.Combine(
            outputDirectory,
            baseFileName + ".csv"
        );

        string json = JsonUtility.ToJson(
            CurrentSession,
            true
        );

        File.WriteAllText(
            LastJsonPath,
            json,
            Encoding.UTF8
        );

        File.WriteAllText(
            LastCsvPath,
            BuildCsv(),
            Encoding.UTF8
        );

        Debug.Log($"Evaluation JSON saved to: {LastJsonPath}");
        Debug.Log($"Evaluation CSV saved to: {LastCsvPath}");
    }

    private string BuildCsv()
    {
        StringBuilder builder = new StringBuilder();

        builder.AppendLine(
            "SessionId,TraineeId,Platform,CaseId,StageName," +
            "EventType,Action,SelectedValue,Evaluated,IsCorrect," +
            "AttemptNumber,HintUsed,SessionTimeSeconds,UtcTimestamp"
        );

        foreach (TrainingEventData item in CurrentSession.events)
        {
            builder.Append(Csv(CurrentSession.sessionId)).Append(",");
            builder.Append(Csv(CurrentSession.traineeId)).Append(",");
            builder.Append(Csv(CurrentSession.platform)).Append(",");
            builder.Append(Csv(item.caseId)).Append(",");
            builder.Append(Csv(item.stageName)).Append(",");
            builder.Append(Csv(item.eventType)).Append(",");
            builder.Append(Csv(item.action)).Append(",");
            builder.Append(Csv(item.selectedValue)).Append(",");
            builder.Append(item.evaluated).Append(",");
            builder.Append(item.isCorrect).Append(",");
            builder.Append(item.attemptNumber).Append(",");
            builder.Append(item.hintUsed).Append(",");

            builder.Append(
                item.sessionTimeSeconds.ToString(
                    "F3",
                    CultureInfo.InvariantCulture
                )
            ).Append(",");

            builder.AppendLine(Csv(item.utcTimestamp));
        }

        return builder.ToString();
    }

    private string Csv(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        string escaped = value.Replace("\"", "\"\"");
        return $"\"{escaped}\"";
    }
}
