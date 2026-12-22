using TMPro;
using UnityEngine;

// Presentation only: the existing mouse interactor still owns selection and label text.
[DisallowMultipleComponent]
public sealed class ClinicalMedicineTooltip : MonoBehaviour
{
    [SerializeField] private MultiCaseTrainingController controller;
    [SerializeField] private CanvasGroup group;
    [SerializeField] private RectTransform hud;
    [SerializeField] private TMP_Text label;

    private void LateUpdate()
    {
        bool visible = controller != null && controller.CanSelectMedicineFromShelf() &&
            label != null && label.gameObject.activeSelf;
        group.alpha = visible ? 1f : 0f;
        group.blocksRaycasts = false;
        if (!visible) return;
        Canvas canvas = hud.GetComponent<Canvas>();
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, Input.mousePosition,
            camera, out Vector2 point)) return;
        RectTransform box = (RectTransform)transform;
        Vector2 half = box.sizeDelta * 0.5f;
        point += new Vector2(half.x + 24f, half.y + 24f);
        point.x = Mathf.Clamp(point.x, hud.rect.xMin + half.x + 24f, hud.rect.xMax - half.x - 24f);
        point.y = Mathf.Clamp(point.y, hud.rect.yMin + half.y + 24f, hud.rect.yMax - half.y - 120f);
        box.anchoredPosition = point;
    }
}
