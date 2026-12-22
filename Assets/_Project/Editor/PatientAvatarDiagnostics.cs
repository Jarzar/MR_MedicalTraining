using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class PatientAvatarDiagnostics
{
    [MenuItem("Tools/Patient Avatar/Preview patient at eye height %&#F5")]
    public static void Preview()
    {
        PatientSpeechDiagnostics.OpenConversation();
        var w=UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>();
        var cam=w.viewCamera.transform;var player=cam.parent;
        var controller=player.GetComponent<CharacterController>();
        bool active=controller!=null && controller.enabled;if(controller!=null)controller.enabled=false;
        var target=w.patient.position+w.patient.forward*2.0f+Vector3.up*1.6f;
        player.position+=target-cam.position;
        player.rotation=Quaternion.LookRotation(-w.patient.forward,Vector3.up);
        cam.localRotation=Quaternion.identity;
        if(controller!=null)controller.enabled=active;
    }

    [MenuItem("Tools/Patient Avatar/Check motion and audio %&#F12")]
    public static void Check()
    {
        if(!Application.isPlaying) throw new Exception("Enter Play Mode first.");
        var face=UnityEngine.Object.FindObjectOfType<PatientAvatarMotion>();
        if(face==null || face.MouthShapeCount==0 || face.BlinkShapeCount!=2) throw new Exception("Missing face bindings.");
        var animator=face.GetComponent<Animator>();
        if(animator==null || animator.runtimeAnimatorController==null) throw new Exception("Missing idle controller.");
        var bones=face.GetComponentsInChildren<Transform>().Where(t=>t.name.Contains("Bip01")).ToArray();
        var rotations=bones.Select(t=>t.localRotation).ToArray();
        var scales=bones.Select(t=>t.localScale).ToArray();
        var positions=bones.Select(t=>t.localPosition).ToArray();
        Vector3 origin=face.transform.position;
        var samples=new float[24000];
        for(int i=0;i<samples.Length;i++) samples[i]=Mathf.Sin(i*2*Mathf.PI*220/24000)*.1f;
        var clip=AudioClip.Create("Avatar motion diagnostic",samples.Length,1,24000,false);
        clip.SetData(samples,0);face.patientAudio.clip=clip;face.patientAudio.Play();
        double deadline=EditorApplication.timeSinceStartup+7;
        float peak=0, movement=0, blink=0;
        EditorApplication.CallbackFunction step=null;
        step=()=>{
            if(!Application.isPlaying || face==null){EditorApplication.update-=step;UnityEngine.Object.DestroyImmediate(clip);return;}
            peak=Mathf.Max(peak,face.MouthWeight);
            for(int i=0;i<bones.Length;i++) { movement=Mathf.Max(movement,Quaternion.Angle(rotations[i],bones[i].localRotation)); movement=Mathf.Max(movement,Vector3.Distance(scales[i],bones[i].localScale)*1000); movement=Mathf.Max(movement,Vector3.Distance(positions[i],bones[i].localPosition)*1000); }
            foreach(var mesh in face.GetComponentsInChildren<SkinnedMeshRenderer>())
                for(int i=0;i<mesh.sharedMesh.blendShapeCount;i++)
                    if(mesh.sharedMesh.GetBlendShapeName(i).Contains("AK_09_EyeBlinkLeft"))blink=Mathf.Max(blink,mesh.GetBlendShapeWeight(i));
            if(EditorApplication.timeSinceStartup<deadline)return;
            EditorApplication.update-=step;
            float drift=Vector3.Distance(origin,face.transform.position);
            bool ok=peak>1 && movement>.01f && blink>1 && drift<.02f && face.MouthWeight<1;
            string result=$"AVATAR_MOTION_{(ok?"OK":"FAILED")}: mouthPeak={peak}, blinkPeak={blink}, boneMotion={movement}, rootDrift={drift}, mouthRest={face.MouthWeight}; camera={UnityEngine.Object.FindObjectOfType<ClinicalTrainingWorkspace>().viewCamera.transform.position}; head={bones.FirstOrDefault(t=>t.name=="Bip01 Head")?.position}";
            File.WriteAllText("Tools/rocketbox-runtime-check.txt",result);
            if(ok)Debug.Log(result);else Debug.LogError(result);
            face.patientAudio.Stop();face.patientAudio.clip=null;UnityEngine.Object.DestroyImmediate(clip);
        };
        EditorApplication.update+=step;
    }
}
