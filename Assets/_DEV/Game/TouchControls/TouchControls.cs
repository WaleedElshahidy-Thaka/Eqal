using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

// FD-11 finger manager. Every finger is claimed by at most one control, on touch-down, and keeps it
// until it lifts - so the stick thumb, DRIFT and BRAKE never interfere with each other.
//   1. A new finger inside a button's drawn circle presses that button.
//   2. Otherwise, a new finger in the stick zone (bottom-left quarter) takes the stick.
//   3. Any other finger is ignored, and a finger that slides onto a control never claims it.
//   4. A finger already down when the controls go live is claimed then, by where it first touched.
// TouchInputSampler reads the result each tick. Cosmetic views read the controls directly.
[DefaultExecutionOrder(-50)]
public class TouchControls : MonoBehaviour
{
    public static TouchControls Active { get; private set; }

    [SerializeField] TouchStick stick;
    [SerializeField] TouchButton drift;
    [SerializeField] TouchButton brake;
    [SerializeField] TouchButton powerUp;

    [Header("Stick zone (fraction of the screen, from the bottom-left)")]
    [SerializeField, Range(0.1f, 1f)] float stickZoneWidth = 0.5f;
    [SerializeField, Range(0.1f, 1f)] float stickZoneHeight = 0.5f;

    public TouchStick Stick => stick;
    public TouchButton Drift => drift;
    public TouchButton Brake => brake;
    public TouchButton PowerUp => powerUp;

    // Off outside a live match and while paused: every control lets go.
    public bool Accepting { get; set; }

    readonly HashSet<int> seen = new HashSet<int>();
    TouchButton[] buttons;
    bool wasLive;

    void Awake() => buttons = new[] { drift, brake, powerUp };

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        Active = this;
    }

    void OnDisable()
    {
        ReleaseAll();
        if (Active == this) Active = null;
        EnhancedTouchSupport.Disable();
    }

    void Update()
    {
        if (!Accepting || PauseUI.IsOpen)
        {
            ReleaseAll();
            wasLive = false;
            return;
        }

        // A thumb waiting on the stick for the match to start would otherwise be ignored until it lifts,
        // and the car looks stuck.
        bool justWentLive = !wasLive;
        wasLive = true;

        seen.Clear();
        foreach (var touch in Touch.activeTouches)
        {
            int id = touch.touchId;
            seen.Add(id);
            switch (touch.phase)
            {
                case TouchPhase.Began: Claim(id, touch.screenPosition); break;
                case TouchPhase.Ended:
                case TouchPhase.Canceled: Release(id); break;
                default:
                    if (justWentLive) Claim(id, touch.startScreenPosition);
                    Move(id, touch.screenPosition);
                    break;
            }
        }

        // A finger that disappeared without an Ended (app focus loss, device reset) lets go too.
        foreach (var b in buttons) if (b != null && b.IsHeld && !seen.Contains(b.FingerId)) b.Release();
        if (stick != null && stick.IsHeld && !seen.Contains(stick.FingerId)) stick.Release();
    }

    void Claim(int id, Vector2 screen)
    {
        if (Owns(id)) return;

        foreach (var b in buttons)
        {
            if (b != null && !b.IsHeld && b.HitTest(screen, withSlop: false))
            {
                b.Press(id);
                return;
            }
        }

        if (stick != null && !stick.IsHeld && InStickZone(screen)) stick.Begin(id, screen);
    }

    void Move(int id, Vector2 screen)
    {
        foreach (var b in buttons)
            if (b != null && b.FingerId == id && !b.HitTest(screen, withSlop: true)) b.Release();

        if (stick != null && stick.FingerId == id) stick.Drag(screen);
    }

    void Release(int id)
    {
        foreach (var b in buttons) if (b != null && b.FingerId == id) b.Release();
        if (stick != null && stick.FingerId == id) stick.Release();
    }

    bool Owns(int id)
    {
        foreach (var b in buttons) if (b != null && b.FingerId == id) return true;
        return stick != null && stick.FingerId == id;
    }

    bool InStickZone(Vector2 screen) =>
        screen.x <= UnityEngine.Device.Screen.width * stickZoneWidth &&
        screen.y <= UnityEngine.Device.Screen.height * stickZoneHeight;

    public void ReleaseAll()
    {
        if (buttons != null) foreach (var b in buttons) if (b != null) b.Release();
        if (stick != null) stick.Release();
    }
}
