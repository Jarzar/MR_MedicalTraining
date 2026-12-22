
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class MediaPipeVisionService : MonoBehaviour
{
    [SerializeField]
    private string serverUrl = "http://127.0.0.1:8000/classify";

    [SerializeField]
    private int timeoutSeconds = 15;

    public IEnumerator Classify(
        byte[] jpgBytes,
        Action<VisionResult> onSuccess,
        Action<string> onError)
    {
        if (jpgBytes == null || jpgBytes.Length == 0)
        {
            onError?.Invoke("Gambar kosong.");
            yield break;
        }

        List<IMultipartFormSection> form =
            new List<IMultipartFormSection>
            {
                new MultipartFormFileSection(
                    "file",
                    jpgBytes,
                    "scan.jpg",
                    "image/jpeg")
            };

        using (UnityWebRequest request = UnityWebRequest.Post(serverUrl, form))
        {
            request.timeout = timeoutSeconds;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(request.error);
                yield break;
            }

            VisionResult result = JsonUtility.FromJson<VisionResult>(
                request.downloadHandler.text);

            if (result == null)
            {
                onError?.Invoke("JSON hasil tidak dapat dibaca.");
                yield break;
            }

            onSuccess?.Invoke(result);
        }
    }

    public void SetServerUrl(string url)
    {
        serverUrl = url;
    }
}