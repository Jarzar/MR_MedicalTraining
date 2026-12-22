using System;
using System.Collections;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

[DefaultExecutionOrder(1300)]
public sealed class PatientSpeechInput : MonoBehaviour
{
    public string transcriptionUrl = "http://127.0.0.1:5003/transcribe";
    private ClinicalTrainingWorkspace workspace;
    private GameObject voicePanel;
    private TMP_Text transcript;
    private TMP_Text status, modeLabel, recordLabel;
    private Button recordButton, askAgainButton;
    private TMP_Text levelLabel;
    private RectTransform levelFill;
    private Image levelImage;
    private float[] levelSamples;
    private bool microphoneReady, recordingFromKeyboard;
    private AudioClip clip;
    private string device;
    private UnityWebRequest request;
    private bool recording, processing, voiceMode = true, wasVisible;
    private float started;
    private int version, generation;
    private string submittedQuestion;
    private bool responseReceived;
    private float transcriptPageAt;
    private int transcriptPage = 1;
    public bool IsBusy => recording || processing;
    public static bool IsEditingTranscript => EventSystem.current != null &&
        EventSystem.current.currentSelectedGameObject != null &&
        EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() is TMP_InputField field && field.isFocused;
    private bool Visible => workspace != null && workspace.questions != null && workspace.questions.gameObject.activeInHierarchy;

    private void Start()
    {
        workspace = GetComponent<ClinicalTrainingWorkspace>();
        if (workspace == null || workspace.questions == null) { enabled = false; return; }
        version = workspace.jan.PatientConversationVersion;
        BuildUI();
        workspace.jan.PatientRequestCompleted += OnPatientCompleted;
    }

    private void Update()
    {
        if (voicePanel == null) return;
        bool visible = Visible;
        int current = workspace.jan.PatientConversationVersion;
        if ((wasVisible && !visible) || current != version)
        {
            Cancel(); submittedQuestion = null; transcript.text = ""; status.text = "Hold to speak. Release to ask the patient.";
        }
        version = current; wasVisible = visible;
        if (!visible || !voiceMode) return;
        if (Input.GetKeyDown(KeyCode.V))
        { BeginRecording(); recordingFromKeyboard = recording; }
        if (recording && ((recordingFromKeyboard && Input.GetKeyUp(KeyCode.V)) || Time.realtimeSinceStartup - started >= 14.5f)) EndRecording();
        if (recording)
        {
            if (Microphone.devices.Length == 0)
            { Cancel(); status.text = "Microphone disconnected. Check your system input."; return; }
            int position = Microphone.GetPosition(device);
            if (!microphoneReady)
            {
                if (position >= Mathf.Max(1, clip.frequency / 20)) microphoneReady = true;
                else if (Time.realtimeSinceStartup - started > 3)
                { Cancel(); status.text = "Microphone did not start. Check input access and device."; return; }
            }
            if (!Microphone.IsRecording(device) && Time.realtimeSinceStartup - started > 1)
            { Cancel(); status.text = "Microphone stopped. Please try again."; }
            else if (microphoneReady)
            { status.text = $"Listening... {Time.realtimeSinceStartup - started:0.0}s / 15s"; UpdateLevel(position); }
            else status.text = "Starting microphone... wait to speak.";
        }
    }

