using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Editor-only, repeatable layout installer. Existing objects and UnityEvents are retained.
public static class ClinicalWorkspaceInstaller
{
    private const string ScenePath = "Assets/Scenes/11_VRDesktopUI.unity";
    private const string ProjectPath = @"E:\Unity\MR_MedicalTraining";
    private const string Patient = "VRWorldRoot/StageUIRoot/PatientPrescriptionUIAnchor/";
    private const string Dispensing = "VRWorldRoot/StageUIRoot/DispensingUIAnchor/";
    private const string Pharmacy = "VRWorldRoot/StageUIRoot/PharmacyUIAnchor/MedicineStage/";
    private static readonly Color Paper = Hex("F8F9FB");
    private static readonly Color Inset = Hex("EEF1F5");
    private static readonly Color Blue = Hex("286FAF");
    private static readonly Color Ink = Hex("26323D");
    private static readonly Color Secondary = Hex("66727F");
    private static readonly Color Rule = Hex("D3DAE1");
    private static Sprite rounded;
    private static TMP_FontAsset font;
    private static Camera camera;
    private static Vector3 patientCenter, patientRight, patientForward;

    [MenuItem("Tools/VR Training UI/Apply reference layout %#F9")]
    public static void Install()
    {
        EnsureProject();
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Dictionary<string, string> events = ButtonEvents();
        camera = Need<Camera>("DesktopPlayer/DesktopCamera");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (font == null) throw new InvalidOperationException("Project TMP font is missing.");
        rounded = MakeRoundedSprite();
        Transform npc = Find("VRWorldRoot/PatientPrescriptionZone/PatientNPC");
        Transform station = Find("VRWorldRoot/NavigationPoint/PatientPrescriptionPoint");
        patientForward = Vector3.ProjectOnPlane(npc.position - station.position, Vector3.up).normalized;
        patientRight = Vector3.Cross(Vector3.up, patientForward).normalized;
        patientCenter = npc.position - patientForward * 1.75f + Vector3.up * 2.03f;
        BuildHome();
        BuildPatient();
        BuildPrescription();
        BuildDialogue();
        BuildMedicine();
        BuildFeedback();
        BuildSummary();
        BuildHud();
        RefinePanels();
        StyleMarkersAndTray();
        foreach (var pair in events)
            if (!ButtonEvents().TryGetValue(pair.Key, out string after) || pair.Value != after)
                throw new InvalidOperationException("Button event changed: " + pair.Key);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath))
            throw new IOException("Unable to save redesigned scene.");
        AssetDatabase.SaveAssets();
        Debug.Log("CLINICAL_WORKSPACE_INSTALLED: saved scene 11; persistent button events preserved.");
    }

    [MenuItem("Tools/VR Training UI/Round corners and move HUD %#F7")]
    public static void RoundCornersAndMoveHud()
    {
        EnsureProject();
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (SceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        rounded = MakeRoundedSprite();
        RectTransform guide = Need<RectTransform>("HUDCanvas/CW_Header");
        guide.anchorMin = guide.anchorMax = guide.pivot = new Vector2(0,1);
        guide.anchoredPosition = new Vector2(28,-28);
        foreach (Transform item in All<Transform>())
            if (item.name == "VR_BoardEdge") item.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),ScenePath))
            throw new IOException("Unable to save rounded UI.");
        AssetDatabase.SaveAssets();
        Debug.Log("VR_UI_POLISH_OK: radius 16, HUD top-left, button events unchanged.");
    }

    public static void InstallAndVerify()
    {
        Install();
        VerifyAndCapture();
    }

    [MenuItem("Tools/VR Training UI/Verify and capture previews %#F10")]
    public static void VerifyAndCapture()
    {
        EnsureProject();
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (SceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        camera = Need<Camera>("DesktopPlayer/DesktopCamera");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        rounded = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Sprites/UI/ClinicalRounded.png");
        var missing = All<MonoBehaviour>().Where(x => x == null).ToArray();
        if (missing.Length > 0) throw new InvalidOperationException("Scene has missing behaviours.");
        foreach (string field in new[] { "homePanel", "preparePanel", "scanPanel", "analyzingPanel", "resultPanel", "medicinePanel", "feedbackPanel", "summaryPanel", "caseCounterText", "caseTitleText", "instructionText", "nextCaseButton", "finishSessionButton", "janTrainingAi" })
            if (new SerializedObject(All<MultiCaseTrainingController>().Single()).FindProperty(field).objectReferenceValue == null)
                throw new InvalidOperationException("Missing controller reference: " + field);
        var cso = new SerializedObject(All<MultiCaseTrainingController>().Single());
        if (cso.FindProperty("caseCounterText").objectReferenceValue == cso.FindProperty("caseTitleText").objectReferenceValue)
            throw new InvalidOperationException("Patient case labels still share a component.");
        var ai = new SerializedObject(All<JanTrainingAi>().Single());
        foreach (string field in new[] { "patientAiPanel", "questionInput", "sendButton", "patientReplyText", "summaryAiPanel", "summaryAiText" })
            if (ai.FindProperty(field).objectReferenceValue == null) throw new InvalidOperationException("Missing AI reference: " + field);
        if (ai.FindProperty("patientProfiles").arraySize != 3) throw new InvalidOperationException("Expected three unchanged patient profiles.");
        if (Find(Patient + "PatientDialogueCanvas").parent != Find(Patient.TrimEnd('/')))
            throw new InvalidOperationException("Patient dialogue must stay independent of PatientStage.");
        if (Find(Dispensing + "FeedbackStage/FeedbackCanvas/FeedbackAIPanel").gameObject.activeSelf)
            throw new InvalidOperationException("Deprecated feedback AI was enabled.");
        foreach (Button button in All<Button>())
            for (int index = 0; index < button.onClick.GetPersistentEventCount(); index++)
                if (button.onClick.GetPersistentTarget(index) == null)
                    throw new InvalidOperationException("Missing button target: " + FullPath(button.transform));
        string output = Environment.GetEnvironmentVariable("CLINICAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(output)) output = Path.Combine(ProjectPath, "Backup/VRTrainingUI/Previews");
        Directory.CreateDirectory(output);
        File.WriteAllLines(Path.Combine(output, "scene-render-diagnostics.txt"),
            new[] { "Camera mask: " + camera.cullingMask, "Clear flags: " + camera.clearFlags,
                "Ambient: " + RenderSettings.ambientMode + " " + RenderSettings.ambientIntensity,
                "Skybox: " + (RenderSettings.skybox == null ? "none" : RenderSettings.skybox.name) }
            .Concat(All<Light>().Select(x => "Light: " + FullPath(x.transform) + " " + x.enabled + " " + x.intensity))
            .Concat(All<Renderer>().Where(x => x.enabled && x.gameObject.activeInHierarchy &&
                (FullPath(x.transform).IndexOf("Monitor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 FullPath(x.transform).IndexOf("Counter", StringComparison.OrdinalIgnoreCase) >= 0))
                .Select(x => FullPath(x.transform) + " center=" + x.bounds.center + " size=" + x.bounds.size)));
        var report = new List<string> { "Clinical Workspace validation", "Scene: " + ScenePath, "Unity: " + Application.unityVersion,
            "Controller and AI references: PASS", "Patient profiles: 3", "Persistent button targets: PASS", "Dialogue hierarchy: PASS", "Deprecated feedback AI: disabled" };
        Action capture = () =>
        {
            try
            {
                CapturePreviews(output, report);
                File.WriteAllLines(Path.Combine(output, "unity-validation.txt"), report);
            }
            finally { EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); }
            Debug.Log("CLINICAL_WORKSPACE_VERIFIED: " + string.Join("; ", report));
        };
        // Preserve the loaded scene's ambient probe; reopening it just before rendering
        // discards the lighting that the Editor already prepared.
        capture();
    }


    private static void BuildHome()
    {
        string p = "VRWorldRoot/StageUIRoot/HomeUIAnchor/HomeStage/HomeCanvas";
        RectTransform root = WorldCanvas(p, 960, 540, new Vector3(0, 1.85f, -6.74f), Quaternion.identity);
        Card(root, Paper, true);
        PlaceText(p + "/TitleText", -410, 168, 820, 72, 44, "Pharmacy training", FontStyles.Bold);
        Label(root, "CW_Intro", "Review the patient and prescription.\nChoose the medicine and complete dispensing.", -410, 35, 820, 120, 28, Ink);
        StyleButton(p + "/StartButton", -180, -122, 460, 76, "Start", true);
        Label(root, "CW_Controls", "WASD: move   /   Right mouse: look   /   E: interact", -410, -220, 820, 34, 19, Secondary);
        Hide(root, "CW_Eyebrow", "CW_Separator");
    }

    private static void BuildPatient()
    {
        string p = Patient + "PatientStage/PatientCanvas";
        RectTransform root = WorldCanvas(p, 620, 560, patientCenter - patientRight * 1.02f, Quaternion.LookRotation(patientForward));
        Card(root, Paper, true);
        Label(root, "CW_Title", "Patient information", -268, 226, 536, 48, 34, Ink, FontStyles.Bold);
        PlaceText(p + "/CaseCounterText", -268, 161, 536, 34, 22, "Case 1 of 3", FontStyles.Normal, Blue);
        TMP_Text caseTitle = Label(root, "CW_CaseTitle", "", -268, 102, 536, 54, 27, Ink, FontStyles.Bold);
        var serialized = new SerializedObject(All<MultiCaseTrainingController>().Single());
        serialized.FindProperty("caseTitleText").objectReferenceValue = caseTitle;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Line(root, "CW_Rule", 0, 52, 536, 1);
        ScrollText(Need<TMP_Text>(p + "/InstructionText"), root, "CW_Information", -268, 22, 536, 176, 24);
        StyleButton(p + "/ContinueButton", 0, -212, 536, 72, "Open prescription", true);
    }

    private static void BuildPrescription()
    {
        string p = Patient + "ScanStage/ScanCanvas";
        RectTransform root = WorldCanvas(p, 800, 720, patientCenter - patientRight * 0.97f, Quaternion.LookRotation(patientForward));
        Card(root, Paper, true);
        PlaceText(p + "/CaseCounterText (1)", -350, 298, 700, 54, 34, "Prescription check", FontStyles.Bold);
        Label(root, "CW_Label", "REVIEW THE PROVIDED DETAILS", -350, 235, 700, 30, 19, Blue);
        Line(root, "CW_Rule", 0, 199, 700, 1);
        ScrollText(Need<TMP_Text>(p + "/PrescriptionText"), root, "CW_Prescription", -350, 174, 700, 280, 25);
        PlaceText(p + "/StatusText", -350, -148, 700, 62, 22, null, FontStyles.Normal, Secondary);
        StyleButton(p + "/ConfirmPrescriptionButton", 0, -265, 700, 72, "Confirm prescription", true);
        // This legacy camera preview is already unused by the prescription-review controller.
        // Retain its object and active state; fit it behind the prescription text if enabled.
        Transform preview = Find(p + "/CameraPreview");
        Position((RectTransform)preview, 0, 0, 700, 250);
        preview.SetAsFirstSibling();
        StyleButton(p + "/PrescriptionIssueButton", 0, -325, 700, 38, "Report an issue", false);

        p = Patient + "AnalyzingStage/AnalyzingCanvas";
        root = WorldCanvas(p, 720, 350, patientCenter - patientRight * 0.97f, Quaternion.LookRotation(patientForward));
        Card(root, Paper, true);
        Label(root, "CW_Label", "PRESCRIPTION REVIEW", -312, 116, 624, 30, 20, Blue);
        PlaceText(p + "/AnalyzingText", -312, 35, 624, 96, 33, "Checking case data...", FontStyles.Bold);
        Label(root, "CW_Note", "Please wait for the review result.", -312, -91, 624, 40, 23, Secondary);

        p = Patient + "ResultStage/ResultCanvas";
        root = WorldCanvas(p, 800, 780, patientCenter - patientRight * 0.97f, Quaternion.LookRotation(patientForward));
        Card(root, Paper, true);
        PlaceText(p + "/ResultLabelText", -350, 325, 700, 54, 34, "Prescription", FontStyles.Bold);
        Label(root, "CW_Label", "Compare these details with the medicine label.", -350, 258, 700, 62, 23, Secondary);
        Line(root, "CW_Rule", 0, 193, 700, 1);
        ScrollText(Need<TMP_Text>(p + "/PrescriptionDetailsText"), root, "CW_Details", -350, 165, 700, 310, 25);
        StyleButton(p + "/ToMedicineButton", 0, -230, 700, 72, "Continue to medicine selection", true);
        StyleButton(p + "/RetryButton", 0, -322, 700, 62, "Review prescription again", false);
    }

    private static void BuildDialogue()
    {
        string p = Patient + "PatientDialogueCanvas";
        RectTransform root = WorldCanvas(p, 800, 560, patientCenter + patientRight * 1.02f, Quaternion.LookRotation(patientForward));
        // The AI script toggles this existing panel, so its background stays on that panel.
        Image canvasImage = root.GetComponent<Image>();
        if (canvasImage != null) canvasImage.enabled = false;
        p += "/PatientAIPanel";
        RectTransform panel = Need<RectTransform>(p);
        Position(panel, 0, 0, 800, 560);
        Card(panel, Paper, true);
        PlaceText(p + "/PatientAITitle", -352, 222, 704, 48, 34, "Patient conversation", FontStyles.Bold);
        Label(panel, "CW_Subtitle", "AI PATIENT", -352, 160, 704, 30, 19, Blue);
        RectTransform bubble = Box(panel, "CW_ReplyBubble", Inset, 0, 12, 704, 210);
        ScrollText(Need<TMP_Text>(p + "/PatientReplyText"), bubble, "CW_Reply", -322, 78, 644, 156, 26);
        TMP_InputField input = Need<TMP_InputField>(p + "/QuestionInput");
        Position((RectTransform)input.transform, -79, -198, 546, 72);
        Card((RectTransform)input.transform, Paper, true);
        input.textComponent.font = font;
        Typography(input.textComponent, 24, Ink);
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.caretColor = Blue;
        input.selectionColor = new Color(0.22f, 0.77f, 0.73f, 0.3f);
        input.customCaretColor = true;
        input.targetGraphic = input.GetComponent<Image>();
        Stretch(input.textViewport, 18, 12);
        Stretch(input.textComponent.rectTransform, 0, 0);
        if (input.placeholder is TMP_Text placeholder)
        {
            Typography(placeholder, 22, Secondary);
            placeholder.text = "Ask the patient a question...";
            Stretch(placeholder.rectTransform, 0, 0);
        }
        StyleButton(p + "/SendButton", 285, -198, 134, 72, "Send", true);
    }

    private static void BuildMedicine()
    {
        string p = Pharmacy + "InstructionCanvas";
        RectTransform root = Need<RectTransform>(p);
        root.sizeDelta = new Vector2(900, 150);
        RectTransform card = Need<RectTransform>(p + "/CardBackground");
        Stretch(card, 0, 0);
        Card(card, Paper, false);
        PlaceText(p + "/CardBackground/TitleText", -410, 39, 820, 32, 23, "Select the prescribed medicine", FontStyles.Bold);
        PlaceText(p + "/CardBackground/InstructionText", -410, -8, 820, 54, 22, "Compare the label with the prescription.", FontStyles.Normal, Secondary);
        // Retain the unreferenced old placeholder without displaying duplicate hover guidance.
        Need<TMP_Text>(p + "/CardBackground/HoveredMedicineText").enabled = false;
        p = Pharmacy + "HintCanvas";
        root = Need<RectTransform>(p);
        root.sizeDelta = new Vector2(900, 190);
        RectTransform background = Need<RectTransform>(p + "/HintBackground");
        Stretch(background, 0, 0);
        Card(background, Paper, false);
        ScrollText(Need<TMP_Text>(p + "/HintText"), root, "CW_Hint", -410, 65, 590, 130, 23);
        StyleButton(p + "/HintButton", 300, 0, 220, 68, "Show hint", false);
    }

    private static void BuildFeedback()
    {
        string p = Dispensing + "FeedbackStage/FeedbackCanvas";
        Vector3 pos = Find(Dispensing.TrimEnd('/')).position;
        pos.y = 2.20f;
        Vector3 station = Find("VRWorldRoot/NavigationPoint/DispensingPoint").position;
        RectTransform root = WorldCanvas(p, 1050, 660, pos, Quaternion.LookRotation(Vector3.ProjectOnPlane(pos - station, Vector3.up)));
        Card(root, Paper, true);
        Label(root, "CW_Label", "DISPENSING RESULT", -465, 268, 930, 30, 20, Blue);
        PlaceText(p + "/FeedbackTitleText", -465, 192, 930, 70, 42, null, FontStyles.Bold);
        Line(root, "CW_Rule", 0, 105, 930, 1);
        ScrollText(Need<TMP_Text>(p + "/FeedbackBodyText"), root, "CW_Feedback", -465, 72, 930, 220, 28);
        StyleButton(p + "/SummaryButton", 0, -242, 930, 76, "View case results", true);
        Find(p + "/FeedbackAIPanel").gameObject.SetActive(false);
    }


    private static void BuildSummary()
    {
        string p = Dispensing + "SummaryStage/SummaryCanvas";
        Vector3 pos = Find(Dispensing.TrimEnd('/')).position;
        pos.y = 2.38f;
        Vector3 station = Find("VRWorldRoot/NavigationPoint/DispensingPoint").position;
        RectTransform root = WorldCanvas(p, 1240, 800, pos, Quaternion.LookRotation(Vector3.ProjectOnPlane(pos - station, Vector3.up)));
        root.localScale = Vector3.one * 0.00165f;
        Card(root, Paper, true);
        TMP_Text title = PlaceText(p + "/SummaryTitle", -550, 326, 790, 62, 36, "Case results", FontStyles.Bold);
        TMP_Text score = Label(root, "CW_Score", "-- / 100", 320, 326, 230, 62, 36, Ink);
        score.alignment = TextAlignmentOptions.MidlineRight;
        Line(root, "CW_TopRule", 0, 267, 1100, 1);
        Label(root, "CW_ResultLabel", "Case details", -550, 221, 510, 42, 26, Ink, FontStyles.Bold);
        TMP_Text outcome = Label(root, "CW_Outcome", "Result recorded", -550, 162, 510, 52, 25, Ink);
        TMP_Text details = Need<TMP_Text>(p + "/SummaryText");
        ScrollText(details, root, "CW_OfficialDetails", -550, 113, 514, 340, 23);
        Line(root, "CW_ColumnRule", 0, 6, 1, 450);
        RectTransform ai = Need<RectTransform>(p + "/SummaryAIPanel");
        Position(ai, 300, 8, 500, 482);
        Image oldImage = ai.GetComponent<Image>(); if (oldImage != null) oldImage.enabled = false;
        PlaceText(p + "/SummaryAIPanel/SummaryAITitle", -222, 213, 444, 42, 26, "AI feedback", FontStyles.Bold);
        TMP_Text scope = Label(ai, "CW_Scope", "Based on this case", -222, 160, 444, 32, 20, Secondary);
        ScrollText(Need<TMP_Text>(p + "/SummaryAIPanel/AISummaryText"), ai, "CW_AISummary", -222, 107, 444, 272, 25);
        Label(ai, "CW_Disclaimer", "This feedback does not affect your score.", -222, -208, 444, 56, 19, Secondary);
        Line(root, "CW_BottomRule", 0, -278, 1100, 1);
        TMP_Text progress = Label(root, "CW_NavigationNote", "", -550, -333, 510, 46, 22, Secondary);
        StyleButton(p + "/NextCaseButton", 365, -333, 370, 66, "Next case", true);
        StyleButton(p + "/FinishButton", 365, -333, 370, 66, "Finish", true);
        Hide(root, "CW_Recorded", "CW_OutOf");
        ClinicalSummaryPresentation view = root.GetComponent<ClinicalSummaryPresentation>();
        if (view == null) view = root.gameObject.AddComponent<ClinicalSummaryPresentation>();
        Assign(view, "heading", title, "score", score, "outcome", outcome, "details", details, "aiScope", scope, "progress", progress);
    }


    private static void BuildHud()
    {
        RectTransform hud = Need<RectTransform>("HUDCanvas");
        CanvasScaler scaler = Need<CanvasScaler>("HUDCanvas");
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        hud.GetComponent<Canvas>().sortingOrder = 100;
        RectTransform guide = Child(hud, "CW_Header");
        Position(guide, 28, -28, 520, 116);
        guide.anchorMin = guide.anchorMax = guide.pivot = new Vector2(0,1);
        Card(guide, Paper, false);
        TMP_Text caseText = Need<TMP_Text>("HUDCanvas/CaseIndicator");
        TMP_Text stepText = Need<TMP_Text>("HUDCanvas/StepIndicator");
        RectTransform objective = Need<RectTransform>("HUDCanvas/ObjectiveGuide");
        caseText.transform.SetParent(guide, false); stepText.transform.SetParent(guide, false); objective.SetParent(guide, false);
        Position(caseText.rectTransform, 22, 90, 240, 24); caseText.rectTransform.anchorMin = caseText.rectTransform.anchorMax = Vector2.zero; caseText.rectTransform.pivot = new Vector2(0,0.5f);
        Typography(caseText, 18, Secondary);
        Position(stepText.rectTransform, 496, 90, 210, 24); stepText.rectTransform.anchorMin = stepText.rectTransform.anchorMax = Vector2.zero; stepText.rectTransform.pivot = new Vector2(1,0.5f);
        Typography(stepText, 18, Secondary); stepText.alignment = TextAlignmentOptions.MidlineRight;
        Position(objective, 260, 42, 476, 62); objective.anchorMin = objective.anchorMax = Vector2.zero;
        Image background = objective.GetComponent<Image>(); if (background != null) background.enabled = false;
        FindUnder(objective, "ObjectiveLabel").gameObject.SetActive(false);
        TMP_Text objectiveText = FindUnder(objective, "ObjectiveText").GetComponent<TMP_Text>();
        Stretch(objectiveText.rectTransform, 0, 0); Typography(objectiveText, 23, Ink);
        objectiveText.enableAutoSizing = true; objectiveText.fontSizeMin = 20; objectiveText.fontSizeMax = 23;
        Need<TMP_Text>("HUDCanvas/SystemStatus").enabled = false;
        Hide(guide, "CW_LeftDivider", "CW_RightDivider");
        CanvasGroup guidance = guide.GetComponent<CanvasGroup>(); if (guidance == null) guidance = guide.gameObject.AddComponent<CanvasGroup>();
        guidance.blocksRaycasts = false; guidance.interactable = false;
        ClinicalGuideVisibility visibility = guide.GetComponent<ClinicalGuideVisibility>();
        if (visibility == null) visibility = guide.gameObject.AddComponent<ClinicalGuideVisibility>();
        var view = new SerializedObject(visibility);
        view.FindProperty("group").objectReferenceValue = guidance;
        var controller = new SerializedObject(All<MultiCaseTrainingController>().Single());
        string[] panels = {"homePanel", "preparePanel", "scanPanel", "analyzingPanel", "resultPanel", "feedbackPanel", "summaryPanel"};
        var array = view.FindProperty("stationPanels"); array.arraySize = panels.Length;
        for (int i=0; i<panels.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = controller.FindProperty(panels[i]).objectReferenceValue;
        view.ApplyModifiedPropertiesWithoutUndo(); visibility.Refresh();
        RectTransform prompt = Need<RectTransform>("HUDCanvas/InteractionPrompt");
        Position(prompt, 0, 64, 720, 60); prompt.anchorMin = prompt.anchorMax = new Vector2(0.5f,0);
        var promptCanvas = prompt.GetComponent<Canvas>(); if (promptCanvas != null) promptCanvas.overrideSorting = false;
        Card(prompt, Paper, false);
        TMP_Text promptText = Need<TMP_Text>("HUDCanvas/InteractionPrompt/PromptText");
        Stretch(promptText.rectTransform, 20, 8); Typography(promptText, 24, Ink); promptText.alignment = TextAlignmentOptions.Center;
        TMP_Text reticle = Need<TMP_Text>("HUDCanvas/GazeReticle");
        Position(reticle.rectTransform, 0, 0, 16, 16); Typography(reticle, 17, new Color(1,1,1,0.5f)); reticle.alignment = TextAlignmentOptions.Center;
        TMP_Text hover = Need<TMP_Text>("HUDCanvas/MedicineHoverText");
        RectTransform tooltip = Child(hud, "CW_MedicineTooltip"); Position(tooltip, 0,-240, 330,88); Card(tooltip, Paper,false);
        hover.transform.SetParent(tooltip,false); Stretch(hover.rectTransform, 18, 10);
        Typography(hover, 22, Ink); hover.alignment = TextAlignmentOptions.MidlineLeft;
        CanvasGroup group = tooltip.GetComponent<CanvasGroup>(); if (group == null) group = tooltip.gameObject.AddComponent<CanvasGroup>();
        group.alpha=0; group.blocksRaycasts=false; group.interactable=false;
        ClinicalMedicineTooltip follow = tooltip.GetComponent<ClinicalMedicineTooltip>(); if (follow == null) follow = tooltip.gameObject.AddComponent<ClinicalMedicineTooltip>();
        Assign(follow, "controller", All<MultiCaseTrainingController>().Single(), "group", group, "hud", hud, "label", hover);
    }

    private static void StyleMarkersAndTray()
    {
        foreach (WorldMarkerVisual marker in All<WorldMarkerVisual>())
        {
            var serialized = new SerializedObject(marker);
            Transform label = serialized.FindProperty("labelRoot").objectReferenceValue as Transform;
            if (label == null) continue;
            Image background = label.GetComponent<Image>();
            if (background != null) { background.sprite = rounded; background.type = Image.Type.Sliced; background.color = Paper; background.raycastTarget = false; }
            foreach (TMP_Text text in label.GetComponentsInChildren<TMP_Text>(true))
            {
                Typography(text, Mathf.Clamp(text.fontSize, 24, 34), Ink, FontStyles.Bold);
                text.alignment = TextAlignmentOptions.Center;
            }
        }
        string p = "VRWorldRoot/NavigationPoint/PatientPrescriptionPoint/TrainingTray/PrescriptionCardCanvas";
        RectTransform root = Need<RectTransform>(p);
        foreach (Image image in root.GetComponentsInChildren<Image>(true))
        { image.color = Hex("EDF2F1"); image.raycastTarget = false; }
        foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            Typography(text, Mathf.Clamp(text.fontSize, 24, 36), Paper);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.enableAutoSizing = true; text.fontSizeMin = 18; text.fontSizeMax = 30;
            text.overflowMode = TextOverflowModes.Truncate;
        }
    }

    private static void CapturePreviews(string output, List<string> report)
    {
        Transform station = Find("VRWorldRoot/NavigationPoint/PatientPrescriptionPoint");
        Transform npc = Find("VRWorldRoot/PatientPrescriptionZone/PatientNPC");
        Vector3 forward = Vector3.ProjectOnPlane(npc.position - station.position, Vector3.up).normalized;
        Vector3 patientView = new Vector3(station.position.x, 1.95f, station.position.z) - forward * 0.7f;
        Transform legacy = Find("LegacyCanvas"); legacy.gameObject.SetActive(false);
        var first = AssetDatabase.LoadAssetAtPath<TrainingCaseDefinition>("Assets/_Project/Data/Cases/Case_Prescription_A.asset");
        var controller = new SerializedObject(All<MultiCaseTrainingController>().Single());
        var ai = new SerializedObject(All<JanTrainingAi>().Single());
        void State(string name, string objective, int step)
        {
            foreach (string f in new[] { "homePanel", "preparePanel", "scanPanel", "analyzingPanel", "resultPanel", "medicinePanel", "feedbackPanel", "summaryPanel" })
                ((GameObject)controller.FindProperty(f).objectReferenceValue).SetActive(f == name);
            ((GameObject)ai.FindProperty("patientAiPanel").objectReferenceValue).SetActive(false);
            ((GameObject)ai.FindProperty("summaryAiPanel").objectReferenceValue).SetActive(false);
            foreach (string f in new[] { "caseIndicatorText", "stepIndicatorText", "objectiveText" })
            {
                var text = (TMP_Text)controller.FindProperty(f).objectReferenceValue;
                text.text = f == "caseIndicatorText" ? "CASE 01 / 03" : f == "stepIndicatorText" ? $"STEP {step} / 5" : objective;
            }
            Find("HUDCanvas/InteractionPrompt").gameObject.SetActive(false);
            foreach (WorldMarkerVisual marker in All<WorldMarkerVisual>()) marker.gameObject.SetActive(false);
        }
        void View(Vector3 position, Vector3 target)
        {
            camera.transform.position = position;
            camera.transform.rotation = Quaternion.LookRotation(target - position);
            camera.fieldOfView = 60;
        }
        State("preparePanel", "Review the patient information", 1);
        ((TMP_Text)controller.FindProperty("caseCounterText").objectReferenceValue).text = "Case 1 of 3";
        ((TMP_Text)controller.FindProperty("caseTitleText").objectReferenceValue).text = first.caseTitle;
        ((TMP_Text)controller.FindProperty("instructionText").objectReferenceValue).text = first.preparationInstruction;
        ((GameObject)ai.FindProperty("patientAiPanel").objectReferenceValue).SetActive(true);
        ((TMP_Text)ai.FindProperty("patientReplyText").objectReferenceValue).text = "Ask the patient about their visit.";
        View(patientView, npc.position + Vector3.up * 1.82f);
        Capture(Path.Combine(output, "01-patient-conversation.png"));

        State("scanPanel", "Review and confirm the prescription", 2);
        ((TMP_Text)controller.FindProperty("prescriptionCheckText").objectReferenceValue).text = Prescription(first);
        Capture(Path.Combine(output, "02-prescription-check.png"));
        State("resultPanel", "Review the prescription result", 3);
        ((TMP_Text)controller.FindProperty("prescriptionDetailsText").objectReferenceValue).text = Prescription(first);
        ((Button)controller.FindProperty("continueToMedicineButton").objectReferenceValue).gameObject.SetActive(true);
        ((Button)controller.FindProperty("retryScanButton").objectReferenceValue).gameObject.SetActive(true);
        Capture(Path.Combine(output, "03-prescription-result.png"));

        State("summaryPanel", "Review your case results", 5);
        ((GameObject)ai.FindProperty("summaryAiPanel").objectReferenceValue).SetActive(true);
        ((Button)controller.FindProperty("nextCaseButton").objectReferenceValue).gameObject.SetActive(true);
        ((Button)controller.FindProperty("finishSessionButton").objectReferenceValue).gameObject.SetActive(false);
        var data = new CaseEvaluationData { caseId = "CASE_01", finalScore = 60, medicineMistakes = 1, prescriptionAttempts = 1, durationSeconds = 92 };
        var summary = All<EvaluationSummaryUI>().Single();
        summary.ShowCaseSummary(data, "Medicine B", false, 1, 3);
        // Preview fixture only. No score is recorded and no request is sent to Jan.
        ((TMP_Text)ai.FindProperty("summaryAiText").objectReferenceValue).text = "AI feedback unavailable. Your training results are still saved.";
        RectTransform summaryRoot = Need<RectTransform>(Dispensing + "SummaryStage/SummaryCanvas");
        Vector3 normal = summaryRoot.forward;
        View(summaryRoot.position - normal * 2.15f + Vector3.up * 0.05f, summaryRoot.position);
        Capture(Path.Combine(output, "04-case-summary-ai-unavailable.png"));
        ((TMP_Text)ai.FindProperty("summaryAiText").objectReferenceValue).text = "Generating AI feedback...";
        Capture(Path.Combine(output, "05-case-summary-loading.png"));

        ((TMP_Text)ai.FindProperty("summaryAiText").objectReferenceValue).text = string.Join(" ", Enumerable.Repeat("Long response layout check. Compare the medicine label with the prescription before placing it on the tray.", 12));
        Canvas.ForceUpdateCanvases();
        TMP_Text longText = (TMP_Text)ai.FindProperty("summaryAiText").objectReferenceValue;
        longText.ForceMeshUpdate(true);
        if (longText.rectTransform.rect.height < longText.preferredHeight - 2)
            throw new InvalidOperationException("Long AI response content does not expand.");
        if (longText.GetComponentInParent<ScrollRect>() == null) throw new InvalidOperationException("AI response cannot scroll.");
        Capture(Path.Combine(output, "06-case-summary-long-text.png"));
        report.Add("Long AI response: expanded, clipped to scroll viewport");
        var session = new EvaluationSessionData { traineeId = "Preview", completedCases = 3, finalScore = 73.3f,
            totalMistakes = 2, totalDurationSeconds = 283, weakestArea = "Medicine Selection", recommendation = "Compare the label with the prescription." };
        summary.ShowSessionSummary(session);
        ((TMP_Text)ai.FindProperty("summaryAiText").objectReferenceValue).text = "AI feedback unavailable. Your training results are still saved.";
        ((Button)controller.FindProperty("nextCaseButton").objectReferenceValue).gameObject.SetActive(false);
        ((Button)controller.FindProperty("finishSessionButton").objectReferenceValue).gameObject.SetActive(true);
        Capture(Path.Combine(output, "07-session-summary.png"));
        if (Mathf.Abs(session.finalScore - 73.3f) > 0.001f) throw new InvalidOperationException("UI changed raw session score.");
        report.Add("Session navigation: Finish; raw score 73.3 retained while display rounds");
        State("homePanel", "Start the training", 1);
        RectTransform home = Need<RectTransform>("VRWorldRoot/StageUIRoot/HomeUIAnchor/HomeStage/HomeCanvas");
        View(home.position - home.forward * 2.4f, home.position);
        Capture(Path.Combine(output, "08-home.png"));
        State("analyzingPanel", "Checking prescription...", 3);
        View(patientView, npc.position + Vector3.up * 1.82f);
        Capture(Path.Combine(output, "09-analyzing.png"));
        State("feedbackPanel", "Review the dispensing feedback", 5);
        ((TMP_Text)controller.FindProperty("feedbackTitleText").objectReferenceValue).text = "Incorrect selection";
        ((TMP_Text)controller.FindProperty("feedbackBodyText").objectReferenceValue).text = first.incorrectFeedback;
        RectTransform feedbackRoot = Need<RectTransform>(Dispensing + "FeedbackStage/FeedbackCanvas");
        View(feedbackRoot.position - feedbackRoot.forward * 2.25f, feedbackRoot.position);
        Capture(Path.Combine(output, "10-dispensing-feedback.png"));
        State("medicinePanel", "Select the prescribed medicine from the shelf", 4);
        Vector3 medicineCenter = Vector3.zero;
        var options = All<MedicineShelfOption>();
        foreach (MedicineShelfOption option in options) medicineCenter += option.transform.position;
        medicineCenter /= options.Length;
        Vector3 pharmacyStation = Find("VRWorldRoot/NavigationPoint/PharmacyPoint").position;
        Vector3 medicineForward = Vector3.ProjectOnPlane(medicineCenter - pharmacyStation, Vector3.up).normalized;
        View(new Vector3(pharmacyStation.x, 1.9f, pharmacyStation.z) - medicineForward * 0.9f,
            new Vector3(medicineCenter.x, 1.65f, medicineCenter.z));
        var tooltip = All<ClinicalMedicineTooltip>().Single();
        tooltip.GetComponent<CanvasGroup>().alpha = 1;
        ((RectTransform)tooltip.transform).anchoredPosition = new Vector2(400, -100);
        tooltip.GetComponentInChildren<TMP_Text>(true).text = "Medicine B\nLeft-click to select";
        ((TMP_Text)controller.FindProperty("hintText").objectReferenceValue).text = "";
        Capture(Path.Combine(output, "11-medicine-selection.png"));
        report.Add("Previews use temporary fixtures; not saved to the scene or evaluation logs");
    }

    private static void Capture(string path)
    {
        // Offscreen edit-mode rendering must wait for actual shaders rather than show
        // Unity's temporary async-compilation placeholders.
        bool previousAsync = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        RenderTexture target = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        RenderTexture oldTarget = camera.targetTexture;
        camera.targetTexture = target;
        foreach (ClinicalGuideVisibility guide in All<ClinicalGuideVisibility>()) guide.Refresh();
        Canvas.ForceUpdateCanvases();
        foreach (TMP_Text text in All<TMP_Text>()) if (text.gameObject.activeInHierarchy) text.ForceMeshUpdate(true);
        Canvas.ForceUpdateCanvases();
        foreach (ScrollRect scroll in All<ScrollRect>().Where(x => x.gameObject.activeInHierarchy))
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)scroll.transform);
            scroll.Rebuild(CanvasUpdate.PostLayout);
            scroll.verticalNormalizedPosition = 1;
            if (scroll.verticalScrollbar != null)
                scroll.verticalScrollbar.gameObject.SetActive(scroll.content.rect.height > scroll.viewport.rect.height + 1);
        }
        camera.Render();
        camera.Render();
        RenderTexture.active = target;
        Texture2D image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        camera.targetTexture = oldTarget; RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);
        ShaderUtil.allowAsyncCompilation = previousAsync;
    }

    private static string Prescription(TrainingCaseDefinition data)
    {
        PrescriptionData p = data.prescription;
        return $"Patient: {p.simulatedPatientId}\nDiagnosis: {p.diagnosis}\nPrescribed medicine: {p.medicineName}\nStrength: {p.strength}\nDosage form: {p.dosageForm}\nQuantity: {p.quantity}\nDirections: {p.directions}";
    }

    private static RectTransform WorldCanvas(string path, float width, float height, Vector3 position, Quaternion rotation)
    {
        RectTransform rect = Need<RectTransform>(path);
        rect.sizeDelta = new Vector2(width, height); rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one * 0.0015f; rect.SetPositionAndRotation(position, rotation);
        Canvas canvas = rect.GetComponent<Canvas>(); canvas.worldCamera = camera;
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 0;
        return rect;
    }

    private static TMP_Text PlaceText(string path, float x, float y, float w, float h, float size,
        string value = null, FontStyles style = FontStyles.Normal, Color? color = null)
    {
        TMP_Text text = Need<TMP_Text>(path);
        Typography(text, size, color ?? Ink, style);
        Position(text.rectTransform, x, y, w, h); text.rectTransform.pivot = new Vector2(0, 0.5f);
        if (value != null) text.text = value;
        return text;
    }

    private static TMP_Text Label(Transform parent, string name, string value, float x, float y,
        float w, float h, float size, Color color, FontStyles style = FontStyles.Normal)
    {
        RectTransform rect = Child(parent, name);
        TMP_Text text = rect.GetComponent<TMP_Text>(); if (text == null) text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        Position(rect, x, y, w, h); rect.pivot = new Vector2(0, 0.5f);
        Typography(text, size, color, style); text.text = value;
        return text;
    }

    private static void Typography(TMP_Text text, float size, Color color, FontStyles style = FontStyles.Normal)
    {
        text.font = font; text.fontStyle = style; text.fontSize = size; text.enableAutoSizing = false;
        text.color = color; text.alignment = TextAlignmentOptions.MidlineLeft;
        text.enableWordWrapping = true; text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false; text.characterSpacing = 0; text.lineSpacing = 9; text.margin = Vector4.zero;
    }


    private static void StyleButton(string path, float x, float y, float w, float h, string caption, bool primary)
    {
        Button button = Need<Button>(path);
        RectTransform rect = (RectTransform)button.transform; Position(rect,x,y,w,h);
        Card(rect, primary ? Blue : Paper, true);
        button.targetGraphic = button.GetComponent<Image>(); button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors; colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.91f,0.95f,1f); colors.selectedColor=Color.white;
        colors.pressedColor = new Color(0.76f,0.84f,0.94f); colors.disabledColor = new Color(0.67f,0.69f,0.72f,0.65f);
        colors.colorMultiplier=1; colors.fadeDuration=0.10f; button.colors=colors;
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        Typography(text, h<45 ? 20 : 26, primary ? Color.white : Ink);
        text.alignment=TextAlignmentOptions.Center; text.text=caption; Stretch(text.rectTransform,18,8);
        text.enableAutoSizing=true; text.fontSizeMin=20; text.fontSizeMax=26;
    }

    private static void ScrollText(TMP_Text text, Transform parent, string name, float x, float y, float w, float h, float size)
    {
        RectTransform scrollRoot = Child(parent, name);
        Position(scrollRoot, x, y - h / 2, w, h); scrollRoot.pivot = new Vector2(0, 0.5f);
        Image hit = scrollRoot.GetComponent<Image>(); if (hit == null) hit = scrollRoot.gameObject.AddComponent<Image>();
        hit.color = Color.clear; hit.raycastTarget = true;
        RectTransform viewport = Child(scrollRoot, "Viewport"); Stretch(viewport, 0, 0);
        if (viewport.GetComponent<RectMask2D>() == null) viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = Child(viewport, "Content");
        content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero; content.sizeDelta = new Vector2(-14, h);
        var layout = content.GetComponent<VerticalLayoutGroup>(); if (layout == null) layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        layout.padding = new RectOffset(0, 0, 0, 4); layout.spacing = 0;
        var fitter = content.GetComponent<ContentSizeFitter>(); if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        text.transform.SetParent(content, false); Typography(text, size, Ink);
        text.alignment = TextAlignmentOptions.TopLeft; text.overflowMode = TextOverflowModes.Overflow;
        text.rectTransform.localRotation = Quaternion.identity; text.rectTransform.localScale = Vector3.one;
        ScrollRect scroll = scrollRoot.GetComponent<ScrollRect>(); if (scroll == null) scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 32; scroll.inertia = true;
        RectTransform bar = Box(scrollRoot, "Scrollbar", Inset, w - 5, 0, 4, h);
        bar.anchorMin = new Vector2(0, 0.5f); bar.anchorMax = new Vector2(0, 0.5f);
        RectTransform handle = Box(bar, "Handle", Rule, 0, 0, 4, h);
        Stretch(handle, 0, 0);
        Scrollbar scrollbar = bar.GetComponent<Scrollbar>(); if (scrollbar == null) scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle; scrollbar.targetGraphic = handle.GetComponent<Image>(); scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = scrollbar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private static RectTransform Box(Transform parent, string name, Color color, float x, float y, float w, float h)
    { RectTransform rect = Child(parent, name); Position(rect, x, y, w, h); Card(rect, color, false); return rect; }

    private static void Line(Transform parent, string name, float x, float y, float w, float h)
    {
        RectTransform rect = Child(parent, name); Position(rect, x, y, w, h);
        Image image = rect.GetComponent<Image>(); if (image == null) image = rect.gameObject.AddComponent<Image>();
        image.sprite = null; image.color = Rule; image.raycastTarget = false;
    }

    private static void Card(RectTransform rect, Color color, bool hit)
    {
        Image image = rect.GetComponent<Image>(); if (image == null) image = rect.gameObject.AddComponent<Image>();
        image.enabled = true; image.sprite = rounded; image.type = Image.Type.Sliced; image.color = color; image.raycastTarget = hit;
        var outline = rect.GetComponent<Outline>(); if (outline == null) outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(Rule.r, Rule.g, Rule.b, 0.8f); outline.effectDistance = new Vector2(1, -1);
    }

    private static RectTransform Child(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null) return (RectTransform)child;
        var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
        go.transform.SetParent(parent, false); return (RectTransform)go.transform;
    }

    private static void Position(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition3D = new Vector3(x, y, 0); rect.sizeDelta = new Vector2(w, h);
        rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
    }

    private static void Stretch(RectTransform rect, float horizontal, float vertical)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(0.5f,0.5f);
        rect.offsetMin = new Vector2(horizontal, vertical); rect.offsetMax = new Vector2(-horizontal, -vertical);
        rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
        Vector3 p = rect.localPosition; p.z = 0; rect.localPosition = p;
    }

    private static void Assign(Object target, params object[] pairs)
    {
        var serialized = new SerializedObject(target);
        for (int i = 0; i < pairs.Length; i += 2)
            serialized.FindProperty((string)pairs[i]).objectReferenceValue = (Object)pairs[i + 1];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Sprite MakeRoundedSprite()
    {
        const string path = "Assets/_Project/Sprites/UI/ClinicalRounded.png";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
        {
            Vector2 q = new Vector2(Mathf.Max(Mathf.Abs(x - 31.5f) - 16, 0), Mathf.Max(Mathf.Abs(y - 31.5f) - 16, 0));
            float alpha = Mathf.Clamp01(16 - q.magnitude);
            texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
        }
        texture.Apply(); File.WriteAllBytes(path, texture.EncodeToPNG()); Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
        importer.spriteBorder = new Vector4(20, 20, 20, 20); importer.spritePixelsPerUnit = 100;
        importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Dictionary<string, string> ButtonEvents()
    {
        var result = new Dictionary<string,string>();
        foreach (Button button in All<Button>())
        {
            var items = new List<string>();
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            {
                Object target = button.onClick.GetPersistentTarget(i);
                items.Add((target == null ? "null" : GlobalObjectId.GetGlobalObjectIdSlow(target).ToString()) + ":" + button.onClick.GetPersistentMethodName(i));
            }
            result[FullPath(button.transform)] = string.Join("|", items);
        }
        return result;
    }

    private static T[] All<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<T>(true)).ToArray();
    private static Transform Find(string path)
    {
        string[] pieces = path.Split(new[] {'/'}, 2);
        GameObject root = SceneManager.GetActiveScene().GetRootGameObjects().SingleOrDefault(x => x.name == pieces[0]);
        if (root == null) throw new InvalidOperationException("Missing scene root: " + path);
        Transform found = pieces.Length == 1 ? root.transform : root.transform.Find(pieces[1]);
        // UI labels may already have been placed inside a scroll viewport/header on a prior run.
        if (found == null)
        {
            int slash = path.LastIndexOf('/');
            if (slash > 0)
            {
                string parentPath = path.Substring(0, slash);
                Transform scope = null;
                try { scope = Find(parentPath); } catch (InvalidOperationException) { }
                if (scope != null)
                {
                    var matches = scope.GetComponentsInChildren<Transform>(true).Where(x => x.name == path.Substring(slash + 1)).ToArray();
                    if (matches.Length == 1) found = matches[0];
                }
            }
        }
        if (found == null) throw new InvalidOperationException("Missing scene object: " + path);
        return found;
    }
    private static Transform FindUnder(Transform root, string name) => root.Find(name) ?? throw new InvalidOperationException("Missing child: " + name);
    private static T Need<T>(string path) where T : Component => Find(path).GetComponent<T>() ?? throw new InvalidOperationException("Missing " + typeof(T).Name + ": " + path);
    private static string FullPath(Transform transform) => transform.parent == null ? transform.name : FullPath(transform.parent) + "/" + transform.name;
    private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out Color color); return color; }

    private static void Hide(Transform parent, params string[] names)
    {
        foreach (string name in names)
        {
            Transform child=parent.Find(name);
            if (child != null) child.gameObject.SetActive(false);
        }
    }

    private static void RefinePanels()
    {
        Hide(Find(Patient+"ScanStage/ScanCanvas"), "CW_Label");
        Hide(Find(Patient+"AnalyzingStage/AnalyzingCanvas"), "CW_Label");
        Hide(Find(Dispensing+"FeedbackStage/FeedbackCanvas"), "CW_Label");
        Hide(Find(Patient+"PatientDialogueCanvas/PatientAIPanel"), "CW_Subtitle");
        foreach (string path in new[] {Patient+"PatientStage/PatientCanvas/CW_Title", Patient+"PatientDialogueCanvas/PatientAIPanel/PatientAITitle"})
            Need<TMP_Text>(path).fontSize=30;
        // Avoid persistent placeholder copy while keeping the AI script's toggle intact.
        Need<TMP_InputField>(Patient+"PatientDialogueCanvas/PatientAIPanel/QuestionInput").text="";
        // Give world panels the thin edge of a physical board. No colliders or interaction changes.
        const string materialPath="Assets/_Project/Materials/UI/TrainingBoardEdge.mat";
        Material edge = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (edge == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(materialPath));
            edge=new Material(Shader.Find("Unlit/Color")); edge.color=Hex("C5CDD5");
            AssetDatabase.CreateAsset(edge,materialPath);
        }
        foreach (Canvas canvas in All<Canvas>().Where(x=>x.renderMode==RenderMode.WorldSpace && x.GetComponent<Image>() != null &&
            (FullPath(x.transform).Contains("StageUIRoot") && !FullPath(x.transform).Contains("MedicineStage"))))
        {
            Image face = canvas.GetComponent<Image>();
            if (!face.enabled) continue;
            RectTransform rect=(RectTransform)canvas.transform;
            Transform backing=canvas.transform.Find("VR_BoardEdge");
            if (backing == null)
            {
                GameObject board=GameObject.CreatePrimitive(PrimitiveType.Cube); board.name="VR_BoardEdge"; board.layer=5;
                Object.DestroyImmediate(board.GetComponent<Collider>());
                board.transform.SetParent(canvas.transform,false); backing=board.transform;
            }
            backing.localPosition=new Vector3(0,0,7);
            backing.localRotation=Quaternion.identity;
            backing.localScale=new Vector3(rect.sizeDelta.x+5,rect.sizeDelta.y+5,10);
            Renderer renderer=backing.GetComponent<Renderer>(); renderer.sharedMaterial=edge;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows=false;
            backing.gameObject.SetActive(false); // Flat rounded panels must not expose square backing corners.
        }
        var review = new SerializedObject(All<MultiCaseTrainingController>().Single());
        review.FindProperty("neutralScanStatusColor").colorValue=Secondary;
        review.FindProperty("correctScanStatusColor").colorValue=Hex("26714C");
        review.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureProject()
    {
        if (!string.Equals(Path.GetFullPath(Path.Combine(Application.dataPath, "..")).TrimEnd('\\','/'), ProjectPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Installer is restricted to " + ProjectPath);
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before applying the layout.");
    }
}
