using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SliderAudioController : MonoBehaviour
{
    [SerializeField] private Sprite[] imagesChangeable;
    [SerializeField] private Image icon;
    [SerializeField] private Image backGround;
    [SerializeField] private Image SliderFill;
    [SerializeField] private TMP_Text percentageText;

    private Slider audioSlider;
    private float shownValue = -1f;

    void Awake()
    {
        audioSlider = GetComponent<Slider>();
        audioSlider.onValueChanged.AddListener(UpdateAudioSliderIcon);
    }

    // Also catches values set without an event (VolumeSettingView uses SetValueWithoutNotify on open).
    void LateUpdate()
    {
        if (!Mathf.Approximately(audioSlider.value, shownValue)) UpdateAudioSliderIcon(audioSlider.value);
    }

    private void UpdateAudioSliderIcon(float value)
    {
        shownValue = value;
        bool muted = value <= 0f;
        if (SliderFill != null) SliderFill.enabled = !muted; // the fill disappears at 0
        UpdatePercentage(value);

        int iconIndex = muted ? 2 : value <= 0.25f ? 3 : value < 0.75f ? 4 : 5;
        SetSprite(icon, iconIndex);
        SetSprite(backGround, muted ? 0 : 1); // Red background at 0, normal above
    }

    // Skips missing images / sprites instead of throwing.
    private void SetSprite(Image image, int index)
    {
        if (image != null && imagesChangeable != null && index < imagesChangeable.Length && imagesChangeable[index] != null)
            image.sprite = imagesChangeable[index];
    }

    private void UpdatePercentage(float value)
    {
        UIText.Set(percentageText, UIText.Number("{0}%", Mathf.RoundToInt(value * 100)));
    }
}
