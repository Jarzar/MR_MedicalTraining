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
using Object=UnityEngine.Object;

public static class ClinicalTrainingWorkspaceEditor
{
    private const string Target="Assets/Scenes/13_VRDesktopUI 2.unity";
    private const string Output=@"C:\Users\ezarl\Documents\Codex\2026-11-29\baca-checkpoint-ini-dan-inspeksi-proyekku-2\outputs\GameplayRevision";
    private static T Ref<T>(SerializedObject s,string name) where T:Object => (T)s.FindProperty(name).objectReferenceValue;
    private static Transform Find(string path)=>SceneManager.GetActiveScene().GetRootGameObjects().Select(x=>x.transform).SelectMany(x=>x.GetComponentsInChildren<Transform>(true)).Single(x=>PathOf(x)==path);
    private static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
    private static Dictionary<int,string> Events()=>Object.FindObjectsOfType<Button>(true).ToDictionary(b=>b.GetInstanceID(),b=>EditorJsonUtility.ToJson(b));

    [MenuItem("Tools/VR Training UI/Install gameplay revision in scene 13 %#F2")]
    public static void Install()
    {
        if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=Target)throw new Exception("Open scene 13 in Edit Mode.");
        if(!string.Equals(Path.GetFullPath(Application.dataPath+"/.."),@"E:\Unity\MR_MedicalTraining",StringComparison.OrdinalIgnoreCase))throw new Exception("Wrong project.");
        var existing=Object.FindObjectOfType<ClinicalTrainingWorkspace>(true);
        if(existing!=null){if(existing.questions!=null){
            existing.bubble.position=existing.patient.position+existing.information.transform.right*.55f+Vector3.up*2.65f-existing.information.transform.forward*.9f;existing.bubble.localScale=Vector3.one*.002f;
            var medicine=Ref<GameObject>(new SerializedObject(existing.training),"medicinePanel");
            existing.medicineUi=medicine.GetComponent<CanvasGroup>();if(existing.medicineUi==null)existing.medicineUi=medicine.AddComponent<CanvasGroup>();
            FixCard(existing);existing.Refresh();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());Debug.Log("GAMEPLAY_PLACEMENT_UPDATED");return;
        }EditorSceneManager.OpenScene(Target,OpenSceneMode.Single);}
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        Directory.CreateDirectory("Backup");File.Copy(Target,"Backup/GameplayRevision_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".unity");
        var controller=Object.FindObjectOfType<MultiCaseTrainingController>(true);var cs=new SerializedObject(controller);
        var jan=Object.FindObjectOfType<JanTrainingAi>(true);var js=new SerializedObject(jan);
        var buttons=Object.FindObjectsOfType<Button>(true).ToDictionary(b=>b.GetInstanceID(),b=>Enumerable.Range(0,b.onClick.GetPersistentEventCount()).Select(i=>b.onClick.GetPersistentTarget(i).GetInstanceID()+":"+b.onClick.GetPersistentMethodName(i)).ToArray());
        var w=controller.gameObject.AddComponent<ClinicalTrainingWorkspace>();w.training=controller;w.jan=jan;
        w.viewCamera=Find("DesktopPlayer/DesktopCamera").GetComponent<Camera>();
        w.patient=Find("VRWorldRoot/PatientPrescriptionZone/PatientNPC");
        w.patientAnchor=Find("VRWorldRoot/StageUIRoot/PatientPrescriptionUIAnchor");
        Canvas Take(string field) {Canvas c=Ref<GameObject>(cs,field).GetComponentInChildren<Canvas>(true);c.transform.SetParent(w.patientAnchor,true);return c;}
        w.information=Take("preparePanel");w.scan=Take("scanPanel");w.analyzing=Take("analyzingPanel");w.result=Take("resultPanel");
        foreach(var c in new[]{w.scan,w.analyzing,w.result})c.transform.position=w.information.transform.position;
        w.oldDialogue=Find("VRWorldRoot/StageUIRoot/PatientPrescriptionUIAnchor/PatientDialogueCanvas").gameObject;
        w.originalOpenPrescription=w.information.transform.Find("ContinueButton").GetComponent<Button>();
        w.oldHud=Find("HUDCanvas/CW_Header").gameObject;w.oldPrompt=Find("HUDCanvas/InteractionPrompt").gameObject;
        foreach(var go in new[]{w.oldHud,w.oldPrompt}) {var group=go.GetComponent<CanvasGroup>();if(group==null)group=go.AddComponent<CanvasGroup>();group.alpha=0;group.blocksRaycasts=false;group.interactable=false;}
        var visibility=w.oldHud.GetComponent<ClinicalGuideVisibility>();if(visibility!=null)visibility.enabled=false;
        w.sourceCase=Ref<TMP_Text>(cs,"caseIndicatorText");w.sourceStep=Ref<TMP_Text>(cs,"stepIndicatorText");w.sourceObjective=Ref<TMP_Text>(cs,"objectiveText");
        w.sourcePrompt=w.oldPrompt.GetComponentInChildren<TMP_Text>(true);
        w.otherPanels=new[]{"homePanel","feedbackPanel","summaryPanel"}.Select(f=>Ref<GameObject>(cs,f)).ToArray();
        w.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        w.rounded=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Sprites/UI/ClinicalRounded.png");
        var medicineStage=Ref<GameObject>(cs,"medicinePanel");w.medicineUi=medicineStage.GetComponent<CanvasGroup>();if(w.medicineUi==null)w.medicineUi=medicineStage.AddComponent<CanvasGroup>();
        w.BuildLayout();
        foreach(var c in new[]{w.information,w.scan,w.analyzing,w.result})c.gameObject.SetActive(false);
        w.oldDialogue.SetActive(false);
        var carry=Ref<TrayCarryController>(cs,"trayCarryController");carry.keepLevelWhileCarrying=true;carry.carryBody=Find("DesktopPlayer");
        carry.levelCarryOffset=new Vector3(.20f,-.76f,.78f);
        var card=Ref<GameObject>(cs,"trayPrescriptionCardCanvas").GetComponent<RectTransform>();
        card.localPosition=new Vector3(-.13f,.035f,.10f);card.localRotation=Quaternion.Euler(90,0,0);card.localScale=Vector3.one*.00035f;
        foreach(TMP_Text text in card.GetComponentsInChildren<TMP_Text>(true)){text.color=new Color32(38,50,61,255);text.richText=false;}
        FixCard(w);
        Object.FindObjectOfType<DesktopMedicineMouseInteractor>(true).workspace=w;
        w.patientAnchor.GetComponent<StationPanelFacing>().RefreshCanvasList();
        foreach(Button b in Object.FindObjectsOfType<Button>(true))if(buttons.TryGetValue(b.GetInstanceID(),out var original))
            if(!original.SequenceEqual(Enumerable.Range(0,b.onClick.GetPersistentEventCount()).Select(i=>b.onClick.GetPersistentTarget(i).GetInstanceID()+":"+b.onClick.GetPersistentMethodName(i))))throw new Exception("Persistent events changed: "+b.name);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("GAMEPLAY_REVISION_INSTALLED: scene13; original persistent button listeners preserved; patient facts unchanged.");
    }

    private static void FixCard(ClinicalTrainingWorkspace w)
    {
        var cs=new SerializedObject(w.training);
        var card=Ref<GameObject>(cs,"trayPrescriptionCardCanvas").GetComponent<RectTransform>();
        card.anchoredPosition3D=new Vector3(-.13f,.045f,.1f);card.localRotation=Quaternion.Euler(90,0,0);card.localScale=Vector3.one*.00035f;
        var background=(RectTransform)card.GetChild(0);background.anchorMin=Vector2.zero;background.anchorMax=Vector2.one;
        background.offsetMin=background.offsetMax=Vector2.zero;background.anchoredPosition3D=Vector3.zero;
        foreach(var r in background.GetComponentsInChildren<RectTransform>(true)){var v=r.localPosition;v.z=0;r.localPosition=v;}
    }
    [MenuItem("Tools/VR Training UI/Check physical prescription card %#F8")]
    public static void CheckTray()
    {
        if(!EditorApplication.isPlaying)throw new Exception("Enter Play Mode.");
        var w=Object.FindObjectOfType<ClinicalTrainingWorkspace>();w.StartCoroutine(CheckTrayRoutine(w));
    }
    private static System.Collections.IEnumerator CheckTrayRoutine(ClinicalTrainingWorkspace w)
    {
        w.training.StartSession();var station=Find("VRWorldRoot/NavigationPoint/PatientPrescriptionPoint");
        var forward=Vector3.ProjectOnPlane(w.patient.position-station.position,Vector3.up).normalized;
        var player=w.viewCamera.transform.parent;player.position=new Vector3(station.position.x,0,station.position.z)-forward*.7f;player.rotation=Quaternion.LookRotation(forward);
        w.viewCamera.transform.localPosition=new Vector3(0,1.95f,0);w.viewCamera.transform.localRotation=Quaternion.Euler(32,0,0);
        w.training.ContinueToMedicine();yield return null;w.Refresh();Capture(w,"06-physical-card-final");
        Debug.Log("PHYSICAL_CARD_CHECK_OK");
    }

    private static System.Collections.IEnumerator CheckJanFixture(ClinicalTrainingWorkspace w)
    {
        var js=new SerializedObject(w.jan);string original=js.FindProperty("bridgeUrl").stringValue;
        string caseId=w.training.ActiveCaseId;
        try
        {
            js.FindProperty("bridgeUrl").stringValue="http://127.0.0.1:5017";js.ApplyModifiedPropertiesWithoutUndo();
            Assert(w.Ask("Pagination fixture"),"Fixture question not sent");
            Assert(!w.Ask("Duplicate question"),"Busy state allowed another question");
            w.ShowInformation();
            float end=Time.unscaledTime+8;
            while(w.jan.IsPatientBusy&&Time.unscaledTime<end)yield return null;
            Assert(!w.bubble.gameObject.activeSelf,"Hidden reply reopened bubble");
            w.OpenConversation();w.Refresh();w.bubbleText.ForceMeshUpdate();
            Assert(w.jan.LastPatientReply.StartsWith("Fixture response"),"Fixture request failed");
            Assert(w.bubbleText.textInfo.pageCount>1,"Long Jan reply did not paginate");
            string allText=w.bubbleText.text;w.bubbleNext.onClick.Invoke();
            Assert(w.bubbleText.pageToDisplay==2&&w.bubbleText.text==allText,"Reply paging changed text");
            w.bubblePrevious.onClick.Invoke();
            Assert(w.bubbleText.pageToDisplay==1,"Reply previous page failed");
            w.ShowInformation();w.OpenConversation();Assert(w.bubbleText.text==allText,"Back lost reply history");
            Assert(w.jan.AskPatient("Delayed fixture"),"Delayed fixture did not start");
            w.jan.ResetPanels();w.Refresh();w.jan.OpenPatientChat(caseId);
            yield return new WaitForSecondsRealtime(2);
            Assert(w.jan.LastPatientReply!="DELAYED_FIXTURE_SHOULD_BE_IGNORED","Late reply leaked after reset");
            File.WriteAllText(Path.Combine(Output,"jan-fixture-validation.txt"),"PASS: JSON request contains existing case/facts; duplicate requests blocked; reply retained while panel hidden; long reply paging preserves text; Back retains history; delayed reply ignored after reset. Local fixture only, not a real Jan model response.");
        }
        finally
        {
            js.Update();js.FindProperty("bridgeUrl").stringValue=original;js.ApplyModifiedPropertiesWithoutUndo();
        }
        w.ShowInformation();w.OpenConversation();
    }

    private static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
    private static void Capture(ClinicalTrainingWorkspace w,string name)
    {
        Directory.CreateDirectory(Output);Camera c=w.viewCamera;var old=c.targetTexture;var active=RenderTexture.active;
        var hud=w.overlay.GetComponent<Canvas>();var mode=hud.renderMode;hud.renderMode=RenderMode.ScreenSpaceCamera;hud.worldCamera=c;hud.planeDistance=.5f;
        var rt=RenderTexture.GetTemporary(1920,1080,24);c.targetTexture=rt;Canvas.ForceUpdateCanvases();
        foreach(var text in Object.FindObjectsOfType<TMP_Text>())text.ForceMeshUpdate();c.Render();RenderTexture.active=rt;
        var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
        Object.DestroyImmediate(image);c.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);hud.renderMode=mode;
    }
    [MenuItem("Tools/VR Training UI/Check gameplay revision in Play Mode %#F1")]
    public static void Check()
    {
        if(!EditorApplication.isPlaying)throw new Exception("Enter Play Mode.");
        var w=Object.FindObjectOfType<ClinicalTrainingWorkspace>(true);w.StartCoroutine(CheckRoutine(w));
    }
    private static System.Collections.IEnumerator CheckRoutine(ClinicalTrainingWorkspace w)
    {
        var t=w.training;
        t.StartSession();w.Refresh();Assert(w.progress.gameObject.activeSelf,"Navigation progress missing");
        var station=Find("VRWorldRoot/NavigationPoint/PatientPrescriptionPoint");
        Vector3 forward=Vector3.ProjectOnPlane(w.patient.position-station.position,Vector3.up).normalized;
        var player=w.viewCamera.transform.parent;
        player.position=new Vector3(station.position.x,0,station.position.z)-forward*.7f;
        player.rotation=Quaternion.LookRotation(forward);
        w.viewCamera.transform.localPosition=new Vector3(0,1.95f,0);
        w.viewCamera.transform.rotation=Quaternion.LookRotation(w.patient.position+Vector3.up*1.65f-w.viewCamera.transform.position);
        t.TryOpenPatientPrescriptionStation();w.Refresh();
        Assert(w.information.gameObject.activeSelf&&!w.questions.gameObject.activeSelf&&!w.progress.gameObject.activeSelf,"Information isolation failed");Capture(w,"01-information");
        w.OpenConversation();Assert(w.questions.gameObject.activeSelf&&!w.information.gameObject.activeSelf,"Conversation isolation failed");Capture(w,"02-conversation-ready");
        Assert(w.Ask("What brings you here?"),"Question was not sent");
        float replyUntil=Time.unscaledTime+45;
        while(w.jan.IsPatientBusy&&Time.unscaledTime<replyUntil)yield return null;
        w.Refresh();Assert(!w.jan.IsPatientBusy&&w.questionButtons.All(b=>b.interactable),"Question controls did not recover");
        File.WriteAllText(Path.Combine(Output,"jan-live-result.txt"),w.jan.LastPatientReply);
        Capture(w,"02b-conversation-response");
        yield return CheckJanFixture(w);
        // Long-response fixture tests pagination only; no request, score or medical facts changed.
        string longReply=string.Join(" ",Enumerable.Repeat("This is a layout test for a long patient response, preserving all text across pages.",35));
        w.bubbleText.text=longReply;w.bubbleText.ForceMeshUpdate();Assert(w.bubbleText.textInfo.pageCount>1,"Long answers did not paginate");
        w.bubbleText.text="Choose a question to ask the patient.";
        w.ShowInformation();Assert(w.information.gameObject.activeSelf&&!w.bubble.gameObject.activeSelf,"Back failed");
        w.OpenPrescription();Assert(t.CurrentState==MultiCaseTrainingController.AppState.Scan&&w.scan.gameObject.activeSelf,"Prescription flow failed");Capture(w,"03-prescription");
        w.ShowInformation();w.OpenPrescription();Assert(t.CurrentState==MultiCaseTrainingController.AppState.Scan,"Back changed workflow state");
        t.ConfirmPrescriptionReview();
        float until=Time.unscaledTime+8;
        while(t.CurrentState!=MultiCaseTrainingController.AppState.Result&&Time.unscaledTime<until)yield return null;
        Assert(t.CurrentState==MultiCaseTrainingController.AppState.Result,"Prescription review did not reach result");
        w.Refresh();Capture(w,"03b-prescription-result");
        // Continue-to-medicine uses the existing method, then selection is still gated by the original pharmacy station.
        t.ContinueToMedicine();w.Refresh();
        Assert(!t.CanSelectMedicineFromShelf(),"Shelf selection was unlocked before entering the station");
        var cs=new SerializedObject(t);var carry=Ref<TrayCarryController>(cs,"trayCarryController");
        typeof(TrayCarryController).GetMethod("LateUpdate",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(carry,null);
        var tray=Ref<Transform>(new SerializedObject(carry),"trayRoot");
        Assert(Vector3.Dot(tray.up,Vector3.up)>.99f,"Tray is not level");
        typeof(TrayCarryController).GetMethod("LateUpdate",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(carry,null);
        Capture(w,"04-carrying-tray");
        var look=w.viewCamera.transform.localRotation;w.viewCamera.transform.localRotation=Quaternion.Euler(32,0,0);yield return null;w.Refresh();Capture(w,"04b-tray-look-down");w.viewCamera.transform.localRotation=look;
        typeof(TrayCarryController).GetMethod("LateUpdate",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(carry,null);
        File.WriteAllText(Path.Combine(Output,"tray-diagnostics.txt"),"Tray position "+tray.position+" scale "+tray.lossyScale+" up "+tray.up+"\nBubble scale "+w.bubble.lossyScale);
        w.OpenCarriedPrescription();Assert(w.IsReadingPrescription&&!w.progress.gameObject.activeSelf,"Reader did not hide HUD");Capture(w,"05-read-carried-prescription");
        w.ClosePrescription();Assert(!w.IsReadingPrescription&&t.CurrentState==MultiCaseTrainingController.AppState.Medicine,"Closing reader changed stage");
        t.TryOpenPharmacyStation();Assert(t.CanSelectMedicineFromShelf(),"Original pharmacy interaction no longer unlocks selection");
        var library=Ref<TrainingCaseLibrary>(new SerializedObject(t),"caseLibrary");
        var option=Object.FindObjectsOfType<MedicineShelfOption>().First(o=>o.ChoiceIndex==library.GetCase(0).correctChoiceIndex);
        Assert(t.TrySelectMedicineFromShelf(option)&&t.CanDispenseTray(),"Shelf selection or dispensing gate failed");
        Assert(t.TryDispenseTray()&&!carry.IsCarrying&&t.CurrentState==MultiCaseTrainingController.AppState.Feedback,"Tray delivery failed");
        w.Refresh();Assert(!w.readerAccess.gameObject.activeSelf,"Reader access remained after delivery");
        t.ShowSummary();int oldVersion=w.jan.PatientConversationVersion;t.NextCase();w.Refresh();
        Assert(w.jan.PatientConversationVersion>oldVersion&&!w.bubble.gameObject.activeSelf&&!carry.IsCarrying,"Next case did not reset presentation");
        File.WriteAllText(Path.Combine(Output,"validation.txt"),"PASS: navigation HUD, panel isolation, Back without stage reset, long reply pagination, original prescription event, level tray, reader open/close, pharmacy selection gating, actual medicine selection, tray delivery, summary and next-case reset.\nJan transport unchanged; live response and error/late-response tests run separately.\n");
        Debug.Log("GAMEPLAY_REVISION_CHECK_OK");
    }
}
