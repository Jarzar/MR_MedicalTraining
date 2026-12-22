using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(1200)]
public sealed class ClinicalTrainingWorkspace : MonoBehaviour
{
    public MultiCaseTrainingController training;
    public JanTrainingAi jan;
    public Camera viewCamera;
    public Transform patient;
    public Transform patientAnchor;
    public Canvas information, scan, analyzing, result;
    public GameObject oldDialogue;
    public Button originalOpenPrescription;
    public GameObject oldHud, oldPrompt;
    public TMP_Text sourceCase, sourceStep, sourceObjective, sourcePrompt;
    public GameObject[] otherPanels;
    public CanvasGroup medicineUi;
    public TMP_FontAsset font;
    public Sprite rounded;
    public RectTransform questions, bubble, reader, overlay;
    public Button talkButton, openButton;
    public TMP_Text bubbleText, bubbleCaption, readerText, progressText, hintText, promptText;
    public RectTransform progress, hint, prompt, readerAccess;
    public Button[] questionButtons;
    public Button bubblePrevious, bubbleNext;
    public TMP_Text[] stageCaptions;
    private string objective = "";
    private int page = 1, version = -1;
    private float nextBubblePage;
    private PatientVoiceOutput patientVoice;
    private float hintUntil;
    private bool chatting, informationBack, reading, bound;
    private MultiCaseTrainingController.AppState previousState;
    private readonly Color ink = new Color32(38,50,61,255);
    private readonly Color blue = new Color32(40,111,175,255);
    private readonly Color paper = new Color32(248,249,251,255);
    private readonly Color dark = new Color32(38,47,59,255);
    public bool IsReadingPrescription => reading;
    public bool IsChatting => chatting;

    private void Start()
    {
        if (questions == null) BuildLayout();
        if (GetComponent<PatientSpeechInput>() == null) gameObject.AddComponent<PatientSpeechInput>();
        patientVoice = FindObjectOfType<PatientVoiceOutput>();
        Bind();
        Refresh();
    }

