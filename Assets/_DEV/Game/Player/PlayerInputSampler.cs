using UnityEngine.InputSystem;

// Reads the local controls into a PlayerNetInput. Called from Fusion's OnInput callback
// (see QuickMatchRunnerFactory). Each platform has its own controls: keyboard on desktop,
// FD-11 touch on Android (InputPlatform decides).
public static class PlayerInputSampler
{
    public static PlayerNetInput Sample() =>
        InputPlatform.IsTouch ? TouchInputSampler.Sample() : SampleKeyboard();

    // Desktop keyboard. Unchanged by FD-11.
    static PlayerNetInput SampleKeyboard()
    {
        var data = new PlayerNetInput();

        // Pause menu open: the match keeps running for everyone, but this car gets no input -
        // it coasts, and Escape/clicks in the menu never steer, hop or fire a power-up.
        if (PauseUI.IsOpen) return data;

        var keyboard = Keyboard.current;
        if (keyboard == null) return data;

        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) data.ThrottleAxis += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) data.ThrottleAxis -= 1f;

        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) data.SteerAxis -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) data.SteerAxis += 1f;

        data.Boost = keyboard.leftShiftKey.isPressed;
        data.Drift = keyboard.leftCtrlKey.isPressed;
        data.Hop = keyboard.spaceKey.isPressed;   // hop, then held through the slide
        data.UsePowerUp = keyboard.fKey.isPressed;
        return data;
    }
}
