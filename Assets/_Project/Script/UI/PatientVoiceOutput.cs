using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed class PatientVoiceOutput : MonoBehaviour
{
    public JanTrainingAi jan;
    public ClinicalTrainingWorkspace workspace;
    public AudioSource patientAudio;

    public string endpoint =
        "http://127.0.0.1:5004/synthesize";

    // Untuk prototipe dengan satu pasien aktif.
    public static bool VoiceBusy { get; private set; }
    public bool IsPlaying => patientAudio != null && patientAudio.isPlaying;
    public float PlaybackProgress => patientAudio != null && patientAudio.clip != null && patientAudio.clip.length > 0
        ? Mathf.Clamp01(patientAudio.time / patientAudio.clip.length) : 0;

    private UnityWebRequest request;
    private AudioClip generatedClip;
    private int conversationVersion;

    [Serializable]
    private sealed class SpeechRequest
    {
        public string text;
    }

    private void OnEnable()
    {
        if (jan != null)
            jan.PatientAnswerReceived += SpeakText;
    }

    private void OnDisable()
    {
        if (jan != null)
            jan.PatientAnswerReceived -= SpeakText;

        StopVoice();
    }

    private void Update()
    {
        if (!VoiceBusy) return;

        bool conversationClosed =
            workspace == null ||
            !workspace.IsChatting ||
            !workspace.questions.gameObject.activeInHierarchy;

        bool caseChanged =
            jan == null ||
            jan.PatientConversationVersion != conversationVersion;

        if (conversationClosed || caseChanged)
            StopVoice();
    }

    public void SpeakText(string text)
    {
        if (string.IsNullOrWhiteSpace(text) ||
            jan == null ||
            patientAudio == null ||
            workspace == null ||
            !workspace.IsChatting ||
            !workspace.questions.gameObject.activeInHierarchy)
            return;

        StopVoice();
        conversationVersion = jan.PatientConversationVersion;
        StartCoroutine(GenerateAndPlay(text));
    }

    private IEnumerator GenerateAndPlay(string text)
    {
        VoiceBusy = true;

        string json = JsonUtility.ToJson(
            new SpeechRequest { text = text }
        );

        using (var operation = new UnityWebRequest(endpoint, "POST"))
        {
            request = operation;

            operation.uploadHandler =
                new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));

            operation.downloadHandler =
                new DownloadHandlerAudioClip(endpoint, AudioType.WAV);

            operation.SetRequestHeader(
                "Content-Type", "application/json"
            );

            operation.timeout = 30;

            yield return operation.SendWebRequest();
            request = null;

            if (operation.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning(
                    "Patient voice unavailable: " + operation.error
                );

                VoiceBusy = false;
                yield break;
            }

            generatedClip =
                DownloadHandlerAudioClip.GetContent(operation);
        }

        if (generatedClip == null)
        {
            VoiceBusy = false;
            yield break;
        }

        patientAudio.clip = generatedClip;
        patientAudio.Play();

        while (patientAudio.isPlaying)
            yield return null;

        StopVoice();
    }

    public void StopVoice()
    {
        if (request != null)
            request.Abort();

        StopAllCoroutines();
        request = null;

        if (patientAudio != null)
        {
            patientAudio.Stop();
            patientAudio.clip = null;
        }

        if (generatedClip != null)
        {
            Destroy(generatedClip);
            generatedClip = null;
        }

        VoiceBusy = false;
    }

    [ContextMenu("Test patient voice")]
    private void TestVoice()
    {
        SpeakText("I do not have any known allergies.");
    }
}