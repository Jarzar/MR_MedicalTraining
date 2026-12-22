using System;

[Serializable]
public class HandPoint
{
    public float x;
    public float y;
    public float z;
}

[Serializable]
public class HandTrackingResult
{
    public bool handDetected;
    public string handedness;
    public HandPoint indexTip;
    public HandPoint thumbTip;
    public bool pinching;
    public float pinchRatio;
    public float confidence;
    public long timestamp;
}