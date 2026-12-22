using System;
using System.IO;
using UnityEngine;

public class SessionLogger : MonoBehaviour
{
    [SerializeField] private string participantId = "DEVTEST";
    private string logPath;

    private void Awake()
    {
        logPath = Path.Combine(
            Application.persistentDataPath,
            "session_log.csv");

        if (!File.Exists(logPath))
        {
            File.WriteAllText(
                logPath,
                "timestamp,participant,event,detail,value\n");
        }

        LogEvent("APP_START", "Application started", 0f);
    }

    public void LogEvent(string eventName, string detail, float value)
    {
        string safeDetail = (detail ?? string.Empty).Replace(",", ";");
        string row = string.Join(",",
            DateTime.UtcNow.ToString("o"),
            participantId,
            eventName,
            safeDetail,
            value.ToString("0.000"));

        File.AppendAllText(logPath, row + "\n");
        Debug.Log("LOG: " + row);
    }

    public string GetLogPath()
    {
        return logPath;
    }
}