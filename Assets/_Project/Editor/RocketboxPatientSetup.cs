using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RocketboxPatientSetup
{
    const string Root="Assets/ThirdParty/MicrosoftRocketbox";
    const string Model=Root+"/Female_Adult_01/Export/Female_Adult_01_facial.fbx";
    const string Idle=Root+"/Animations/f_idle_breathe_01.max.fbx";
    const string Generated="Assets/_Project/Art/PatientRocketbox";

    [MenuItem("Tools/Patient Avatar/Install Rocketbox patient %&#F7")]
    public static void Install()
    {
        if(Application.isPlaying) throw new Exception("Exit Play Mode before installation.");
        if(EditorSceneManager.GetActiveScene().path!="Assets/Scenes/15_VRDesktopAvatar.unity")
            throw new Exception("Open scene 15_VRDesktopAvatar first.");
        var workspace=UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>();
        if(workspace==null || workspace.patient==null) throw new Exception("Missing patient workspace.");

        Directory.CreateDirectory(Generated);
        AssetDatabase.Refresh();
        foreach(string path in AssetDatabase.FindAssets("t:Texture2D",new[]{Root}).Select(AssetDatabase.GUIDToAssetPath))
        {
            var ti=(TextureImporter)AssetImporter.GetAtPath(path);
            ti.maxTextureSize=2048;
            if(path.Contains("normal")) ti.textureType=TextureImporterType.NormalMap;
            if(ti.importSettingsMissing || ti.maxTextureSize!=2048) ti.SaveAndReimport();
        }
        foreach(string path in new[]{Model,Idle})
        {
            var mi=(ModelImporter)AssetImporter.GetAtPath(path);
            mi.animationType=ModelImporterAnimationType.Generic;
            mi.importBlendShapes=true;
            mi.importAnimation=path==Idle;
            mi.SaveAndReimport();
        }
        var motion=(ModelImporter)AssetImporter.GetAtPath(Idle);
        var clips=motion.defaultClipAnimations;
        foreach(var c in clips){c.loopTime=true;c.lockRootPositionXZ=true;c.lockRootHeightY=true;c.lockRootRotation=true;}
        motion.clipAnimations=clips;motion.SaveAndReimport();
        var clip=AssetDatabase.LoadAllAssetsAtPath(Idle).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__"));
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(Generated+"/PatientIdle.controller");
        if(controller==null) {controller=AnimatorController.CreateAnimatorControllerAtPath(Generated+"/PatientIdle.controller");controller.AddMotion(clip);}
        var root=workspace.patient;
        foreach(Transform old in root) if(old.name!="RocketboxPatient") old.gameObject.SetActive(false);
        var existing=root.Find("RocketboxPatient");
        var character=existing!=null ? existing.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model),root);
        character.name="RocketboxPatient";
        character.transform.localPosition=Vector3.zero;
        character.transform.localRotation=Quaternion.identity;
        foreach(var r in character.GetComponentsInChildren<Renderer>(true))
        {
            string lower=r.name.ToLowerInvariant();
            // Facial export includes all four geometry levels. Keep the detailed face only once.
            if(lower.Contains("poly") && !lower.Contains("hipoly")) r.gameObject.SetActive(false);
            var materials=r.sharedMaterials;
            for(int i=0;i<materials.Length;i++)
            {
                string n=materials[i]!=null ? materials[i].name.ToLowerInvariant() : lower;
                string kind=n.Contains("opacity")||n.Contains("hair") ? "opacity" : n.Contains("head") ? "head" : "body";
                string path=Generated+"/"+kind+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(mat==null)
                {
                    mat=new Material(Shader.Find("Standard"));mat.name=kind;
                    mat.color=Color.white;mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Female_Adult_01/Textures/f001_"+kind+"_color.tga");
                    mat.SetFloat("_Glossiness",.15f);
                    var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Female_Adult_01/Textures/f001_"+kind+"_normal.tga");
                    if(normal!=null){mat.SetTexture("_BumpMap",normal);mat.EnableKeyword("_NORMALMAP");}
                    if(kind=="opacity") {mat.SetFloat("_Mode",1);mat.SetFloat("_Cutoff",.35f);mat.SetOverrideTag("RenderType","TransparentCutout");mat.EnableKeyword("_ALPHATEST_ON");mat.renderQueue=2450;}
                    AssetDatabase.CreateAsset(mat,path);
                }
                materials[i]=mat;
            }
            r.sharedMaterials=materials;
        }
        character.transform.localScale=Vector3.one;
        Bounds bounds=GeometryBounds(character);
        character.transform.localScale*=1.7f/bounds.size.y;
        bounds=GeometryBounds(character);
        character.transform.position+=Vector3.up*(root.position.y-bounds.min.y);
        // Keep this character's proportions while mapping native idle curves to its rig.
        var adapted=AssetDatabase.LoadAssetAtPath<AnimationClip>(Generated+"/PatientIdle.anim");
        if(adapted==null){adapted=new AnimationClip();AssetDatabase.CreateAsset(adapted,Generated+"/PatientIdle.anim");}
        adapted.ClearCurves();adapted.frameRate=clip.frameRate;
        var bonePaths=character.GetComponentsInChildren<Transform>(true)
            .GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>AnimationUtility.CalculateTransformPath(g.First(),character.transform));
        int mapped=0;
        foreach(var binding in AnimationUtility.GetCurveBindings(clip))
        {
            string bone=binding.path.Split('/').Last();
            if(!bonePaths.TryGetValue(bone,out string target))continue;
            var curve=AnimationUtility.GetEditorCurve(clip,binding);
            if(binding.propertyName.Contains("Scale") || binding.propertyName.Contains("Position"))
            {
                var transform=character.transform.Find(target);
                if(transform==null || curve.length==0) continue;
                int axis=binding.propertyName.EndsWith(".x")?0:binding.propertyName.EndsWith(".y")?1:2;
                bool scale=binding.propertyName.Contains("Scale");
                float rest=scale?transform.localScale[axis]:transform.localPosition[axis];
                float initial=curve.keys[0].value;
                float factor=scale && Mathf.Abs(initial)>.0001f ? rest/initial : 1;
                var keys=curve.keys;
                for(int k=0;k<keys.Length;k++)
                {
                    keys[k].value=scale ? keys[k].value*factor : rest+keys[k].value-initial;
                    keys[k].inTangent*=factor;keys[k].outTangent*=factor;
                }
                curve.keys=keys;
            }
            else if(!binding.propertyName.Contains("Rotation"))continue;
            var mappedBinding=binding;mappedBinding.path=target;
            AnimationUtility.SetEditorCurve(adapted,mappedBinding,curve);mapped++;

        }
        var settings=AnimationUtility.GetAnimationClipSettings(adapted);settings.loopTime=true;
        AnimationUtility.SetAnimationClipSettings(adapted,settings);
        controller.layers[0].stateMachine.states[0].state.motion=adapted;
        EditorUtility.SetDirty(controller);EditorUtility.SetDirty(adapted);
        var animator=character.GetComponent<Animator>();
        if(animator==null) animator=character.AddComponent<Animator>();
        animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
        var face=character.GetComponent<PatientAvatarMotion>();
        if(face==null) face=character.AddComponent<PatientAvatarMotion>();
        face.patientAudio=root.GetComponent<AudioSource>();
        var report=new StringBuilder();
        report.AppendLine("Model: "+Model+"; actual geometry="+GeometryBounds(character)+"; idle curves="+mapped);
        foreach(var t in character.GetComponentsInChildren<Transform>(true)) if(t.name.Contains("Spine")) report.AppendLine("Bone: "+t.name);
        foreach(var mesh in character.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            report.AppendLine(mesh.name+": "+mesh.sharedMesh.vertexCount+" vertices");
            for(int i=0;i<mesh.sharedMesh.blendShapeCount;i++)report.AppendLine("  "+mesh.sharedMesh.GetBlendShapeName(i));
        }
        File.WriteAllText("Tools/rocketbox-install-report.txt",report.ToString());
        EditorUtility.SetDirty(character);EditorSceneManager.MarkSceneDirty(character.scene);
        AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(character.scene);
        Selection.activeGameObject=character;
        Debug.Log("ROCKETBOX_INSTALLED; "+report);
    }
    static Bounds GeometryBounds(GameObject model)
    {
        Bounds bounds=new Bounds();bool first=true;
        foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var baked=new Mesh();renderer.BakeMesh(baked);
            foreach(var point in baked.vertices)
            {
                Vector3 world=renderer.transform.TransformPoint(point);
                if(first){bounds=new Bounds(world,Vector3.zero);first=false;}else bounds.Encapsulate(world);
            }
            UnityEngine.Object.DestroyImmediate(baked);
        }
        if(first || bounds.size.y<.001f)throw new Exception("Invalid patient geometry bounds.");
        return bounds;
    }

}
