using UnityEngine;

// Keeps a fixed-size block of UI whole on every screen shape. The block keeps its designed size and is scaled down,
// never up, until it fits inside its parent. Used by How To Play: its three columns sit side by side in one block,
// so they never overlap each other or the gamepad line below, from 4:3 tablets and monitors to 21:9.
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class ScaleToFitParent : MonoBehaviour
{
    Vector2 fittedTo = new Vector2(-1f, -1f);

    void OnEnable() => Fit();

    void Update()
    {
        if (transform.parent is RectTransform parent && parent.rect.size != fittedTo) Fit();
    }

    void Fit()
    {
        var self = (RectTransform)transform;
        if (!(self.parent is RectTransform parent)) return;
        fittedTo = parent.rect.size;
        Vector2 size = self.rect.size;
        if (size.x <= 0f || size.y <= 0f) return;
        float scale = Mathf.Min(1f, fittedTo.x / size.x, fittedTo.y / size.y);
        if (scale <= 0f) return;
        if (!Mathf.Approximately(self.localScale.x, scale)) self.localScale = new Vector3(scale, scale, 1f);
    }
}
