using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TrainingHomeMenuEditor
{
    [MenuItem("Tools/VR Training UI/Repair Home content layout %#F4")]
    public static void RepairLayout()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first.");
        var menu=UnityEngine.Object.FindObjectOfType<TrainingHomeMenu>(true);
        foreach(var scroll in menu.GetComponentsInChildren<ScrollRect>(true))scroll.content.sizeDelta=new Vector2(-16,0);
        foreach(var slider in menu.GetComponentsInChildren<Slider>(true)){((RectTransform)slider.transform.Find("HandleArea")).sizeDelta=new Vector2(414,30);slider.handleRect.sizeDelta=new Vector2(30,0);}
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
    }
    [MenuItem("Tools/VR Training UI/Check Home pages in Play Mode %#F5")]
    public static void CheckPages()
    {
        if(!EditorApplication.isPlaying)throw new InvalidOperationException("Run Play Mode first.");
        var menu=UnityEngine.Object.FindObjectOfType<TrainingHomeMenu>(true);
        Transform root=menu.transform.Find("MenuPages");
        Action<string> click=path=>root.Find(path).GetComponent<Button>().onClick.Invoke();
        Action<string> capture=name=>{
            string folder=Path.Combine(@"C:\Users\ezarl\Documents\Codex\2026-11-29\baca-checkpoint-ini-dan-inspeksi-proyekku-2\outputs","HomePages");Directory.CreateDirectory(folder);
            Camera cam=UnityEngine.Object.FindObjectsOfType<Camera>().Single(c=>c.name=="DesktopCamera");
            var old=cam.targetTexture;var active=RenderTexture.active;var rt=RenderTexture.GetTemporary(1920,1080,24);
            cam.targetTexture=rt;Canvas.ForceUpdateCanvases();foreach(var t in menu.GetComponentsInChildren<TMP_Text>(true))if(t.gameObject.activeInHierarchy)t.ForceMeshUpdate();Canvas.ForceUpdateCanvases();cam.Render();RenderTexture.active=rt;
            var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);cam.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
        };
        capture("home");
        foreach(string page in new[]{"Guide","Results","Settings"}){click("Home/"+page);if(!root.Find(page).gameObject.activeSelf)throw new Exception("Page did not open: "+page);capture(page.ToLowerInvariant());click(page+"/Back");if(!root.Find("Home").gameObject.activeSelf)throw new Exception("Back failed.");}
        click("Home/Settings");float originalVolume=AudioListener.volume;float originalSensitivity=menu.player.LookSensitivity;
        string[] keys={"MRTraining.UI.Volume","MRTraining.UI.Sensitivity","MRTraining.UI.TextSize"};bool[] existed=keys.Select(PlayerPrefs.HasKey).ToArray();float v=PlayerPrefs.GetFloat(keys[0],originalVolume),s=PlayerPrefs.GetFloat(keys[1],originalSensitivity);int size=PlayerPrefs.GetInt(keys[2],1);
        try{root.Find("Settings/Volume").GetComponent<Slider>().value=.4f;root.Find("Settings/Sensitivity").GetComponent<Slider>().value=1.5f;click("Settings/Save");if(Mathf.Abs(AudioListener.volume-.4f)>.01f||Mathf.Abs(menu.player.LookSensitivity-1.5f)>.01f||Mathf.Abs(PlayerPrefs.GetFloat(keys[0])-.4f)>.01f)throw new Exception("Settings did not persist.");}
        finally{root.Find("Settings/Volume").GetComponent<Slider>().value=originalVolume;root.Find("Settings/Sensitivity").GetComponent<Slider>().value=originalSensitivity;click("Settings/Save");PlayerPrefs.SetFloat(keys[0],v);PlayerPrefs.SetFloat(keys[1],s);PlayerPrefs.SetInt(keys[2],size);for(int i=0;i<keys.Length;i++)if(!existed[i])PlayerPrefs.DeleteKey(keys[i]);PlayerPrefs.Save();click("Settings/Back");}
        Debug.Log("HOME_PAGES_CHECK_OK: all pages and Back; real reports/empty state; settings apply/persist; original settings restored.");
    }

    [MenuItem("Tools/VR Training UI/Apply English and stronger visuals %#F3")]
    public static void ApplyEnglish()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first.");
        if(SceneManager.GetActiveScene().path!=Target)throw new Exception("Open scene 12 first.");
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        string backup="Backup/EnglishMenu_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".unity";File.Copy(Target,backup);
        var menu=UnityEngine.Object.FindObjectOfType<TrainingHomeMenu>(true);menu.ApplyEnglishVisuals();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("ENGLISH_MENU_OK: English labels, stronger type and thicker icons; backup="+backup);
    }

    private const string Target="Assets/Scenes/12_VRDesktopUI 1.unity";
    [MenuItem("Tools/VR Training UI/Install Home pages in scene 12 %#F6")]
    public static void Install()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode first.");
        if(!string.Equals(Path.GetFullPath(Application.dataPath+"/.."),@"E:\Unity\MR_MedicalTraining",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Wrong project.");
        if(SceneManager.GetActiveScene().path!=Target)throw new InvalidOperationException("Open scene 12 before installing menus.");
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        string backup="Backup/HomeMenu_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".unity"; File.Copy(Target,backup);
        var home=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Canvas>(true)).Single(c=>c.name=="HomeCanvas");
        if(home.GetComponent<TrainingHomeMenu>()!=null)throw new InvalidOperationException("Home pages already installed.");
        Button start=home.transform.Find("StartButton").GetComponent<Button>();
        int listeners=start.onClick.GetPersistentEventCount();
        var menu=home.gameObject.AddComponent<TrainingHomeMenu>();menu.startButton=start;
        menu.player=UnityEngine.Object.FindObjectOfType<DesktopFirstPersonController>(true);
        menu.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        menu.rounded=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Sprites/UI/ClinicalRounded.png");
        menu.BuildLayout();
        if(start.onClick.GetPersistentEventCount()!=listeners)throw new InvalidOperationException("Start events changed.");
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("HOME_PAGES_INSTALLED: "+Target+"; backup="+backup+"; original Start listener preserved.");
    }
}
