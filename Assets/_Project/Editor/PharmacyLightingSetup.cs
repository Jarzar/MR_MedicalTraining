using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class PharmacyLightingSetup
{
    const string ScenePath="Assets/Scenes/15_VRDesktopAvatar.unity";
    const string Review="Tools/LightingReview";
    const string AssetsPath="Assets/_Project/Art/PharmacyLighting";

    static void RequireScene()
    {
        if(Application.isPlaying || SceneManager.GetActiveScene().path!=ScenePath)
            throw new Exception("Open scene 15_VRDesktopAvatar in Edit Mode.");
        Directory.CreateDirectory(Review);
    }

    [MenuItem("Tools/Pharmacy Lighting/Audit and capture before %&#F2")]
    public static void Audit()
    {
        RequireScene();
        var text=new StringBuilder();
        text.AppendLine($"Ambient={RenderSettings.ambientMode}; intensity={RenderSettings.ambientIntensity}; quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}; pixelLights={QualitySettings.pixelLightCount}; shadows={QualitySettings.shadows}");
        foreach(var light in UnityEngine.Object.FindObjectsOfType<Light>())
            text.AppendLine($"LIGHT {light.name}: {light.type}, position={light.transform.position}, intensity={light.intensity}, shadows={light.shadows}");
        foreach(var r in UnityEngine.Object.FindObjectsOfType<Renderer>())
        {
            if(r.GetComponentInParent<Canvas>()!=null || r is ParticleSystemRenderer) continue;
            text.AppendLine($"RENDERER {PathOf(r.transform)}; bounds={r.bounds}; cast={r.shadowCastingMode}; receive={r.receiveShadows}");
            foreach(var m in r.sharedMaterials)
                if(m!=null) text.AppendLine($"  MATERIAL {AssetDatabase.GetAssetPath(m)} shader={m.shader.name} color={(m.HasProperty("_Color")?m.color:Color.white)}");
        }
        File.WriteAllText(Review+"/audit-before.txt",text.ToString());
        if(!File.Exists(Review+"/before.png")) Capture("before");
        Debug.Log("PHARMACY_LIGHT_AUDIT_READY");
    }

    static string PathOf(Transform t)=>t.parent!=null?PathOf(t.parent)+"/"+t.name:t.name;

    static void Capture(string name)
    {
        var w=UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>();
        var obj=new GameObject("Lighting review camera"){hideFlags=HideFlags.HideAndDontSave};
        var camera=obj.AddComponent<Camera>();
        camera.fieldOfView=60;camera.nearClipPlane=.05f;camera.farClipPlane=50;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.23f,.25f,.27f);
        camera.allowHDR=false;
        camera.transform.position=w.patient.position+w.patient.forward*3.2f+Vector3.up*1.65f;
        camera.transform.LookAt(w.patient.position+Vector3.up*1.45f);
        var canvases=UnityEngine.Object.FindObjectsOfType<Canvas>().Where(c=>c.enabled).ToArray();
        var target=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
        var previous=RenderTexture.active;
        Texture2D pixels=null;
        try
        {
            foreach(var c in canvases)c.enabled=false;
            camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();
            File.WriteAllBytes(Review+"/"+name+".png",pixels.EncodeToPNG());
        }
        finally
        {
            foreach(var c in canvases)if(c!=null)c.enabled=true;
            RenderTexture.active=previous;camera.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(obj);target.Release();UnityEngine.Object.DestroyImmediate(target);
            if(pixels!=null)UnityEngine.Object.DestroyImmediate(pixels);
        }
    }
    [MenuItem("Tools/Pharmacy Lighting/Apply neutral pharmacy lighting %&#F3")]
    public static void Apply()
    {
        RequireScene();
        if(Lightmapping.isRunning)throw new Exception("A lighting bake is already running.");
        if(GameObject.Find("PharmacyLighting")!=null)throw new Exception("Lighting is already installed; adjust existing lights instead.");
        Directory.CreateDirectory(AssetsPath);AssetDatabase.Refresh();
        foreach(var old in UnityEngine.Object.FindObjectsOfType<Light>())old.enabled=false;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.30f,.30f,.29f);
        RenderSettings.ambientEquatorColor=new Color(.22f,.22f,.21f);
        RenderSettings.ambientGroundColor=new Color(.12f,.12f,.11f);
        RenderSettings.ambientIntensity=1;RenderSettings.skybox=null;RenderSettings.sun=null;
        RenderSettings.subtractiveShadowColor=new Color(.26f,.26f,.25f);
        RenderSettings.reflectionIntensity=.55f;
        var root=new GameObject("PharmacyLighting");
        var materials=new System.Collections.Generic.Dictionary<string,Material>();
        int staticCount=0;
        foreach(var r in UnityEngine.Object.FindObjectsOfType<Renderer>())
        {
            string path=PathOf(r.transform);
            if(r.GetComponentInParent<Canvas>()!=null || !path.StartsWith("VRWorldRoot/") || path.Contains("NavigationPoint"))continue;
            if(r.name=="FloorCollider" || r.name=="Floor") {r.enabled=false;continue;}
            if(r is ParticleSystemRenderer)continue;
            var mats=r.sharedMaterials;
            for(int i=0;i<mats.Length;i++)
            {
                var original=mats[i];if(original==null || original.shader.name!="Standard")continue;
                string id=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(original))+"_"+original.name;
                bool wall=r.name.StartsWith("Wall");bool ceiling=r.name=="Ceiling";bool floor=r.name=="ClinicFloor";
                string category=wall?"Wall":ceiling?"Ceiling":floor?"Floor":"Surface";
                string key=category+"_"+id;
                if(!materials.TryGetValue(key,out var mat))
                {
                    mat=new Material(original);mat.name=category+"_"+original.name;
                    if(wall)mat.color=new Color(.84f,.845f,.83f);
                    if(ceiling)mat.color=new Color(.88f,.88f,.86f);
                    mat.SetFloat("_Glossiness",Mathf.Min(original.GetFloat("_Glossiness"),floor?.20f:wall||ceiling?.08f:.30f));
                    if(wall||ceiling||floor)mat.SetFloat("_Metallic",0);
                    if(path.Contains("RocketboxPatient") && mat.HasProperty("_BumpScale"))
                        mat.SetFloat("_BumpScale",Mathf.Min(mat.GetFloat("_BumpScale"),.4f));
                    string file=System.Text.RegularExpressions.Regex.Replace(key,"[^a-zA-Z0-9_-]","_");
                    AssetDatabase.CreateAsset(mat,AssetsPath+"/"+file+".mat");materials.Add(key,mat);
                }
                mats[i]=mat;
            }
            r.sharedMaterials=mats;r.receiveShadows=true;r.shadowCastingMode=ShadowCastingMode.On;
            if(!(r is MeshRenderer) || path.Contains("PatientNPC") || path.Contains("CaseMedicineOptions") || path.Contains("TrainingTray"))continue;
            var mf=r.GetComponent<MeshFilter>();if(mf==null || mf.sharedMesh==null)continue;
            if(mf.sharedMesh.uv2.Length==0)
            {
                var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);mesh.name=mf.sharedMesh.name+"_Lightmap";
                if(!Unwrapping.GenerateSecondaryUVSet(mesh))throw new Exception("Could not unwrap "+path);
                AssetDatabase.CreateAsset(mesh,AssetsPath+"/Mesh_"+r.GetInstanceID()+".asset");mf.sharedMesh=mesh;
            }
            GameObjectUtility.SetStaticEditorFlags(r.gameObject,GameObjectUtility.GetStaticEditorFlags(r.gameObject)|StaticEditorFlags.ContributeGI);
            staticCount++;
        }
        var panelMaterial=new Material(Shader.Find("Standard")){name="Neutral ceiling diffuser",color=new Color(.94f,.94f,.92f)};
        panelMaterial.EnableKeyword("_EMISSION");panelMaterial.SetColor("_EmissionColor",new Color(1,.98f,.93f)*2);
        panelMaterial.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
        AssetDatabase.CreateAsset(panelMaterial,AssetsPath+"/CeilingDiffuser.mat");
        int count=0;
        foreach(float z in new[]{-4.5f,0,4.5f})foreach(float x in new[]{-3f,3f})
        {
            count++;
            var panel=GameObject.CreatePrimitive(PrimitiveType.Cube);panel.name="Ceiling panel "+count;
            panel.transform.SetParent(root.transform);panel.transform.position=new Vector3(x,4.66f,z);
            panel.transform.localScale=new Vector3(.65f,.035f,1.3f);
            panel.GetComponent<Renderer>().sharedMaterial=panelMaterial;
            panel.GetComponent<Collider>().enabled=false;
            GameObjectUtility.SetStaticEditorFlags(panel,StaticEditorFlags.ContributeGI);
            bool mixed=(x<0 && z!=0)||(x>0 && z==0);
            var obj=new GameObject("Ceiling light "+count+(mixed?" - dynamic shadows":" - baked"));obj.transform.SetParent(root.transform);
            obj.transform.position=new Vector3(x,4.60f,z);
            Vector3 aim=new Vector3(x,0,z);
            if(x<0 && z<0)aim=UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>().patient.position+Vector3.up*1.2f;
            obj.transform.rotation=Quaternion.LookRotation(aim-obj.transform.position);
            var light=obj.AddComponent<Light>();light.type=LightType.Spot;light.spotAngle=110;light.innerSpotAngle=80;
            light.range=10;light.intensity=(x<0 && z<0)?2.8f:2.4f;
            light.color=new Color(1,.98f,.94f);light.bounceIntensity=1;
            light.lightmapBakeType=mixed?LightmapBakeType.Mixed:LightmapBakeType.Baked;
            light.shadows=mixed?LightShadows.Soft:LightShadows.None;
            light.shadowStrength=.8f;light.shadowBias=.025f;light.shadowNormalBias=.12f;light.shadowNearPlane=.1f;
            light.shadowResolution=LightShadowResolution.High;
        }
        var probes=new GameObject("Interior light probes");probes.transform.SetParent(root.transform);
        var group=probes.AddComponent<LightProbeGroup>();
        var positions=new System.Collections.Generic.List<Vector3>();
        foreach(float x in new[]{-4.5f,0,4.5f})foreach(float z in new[]{-6f,-2f,2f,6f})foreach(float y in new[]{.5f,1.6f,3.4f})positions.Add(new Vector3(x,y,z));
        group.probePositions=positions.ToArray();
        var settings=new LightingSettings {name="Pharmacy neutral interior",autoGenerate=false,bakedGI=true,realtimeGI=false,
            lightmapper=LightingSettings.Lightmapper.ProgressiveCPU,lightmapResolution=8,lightmapMaxSize=1024,
            directSampleCount=32,indirectSampleCount=64,environmentSampleCount=32,maxBounces=2,
            ao=true,aoMaxDistance=.35f,aoExponentIndirect=1.15f,aoExponentDirect=0,mixedBakeMode=MixedLightingMode.Shadowmask};
        AssetDatabase.CreateAsset(settings,AssetsPath+"/PharmacyInterior.lighting");Lightmapping.lightingSettings=settings;
        var reflection=new GameObject("Interior reflection");reflection.transform.SetParent(root.transform);reflection.transform.position=new Vector3(0,2,0);
        var probe=reflection.AddComponent<ReflectionProbe>();probe.mode=ReflectionProbeMode.Baked;probe.resolution=128;
        probe.size=new Vector3(12,4.6f,16);probe.boxProjection=true;probe.intensity=.65f;probe.nearClipPlane=.1f;probe.farClipPlane=30;
        probe.clearFlags=ReflectionProbeClearFlags.SolidColor;probe.backgroundColor=new Color(.16f,.16f,.15f);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        FinishRealtime();
    }

    [Serializable]
    sealed class Tuning
    {
        public float ambientSky=.64f, ambientEquator=.52f, ambientGround=.30f;
        public float key=1.25f, other=1.0f, bounce=.45f;
    }

    [MenuItem("Tools/Pharmacy Lighting/Finish lightweight lighting %&#F4")]
    public static void FinishRealtime()
    {
        RequireScene();
        if(Lightmapping.isRunning) Lightmapping.Cancel();
        LightmapSettings.lightmaps=Array.Empty<LightmapData>();
        if(Lightmapping.lightingSettings!=null)
        {
            Lightmapping.lightingSettings.autoGenerate=false;
            Lightmapping.lightingSettings.bakedGI=false;
            Lightmapping.lightingSettings.realtimeGI=false;
            EditorUtility.SetDirty(Lightmapping.lightingSettings);
        }
        RenderSettings.ambientMode=AmbientMode.Trilight;
        string tuningPath=Review+"/tuning.json";
        var tuning=File.Exists(tuningPath)?JsonUtility.FromJson<Tuning>(File.ReadAllText(tuningPath)):new Tuning();
        RenderSettings.ambientSkyColor=new Color(tuning.ambientSky,tuning.ambientSky,tuning.ambientSky*.98f);
        RenderSettings.ambientEquatorColor=new Color(tuning.ambientEquator,tuning.ambientEquator,tuning.ambientEquator*.98f);
        RenderSettings.ambientGroundColor=new Color(tuning.ambientGround,tuning.ambientGround,tuning.ambientGround*.98f);
        var root=GameObject.Find("PharmacyLighting");
        foreach(var renderer in UnityEngine.Object.FindObjectsOfType<Renderer>())
        {
            if(renderer.GetComponentInParent<Canvas>()!=null)continue;
            renderer.lightmapIndex=-1;
            renderer.lightProbeUsage=LightProbeUsage.Off;
        }
        foreach(var light in root.GetComponentsInChildren<Light>())
        {
            light.lightmapBakeType=LightmapBakeType.Realtime;
            light.intensity=light.name.Contains("light 1")?tuning.key:tuning.other;
            light.renderMode=light.shadows==LightShadows.None?LightRenderMode.ForceVertex:LightRenderMode.ForcePixel;
            light.color=new Color(1,.99f,.97f);
        }
        if(root.transform.Find("Soft room bounce")==null)
        {
            var bounce=new GameObject("Soft room bounce");bounce.transform.SetParent(root.transform);
            bounce.transform.position=new Vector3(0,3.5f,0);
            var fill=bounce.AddComponent<Light>();fill.type=LightType.Point;fill.range=16;fill.intensity=.35f;
            fill.color=new Color(1,.99f,.97f);fill.shadows=LightShadows.None;fill.renderMode=LightRenderMode.ForceVertex;
        }
        root.transform.Find("Soft room bounce").GetComponent<Light>().intensity=tuning.bounce;
        var probe=GameObject.Find("Interior reflection").GetComponent<ReflectionProbe>();
        string path=AssetsPath+"/InteriorReflection.exr";
        foreach(var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
        {
            string rp=PathOf(r.transform);
            if(r.enabled && r.GetComponentInParent<Canvas>()==null && (rp.StartsWith("VRWorldRoot/") || rp.StartsWith("PharmacyLighting/")) && !rp.Contains("NavigationPoint") && !rp.Contains("CaseMedicineOptions") && !rp.Contains("TrainingTray"))
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,GameObjectUtility.GetStaticEditorFlags(r.gameObject)|StaticEditorFlags.ReflectionProbeStatic);
        }
        var reflectionCanvases=UnityEngine.Object.FindObjectsOfType<Canvas>().Where(c=>c.enabled).ToArray();
        bool reflected;
        try {foreach(var c in reflectionCanvases)c.enabled=false;reflected=Lightmapping.BakeReflectionProbe(probe,path);}
        finally {foreach(var c in reflectionCanvases)if(c!=null)c.enabled=true;}
        if(reflected)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            probe.bakedTexture=AssetDatabase.LoadAssetAtPath<Texture>(path);
        }
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        EditorApplication.delayCall+=()=>Capture("after");
        string result=$"PHARMACY_LIGHT_READY: mode=realtime+neutral ambient; bakedGI=false (system memory limit); reflection={reflected}; active lights={UnityEngine.Object.FindObjectsOfType<Light>().Count(l=>l.enabled)}; shadow lights={root.GetComponentsInChildren<Light>().Count(l=>l.shadows!=LightShadows.None)}; floor colliders retained";
        File.WriteAllText(Review+"/validation.txt",result);File.WriteAllText(tuningPath,JsonUtility.ToJson(tuning,true));Debug.Log(result);
    }
}
