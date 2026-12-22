using UnityEngine;

public sealed class DesktopInteractionModeController : MonoBehaviour
{
    [Header("Player Control Scripts")]
    [Tooltip(
        "Masukkan script WASD dan Mouse Look. " +
        "Jangan masukkan script ini sendiri.")]
    [SerializeField]
    private MonoBehaviour[] playerControlScripts;

    [Header("UI Interaction")]
    [Tooltip(
        "Jika aktif, WASD dan kontrol kamera tetap berjalan saat UI terbuka. " +
        "Lepaskan klik kanan untuk menggunakan cursor pada tombol UI.")]
    [SerializeField]
    private bool keepPlayerControlsInUiMode = true;

    public bool IsUiMode { get; private set; }

    public void EnterUiMode()
    {
        IsUiMode = true;
        SetPlayerControlsEnabled(keepPlayerControlsInUiMode);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void EnterNavigationMode()
    {
        IsUiMode = false;
        SetPlayerControlsEnabled(true);

        // The first-person controller locks the cursor only while
        // the right mouse button is held, in either interaction mode.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void SetPlayerControlsEnabled(bool isEnabled)
    {
        if (playerControlScripts == null)
        {
            return;
        }

        foreach (MonoBehaviour controlScript in playerControlScripts)
        {
            if (controlScript != null &&
                controlScript != this)
            {
                controlScript.enabled = isEnabled;
            }
        }
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
