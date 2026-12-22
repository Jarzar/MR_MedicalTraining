using System;
using System.Collections.Generic;

[Serializable]
public class TrainingEventData
{
    public string eventType;
    public string action;
    public string selectedValue;

    public string caseId;
    public string stageName;

    public bool evaluated;
    public bool isCorrect;
    public bool hintUsed;

    public int attemptNumber;

    public double sessionTimeSeconds;
    public string utcTimestamp;
}

[Serializable]
public class StageTimingData
{
    public string caseId;
    public string stageName;
    public double durationSeconds;
}

[Serializable]
public class CaseEvaluationData
{
    public string caseId;

    public int prescriptionAttempts;
    public int prescriptionMistakes;

    public int medicineAttempts;
    public int medicineMistakes;

    public int procedureMistakes;
    public int hintsUsed;

    public double durationSeconds;

    public float prescriptionScore;
    public float medicineScore;
    public float procedureScore;
    public float timeScore;
    public float hintPenalty;
    public float finalScore;

    public bool completed;
}

[Serializable]
public class EvaluationSessionData
{
    public string sessionId;
    public string traineeId;
    public string platform;

    public string startedAtUtc;
    public string finishedAtUtc;

    public double totalDurationSeconds;

    public int totalMistakes;
    public int totalHintsUsed;
    public int completedCases;

    public float finalScore;

    public string weakestArea;
    public string recommendation;

    public List<CaseEvaluationData> cases =
        new List<CaseEvaluationData>();

    public List<TrainingEventData> events =
        new List<TrainingEventData>();

    public List<StageTimingData> stageTimings =
        new List<StageTimingData>();
}