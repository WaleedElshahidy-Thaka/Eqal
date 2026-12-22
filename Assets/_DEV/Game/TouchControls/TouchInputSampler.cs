// FD-11 Android input. Same PlayerNetInput the keyboard fills, so the simulation is unchanged:
//   Steer      stick, horizontal only (-1..1)
//   Throttle   pinned to +1 (auto-accelerate); -1 while BRAKE is held (brake, then reverse after ReverseDelay)
//   Hop        DRIFT, held
//   AutoBoost  always true: each stage boost fires on the tick its window opens while DRIFT is held
//   UsePowerUp POWER-UP button
public static class TouchInputSampler
{
    public static PlayerNetInput Sample()
    {
        var data = new PlayerNetInput();

        // Same rule as the keyboard: pause menu open = no input, the car coasts.
        if (PauseUI.IsOpen) return data;

        var controls = TouchControls.Active;
        if (controls == null || !controls.Accepting) return data;

        bool brake = controls.Brake != null && controls.Brake.SampleHeld();
        data.ThrottleAxis = brake ? -1f : 1f;
        data.SteerAxis = controls.Stick != null ? controls.Stick.Steer : 0f;
        data.Hop = controls.Drift != null && controls.Drift.SampleHeld();
        data.AutoBoost = true;
        data.Boost = false; // no BOOST button on touch (FD-11 §2)
        data.UsePowerUp = controls.PowerUp != null && controls.PowerUp.SampleHeld();
        return data;
    }
}
