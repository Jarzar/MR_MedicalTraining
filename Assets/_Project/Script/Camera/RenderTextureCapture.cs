
using System.IO;
using UnityEngine;

public class RenderTextureCapture : MonoBehaviour
{
    [SerializeField] private RenderTexture sourceTexture;
    [Range(50, 100)]
    [SerializeField] private int jpgQuality = 85;

    public byte[] CaptureJpg()
    {
        if (sourceTexture == null)
        {
            Debug.LogError("Source Texture belum diisi.");
            return null;
        }

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = sourceTexture;

        Texture2D image = new Texture2D(
            sourceTexture.width,
            sourceTexture.height,
            TextureFormat.RGB24,
            false);

        image.ReadPixels(
            new Rect(0, 0, sourceTexture.width, sourceTexture.height),
            0,
            0);
        image.Apply();

        byte[] jpgBytes = image.EncodeToJPG(jpgQuality);

        RenderTexture.active = previous;
        Destroy(image);
        return jpgBytes;
    }

    public string SaveJpg(byte[] jpgBytes)
    {
        if (jpgBytes == null || jpgBytes.Length == 0)
            return string.Empty;

        string fileName =
            "scan_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".jpg";
        string path = Path.Combine(Application.persistentDataPath, fileName);
        File.WriteAllBytes(path, jpgBytes);
        Debug.Log("Gambar tersimpan di: " + path);
        return path;
    }
}