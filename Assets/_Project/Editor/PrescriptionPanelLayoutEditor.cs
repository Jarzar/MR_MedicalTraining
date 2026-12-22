using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class PrescriptionPanelLayoutEditor
{
    private const string Target="Assets/Scenes/13_VRDesktopUI 2.unity";
    private const string Output=@"C:\Users\ezarl\Documents\Codex\2026-11-29\baca-checkpoint-ini-dan-inspeksi-proyekku-2\outputs\PrescriptionLayout";
    [MenuItem("Tools/VR Training UI/Reflow prescription panels %#F11")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=Target)throw new Exception("Open scene 13 in Edit Mode.");
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        File.Copy(Target,"Backup/PrescriptionLayout_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".unity");
        var w=UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>(true);PrescriptionPanelLayout.Apply(w);
        var cs=new SerializedObject(w.training);
        cs.FindProperty("uiText.initialScanInstruction").stringValue="Review the details, then confirm the prescription.";
        cs.FindProperty("uiText.retryScanInstruction").stringValue="Review the details again, then confirm when ready.";
        cs.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("PRESCRIPTION_REFLOW_SAVED");
    }
    [MenuItem("Tools/VR Training UI/Capture prescription panels in Play Mode %&F12")]
    public static void Check()
    {
        if(!EditorApplication.isPlaying)throw new Exception("Enter Play Mode.");
        var w=UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>();w.StartCoroutine(Run(w));
    }
    private static System.Collections.IEnumerator Run(ClinicalTrainingWorkspace w)
    {
        w.training.StartSession();w.training.TryOpenPatientPrescriptionStation();w.OpenPrescription();
        var root=w.scan.transform;
        w.viewCamera.GetComponentInParent<DesktopFirstPersonController>().enabled=false;
        w.viewCamera.transform.position=root.position-root.forward*2.1f;w.viewCamera.transform.rotation=root.rotation;
        yield return null;w.Refresh();Capture(w,"01-prescription-check");
        w.scan.transform.Find("WorkspaceBack").GetComponent<Button>().onClick.Invoke();
        if(!w.information.gameObject.activeSelf)throw new Exception("Patient info navigation failed");
        w.OpenPrescription();
        w.scan.transform.Find("ConfirmPrescriptionButton").GetComponent<Button>().onClick.Invoke();
        float until=Time.unscaledTime+8;
        while(w.training.CurrentState!=MultiCaseTrainingController.AppState.Result&&Time.unscaledTime<until)yield return null;
        if(w.training.CurrentState!=MultiCaseTrainingController.AppState.Result)throw new Exception("Prescription flow failed");
        w.Refresh();Capture(w,"02-prescription-result");
        Directory.CreateDirectory(Output);File.WriteAllText(Path.Combine(Output,"verification.txt"),"PASS: both panel layouts captured; all visible buttons inside panel bounds and non-overlapping; Patient info Back and original confirmation event reach expected states. Original persistent listeners verified separately.\n");
        Debug.Log("PRESCRIPTION_LAYOUT_CHECK_OK");
    }
    [MenuItem("Tools/VR Training UI/Check patient and loading header margins %&F11")]
    public static void CheckHeaders()
    {
        if(!EditorApplication.isPlaying)throw new Exception("Enter Play Mode.");
        var w=UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>();w.StartCoroutine(HeaderPreviews(w));
    }
    private static System.Collections.IEnumerator HeaderPreviews(ClinicalTrainingWorkspace w)
    {
        w.training.StartSession();w.training.TryOpenPatientPrescriptionStation();
        w.viewCamera.GetComponentInParent<DesktopFirstPersonController>().enabled=false;
        foreach(Canvas c in new[]{w.information,w.analyzing})
        {
            var root=(RectTransform)c.transform;var header=(RectTransform)root.Find("WorkspaceStage");
            float gap=root.rect.yMax-header.anchoredPosition.y-header.rect.height/2;
            if(Mathf.Abs(gap-25)>.1f)throw new Exception("Header margin mismatch: "+c.name);
        }
        w.viewCamera.transform.position=w.information.transform.position-w.information.transform.forward*1.7f;w.viewCamera.transform.rotation=w.information.transform.rotation;
        yield return null;w.Refresh();Capture(w,"03-patient-information-header");
        w.OpenPrescription();w.training.ConfirmPrescriptionReview();
        float until=Time.unscaledTime+5;
        while(w.training.CurrentState!=MultiCaseTrainingController.AppState.Analyzing&&Time.unscaledTime<until)yield return null;
        if(w.training.CurrentState!=MultiCaseTrainingController.AppState.Analyzing)throw new Exception("Loading stage did not appear");
        w.Refresh();w.viewCamera.transform.position=w.analyzing.transform.position-w.analyzing.transform.forward*1.7f;w.viewCamera.transform.rotation=w.analyzing.transform.rotation;
        Canvas.ForceUpdateCanvases();Capture(w,"04-checking-case-data-header");
        Debug.Log("HEADER_MARGINS_CHECK_OK: 25 units inside edge, matching prescription panel");
    }

    private static void Capture(ClinicalTrainingWorkspace w,string name)
    {
        Directory.CreateDirectory(Output);Canvas.ForceUpdateCanvases();
        foreach(Canvas panel in new[]{w.scan,w.result})
        {
            var root=(RectTransform)panel.transform;
            var buttons=panel.GetComponentsInChildren<Button>(true).Where(b=>b.gameObject.activeSelf).ToArray();
            var rectangles=buttons.Select(b=>{
                var r=(RectTransform)b.transform;var corners=new Vector3[4];r.GetWorldCorners(corners);
                var points=corners.Select(p=>root.InverseTransformPoint(p)).ToArray();
                return Rect.MinMaxRect(points.Min(p=>p.x),points.Min(p=>p.y),points.Max(p=>p.x),points.Max(p=>p.y));
            }).ToArray();
            for(int i=0;i<rectangles.Length;i++)
            {
                if(!root.rect.Contains(rectangles[i].min+Vector2.one*.1f)||!root.rect.Contains(rectangles[i].max-Vector2.one*.1f))throw new Exception("Button outside panel: "+buttons[i].name);
                for(int j=i+1;j<rectangles.Length;j++)if(rectangles[i].Overlaps(rectangles[j]))throw new Exception("Overlapping buttons: "+buttons[i].name+" / "+buttons[j].name);
            }
        }
        Camera camera=w.viewCamera;var old=camera.targetTexture;var active=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(1600,1200,24);camera.targetTexture=rt;
        foreach(var t in UnityEngine.Object.FindObjectsOfType<TMP_Text>())t.ForceMeshUpdate();camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(1600,1200,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1200),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image);camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
    }
}
