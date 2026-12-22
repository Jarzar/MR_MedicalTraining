using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TrainingHomeMenu : MonoBehaviour
{
    public Button startButton;
    public DesktopFirstPersonController player;
    public TMP_FontAsset font;
    public Sprite rounded;
    private readonly Color ink = new Color32(38,50,61,255), blue = new Color32(40,111,175,255);
    private readonly Color pale = new Color32(237,241,245,255);
    private Transform pages;
    private TMP_Text detail, reportStatus, volumeValue, sensitivityValue, settingsStatus;
    private Slider volume, sensitivity;
    private int textChoice = 1;
    private float defaultSensitivity, defaultVolume;
    private readonly List<string> reports = new List<string>();
    private readonly List<Button> reportActions = new List<Button>();
    private string selectedReport;
    private readonly Dictionary<TMP_Text, Vector3> typography = new Dictionary<TMP_Text, Vector3>();
    private const string Prefix = "MRTraining.UI.";
    private string ReportDirectory => Path.Combine(Application.persistentDataPath,"EvaluationResults");

    private void Awake()
    {
        defaultSensitivity = player != null ? player.LookSensitivity : 2;
        defaultVolume = AudioListener.volume;
        pages = transform.Find("MenuPages");
        if (pages == null) BuildLayout();
        foreach(var scroll in pages.GetComponentsInChildren<ScrollRect>(true))scroll.content.sizeDelta=new Vector2(-16,0);
        foreach(var slider in pages.GetComponentsInChildren<Slider>(true)){((RectTransform)slider.transform.Find("HandleArea")).sizeDelta=new Vector2(414,30);slider.handleRect.sizeDelta=new Vector2(30,0);}
        ApplyEnglishVisuals();
        Bind();
        foreach (var text in gameObject.scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<TMP_Text>(true)))
            typography[text] = new Vector3(text.fontSize,text.fontSizeMin,text.fontSizeMax);
        ApplySettings(PlayerPrefs.GetFloat(Prefix+"Volume",defaultVolume),PlayerPrefs.GetFloat(Prefix+"Sensitivity",defaultSensitivity),PlayerPrefs.GetInt(Prefix+"TextSize",1));
        Show("Home");
    }

    private void OnEnable() { if (Application.isPlaying && pages != null) Show("Home"); }
    private void Bind()
    {
        Action<string,Action> bind = (path, action)=>pages.Find(path).GetComponent<Button>().onClick.AddListener(()=>action());
        bind("Home/Guide",()=>Show("Guide")); bind("Home/Results",()=>{Show("Results");LoadReports();});
        bind("Home/Settings",()=>{Show("Settings");ReadSettings();});
        bind("Home/Exit",()=>Show("Exit")); bind("Exit/Cancel",()=>Show("Home"));
        bind("Exit/Confirm",()=>{
#if UNITY_EDITOR
            Show("Home"); pages.Find("Home/Notice").GetComponent<TMP_Text>().text="Exit is available in the built application.";
#else
            Application.Quit();
#endif
        });
        foreach(string page in new[]{"Guide","Results","Settings"}) { string captured=page; bind(captured+"/Back",()=>Show("Home")); }
        bind("Guide/Begin",()=>startButton.onClick.Invoke());
        detail=pages.Find("Results/Details").GetComponentInChildren<ScrollRect>(true).content.GetComponentInChildren<TMP_Text>(true);
        reportStatus=pages.Find("Results/Status").GetComponent<TMP_Text>();
        foreach(string kind in new[]{"CSV","JSON","Folder"}) {string captured=kind;Button b=pages.Find("Results/"+kind).GetComponent<Button>();reportActions.Add(b);b.onClick.AddListener(()=>OpenReport(captured));}
        volume=pages.Find("Settings/Volume").GetComponent<Slider>(); sensitivity=pages.Find("Settings/Sensitivity").GetComponent<Slider>();
        volumeValue=pages.Find("Settings/VolumeValue").GetComponent<TMP_Text>(); sensitivityValue=pages.Find("Settings/SensitivityValue").GetComponent<TMP_Text>();
        settingsStatus=pages.Find("Settings/Status").GetComponent<TMP_Text>();
        volume.onValueChanged.AddListener(v=>volumeValue.text=Mathf.RoundToInt(v*100)+"%");
        sensitivity.onValueChanged.AddListener(v=>sensitivityValue.text=v.ToString("0.0"));
        for(int i=0;i<3;i++){int choice=i;bind("Settings/Size"+i,()=>{textChoice=choice;UpdateSizeButtons();});}
        bind("Settings/Defaults",()=>{volume.value=defaultVolume;sensitivity.value=defaultSensitivity;textChoice=1;UpdateSizeButtons();settingsStatus.text="Press Save to apply these changes.";});
        bind("Settings/Save",()=>{ApplySettings(volume.value,sensitivity.value,textChoice);PlayerPrefs.SetFloat(Prefix+"Volume",volume.value);PlayerPrefs.SetFloat(Prefix+"Sensitivity",sensitivity.value);PlayerPrefs.SetInt(Prefix+"TextSize",textChoice);PlayerPrefs.Save();settingsStatus.text="Settings saved.";});
    }
    private void Show(string name) { foreach(Transform page in pages) page.gameObject.SetActive(page.name==name); }
    private void ReadSettings()
    {
        volume.value=AudioListener.volume; sensitivity.value=player != null ? player.LookSensitivity : defaultSensitivity;
        volumeValue.text=Mathf.RoundToInt(volume.value*100)+"%";sensitivityValue.text=sensitivity.value.ToString("0.0");
        textChoice=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"TextSize",1),0,2);UpdateSizeButtons();settingsStatus.text="";
    }
    private void UpdateSizeButtons() { for(int i=0;i<3;i++){Button b=pages.Find("Settings/Size"+i).GetComponent<Button>();b.GetComponent<Image>().color=i==textChoice?blue:pale;b.GetComponentInChildren<TMP_Text>().color=i==textChoice?Color.white:ink;} }
    private void ApplySettings(float sound,float look,int size)
    {
        AudioListener.volume=Mathf.Clamp01(sound);if(player!=null)player.LookSensitivity=look;
        float scale=new[]{0.90f,1f,1.15f}[Mathf.Clamp(size,0,2)];
        foreach(var entry in typography) if(entry.Key!=null){entry.Key.fontSize=entry.Value.x*scale;entry.Key.fontSizeMin=entry.Value.y*scale;entry.Key.fontSizeMax=entry.Value.z*scale;}
    }
    private void LoadReports()
    {
        reports.Clear();selectedReport=null;detail.text="Select a session to view its details."; reportStatus.text="";
        Transform list=pages.Find("Results/List").GetComponent<ScrollRect>().content;
        foreach(Transform row in list.Cast<Transform>().ToArray()){row.gameObject.SetActive(false);row.SetParent(null,false);Destroy(row.gameObject);}
        int unreadable=0;
        try
        {
            if(Directory.Exists(ReportDirectory)) foreach(string path in Directory.GetFiles(ReportDirectory,"Evaluation_*.json").OrderByDescending(File.GetLastWriteTimeUtc))
            {
                try {var data=JsonUtility.FromJson<EvaluationSessionData>(File.ReadAllText(path));if(data==null||string.IsNullOrWhiteSpace(data.sessionId)||data.completedCases<1){unreadable++;continue;}
                    reports.Add(path);string captured=path;
                    Button row=MakeButton(list,"Session"+reports.Count,$"Session {reports.Count:00} · {data.traineeId}\n{data.finalScore:0} / 100",0,0,360,96,false);
                    row.gameObject.AddComponent<LayoutElement>().preferredHeight=96;
                    row.onClick.AddListener(()=>SelectReport(captured));
                }catch(Exception ex) when(ex is IOException||ex is ArgumentException||ex is UnauthorizedAccessException){unreadable++;}
            }
            reportStatus.text=reports.Count==0?"No saved training results yet.":$"{reports.Count} saved sessions";
            if(unreadable>0)reportStatus.text+=$" · {unreadable} incomplete or unreadable reports";
            if(reports.Count>0)SelectReport(reports[0]);
        }catch(Exception ex) when(ex is IOException||ex is UnauthorizedAccessException){reportStatus.text="The reports folder could not be read.";}
        foreach(Button action in reportActions)action.interactable=selectedReport!=null;
    }
    private void SelectReport(string path)
    {
        try {var d=JsonUtility.FromJson<EvaluationSessionData>(File.ReadAllText(path));selectedReport=path;
            string rows=d.cases==null?"":string.Join("\n",d.cases.Select(c=>$"{c.caseId}     {c.finalScore:0} / 100"));
            detail.text=$"{d.traineeId}\n{d.finalScore:0} / 100\n\nCases completed: {d.completedCases}\nMistakes: {d.totalMistakes}\nHints used: {d.totalHintsUsed}\nDuration: {TimeSpan.FromSeconds(Math.Max(0,d.totalDurationSeconds)):mm\\:ss}\n\n{rows}\n\n{DisplayDate(d.finishedAtUtc)}";
            foreach(Button b in reportActions)b.interactable=true;
            foreach(Transform row in pages.Find("Results/List").GetComponent<ScrollRect>().content)row.GetComponent<Image>().color=row.GetSiblingIndex()<reports.Count&&reports[row.GetSiblingIndex()]==path?new Color32(219,234,248,255):pale;
        }catch(Exception ex) when(ex is IOException||ex is ArgumentException||ex is UnauthorizedAccessException){detail.text="This report could not be read.";selectedReport=null;foreach(Button b in reportActions)b.interactable=false;}
    }
    private static string DisplayDate(string value) => DateTime.TryParse(value, out DateTime date) ? date.ToLocalTime().ToString("dd MMM yyyy, HH:mm") : "";
    private void OpenReport(string kind)
    {
#if UNITY_EDITOR || UNITY_STANDALONE
        string path=kind=="Folder"?ReportDirectory:Path.ChangeExtension(selectedReport,kind=="CSV"?".csv":".json");
        if((kind=="Folder"&&Directory.Exists(path))||File.Exists(path))Application.OpenURL(new Uri(path).AbsoluteUri);
        else reportStatus.text="Report file not found.";
#else
        reportStatus.text="Opening report files is available on desktop.";
#endif
    }

    public void BuildLayout()
    {
        pages=transform.Find("MenuPages"); if(pages!=null)throw new InvalidOperationException("Menu already installed; refusing to duplicate it.");
        RectTransform root=(RectTransform)transform;root.sizeDelta=new Vector2(1240,800);
        foreach(Transform child in transform)if(child!=startButton.transform)child.gameObject.SetActive(false);
        pages=Rect(transform,"MenuPages",0,0,1240,800); // Keep existing start button and persistent controller event.
        Transform home=Page("Home","Pharmacy Training","");
        startButton.transform.SetParent(home,false);Place((RectTransform)startButton.transform,-284,120,530,170);
        startButton.GetComponent<Image>().sprite=rounded;startButton.GetComponent<Image>().type=Image.Type.Sliced;startButton.GetComponent<Image>().color=blue;
        TMP_Text start=startButton.GetComponentInChildren<TMP_Text>(true);start.text="Start training\n<size=23>Three pharmacy cases</size>";start.fontSize=31;start.enableAutoSizing=false;start.color=Color.white;
        MakeButton(home,"Guide","Guide\n<size=23>Controls and training workflow</size>",284,120,530,170,false);
        MakeButton(home,"Results","Training results\n<size=23>Session history and reports</size>",-284,-85,530,170,false);
        MakeButton(home,"Settings","Settings\n<size=23>Audio and display</size>",284,-85,530,170,false);
        MakeButton(home,"Exit","Exit",448,-313,200,64,false);Text(home,"Notice","",-540,-320,750,48,21);
        Transform guide=Page("Guide","Guide","Controls and training workflow");
        Text(guide,"Controls","Controls\n\nW A S D     Move\n\nHold right mouse    Look around\n\nE                 Interact\n\nLeft click        Select medicine",-540,0,500,430,27);
        Text(guide,"Workflow","Training workflow\n\n1   Meet the patient\n\n2   Review the prescription\n\n3   Take the tray and select medicine\n\n4   Hand over the tray\n\n5   Review your results",40,0,510,430,27);
        Back(guide);MakeButton(guide,"Begin","Start training",385,-317,330,68,true);
        Transform results=Page("Results","Training results","Session history");
        MakeScroll(results,"List",-550,0,390,440,true);
        MakeScroll(results,"Details",-100,0,650,440,false);
        Text(results,"Status","",-550,235,1100,42,21);Back(results);
        MakeButton(results,"CSV","CSV",80,-317,120,68,false);MakeButton(results,"JSON","JSON",225,-317,130,68,false);MakeButton(results,"Folder","Open reports folder",437,-317,270,68,true);
        Transform settings=Page("Settings","Settings","Audio, controls, and display");
        Text(settings,"VolumeLabel","Volume",-540,132,420,52,29);MakeSlider(settings,"Volume",132,0,1);Text(settings,"VolumeValue","100%",410,132,140,52,27);
        Text(settings,"SensitivityLabel","Mouse sensitivity",-540,12,420,52,29);MakeSlider(settings,"Sensitivity",12,0.25f,5);Text(settings,"SensitivityValue","2.0",410,12,140,52,27);
        Text(settings,"SizeLabel","Text size",-540,-112,420,52,29);for(int i=0;i<3;i++)MakeButton(settings,"Size"+i,new[]{"Small","Normal","Large"}[i],-20+i*220,-112,205,66,i==1);
        Text(settings,"Status","",-540,-225,1090,42,21);Back(settings);MakeButton(settings,"Defaults","Restore defaults",125,-317,330,68,false);MakeButton(settings,"Save","Save",435,-317,230,68,true);
        Transform exit=Page("Exit","Exit training?","");Text(exit,"Question","Return to your device by closing the application.",-540,60,1080,100,30);MakeButton(exit,"Cancel","Cancel",-280,-140,480,80,false);MakeButton(exit,"Confirm","Exit",280,-140,480,80,true);
        AddHomeIcons(home);
        ApplyEnglishVisuals();
        Show("Home");
    }

    public void ApplyEnglishVisuals()
    {
        Transform root=transform.Find("MenuPages"); if(root==null)return;
        string[][] translations = new[] {
            new[] { "Keluar tersedia pada aplikasi yang sudah dibuild.", "Exit is available in the built application." },
            new[] { "Membuka file laporan tersedia pada versi desktop.", "Opening report files is available on desktop." },
            new[] { "Kembali ke perangkat atau tutup aplikasi.", "Return to your device by closing the application." },
            new[] { "Belum ada hasil latihan yang tersimpan.", "No saved training results yet." },
            new[] { "laporan tidak lengkap/tidak terbaca", "incomplete or unreadable reports" },
            new[] { "Folder laporan belum dapat dibaca.", "The reports folder could not be read." },
            new[] { "Pilih sesi untuk melihat rincian.", "Select a session to view its details." },
            new[] { "Laporan ini tidak dapat dibaca.", "This report could not be read." },
            new[] { "Tekan Simpan untuk menerapkan.", "Press Save to apply these changes." },
            new[] { "File laporan tidak ditemukan.", "Report file not found." },
            new[] { "Audio, kontrol, dan tampilan", "Audio, controls, and display" },
            new[] { "Ambil tray dan pilih obat", "Take the tray and select medicine" },
            new[] { "Kontrol dan alur latihan", "Controls and training workflow" },
            new[] { "Riwayat dan laporan sesi", "Session history and reports" },
            new[] { "Sesi {reports.Count:00}", "Session {reports.Count:00}" },
            new[] { "Pengaturan disimpan.", "Settings saved." },
            new[] { "Keluar dari latihan?", "Exit training?" },
            new[] { "Audio dan kenyamanan", "Audio and display" },
            new[] { "Buka folder laporan", "Open reports folder" },
            new[] { "Tiga kasus farmasi", "Three pharmacy cases" },
            new[] { "Sensitivitas mouse", "Mouse sensitivity" },
            new[] { "Kembalikan default", "Restore defaults" },
            new[] { "Pharmacy training", "Pharmacy Training" },
            new[] { "Melihat sekitar", "Look around" },
            new[] { "Hint digunakan:", "Hints used:" },
            new[] { "Kasus selesai:", "Cases completed:" },
            new[] { "sesi tersimpan", "saved sessions" },
            new[] { "Mulai latihan", "Start training" },
            new[] { "Hasil latihan", "Training results" },
            new[] { "Periksa resep", "Review the prescription" },
            new[] { "Serahkan tray", "Hand over the tray" },
            new[] { "Riwayat sesi", "Session history" },
            new[] { "Berinteraksi", "Interact" },
            new[] { "Memilih obat", "Select medicine" },
            new[] { "Alur latihan", "Training workflow" },
            new[] { "Temui pasien", "Meet the patient" },
            new[] { "Tinjau hasil", "Review your results" },
            new[] { "Ukuran teks", "Text size" },
            new[] { "Menu utama", "Main menu" },
            new[] { "Pengaturan", "Settings" },
            new[] { "Klik kanan", "Hold right mouse" },
            new[] { "Kesalahan:", "Mistakes:" },
            new[] { "Klik kiri", "Left click" },
            new[] { "Bergerak", "Move" },
            new[] { "Panduan", "Guide" },
            new[] { "Kembali", "Cancel" },
            new[] { "Kontrol", "Controls" },
            new[] { "Durasi:", "Duration:" },
            new[] { "Keluar", "Exit" },
            new[] { "Simpan", "Save" },
            new[] { "Kecil", "Small" },
            new[] { "Besar", "Large" },
        };
        foreach(TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            foreach(var pair in translations)text.text=text.text.Replace(pair[0],pair[1]);
            if(text.name=="Title"){text.fontSize=52;text.fontStyle=FontStyles.Bold;text.fontWeight=FontWeight.Bold;text.color=ink;}
            else if(text.name=="Subtitle"){text.fontSize=27;text.color=new Color32(68,82,96,255);}
            else if(text.GetComponentInParent<Button>(true)!=null)
            {
                text.fontStyle=FontStyles.Bold;text.fontWeight=FontWeight.Bold;text.fontSize=32;text.fontSizeMin=24;text.fontSizeMax=32;
                text.enableAutoSizing=true;text.text=text.text.Replace("<size=23>","<size=25>");
                if(!text.text.StartsWith("<b>")){int end=text.text.IndexOf('\n');text.text=end>0?"<b>"+text.text.Substring(0,end)+"</b>"+text.text.Substring(end):"<b>"+text.text+"</b>";}
                var buttonImage=text.GetComponentInParent<Button>(true).GetComponent<Image>();
                text.color=buttonImage!=null&&buttonImage.color.b>buttonImage.color.r+.15f?Color.white:ink;
                text.ForceMeshUpdate(true);
            }
            else {text.color=ink;}
        }
        foreach(string name in new[]{"Controls","Workflow"})
        {
            var text=root.Find("Guide/"+name).GetComponent<TMP_Text>();
            text.fontSize=29;
            if(!text.text.StartsWith("<b>")){int end=text.text.IndexOf('\n');if(end>0)text.text="<b>"+text.text.Substring(0,end)+"</b>"+text.text.Substring(end);}
        }
        foreach(Transform icon in root.GetComponentsInChildren<Transform>(true).Where(x=>x.name=="Icon"))
        {
            icon.localScale=Vector3.one*1.15f;
            foreach(RectTransform stroke in icon.Cast<Transform>().Select(x=>x as RectTransform).Where(x=>x!=null))
                {stroke.sizeDelta=new Vector2(stroke.sizeDelta.x,6);var lineImage=stroke.GetComponent<Image>();lineImage.sprite=null;lineImage.type=Image.Type.Simple;}
        }
    }

    private void AddHomeIcons(Transform home)
    {
        string[] names={startButton.name,"Guide","Results","Settings"};
        for(int i=0;i<names.Length;i++)
        {
            Transform button=home.Find(names[i]);var label=button.GetComponentInChildren<TMP_Text>().rectTransform;
            label.anchorMin=Vector2.zero;label.anchorMax=Vector2.one;label.pivot=new Vector2(.5f,.5f);label.offsetMin=new Vector2(126,12);label.offsetMax=new Vector2(-18,-12);
            var icon=Rect(button,"Icon",-196,0,64,64);Color c=i==0?Color.white:blue;
            Action<Vector2,Vector2> line=(a,b)=>{var r=Rect(icon,"Stroke",(a.x+b.x)/2,(a.y+b.y)/2,Vector2.Distance(a,b),6);r.localEulerAngles=new Vector3(0,0,Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg);Surface(r,c).raycastTarget=false;};
            Action<Vector2[]> path=points=>{for(int k=1;k<points.Length;k++)line(points[k-1],points[k]);};
            if(i==0)path(new[]{new Vector2(-20,29),new Vector2(27,0),new Vector2(-20,-29),new Vector2(-20,29)});
            if(i==1){path(new[]{new Vector2(0,-26),new Vector2(-28,-20),new Vector2(-28,26),new Vector2(0,20),new Vector2(28,26),new Vector2(28,-20),new Vector2(0,-26),new Vector2(0,20)});}
            if(i==2){path(new[]{new Vector2(-22,-29),new Vector2(-22,29),new Vector2(9,29),new Vector2(24,14),new Vector2(24,-29),new Vector2(-22,-29)});line(new Vector2(-12,-3),new Vector2(14,-3));line(new Vector2(-12,-15),new Vector2(14,-15));}
            if(i==3){for(int k=0;k<32;k++){float a=k*Mathf.PI/16,b=(k+1)*Mathf.PI/16;line(new Vector2(Mathf.Cos(a),Mathf.Sin(a))*23,new Vector2(Mathf.Cos(b),Mathf.Sin(b))*23);line(new Vector2(Mathf.Cos(a),Mathf.Sin(a))*9,new Vector2(Mathf.Cos(b),Mathf.Sin(b))*9);}for(int k=0;k<8;k++){var v=new Vector2(Mathf.Cos(k*Mathf.PI/4),Mathf.Sin(k*Mathf.PI/4));line(v*23,v*32);}}
        }
    }
    private Transform Page(string name,string title,string subtitle){var p=Rect(pages,name,0,0,1240,800);Text(p,"Title",title,-550,310,1100,70,42);if(subtitle!="")Text(p,"Subtitle",subtitle,-550,253,1100,44,25);return p;}
    private void Back(Transform p)=>MakeButton(p,"Back","← Main menu",-412,-317,280,68,false);
    private RectTransform Rect(Transform p,string name,float x,float y,float w,float h){var g=new GameObject(name,typeof(RectTransform));g.layer=5;g.transform.SetParent(p,false);var r=(RectTransform)g.transform;Place(r,x,y,w,h);return r;}
    private void Place(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition3D=new Vector3(x,y,0);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;r.localRotation=Quaternion.identity;}
    private TMP_Text Text(Transform p,string name,string value,float x,float y,float w,float h,float size){var r=Rect(p,name,x,y,w,h);r.pivot=new Vector2(0,.5f);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=value;t.fontSize=size;t.color=ink;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;t.enableWordWrapping=true;t.overflowMode=TextOverflowModes.Ellipsis;return t;}
    private Image Surface(RectTransform r,Color color){var i=r.gameObject.AddComponent<Image>();i.sprite=rounded;i.type=Image.Type.Sliced;i.color=color;return i;}
    private Button MakeButton(Transform p,string name,string caption,float x,float y,float w,float h,bool primary){var r=Rect(p,name,x,y,w,h);var image=Surface(r,primary?blue:pale);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;var label=Text(r,"Label",caption,-w/2+22,0,w-44,h-16,32);label.fontStyle=FontStyles.Bold;label.color=primary?Color.white:ink;label.enableAutoSizing=true;label.fontSizeMin=24;label.fontSizeMax=32;return b;}
    private void MakeSlider(Transform p,string name,float y,float min,float max){var r=Rect(p,name,135,y,430,54);var bg=Rect(r,"Track",0,0,430,10);Surface(bg,new Color32(204,212,220,255));var area=Rect(r,"HandleArea",0,0,414,30);var handle=Rect(area,"Handle",0,0,30,0);var image=Surface(handle,blue);var s=r.gameObject.AddComponent<Slider>();s.minValue=min;s.maxValue=max;s.handleRect=handle;s.targetGraphic=image;s.direction=Slider.Direction.LeftToRight;}
    private void MakeScroll(Transform p,string name,float x,float y,float w,float h,bool list){var r=Rect(p,name,x+w/2,y,w,h);Surface(r,new Color32(248,249,251,255));var vp=Rect(r,"Viewport",0,0,w,h);vp.gameObject.AddComponent<RectMask2D>();var content=Rect(vp,"Content",0,0,w-18,h);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.anchoredPosition=Vector2.zero;content.sizeDelta=new Vector2(-16,0);
        var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlWidth=layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.childForceExpandWidth=true;layout.spacing=12;content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        if(!list){var t=Text(content,"Body","Select a session to view its details.",0,0,w-24,h,27);t.alignment=TextAlignmentOptions.TopLeft;t.overflowMode=TextOverflowModes.Overflow;t.richText=false;}
        var scroll=r.gameObject.AddComponent<ScrollRect>();scroll.viewport=vp;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=34;}
}
