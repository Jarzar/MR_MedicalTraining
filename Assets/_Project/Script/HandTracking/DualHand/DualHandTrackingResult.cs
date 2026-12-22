using System;

[Serializable]
public class HandLandmarkData
{
    public float x;
    public float y;
    public float z;
}

[Serializable]
public class TrackedHandData
{
    public string handedness;
    public float score;
    public bool pinch;
    public float pinchRatio;

    public HandLandmarkData[] landmarks;
    public HandLandmarkData[] worldLandmarks;
}

[Serializable]
public class DualHandTrackingResult
{
    public long timestamp;
    public TrackedHandData[] hands;
}