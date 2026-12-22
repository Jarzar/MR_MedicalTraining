using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class HandPointerInteractor : MonoBehaviour
{
    [SerializeField]
    private HandCursorController handCursor;

    [SerializeField]
    private Camera interactionCamera;

    [SerializeField]
    private LayerMask interactionLayer;

    [SerializeField]
    private float maxDistance = 10f;

    [SerializeField]
    private float pinchCooldown = 0.5f;

    [SerializeField]
    private bool logDebug = true;

    private readonly List<RaycastResult> results = new List<RaycastResult>();
    private PointerEventData pointerData;
    private Button currentButton;
    private HandInteractable currentTarget;
    private bool previousPinch;
    private float lastActivationTime = -10f;

    private void Update()
    {
        if (handCursor == null || !handCursor.HasHand)
        {
            ClearButton();
            ClearTarget();
            previousPinch = false;
            return;
        }

        UpdateUIButton();

        if (currentButton == null)
        {
            Update3DTarget();
        }
        else
        {
            ClearTarget();
        }

        bool pinch = handCursor.IsPinching;
        bool pinchStarted = pinch && !previousPinch;
        bool cooldownReady = Time.unscaledTime - lastActivationTime
            >= pinchCooldown;

        if (pinchStarted && cooldownReady)
        {
            if (currentButton != null)
            {
                lastActivationTime = Time.unscaledTime;
                currentButton.onClick.Invoke();

                if (logDebug)
                {
                    Debug.Log("PINCH UI CLICK: " + currentButton.name);
                }
            }
            else if (currentTarget != null)
            {
                lastActivationTime = Time.unscaledTime;
                currentTarget.Activate();

                if (logDebug)
                {
                    Debug.Log("PINCH 3D CLICK: " + currentTarget.name);
                }
            }
            else if (logDebug)
            {
                Debug.LogWarning(
                    "PINCH terdeteksi, tetapi cursor tidak mengenai Button/HandInteractable."
                );
            }
        }

        previousPinch = pinch;
    }

    private void UpdateUIButton()
    {
        if (EventSystem.current == null)
        {
            ClearButton();
            return;
        }

        if (pointerData == null)
        {
            pointerData = new PointerEventData(EventSystem.current);
        }

        pointerData.position = handCursor.ScreenPosition;
        pointerData.button = PointerEventData.InputButton.Left;

        results.Clear();
        EventSystem.current.RaycastAll(pointerData, results);

        Button nextButton = null;

        foreach (RaycastResult hit in results)
        {
            Button candidate = hit.gameObject.GetComponentInParent<Button>();

            if (candidate != null
                && candidate.isActiveAndEnabled
                && candidate.interactable)
            {
                nextButton = candidate;
                break;
            }
        }

        if (nextButton == currentButton)
        {
            return;
        }

        if (currentButton != null)
        {
            currentButton.OnPointerExit(pointerData);
        }

        currentButton = nextButton;

        if (currentButton != null)
        {
            currentButton.OnPointerEnter(pointerData);

            if (logDebug)
            {
                Debug.Log("HAND HOVER UI: " + currentButton.name);
            }
        }
    }

    private void Update3DTarget()
    {
        if (interactionCamera == null)
        {
            ClearTarget();
            return;
        }

        Ray ray = interactionCamera.ScreenPointToRay(
            handCursor.ScreenPosition
        );

        HandInteractable nextTarget = null;

        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            maxDistance,
            interactionLayer,
            QueryTriggerInteraction.Ignore
        ))
        {
            nextTarget = hit.collider.GetComponentInParent<HandInteractable>();
        }

        if (nextTarget == currentTarget)
        {
            return;
        }

        if (currentTarget != null)
        {
            currentTarget.SetHighlighted(false);
        }

        currentTarget = nextTarget;

        if (currentTarget != null)
        {
            currentTarget.SetHighlighted(true);
        }
    }

    private void ClearButton()
    {
        if (currentButton != null && pointerData != null)
        {
            currentButton.OnPointerExit(pointerData);
        }

        currentButton = null;
    }

    private void ClearTarget()
    {
        if (currentTarget != null)
        {
            currentTarget.SetHighlighted(false);
        }

        currentTarget = null;
    }

    private void OnDisable()
    {
        ClearButton();
        ClearTarget();
    }
}