    private void Bind()
    {
        if (bound) return;
        bound = true;
        talkButton.onClick.AddListener(OpenConversation);
        openButton.onClick.AddListener(OpenPrescription);
        ButtonAt(questions,"Back").onClick.AddListener(ShowInformation);
        ButtonAt(questions,"OpenPrescription").onClick.AddListener(OpenPrescription);
        string[] choices = {"What brings you here?", "Do you have any allergies?", "Are you taking any other medicines?", "What instructions were you given?"};
        for (int i=0;i<questionButtons.Length;i++)
        {
            string question = choices[i];
            questionButtons[i].onClick.AddListener(()=>Ask(question));
        }
        if (bubblePrevious != null) bubblePrevious.gameObject.SetActive(false);
        if (bubbleNext != null) bubbleNext.gameObject.SetActive(false);
        foreach (Canvas c in new[]{scan,result}) ButtonAt(c.transform,"WorkspaceBack").onClick.AddListener(ShowInformation);
        ButtonAt(reader,"Close").onClick.AddListener(ClosePrescription);
        ButtonAt(overlay,"ViewPrescription").onClick.AddListener(OpenCarriedPrescription);
        ButtonAt(overlay,"Help").onClick.AddListener(ShowHelp);
        jan.PatientReplyChanged += ReceiveReply;
    }
    private void OnDestroy() { if(jan!=null) jan.PatientReplyChanged-=ReceiveReply; }
    public void OpenConversation()
    {
        if(!IsPatientStage()) return;
        chatting=true; informationBack=false;

        Refresh();
    }
    public void ShowInformation() { chatting=false;jan.CancelPatientTurn();informationBack=true;Refresh(); }
    public void OpenPrescription()
    {
        chatting=false;jan.CancelPatientTurn();informationBack=false;
        if(training.CurrentState==MultiCaseTrainingController.AppState.Prepare) originalOpenPrescription.onClick.Invoke();
        Refresh();
    }
    public bool Ask(string question)
    {
        if(!chatting || jan.IsPatientBusy) return false;
        return jan.AskPatient(question);
    }
    private void ReceiveReply(string text,bool busy)
    {
        SetBubble(busy ? "" : text);
    }
    private void SetBubble(string text)
    {
        if (bubbleText == null) return;
        bubbleText.text=text ?? ""; page=1; bubbleText.pageToDisplay=1;
        nextBubblePage=Time.unscaledTime+4;
        bubble.gameObject.SetActive(IsPatientStage() && chatting && !string.IsNullOrWhiteSpace(bubbleText.text));
        UpdateBubbleControls();
    }
    private void UpdateBubbleControls()
    {
        if (bubbleText == null || bubble == null) return;
        if (bubblePrevious != null) bubblePrevious.gameObject.SetActive(false);
        if (bubbleNext != null) bubbleNext.gameObject.SetActive(false);
        bubbleCaption.text="Patient";
        float contentHeight=Mathf.Clamp(bubbleText.GetPreferredValues(bubbleText.text,440,Mathf.Infinity).y+8,64,280);
        bubble.sizeDelta=new Vector2(510,contentHeight+98);
        bubbleCaption.rectTransform.anchoredPosition=new Vector2(-220,contentHeight/2+15);
        bubbleText.rectTransform.anchoredPosition=new Vector2(-220,-18);
        bubbleText.rectTransform.sizeDelta=new Vector2(440,contentHeight);
        bubbleText.overflowMode=TextOverflowModes.Page;
        bubbleText.ForceMeshUpdate(true);
        int pages=Mathf.Max(1,bubbleText.textInfo.pageCount);
        if (pages>1 && patientVoice!=null && patientVoice.IsPlaying)
            page=Mathf.Clamp(1+Mathf.FloorToInt(patientVoice.PlaybackProgress*pages),1,pages);
        else if (PatientVoiceOutput.VoiceBusy) nextBubblePage=Time.unscaledTime+4;
        else if (Time.unscaledTime>=nextBubblePage)
        { page=Mathf.Min(pages,page+1); nextBubblePage=Time.unscaledTime+4; }
        bubbleText.pageToDisplay=page;
    }
    public void OpenCarriedPrescription()
    {
        if(training.CurrentState!=MultiCaseTrainingController.AppState.Medicine)return;
        reading=true;readerText.text=training.CurrentPrescription;
        reader.gameObject.SetActive(true);
        reader.position=viewCamera.transform.position+viewCamera.transform.forward*1.15f;
        reader.rotation=viewCamera.transform.rotation;
        reader.GetComponentInChildren<ScrollRect>(true).verticalNormalizedPosition=1;
        Refresh();
    }
    public void ClosePrescription() { reading=false;reader.gameObject.SetActive(false);Refresh(); }
    public void ShowHelp() { hintUntil=Time.unscaledTime+6; }
    private void Update()
    {
        if (PatientSpeechInput.IsEditingTranscript) return;
        if(Input.GetKeyDown(KeyCode.H))ShowHelp();
        if(Input.GetKeyDown(KeyCode.R)) {if(reading)ClosePrescription();else OpenCarriedPrescription();}
        if(reading&&Input.GetKeyDown(KeyCode.Escape))ClosePrescription();
    }
    private void LateUpdate() => Refresh();
    private bool IsPatientStage()
    {
        var state=training.CurrentState;
        return training.IsStagePanelVisible&&(state==MultiCaseTrainingController.AppState.Prepare||state==MultiCaseTrainingController.AppState.Scan||state==MultiCaseTrainingController.AppState.Result);
    }
    public void Refresh()
    {
        if(questions==null)return;
        var state=training.CurrentState;
        if(version!=jan.PatientConversationVersion)
        {
            version=jan.PatientConversationVersion;page=1;chatting=false;informationBack=false;
            SetBubble("");
        }
        if(state!=previousState) {chatting=false;informationBack=false;previousState=state;}
        if(state!=MultiCaseTrainingController.AppState.Medicine&&reading) {reading=false;reader.gameObject.SetActive(false);}
        bool patientStage=IsPatientStage();
        information.gameObject.SetActive(patientStage&&!chatting&&(state==MultiCaseTrainingController.AppState.Prepare||informationBack));
        scan.gameObject.SetActive(patientStage&&!chatting&&!informationBack&&state==MultiCaseTrainingController.AppState.Scan);
        result.gameObject.SetActive(patientStage&&!chatting&&!informationBack&&state==MultiCaseTrainingController.AppState.Result);
        analyzing.gameObject.SetActive(training.IsStagePanelVisible&&state==MultiCaseTrainingController.AppState.Analyzing);
        questions.gameObject.SetActive(patientStage&&chatting);
        bubble.gameObject.SetActive(patientStage&&chatting&&!string.IsNullOrWhiteSpace(bubbleText.text));
        // Retain the legacy Jan references but do not display its former panel.
        oldDialogue.SetActive(false);
        foreach(Button button in questionButtons)button.interactable=!jan.IsPatientBusy;
        UpdateBubbleControls();
        string caption=sourceCase.text+"   ·   "+sourceStep.text;
        foreach(var text in stageCaptions)text.text=caption;
        bool otherOpen=false;foreach(GameObject p in otherPanels)otherOpen|=p!=null&&p.activeInHierarchy;
        if(medicineUi!=null){medicineUi.alpha=reading?0:1;medicineUi.blocksRaycasts=!reading;medicineUi.interactable=!reading;}
        bool mainOpen=patientStage||analyzing.gameObject.activeSelf||otherOpen||reading;
        bool inTraining=state!=MultiCaseTrainingController.AppState.Home;
        overlay.Find("Help").gameObject.SetActive(inTraining&&!mainOpen);
        progress.gameObject.SetActive(inTraining&&!mainOpen);
        progressText.text=caption;
        readerAccess.gameObject.SetActive(state==MultiCaseTrainingController.AppState.Medicine&&!reading&&!otherOpen);
        if(objective!=sourceObjective.text){objective=sourceObjective.text;hintUntil=Time.unscaledTime+5;}
        hint.gameObject.SetActive(inTraining&&!mainOpen&&Time.unscaledTime<hintUntil);
        hintText.text=objective;
        Transform owner=SharedStationPrompt.CurrentOwner(oldPrompt)?.transform;
        bool showPrompt=inTraining&&!mainOpen&&oldPrompt.activeInHierarchy&&owner!=null;
        if(showPrompt)
        {
            Vector3 screen=viewCamera.WorldToScreenPoint(owner.position+Vector3.up*1.05f);
            showPrompt=screen.z>0&&screen.x>0&&screen.x<Screen.width&&screen.y>0&&screen.y<Screen.height;
            if(showPrompt)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay,screen,null,out Vector2 local);
                Vector2 half=overlay.rect.size*.5f;
                prompt.anchoredPosition=new Vector2(Mathf.Clamp(local.x,-half.x+240,half.x-240),Mathf.Clamp(local.y,-half.y+70,half.y-70));
                promptText.text=sourcePrompt.text.Replace("Press E to ","[E] ");
            }
        }
        prompt.gameObject.SetActive(showPrompt);
    }

    // Called once by the scene installer; serialized UI remains inspectable in Edit Mode.
    public void BuildLayout()
    {
        questions=WorldCanvas("GuidedQuestions",patientAnchor,620,650);
        questions.position=information.transform.position;questions.rotation=information.transform.rotation;
        Label(questions,"Title","Ask the patient",-265,265,530,52,34,ink,true);
        Label(questions,"Stage","",-265,211,530,32,19,blue);
        string[] choices={"What brings you here?","Do you have any allergies?","Are you taking any other medicines?","What instructions were you given?"};
        questionButtons=new Button[choices.Length];
        for(int i=0;i<choices.Length;i++)questionButtons[i]=Button(questions,"Question"+i,choices[i],0,133-i*92,530,78,false);
        Button(questions,"Back","Back",-165,-265,200,64,false);
        Button(questions,"OpenPrescription","Open prescription",110,-265,310,64,true);
        talkButton=Button(information.transform,"TalkToPatient","Talk to patient",0,-124,536,66,false);
        openButton=Button(information.transform,"WorkspaceOpenPrescription","Open prescription",0,-212,536,72,true);
        originalOpenPrescription.gameObject.SetActive(false);
        foreach(Canvas c in new[]{scan,result})Button(c.transform,"WorkspaceBack","Patient information",0,-((RectTransform)c.transform).rect.height/2+24,530,42,false);
        bubble=WorldCanvas("PatientReplyBubble",patientAnchor,510,350,dark);
        Vector3 right=information.transform.right;
        bubble.position=patient.position+right*.55f+Vector3.up*2.65f-information.transform.forward*.9f;
        bubble.rotation=information.transform.rotation;bubble.localScale=Vector3.one*.002f;
        bubbleCaption=Label(bubble,"Caption","Patient",-220,139,440,32,18,Color.white);
        bubbleText=Label(bubble,"Reply","Choose a question to ask the patient.",-220,18,440,190,27,Color.white);
        bubbleText.overflowMode=TextOverflowModes.Page;bubbleText.richText=false;
        bubblePrevious=Button(bubble,"Previous","Previous",-114,-132,204,50,false);
        bubbleNext=Button(bubble,"Next","Next",114,-132,204,50,false);
        reader=WorldCanvas("CarriedPrescriptionReader",transform,820,740);
        reader.localScale=Vector3.one*.001f;
        Label(reader,"Title","Prescription",-355,305,710,54,36,ink,true);
        readerText=Scroll(reader,"Details",0,12,710,460);
        Button(reader,"Close","Close prescription",0,-300,710,64,true);
        var o=new GameObject("ContextualHUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        overlay=o.GetComponent<RectTransform>();overlay.SetParent(transform,false);
        o.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;o.GetComponent<Canvas>().sortingOrder=40;
        var scaler=o.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
        progress=Box(overlay,"Progress",0,0,440,52,dark);AnchorBottomLeft(progress,24,24);
        progressText=Label(progress,"Text","",-202,0,404,40,20,Color.white);
        var help=Button(overlay,"Help","Help [H]",0,0,130,48,false);AnchorBottomLeft((RectTransform)help.transform,480,26);
        hint=Box(overlay,"Instruction",0,0,540,76,dark);AnchorBottomLeft(hint,24,92);
        hintText=Label(hint,"Text","",-250,0,500,62,23,Color.white);
        prompt=Box(overlay,"StationPrompt",0,0,460,62,paper);
        promptText=Label(prompt,"Text","",-210,0,420,50,23,ink);
        readerAccess=(RectTransform)Button(overlay,"ViewPrescription","View prescription [R]",0,0,285,52,false).transform;
        readerAccess.anchorMin=readerAccess.anchorMax=readerAccess.pivot=new Vector2(1,0);readerAccess.anchoredPosition=new Vector2(-24,24);
        var captions=new List<TMP_Text>{questions.Find("Stage").GetComponent<TMP_Text>()};
        foreach(Canvas c in new[]{information,scan,analyzing,result})
        {
            var rt=(RectTransform)c.transform;
            captions.Add(Label(rt,"WorkspaceStage","",-rt.rect.width/2+42,rt.rect.height/2-16,rt.rect.width-84,25,16,blue));
        }
        stageCaptions=captions.ToArray();
        PrescriptionPanelLayout.Apply(this);
        questions.gameObject.SetActive(false);bubble.gameObject.SetActive(false);reader.gameObject.SetActive(false);
    }
    private RectTransform WorldCanvas(string name,Transform parent,float w,float h,Color? color=null)
    {
        var rt=Rect(parent,name,0,0,w,h);var c=rt.gameObject.AddComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;c.worldCamera=viewCamera;
        rt.gameObject.AddComponent<GraphicRaycaster>();rt.localScale=Vector3.one*.0014f;Surface(rt,color??paper);return rt;
    }
    private RectTransform Rect(Transform p,string n,float x,float y,float w,float h)
    {
        var rt=new GameObject(n,typeof(RectTransform)).GetComponent<RectTransform>();rt.SetParent(p,false);rt.sizeDelta=new Vector2(w,h);rt.anchoredPosition=new Vector2(x,y);return rt;
    }
    private void Surface(RectTransform r,Color c)
    {
        var image=r.gameObject.AddComponent<Image>();image.sprite=rounded;image.type=Image.Type.Sliced;image.color=c;
    }
    private RectTransform Box(Transform p,string n,float x,float y,float w,float h,Color c){var r=Rect(p,n,x,y,w,h);Surface(r,c);r.GetComponent<Image>().raycastTarget=false;return r;}
    private TMP_Text Label(Transform p,string n,string value,float x,float y,float w,float h,float size,Color c,bool bold=false)
    {
        var r=Rect(p,n,x,y,w,h);r.pivot=new Vector2(0,.5f);
        var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=value;t.fontSize=size;t.color=c;t.alignment=TextAlignmentOptions.MidlineLeft;t.raycastTarget=false;t.enableWordWrapping=true;
        if(bold)t.fontStyle=FontStyles.Bold;return t;
    }
    private Button Button(Transform p,string n,string text,float x,float y,float w,float h,bool primary)
    {
        var r=Rect(p,n,x,y,w,h);Surface(r,primary?blue:new Color32(235,240,245,255));var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();
        var t=Label(r,"Label",text,-w/2+18,0,w-36,h-10,25,primary?Color.white:ink,true);t.enableAutoSizing=true;t.fontSizeMin=20;t.fontSizeMax=25;return b;
    }
    private TMP_Text Scroll(Transform p,string name,float x,float y,float w,float h)
    {
        var r=Rect(p,name,x,y,w,h);Surface(r,paper);var scroll=r.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=32;
        var viewport=Rect(r,"Viewport",0,0,w,h);viewport.gameObject.AddComponent<RectMask2D>();scroll.viewport=viewport;
        var content=Rect(viewport,"Content",0,0,w-24,h);content.anchorMin=new Vector2(0,1);content.anchorMax=new Vector2(1,1);content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(-24,0);
        var text=content.gameObject.AddComponent<TextMeshProUGUI>();text.font=font;text.fontSize=27;text.color=ink;text.enableWordWrapping=true;text.alignment=TextAlignmentOptions.TopLeft;text.richText=false;
        var fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.content=content;return text;
    }
    private static Button ButtonAt(Transform parent,string name)=>parent.Find(name).GetComponent<Button>();
    private static void AnchorBottomLeft(RectTransform r,float x,float y){r.anchorMin=r.anchorMax=r.pivot=Vector2.zero;r.anchoredPosition=new Vector2(x,y);}
}
