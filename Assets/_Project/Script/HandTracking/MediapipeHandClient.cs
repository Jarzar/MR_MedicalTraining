using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class MediaPipeHandClient : MonoBehaviour
{
    [Serializable]
    private class Point3D
    {
        public float x;
        public float y;
        public float z;
    }

    [Serializable]
    private class HandsResponse
    {
        public bool detected;
        public bool handDetected;
        public bool hand_detected;
        public bool isHandDetected;
        public bool is_hand_detected;

        public Point3D indexTip;

        public float x;
        public float y;
        public float indexX;
        public float indexY;
        public float index_x;
        public float index_y;

        public bool pinch;
        public bool pinching;
        public bool isPinching;
        public bool is_pinching;
    }

    [Header("Combined Dual-Hand Endpoint")]
    [SerializeField]
    private string serverUrl = "http://127.0.0.1:5001/hands";

    [SerializeField]
    [Range(0.03f, 0.5f)]
    private float requestInterval = 0.07f;

    [Header("Debug")]
    [SerializeField]
    private bool logResult = true;

    public bool HasHand { get; private set; }
    public bool IsPinching { get; private set; }
    public Vector3 IndexTip { get; private set; } =
        new Vector3(0.5f, 0.5f, 0f);

    private Coroutine requestRoutine;

    private void OnEnable()
    {
        requestRoutine = StartCoroutine(RequestLoop());
    }

    private void OnDisable()
    {
        if (requestRoutine != null)
        {
            StopCoroutine(requestRoutine);
            requestRoutine = null;
        }

        ResetState();
    }

    private IEnumerator RequestLoop()
    {
        while (true)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(serverUrl))
            {
                request.timeout = 2;
                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    ReadResponse(request.downloadHandler.text);
                }
                else
                {
                    ResetState();

                    if (logResult)
                    {
                        Debug.LogWarning(
                            "Request /hands gagal: " + request.error
                        );
                    }
                }
            }

            yield return new WaitForSecondsRealtime(requestInterval);
        }
    }

    private void ReadResponse(string json)
    {
        HandsResponse result;

        try
        {
            result = JsonUtility.FromJson<HandsResponse>(json);
        }
        catch (Exception exception)
        {
            ResetState();

            if (logResult)
            {
                Debug.LogWarning(
                    "JSON /hands gagal dibaca: " + exception.Message
                );
            }

            return;
        }

        if (result == null)
        {
            ResetState();
            return;
        }

        HasHand = result.detected
            || result.handDetected
            || result.hand_detected
            || result.isHandDetected
            || result.is_hand_detected;

        IsPinching = result.pinch
            || result.pinching
            || result.isPinching
            || result.is_pinching;

        if (!HasHand)
        {
            IndexTip = new Vector3(0.5f, 0.5f, 0f);
            IsPinching = false;
        }
        else if (result.indexTip != null)
        {
            IndexTip = new Vector3(
                Mathf.Clamp01(result.indexTip.x),
                Mathf.Clamp01(result.indexTip.y),
                result.indexTip.z
            );
        }
        else
        {
            float px = result.indexX != 0f
                ? result.indexX
                : result.index_x != 0f
                    ? result.index_x
                    : result.x;

            float py = result.indexY != 0f
                ? result.indexY
                : result.index_y != 0f
                    ? result.index_y
                    : result.y;

            IndexTip = new Vector3(
                Mathf.Clamp01(px),
                Mathf.Clamp01(py),
                0f
            );
        }

        if (logResult)
        {
            Debug.Log(
                $"UI /hands | Detected: {HasHand}, " +
                $"X: {IndexTip.x:F2}, Y: {IndexTip.y:F2}, " +
                $"Pinch: {IsPinching}"
            );
        }
    }

    private void ResetState()
    {
        HasHand = false;
        IsPinching = false;
        IndexTip = new Vector3(0.5f, 0.5f, 0f);
    }
}