    private void LateUpdate()
    {
        if (voicePanel == null) return;
        voicePanel.SetActive(voiceMode);
        foreach (Button b in workspace.questionButtons) b.gameObject.SetActive(!voiceMode);
        recordButton.interactable =
            !processing &&
            !workspace.jan.IsPatientBusy &&
            !PatientVoiceOutput.VoiceBusy;
        askAgainButton.interactable = !recording &&
            (submittedQuestion != null || processing || workspace.jan.IsPatientBusy || PatientVoiceOutput.VoiceBusy);
        if (!IsBusy && workspace.jan.IsPatientBusy) status.text = "Patient is thinking...";
        else if (!IsBusy && PatientVoiceOutput.VoiceBusy) status.text = "Patient is preparing or speaking...";
        else if (!IsBusy && submittedQuestion != null && responseReceived) status.text = "Hold to speak when you're ready.";
        modeLabel.text = voiceMode ? "Switch to suggested questions" : "Switch to voice input";
        recordLabel.text = recording ? (microphoneReady ? "Release to stop" : "Starting microphone...") : "Hold to speak [V]";
        // TMP has no generated textInfo until its containing canvas is active.
        if (!Visible || !voiceMode) return;
        transcript.ForceMeshUpdate(true);
        int pages = Mathf.Max(1, transcript.textInfo == null ? 1 : transcript.textInfo.pageCount);
        if (pages > 1 && Time.unscaledTime >= transcriptPageAt)
        { transcriptPage = Mathf.Min(pages, transcriptPage + 1); transcriptPageAt = Time.unscaledTime + 4; }
        transcript.pageToDisplay = transcriptPage;
    }

    public void BeginRecording()
    {
        if (PatientVoiceOutput.VoiceBusy) return;
        if (!Visible || !voiceMode || IsBusy || workspace.jan.IsPatientBusy) return;
        if (Microphone.devices.Length == 0) { status.text = "No microphone found. Check your system input."; return; }
        // Null uses Unity's system default input; ignore previously saved device choices.
        device = null;
        try
        {
            clip = Microphone.Start(device, false, 16, 16000);
            if (clip == null) { status.text = "Microphone unavailable. Check Windows microphone access."; return; }
            submittedQuestion = null;
            microphoneReady = false; recordingFromKeyboard = false;
            levelSamples = new float[256 * clip.channels];
            recording = true; started = Time.realtimeSinceStartup;
            ResetLevel(); status.text = "Starting microphone... wait to speak.";
        }
        catch (Exception) { Cancel(); status.text = "Unable to access microphone. Check Windows microphone access."; }
    }

    public void EndRecording()
    {
        if (!recording) return;
        int frames = Microphone.GetPosition(device);
        Microphone.End(device); recording = false;
        AudioClip captured = clip; clip = null;
        bool wasReady = microphoneReady;
        microphoneReady = false; recordingFromKeyboard = false; ResetLevel();
        try
        {
            if (!wasReady) { status.text = "Microphone was not ready. Hold until Listening appears."; return; }
            if (frames < captured.frequency / 4) { status.text = "Recording too short. Hold and speak again."; return; }
            float[] samples = new float[frames * captured.channels];
            if (!captured.GetData(samples, 0)) { status.text = "Unable to read recording. Please retry."; return; }
            byte[] wav = EncodeWav(samples, captured.channels, captured.frequency);
            StartCoroutine(Transcribe(wav, generation, version));
        }
        catch (Exception) { status.text = "Unable to read recording. Please retry."; }
        finally { if (captured != null) Destroy(captured); }
    }

    private IEnumerator Transcribe(byte[] wav, int ticket, int conversation)
    {
        processing = true; status.text = "Recognizing speech...";
        var form = new WWWForm(); form.AddBinaryData("audio", wav, "question.wav", "audio/wav");
        using (var operation = UnityWebRequest.Post(transcriptionUrl, form))
        {
            request = operation; operation.timeout = 90;
            yield return operation.SendWebRequest();
            request = null;
            if (ticket != generation || conversation != workspace.jan.PatientConversationVersion || !Visible) { processing = false; yield break; }
            processing = false;
            if (operation.result != UnityWebRequest.Result.Success)
            {
                SpeechReply error = null;
                try { error = JsonUtility.FromJson<SpeechReply>(operation.downloadHandler.text); } catch (Exception) { }
                status.text = !string.IsNullOrWhiteSpace(error?.error) ? error.error : "Speech service unavailable. Start the speech server and retry.";
                yield break;
            }
            SpeechReply reply = null;
            try { reply = JsonUtility.FromJson<SpeechReply>(operation.downloadHandler.text); } catch (Exception) { }
            if (reply == null || string.IsNullOrWhiteSpace(reply.text))
            { status.text = "No speech detected. Please try again."; yield break; }
            AcceptTranscript(reply.text);

        }
    }

