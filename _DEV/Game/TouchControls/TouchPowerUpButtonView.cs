using UnityEngine;
using UnityEngine.UI;

// FD-11 §3.1: the power-up is an input on touch. This only skins the button (empty / holding).
// The item icon, its name, the pickup reveal roll and the running-effect blink are drawn by InGameUI's
// existing power-up slot logic, pointed at this button by TouchHudLayout - nothing is duplicated.
public class TouchPowerUpButtonView : MonoBehaviour
{
    [SerializeField] Image background;
    [SerializeField] Sprite emptySprite;   // Powerup inactive
    [SerializeField] Sprite heldSprite;    // Power up active
    [Tooltip("Dims the whole button while the slot is empty.")]
    [SerializeField] CanvasGroup group;
    [SerializeField, Range(0f, 1f)] float emptyAlpha = 0.6f;

    void Update()
    {
        var local = PlayerRoster.Local;
        bool holding = local != null && local.HasState &&
                       local.TryGetComponent(out PowerUpInventory inventory) &&
                       inventory.HeldItem != PowerUpType.None;

        Sprite s = holding ? heldSprite : emptySprite;
        if (background != null && s != null && background.sprite != s) background.sprite = s;
        if (group != null) group.alpha = Mathf.MoveTowards(group.alpha, holding ? 1f : emptyAlpha, Time.unscaledDeltaTime * 4f);
    }
}
