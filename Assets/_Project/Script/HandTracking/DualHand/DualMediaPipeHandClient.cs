using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class DualMediaPipeHandClient : MonoBehaviour
{
    [Header("Server")]
    [SerializeField]
    private string serverUrl =
        "http://127.0.0.1:5001/hands";

    [SerializeField]
    private float pollingInterval = 0.04f;

    [SerializeField]
    private float dataTimeout = 0.5f;

    [Header("Debug")]
    [SerializeField]
    private bool logErrors = false;

    public DualHandTrackingResult LatestResult
    {
        get;
        private set;
    }

    public bool HasFreshData
    {
        get
        {
            return LatestResult != null
                && Time.unscaledTime - lastSuccessTime <= dataTimeout;
        }
    }

    private float lastSuccessTime;
    private float lastErrorTime;
    private Coroutine pollingCoroutine;

    private void OnEnable()
    {
        pollingCoroutine = StartCoroutine(PollServer());
    }

    private void OnDisable()
    {
        if (pollingCoroutine != null)
        {
            StopCoroutine(pollingCoroutine);
            pollingCoroutine = null;
        }
    }

    private IEnumerator PollServer()
    {
        while (enabled)
        {
            using (UnityWebRequest request =
                   UnityWebRequest.Get(serverUrl))
            {
                request.timeout = 1;

                yield return request.SendWebRequest();

                if (request.result ==
                    UnityWebRequest.Result.Success)
                {
                    DualHandTrackingResult parsed =
                        JsonUtility.FromJson<DualHandTrackingResult>(
                            request.downloadHandler.text
                        );

                    if (parsed != null)
                    {
                        LatestResult = parsed;
                        lastSuccessTime = Time.unscaledTime;
                    }
                }
                else if (
                    logErrors
                    && Time.unscaledTime - lastErrorTime > 2f
                )
                {
                    Debug.LogWarning(
                        "Dual-hand server error: "
                        + request.error
                    );

                    lastErrorTime = Time.unscaledTime;
                }
            }

            yield return new WaitForSecondsRealtime(
                pollingInterval
            );
        }
    }
}