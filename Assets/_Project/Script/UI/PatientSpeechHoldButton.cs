using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PatientSpeechHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public PatientSpeechInput input;
    public void OnPointerDown(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left && GetComponent<Button>().IsInteractable()) input.BeginRecording();
    }
    public void OnPointerUp(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left) input.EndRecording();
    }
}
