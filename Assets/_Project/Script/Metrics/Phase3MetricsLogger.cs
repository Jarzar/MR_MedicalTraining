using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class Phase3MetricsLogger : MonoBehaviour
{
    [SerializeField] private string participantId = "DEVTEST";
    [SerializeField] private string environmentName = "UNITY_EDITOR";

    private string sessionId;
    private string csvPath;

    private readonly List<Row> rows = new List<Row>();

    private class Row
    {
        public string timestampUtc;
        public string eventType;
        public string caseId;
        public string expectedLabel;
        public string predictedLabel;
        public float confidence;
        public bool unknown;
        public float modelLatencyMs;
        public float endToEndLatencyMs;
        public string medicine;
        public string correct;
        public int hintCount;
        public string error;
    }

    public void BeginSession()
    {
        rows.Clear();
        sessionId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
        csvPath = Path.Combine(
            Application.persistentDataPath,
            "phase3_session_" + sessionId + ".csv");
        Save();
    }

    public void RecordScan(
        string caseId,
        string expectedLabel,
        string predictedLabel,
        float confidence,
        bool unknown,
        float modelLatencyMs,
        float endToEndLatencyMs,
        string error = "")
    {
        rows.Add(new Row
        {
            timestampUtc = DateTime.UtcNow.ToString("o"),
            eventType = "SCAN",
            caseId = caseId,
            expectedLabel = expectedLabel,
            predictedLabel = predictedLabel,
            confidence = confidence,
            unknown = unknown,
            modelLatencyMs = modelLatencyMs,
            endToEndLatencyMs = endToEndLatencyMs,
            medicine = "",
            correct = "",
            hintCount = 0,
            error = error
        });
        Save();
    }

    public void RecordDecision(
        string caseId,
        string medicine,
        bool correct,
        int hintCount)
    {
        rows.Add(new Row
        {
            timestampUtc = DateTime.UtcNow.ToString("o"),
            eventType = "DECISION",
            caseId = caseId,
            expectedLabel = "",
            predictedLabel = "",
            confidence = 0f,
            unknown = false,
            modelLatencyMs = 0f,
            endToEndLatencyMs = 0f,
            medicine = medicine,
            correct = correct ? "TRUE" : "FALSE",
            hintCount = hintCount,
            error = ""
        });
        Save();
    }

    public string ExportCsv()
    {
        Save();
        return csvPath;
    }

    private void Save()
    {
        if (string.IsNullOrWhiteSpace(csvPath))
            return;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine(
            "timestamp_utc,session_id,participant_id,environment," +
            "event_type,case_id,expected_label,predicted_label," +
            "confidence,unknown,model_latency_ms,end_to_end_latency_ms," +
            "medicine,correct,hint_count,error");

        foreach (Row row in rows)
        {
            string[] values =
            {
                row.timestampUtc,
                sessionId,
                participantId,
                environmentName,
                row.eventType,
                row.caseId,
                row.expectedLabel,
                row.predictedLabel,
                row.confidence.ToString("0.000", CultureInfo.InvariantCulture),
                row.unknown.ToString(),
                row.modelLatencyMs.ToString("0.0", CultureInfo.InvariantCulture),
                row.endToEndLatencyMs.ToString("0.0", CultureInfo.InvariantCulture),
                row.medicine,
                row.correct,
                row.hintCount.ToString(),
                row.error
            };

            sb.AppendLine(string.Join(",", Array.ConvertAll(values, Csv)));
        }

        File.WriteAllText(csvPath, sb.ToString());
    }

    private static string Csv(string value)
    {
        value = value ?? "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
