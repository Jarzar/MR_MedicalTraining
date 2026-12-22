using System.Collections;
using TMPro;
using UnityEngine;

public class DeviceSmokeTestController : MonoBehaviour
{
    [SerializeField] private RenderTextureCapture frameCapture;
    [SerializeField] private SessionLogger sessionLogger;
    [SerializeField] private TMP_Text statusText;

    private void Start()
    {
        statusText.text = "Siap. Arahkan kamera lalu tekan Scan.";
    }

    public void Scan()
    {
        StartCoroutine(CaptureRoutine());
    }

    private IEnumerator CaptureRoutine()
    {
        statusText.text = "Mengambil gambar...";
        yield return new WaitForEndOfFrame();

        byte[] jpgBytes = frameCapture.CaptureJpg();
        if (jpgBytes == null || jpgBytes.Length == 0)
        {
            statusText.text = "Gagal mengambil gambar.";
            sessionLogger.LogEvent("SCAN_FAILED", "No image bytes", 0f);
            yield break;
        }

        string savedPath = frameCapture.SaveJpg(jpgBytes);
        sessionLogger.LogEvent("SCAN_SAVED", savedPath, jpgBytes.Length);
        statusText.text = "Scan berhasil disimpan.";
    }
}