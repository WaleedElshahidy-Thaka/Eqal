using TMPro;
using UnityEngine;
using ZeroOne.LocalizationKit;

// Arabic-only layout fix for one label: moves / resizes its box and changes its text alignment,
// for screens where the English box was fitted to the English words.
// Values are written as in the English layout (left = start of the line); the screen's RTL Mirror
// runs right after and flips them, so "Left" here ends up right-aligned in Arabic.
// English is never touched.
[DefaultExecutionOrder(RtlMirror.ExecutionOrder - 100)]
[DisallowMultipleComponent]
public sealed class ArabicRect : MonoBehaviour
{
    [Tooltip("Replace the box's X position and width in Arabic.")]
    [SerializeField] bool overrideX;
    [SerializeField] float x;
    [SerializeField] float width;

    [Tooltip("Replace the box's Y position in Arabic.")]
    [SerializeField] bool overrideY;
    [SerializeField] float y;

    [Tooltip("Replace the text alignment in Arabic (as in English: Left = the start of the line).")]
    [SerializeField] bool overrideAlignment;
    [SerializeField] TextAlignmentOptions alignment = TextAlignmentOptions.Left;

    bool applied;

    // Runs before RtlMirror.OnEnable, so the mirror flips the Arabic values like any other.
    void Awake()
    {
        if (applied || !GameLanguage.IsArabic) return;
        applied = true;

        var rect = (RectTransform)transform;
        Vector2 pos = rect.anchoredPosition;
        Vector2 size = rect.sizeDelta;
        if (overrideX) { pos.x = x; size.x = width; }
        if (overrideY) pos.y = y;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        if (overrideAlignment && TryGetComponent(out TMP_Text label)) label.alignment = alignment;
    }
}
