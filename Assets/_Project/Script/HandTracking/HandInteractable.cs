using UnityEngine;
using UnityEngine.Events;

public class HandInteractable : MonoBehaviour
{
    [SerializeField]
    private Transform visualRoot;

    [SerializeField]
    private float highlightedScale = 1.12f;

    [SerializeField]
    private UnityEvent onPinch;

    private Vector3 normalScale;

    private void Awake()
    {
        if (visualRoot == null)
            visualRoot = transform;

        normalScale = visualRoot.localScale;
    }

    public void SetHighlighted(bool highlighted)
    {
        visualRoot.localScale = highlighted
            ? normalScale * highlightedScale
            : normalScale;
    }

    public void Activate()
    {
        onPinch.Invoke();
    }
}