    public bool AcceptTranscript(string text)
    {
        if (!Visible || !voiceMode || IsBusy || workspace.jan.IsPatientBusy ||
            PatientVoiceOutput.VoiceBusy || string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        if (text.Length > 300) { status.text = "Question too long. Please say it more briefly."; return false; }
        transcript.text = text; transcriptPage = 1; transcriptPageAt = Time.unscaledTime + 4;
        submittedQuestion = text; responseReceived = false;
        if (!workspace.Ask(text)) { status.text = "Patient chat is not ready. Please try again."; return false; }
        status.text = "Patient is thinking...";
        return true;
    }

    public void AskAgain()
    {
        if (!Visible) return;
        Cancel();
        workspace.jan.CancelPatientTurn(submittedQuestion);
        var voice = FindObjectOfType<PatientVoiceOutput>();
        if (voice != null) voice.StopVoice();
        submittedQuestion = null;
        status.text = "Hold to speak again. Release to ask the patient.";
    }

    private void OnPatientCompleted(bool success)
    {
        if (submittedQuestion == null || !Visible ||
            version != workspace.jan.PatientConversationVersion) return;
        responseReceived = success;
        if (success)
        {
            status.text = "Hold to speak when you're ready.";
        }
        else status.text = "Patient unavailable. Use Ask again to repeat your question.";
    }

    private void OnDestroy()
    {
        if (workspace != null && workspace.jan != null)
            workspace.jan.PatientRequestCompleted -= OnPatientCompleted;
    }

    private void Cancel()
    {
        generation++;
        if (recording) Microphone.End(device);
        recording = false; microphoneReady = false; recordingFromKeyboard = false; ResetLevel();
        if (clip != null) { Destroy(clip); clip = null; }
        if (request != null) request.Abort();
        StopAllCoroutines(); request = null; processing = false;
    }
    private void OnApplicationFocus(bool focused) { if (!focused && voicePanel != null && IsBusy) { Cancel(); status.text = "Recording cancelled. Hold to speak again."; } }
    private void OnDisable() { Cancel(); }

    public static float CalculateRms(float[] samples)
    {
        if (samples == null || samples.Length == 0) return 0;
        double sum = 0; foreach (float sample in samples) sum += sample * sample;
        return (float)Math.Sqrt(sum / samples.Length);
    }

    private void UpdateLevel(int position)
    {
        if (clip == null || levelSamples == null || position < 256) return;
        if (!clip.GetData(levelSamples, position - 256)) return;
        float rms = CalculateRms(levelSamples), peak = 0;
        foreach (float sample in levelSamples) peak = Mathf.Max(peak, Mathf.Abs(sample));
        float db = 20 * Mathf.Log10(Mathf.Max(rms, 0.000001f));
        levelFill.sizeDelta = new Vector2(530 * Mathf.InverseLerp(-60, 0, db), 12);
        bool clipping = peak >= 0.98f;
        levelImage.color = clipping ? new Color32(192, 73, 54, 255) : new Color32(40, 111, 175, 255);
        levelLabel.text = clipping ? "Input: too loud" : db < -45 ? "Input: low" : "Input: detected";
    }

    private void ResetLevel()
    {
        if (levelFill != null) levelFill.sizeDelta = new Vector2(0, 12);
        if (levelLabel != null) levelLabel.text = "Input level (while recording)";
    }

    public static byte[] EncodeWav(float[] samples, int channels, int rate)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            int length = checked(samples.Length * 2);
            writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + length);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
            writer.Write((short)1); writer.Write((short)channels); writer.Write(rate);
            writer.Write(rate * channels * 2); writer.Write((short)(channels * 2)); writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(length);
            foreach (float value in samples) writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * 32767));
            return stream.ToArray();
        }
    }
    [Serializable] private sealed class SpeechReply { public string text; public string error; }

    private void BuildUI()
    {
        var mode = MakeButton(workspace.questions, "SpeechMode", "", 0, 166, 530, 40, false);
        modeLabel = mode.GetComponentInChildren<TMP_Text>();
        mode.onClick.AddListener(() => { Cancel(); voiceMode = !voiceMode; });
        for (int i = 0; i < workspace.questionButtons.Length; i++)
        {
            var rect = (RectTransform)workspace.questionButtons[i].transform;
            rect.anchoredPosition = new Vector2(0, 110 - i * 85); rect.sizeDelta = new Vector2(530, 72);
        }
        voicePanel = Rect(workspace.questions, "VoiceInput", 0, -15, 530, 390).gameObject;
        status = Label(voicePanel.transform, "Status", "Hold to speak. Release to ask the patient.", 0, 125, 530, 44, 21);
        var meter = Rect(voicePanel.transform, "InputMeter", 0, -86, 530, 12);
        Surface(meter, new Color32(220, 228, 237, 255)); meter.GetComponent<Image>().raycastTarget = false;
        levelFill = Rect(meter, "Level", 0, 0, 0, 12);
        levelFill.anchorMin = levelFill.anchorMax = levelFill.pivot = new Vector2(0, 0.5f);
        Surface(levelFill, new Color32(40, 111, 175, 255));
        levelImage = levelFill.GetComponent<Image>(); levelImage.raycastTarget = false;
        levelLabel = Label(voicePanel.transform, "InputLevel", "Input level (while recording)", 0, -108, 530, 24, 18);
        Label(voicePanel.transform, "YouSaid", "You said", 0, 88, 530, 24, 20);
        var field = Rect(voicePanel.transform, "Transcript", 0, 3, 530, 138);
        Surface(field, new Color32(235, 240, 245, 255)); field.GetComponent<Image>().raycastTarget = false;
        transcript = Label(field, "Text", "Your words will appear here.", 0, 0, 494, 116, 25);
        transcript.alignment = TextAlignmentOptions.TopLeft;
        transcript.overflowMode = TextOverflowModes.Page;
        recordButton = MakeButton(voicePanel.transform, "Record", "Hold to speak [V]", -90, -158, 350, 58, true);
        recordLabel = recordButton.GetComponentInChildren<TMP_Text>();
        var hold = recordButton.gameObject.AddComponent<PatientSpeechHoldButton>(); hold.input = this;
        askAgainButton = MakeButton(voicePanel.transform, "AskAgain", "Ask again", 190, -158, 150, 44, false);
        askAgainButton.onClick.AddListener(AskAgain);
    }
    private RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, y); return r;
    }
    private void Surface(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>(); image.sprite = workspace.rounded;
        image.type = Image.Type.Sliced; image.color = color;
    }
    private TMP_Text Label(Transform parent, string name, string value, float x, float y, float w, float h, int size)
    {
        var label = Rect(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = workspace.font; label.text = value; label.fontSize = size;
        label.color = new Color32(38, 50, 61, 255); label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.MidlineLeft; label.richText = false; label.enableWordWrapping = true; return label;
    }
    private Button MakeButton(Transform parent, string name, string value, float x, float y, float w, float h, bool primary)
    {
        var rect = Rect(parent, name, x, y, w, h);
        Surface(rect, primary ? new Color32(40, 111, 175, 255) : new Color32(227, 234, 241, 255));
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = rect.GetComponent<Image>();
        var label = Label(rect, "Label", value, 0, 0, w - 24, h - 8, 23);
        label.alignment = TextAlignmentOptions.Center; if (primary) label.color = Color.white;
        return button;
    }
}
