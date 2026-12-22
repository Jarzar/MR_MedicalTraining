using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Reflow these two panels as a whole, including the navigation added later.
public static class PrescriptionPanelLayout
{
    public static void Apply(ClinicalTrainingWorkspace w)
    {
        var information=(RectTransform)w.information.transform;
        Place(information,"WorkspaceStage",-268,information.rect.height/2-38,536,26,true);
        Place(information,"CW_Title",-268,188,536,48,true);
        Place(information,"CaseCounterText",-268,139,536,34,true);
        Place(information,"CW_CaseTitle",-268,80,536,54,true);
        Place(information,"CW_Rule",0,30,536,1);
        var infoScroll=Place(information,"CW_Information",0,-32,536,80).GetComponent<ScrollRect>();
        var infoBar=infoScroll.verticalScrollbar.GetComponent<RectTransform>();
        infoBar.anchorMin=new Vector2(1,0);infoBar.anchorMax=Vector2.one;infoBar.offsetMin=new Vector2(-5,0);infoBar.offsetMax=Vector2.zero;
        var loading=(RectTransform)w.analyzing.transform;
        Place(loading,"WorkspaceStage",-312,loading.rect.height/2-38,624,26,true);
        Place(loading,"AnalyzingText",-312,65,624,72,true);
        foreach(Canvas canvas in new[]{w.scan,w.result})
        {
            bool scan=canvas==w.scan;
            var root=(RectTransform)canvas.transform;root.sizeDelta=new Vector2(800,720);
            Place(root,"WorkspaceStage",-350,322,700,26,true);
            Place(root,scan?"CaseCounterText (1)":"ResultLabelText",-350,268,450,60,true);
            var title=root.Find(scan?"CaseCounterText (1)":"ResultLabelText").GetComponent<TMP_Text>();
            title.fontSize=36;title.enableAutoSizing=true;title.fontSizeMin=30;title.fontSizeMax=36;
            Place(root,"WorkspaceBack",240,268,220,48);
            var back=root.Find("WorkspaceBack").GetComponentInChildren<TMP_Text>(true);
            var label=back.rectTransform;label.anchorMin=Vector2.zero;label.anchorMax=Vector2.one;label.pivot=new Vector2(.5f,.5f);label.offsetMin=new Vector2(14,4);label.offsetMax=new Vector2(-14,-4);back.alignment=TextAlignmentOptions.Center;
            back.text="Patient info";back.fontSize=22;back.fontSizeMin=20;back.fontSizeMax=22;
            if(scan)root.Find("CW_Label").gameObject.SetActive(false);
            else Place(root,"CW_Label",-350,202,700,54,true);
            // The scan subtitle is not a second instruction; its status below the content owns that role.
            Place(root,"CW_Rule",0,scan?204:156,700,1);
            var scrollRoot=Place(root,scan?"CW_Prescription":"CW_Details",0,scan?28:0,700,scan?300:270);
            var scroll=scrollRoot.GetComponent<ScrollRect>();
            var bar=scroll.verticalScrollbar.GetComponent<RectTransform>();
            bar.anchorMin=new Vector2(1,0);bar.anchorMax=Vector2.one;bar.pivot=new Vector2(1,.5f);bar.offsetMin=new Vector2(-5,0);bar.offsetMax=Vector2.zero;
            scroll.content.anchoredPosition=Vector2.zero;scroll.verticalNormalizedPosition=1;
            if(scan)
            {
                Place(root,"StatusText",-350,-196,700,68,true);
                Place(root,"ConfirmPrescriptionButton",0,-290,700,68);
            }
            else
            {
                Place(root,"ToMedicineButton",0,-218,700,68);
                Place(root,"RetryButton",0,-300,700,56);
            }
        }
    }
    private static RectTransform Place(Transform root,string path,float x,float y,float width,float height,bool left=false)
    {
        var r=(RectTransform)root.Find(path);r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.pivot=new Vector2(left?0:.5f,.5f);
        r.sizeDelta=new Vector2(width,height);r.anchoredPosition3D=new Vector3(x,y,0);return r;
    }
}
