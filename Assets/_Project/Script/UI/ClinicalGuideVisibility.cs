using UnityEngine;

// Keeps navigation guidance out of the way while a station's UI is open.
// Reads visibility only; the training controller still owns the workflow.
[DisallowMultipleComponent]
public sealed class ClinicalGuideVisibility : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private GameObject[] stationPanels;

    private void LateUpdate() => Refresh();

    public void Refresh()
    {
        bool stationOpen = false;
        foreach (GameObject panel in stationPanels)
            stationOpen |= panel != null && panel.activeInHierarchy;
        group.alpha = stationOpen ? 0 : 1;
        group.blocksRaycasts = false;
        group.interactable = false;
    }
}
