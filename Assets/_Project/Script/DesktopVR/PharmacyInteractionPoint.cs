using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed class PharmacyInteractionPoint : MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private MultiCaseTrainingController trainingController;

    [SerializeField]
    private GameObject interactionPrompt;

    [SerializeField]
    private TMP_Text promptText;

    [SerializeField]
    private GameObject worldMarker;

    [Header("Interaction")]
    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private KeyCode interactionKey = KeyCode.E;

    [SerializeField]
    private string promptMessage =
        "Press E to select medicine";

    private bool isAvailable;
    private bool playerInside;

    private void Awake()
    {
        SharedStationPrompt.Initialize(interactionPrompt);

        if (worldMarker != null)
        {
            worldMarker.SetActive(false);
        }
    }

    private void Update()
    {
        RefreshPrompt();

        if (!isAvailable || !playerInside)
        {
            return;
        }

        if (!Input.GetKeyDown(interactionKey))
        {
            return;
        }

        if (trainingController == null)
        {
            Debug.LogError(
                "Training Controller has not been assigned.");
            return;
        }

        if (trainingController.TryOpenPharmacyStation())
        {
            SetAvailable(false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        playerInside = true;
        RefreshPrompt();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        playerInside = false;
        HidePrompt();
    }

    private void OnDisable()
    {
        playerInside = false;
        HidePrompt();
    }

    public void SetAvailable(bool available)
    {
        isAvailable = available;

        if (worldMarker != null)
        {
            worldMarker.SetActive(available);
        }

        RefreshPrompt();
    }

    private bool IsPlayer(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            return true;
        }

        Transform root = other.transform.root;

        return root != null &&
               root.CompareTag(playerTag);
    }

    private void RefreshPrompt()
    {
        bool shouldShow = isAvailable && playerInside &&
                          trainingController != null;

        if (!shouldShow)
        {
            HidePrompt();
            return;
        }

        SharedStationPrompt.Show(
            interactionPrompt, promptText, this, promptMessage);
    }

    private void HidePrompt()
    {
        SharedStationPrompt.Hide(interactionPrompt, this);
    }
}

// Both station scripts share this ownership registry.
// This is a helper, not a component to add to the scene.
internal static class SharedStationPrompt
{
    private static readonly Dictionary<GameObject, MonoBehaviour> owners =
        new Dictionary<GameObject, MonoBehaviour>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOwners()
    {
        owners.Clear();
    }

    internal static MonoBehaviour CurrentOwner(GameObject prompt)
    {
        return prompt != null && owners.TryGetValue(prompt, out MonoBehaviour owner) ? owner : null;
    }

    internal static void Initialize(GameObject prompt)
    {
        if (prompt == null)
        {
            return;
        }

        if (owners.TryGetValue(prompt, out MonoBehaviour owner) &&
            owner != null)
        {
            return;
        }

        owners.Remove(prompt);
        prompt.SetActive(false);
    }

    internal static void Show(
        GameObject prompt,
        TMP_Text text,
        MonoBehaviour owner,
        string message)
    {
        if (prompt == null || owner == null)
        {
            return;
        }

        owners[prompt] = owner;

        if (text != null)
        {
            text.text = message;
        }

        if (!prompt.activeSelf)
        {
            prompt.SetActive(true);
        }
    }

    internal static void Hide(GameObject prompt, MonoBehaviour owner)
    {
        if (prompt == null ||
            !owners.TryGetValue(prompt, out MonoBehaviour currentOwner) ||
            currentOwner != owner)
        {
            return;
        }

        owners.Remove(prompt);

        if (prompt.activeSelf)
        {
            prompt.SetActive(false);
        }
    }
}
