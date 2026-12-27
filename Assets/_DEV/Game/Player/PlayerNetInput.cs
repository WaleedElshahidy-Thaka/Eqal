using Fusion;

// One tick of driving input. Gathered in Fusion's OnInput callback (PlayerInputSampler) and
// read by PlayerMovement via GetInput, or produced by BotDriver for unowned cars.
public struct PlayerNetInput : INetworkInput
{
    public float ThrottleAxis; // -1..1, W/S or Up/Down
    public float SteerAxis;    // -1..1, A/D or Left/Right
    public NetworkBool Boost;  // Left Shift / right shoulder, HELD (Layer C decides what a press means)
    public NetworkBool Drift;  // Left Ctrl. OBSOLETE: not in the Driving Foundation; PlayerMovement ignores it.
    public NetworkBool Hop;    // Space / A-Cross, HELD: press = hop, held = slide, release = open the boost window
    public NetworkBool UsePowerUp;  // F: activate the carried power-up
    // FD-11 Android only: while Hop is held, each stage boost fires on the tick its window opens.
    // Set only by TouchInputSampler; keyboard and bots leave it false. Appended - keep it last.
    public NetworkBool AutoBoost;
    // Android BRAKE button, HELD: slows the car to a stop either way and never engages reverse.
    // Set only by TouchInputSampler; keyboard and bots leave it false. Appended - keep it last.
    public NetworkBool BrakeOnly;
}