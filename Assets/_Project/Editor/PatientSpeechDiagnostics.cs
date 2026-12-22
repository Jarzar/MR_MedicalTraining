using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class PatientSpeechDiagnostics
{
    [MenuItem("Tools/Voice Input/Check microphone UI and meter %&F6")]
    public static void CheckMicrophoneUi()
    {
        if (Mathf.Abs(PatientSpeechInput.CalculateRms(new float[]{-0.5f, 0.5f}) - 0.5f) > 0.0001f ||
            PatientSpeechInput.CalculateRms(new float[256]) != 0 ||
            PatientSpeechInput.CalculateRms(null) != 0)
            throw new Exception("RMS meter calculation failed.");
        if (!Application.isPlaying) { Debug.Log("MIC_RMS_OK (enter Play Mode for UI checks)"); return; }
        var w = UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>();
        var voice = w.questions.Find("VoiceInput");
        if (voice.Find("Microphone") != null) throw new Exception("Microphone selector should be removed.");
        string[] paths = {"Status", "YouSaid", "Transcript", "InputMeter", "InputLevel", "Record", "AskAgain"};
        Rect[] bounds = paths.Select(path => {
            var r = voice.Find(path) as RectTransform;
            if (r == null) throw new Exception("Missing UI: " + path);
            return new Rect(r.anchoredPosition - r.sizeDelta / 2, r.sizeDelta);
        }).ToArray();
        for (int i = 0; i < bounds.Length; i++)
            for (int j = i + 1; j < bounds.Length; j++)
                if (bounds[i].Overlaps(bounds[j])) throw new Exception("Overlapping UI: " + paths[i] + " / " + paths[j]);
        if (w.questions.Find("VoiceInput/InputMeter/Level").GetComponent<Image>().raycastTarget)
            throw new Exception("Meter must not block UI clicks.");
        Debug.Log("MIC_UI_AND_RMS_OK; microphones=" + Microphone.devices.Length);
    }

    [MenuItem("Tools/Voice Input/Open conversation test %&F8")]
    public static void OpenConversation()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Enter Play Mode first."); return; }
        var w = UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>();
        if (w == null) throw new Exception("No conversation workspace in this scene.");
        if (w.training.CurrentState == MultiCaseTrainingController.AppState.Home) w.training.StartSession();
        w.training.TryOpenPatientPrescriptionStation(); w.Refresh(); w.OpenConversation();
        var camera = w.viewCamera.transform;
        var player = camera.parent;
        var controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (controller != null) controller.enabled = false;
        player.position += w.questions.position - w.questions.forward * 1.55f - camera.position;
        player.rotation = Quaternion.Euler(0, w.questions.eulerAngles.y, 0);
        camera.rotation = w.questions.rotation;
        if (controller != null) controller.enabled = wasEnabled;
        Debug.Log("VOICE_TEST_OPEN: runtime only; no scene saved.");
    }

    [MenuItem("Tools/Voice Input/Check runtime and WAV %&F9")]
    public static void Check()
    {
        byte[] bytes = PatientSpeechInput.EncodeWav(new float[] {-1, 0, 1, 0.5f}, 1, 16000);
        using (var reader = new BinaryReader(new MemoryStream(bytes)))
        {
            if (bytes.Length != 52) throw new Exception("WAV size incorrect.");
            reader.BaseStream.Position = 24;
            if (reader.ReadInt32() != 16000) throw new Exception("WAV sample rate incorrect.");
            reader.BaseStream.Position = 40;
            if (reader.ReadInt32() != 8 || reader.ReadInt16() != -32767 || reader.ReadInt16() != 0 || reader.ReadInt16() != 32767)
                throw new Exception("WAV samples incorrect.");
        }
        if (Application.isPlaying)
        {
            var w = UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>();
            if (w == null || w.GetComponent<PatientSpeechInput>() == null) throw new Exception("Speech component missing.");
            var field = w.questions.Find("VoiceInput/Transcript/Text").GetComponent<TMP_Text>();
            if (field == null || w.questions.Find("VoiceInput/Send") != null) throw new Exception("Automatic voice UI incomplete.");
            Debug.Log("VOICE_RUNTIME_OK; microphones=" + Microphone.devices.Length);
        }
        Debug.Log("VOICE_WAV_OK");
    }

    [MenuItem("Tools/Voice Input/Check automatic turn and cancellation %&#F11")]
    public static void CheckAutomaticTurn()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode and open conversation first.");
        var w = UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>();
        var input = w.GetComponent<PatientSpeechInput>();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var history = (System.Collections.IList)typeof(JanTrainingAi).GetField("patientHistory", flags).GetValue(w.jan);
        int count = history.Count;
        if (input.AcceptTranscript(" ")) throw new Exception("Blank transcript accepted.");
        if (!input.AcceptTranscript("Please wait a moment.")) throw new Exception("Automatic submission failed.");
        if (!w.jan.IsPatientBusy || input.AcceptTranscript("Duplicate")) throw new Exception("Busy guard failed.");
        if (w.questions.Find("VoiceInput/Transcript/Text").GetComponent<TMP_Text>().text != "Please wait a moment.")
            throw new Exception("Recognized words not retained.");
        input.AskAgain();
        if (w.jan.IsPatientBusy || PatientVoiceOutput.VoiceBusy || history.Count != count)
            throw new Exception("Cancellation changed history or left services busy.");
        var setBubble = typeof(ClinicalTrainingWorkspace).GetMethod("SetBubble", flags);
        setBubble.Invoke(w, new object[]{"A short answer."});
        float shortHeight = w.bubble.sizeDelta.y;
        setBubble.Invoke(w, new object[]{string.Join(" ", Enumerable.Repeat("This is a long patient reply for checking automatic subtitle pages.", 30))});
        if (w.bubble.sizeDelta.y <= shortHeight || w.bubbleText.textInfo.pageCount < 2 ||
            w.bubblePrevious.gameObject.activeSelf || w.bubbleNext.gameObject.activeSelf || w.bubbleCaption.text != "Patient")
            throw new Exception($"Simple adaptive bubble failed: short={shortHeight}, long={w.bubble.sizeDelta.y}, pages={w.bubbleText.textInfo.pageCount}, caption={w.bubbleCaption.text}");
        setBubble.Invoke(w, new object[]{""});
        double deadline = EditorApplication.timeSinceStartup + 2;
        EditorApplication.CallbackFunction verify = null;
        verify = () => {
            if (EditorApplication.timeSinceStartup < deadline) return;
            EditorApplication.update -= verify;
            if (!Application.isPlaying) return;
            if (w.jan.IsPatientBusy || history.Count != count || !string.IsNullOrEmpty(w.bubbleText.text))
                Debug.LogError("VOICE_CANCEL_FAILED: stale response appeared.");
            else Debug.Log("VOICE_AUTO_FLOW_OK: auto submit, blank/busy guards, retained transcript, cancellation, adaptive bubble and hidden navigation.");
        };
        EditorApplication.update += verify;
    }

    [MenuItem("Tools/Voice Input/Transcribe sample WAV %&F10")]
    public static void TranscribeSample()
    {
        if (!Application.isPlaying) return;
        var input = UnityEngine.Object.FindObjectOfType<PatientSpeechInput>();
        var type = typeof(PatientSpeechInput);
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var bytes = File.ReadAllBytes(Path.Combine(Application.dataPath, "../Tools/SpeechTests/question.wav"));
        var routine = (System.Collections.IEnumerator)type.GetMethod("Transcribe", flags).Invoke(input, new object[] {
            bytes, (int)type.GetField("generation", flags).GetValue(input),
            (int)type.GetField("version", flags).GetValue(input) });
        input.StartCoroutine(routine);
        Debug.Log("VOICE_SAMPLE_SENT (synthetic speech, not microphone capture)");
    }
}
