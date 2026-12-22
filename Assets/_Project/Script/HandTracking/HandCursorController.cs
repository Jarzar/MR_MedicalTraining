using UnityEngine;
using UnityEngine.UI;

public class HandCursorController : MonoBehaviour
{
    [SerializeField]
    private MediaPipeHandClient handClient;

    [SerializeField]
    private RectTransform cursor;

    [SerializeField]
    private RectTransform canvasRect;

    [SerializeField]
    private Image cursorImage;

    [Header("Movement")]
    [SerializeField]
    private float smoothing = 14f;

    [SerializeField]
    private float xScale = 1f;

    [SerializeField]
    private float yScale = 1f;

    [SerializeField]
    private float xOffset;

    [SerializeField]
    private float yOffset;

    public bool HasHand => handClient != null && handClient.HasHand;
    public bool IsPinching => HasHand && handClient.IsPinching;
    public Vector2 ScreenPosition { get; private set; }

    private void Awake()
    {
        if (cursorImage != null)
        {
            cursorImage.raycastTarget = false;
        }
    }

    private void Update()
    {
        if (cursor == null || canvasRect == null)
        {
            return;
        }

        if (!HasHand)
        {
            cursor.gameObject.SetActive(false);
            return;
        }

        cursor.gameObject.SetActive(true);

        Vector3 tip = handClient.IndexTip;

        float normalizedX = Mathf.Clamp01(
            ((tip.x - 0.5f) * xScale) + 0.5f + xOffset
        );

        float normalizedY = Mathf.Clamp01(
            ((tip.y - 0.5f) * yScale) + 0.5f + yOffset
        );

        Vector2 target = new Vector2(
            (normalizedX - 0.5f) * canvasRect.rect.width,
            (0.5f - normalizedY) * canvasRect.rect.height
        );

        float t = 1f - Mathf.Exp(
            -smoothing * Time.unscaledDeltaTime
        );

        cursor.anchoredPosition = Vector2.Lerp(
            cursor.anchoredPosition,
            target,
            t
        );

        ScreenPosition = new Vector2(
            normalizedX * Screen.width,
            (1f - normalizedY) * Screen.height
        );

        if (cursorImage != null)
        {
            cursorImage.color = IsPinching
                ? new Color(1f, 0.8f, 0.15f, 1f)
                : new Color(0.3f, 0.9f, 1f, 1f);
        }

        cursor.localScale = IsPinching
            ? Vector3.one * 0.75f
            : Vector3.one;
    }
}
