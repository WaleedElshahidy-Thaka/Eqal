using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// A blurred picture of the screen behind a pop-up: the scene and the buttons stay recognisable as soft shapes,
// but nothing behind can be read or mistaken for something clickable.
//
// Capture() (a coroutine, started by the pop-up just before it shows) waits for the end of the frame, copies
// the screen, shrinks and blurs it on the GPU and shows it on this RawImage, tinted. The picture is frozen
// while the pop-up is open, and released when this object is turned off.
// Put it on a full-screen RawImage behind the pop-up's panel, with Raycast Target off.
[RequireComponent(typeof(RawImage))]
public class BlurredScreenBackdrop : MonoBehaviour
{
    [Tooltip("Shrink factor before blurring: higher = softer and cheaper.")]
    [SerializeField, Range(2, 16)] int downsample = 8;
    [Tooltip("Extra blur passes (down + up each).")]
    [SerializeField, Range(0, 6)] int blurPasses = 3;
    [Tooltip("Multiplies the picture: darker keeps the pop-up readable.")]
    [SerializeField] Color tint = new Color(0.45f, 0.45f, 0.55f, 1f);

    RawImage image;
    RenderTexture blurred;

    void Awake()
    {
        image = GetComponent<RawImage>();
        image.raycastTarget = false;
        image.color = tint;
    }

    void OnDisable() => Release();

    public IEnumerator Capture()
    {
        yield return new WaitForEndOfFrame(); // the finished frame, before the pop-up is drawn

        int w = Screen.width, h = Screen.height;
        if (w <= 0 || h <= 0) yield break;

        var screen = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
        ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);

        // Halve step by step (bilinear = a cheap box blur), then go down and up between the two smallest
        // sizes a few times to smooth the blocks away.
        int targetW = Mathf.Max(1, w / downsample), targetH = Mathf.Max(1, h / downsample);
        RenderTexture current = screen;
        int cw = w, ch = h;
        while (cw / 2 >= targetW && ch / 2 >= targetH)
        {
            cw /= 2; ch /= 2;
            var next = RenderTexture.GetTemporary(cw, ch, 0, RenderTextureFormat.ARGB32);
            next.filterMode = FilterMode.Bilinear;
            Graphics.Blit(current, next);
            RenderTexture.ReleaseTemporary(current);
            current = next;
        }
        for (int i = 0; i < blurPasses; i++)
        {
            var small = RenderTexture.GetTemporary(Mathf.Max(1, cw / 2), Mathf.Max(1, ch / 2), 0, RenderTextureFormat.ARGB32);
            small.filterMode = FilterMode.Bilinear;
            Graphics.Blit(current, small);
            Graphics.Blit(small, current);
            RenderTexture.ReleaseTemporary(small);
        }

        Release();
        blurred = new RenderTexture(cw, ch, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear };
        Graphics.Blit(current, blurred);
        RenderTexture.ReleaseTemporary(current);

        if (image == null) image = GetComponent<RawImage>();
        image.texture = blurred;
        image.color = tint;
        // The screen copy comes out upside down where textures start at the top (DirectX, Metal).
        image.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
    }

    void Release()
    {
        if (image != null) image.texture = null;
        if (blurred == null) return;
        blurred.Release();
        Destroy(blurred);
        blurred = null;
    }
}
