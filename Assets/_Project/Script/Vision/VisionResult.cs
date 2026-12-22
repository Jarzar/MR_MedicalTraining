
using System;

[Serializable]
public class VisionResult
{
    public string label;
    public float confidence;
    public float latency_ms;
    public bool is_unknown;
}