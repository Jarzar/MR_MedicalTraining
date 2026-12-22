using System;
using System.Collections.Generic;
using UnityEngine;

// Presentation only. Mouth motion follows the actual AudioSource, not AI loading.
[DefaultExecutionOrder(1500)]
public sealed class PatientAvatarMotion : MonoBehaviour
{
    public AudioSource patientAudio;
    private readonly List<Tuple<SkinnedMeshRenderer,int>> mouths = new List<Tuple<SkinnedMeshRenderer,int>>();
    private readonly List<Tuple<SkinnedMeshRenderer,int>> eyelids = new List<Tuple<SkinnedMeshRenderer,int>>();
    private readonly float[] samples = new float[256];
    private float mouth, nextBlink, blinkStarted = -10;
    public int MouthShapeCount => mouths.Count;
    public int BlinkShapeCount => eyelids.Count;
    public float MouthWeight => mouth;

    private void Awake()
    {
        foreach (var mesh in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (mesh.sharedMesh == null) continue;
            bool foundMouth = false;
            for (int i=0; i<mesh.sharedMesh.blendShapeCount; i++)
            {
                string n = mesh.sharedMesh.GetBlendShapeName(i).ToLowerInvariant();
                if (n.Contains("ak_09_eyeblinkleft") || n.Contains("ak_10_eyeblinkright")) eyelids.Add(Tuple.Create(mesh,i));
                if (!foundMouth && (n.Contains("jawopen") || n.Contains("mouthopen") || n.Contains("viseme_aa") || n.EndsWith(".aa") || n.Contains("au26")))
                { mouths.Add(Tuple.Create(mesh,i)); foundMouth = true; }
            }
        }
        nextBlink = Time.unscaledTime + UnityEngine.Random.Range(2.5f,5f);
    }

    private void LateUpdate()
    {
        float target = 0;
        if (patientAudio != null && patientAudio.isPlaying)
        {
            // Read the playing clip so mouth motion is independent of speaker volume.
            if(patientAudio.clip==null || !patientAudio.clip.GetData(samples,patientAudio.timeSamples))
                patientAudio.GetOutputData(samples,0);
            float sum = 0; foreach (float s in samples) sum += s*s;
            target = Mathf.Clamp(Mathf.Sqrt(sum/samples.Length)*350,0,60);
        }
        mouth = Mathf.Lerp(mouth,target,1-Mathf.Exp(-18*Time.unscaledDeltaTime));
        foreach (var m in mouths) m.Item1.SetBlendShapeWeight(m.Item2,mouth);
        if (Time.unscaledTime >= nextBlink)
        { blinkStarted=Time.unscaledTime; nextBlink=blinkStarted+UnityEngine.Random.Range(3,6); }
        float t=(Time.unscaledTime-blinkStarted)/.18f;
        float blink=t>=0 && t<=1 ? (1-Mathf.Abs(t*2-1))*100 : 0;
        foreach(var e in eyelids) e.Item1.SetBlendShapeWeight(e.Item2,blink);
    }
    private void OnDisable()
    {
        mouth=0;
        foreach(var m in mouths) if(m.Item1!=null) m.Item1.SetBlendShapeWeight(m.Item2,0);
        foreach(var e in eyelids) if(e.Item1!=null) e.Item1.SetBlendShapeWeight(e.Item2,0);
    }
}
