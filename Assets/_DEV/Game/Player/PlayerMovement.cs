using Fusion;
using UnityEngine;

// Network adapter for one car. Owns the replicated drive state, chooses where this tick's input
// comes from (player, bot, or nothing yet) and hands the physics to VehicleDriveModel.
// Runs before RunnerSimulatePhysics (order 0) so the velocity written is integrated this tick.
//
// Layer C (drift & boost) is stepped here once per tick, BEFORE the drive model, so the drive model
// sees this tick's grip / yaw / boost-target modifiers.
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerMatchState))]
public class PlayerMovement : NetworkBehaviour
{
    HandlingValues handling;
    [SerializeField] LayerMask groundMask = ~0;

    [Header("Probe geometry (baked from the art by GameSceneSetup - don't hand-edit)")]
    [Tooltip("Local wheel positions: front-left, front-right, rear-left, rear-right.")]
    [SerializeField] Vector3[] probeOffsets = new Vector3[4];
    [Tooltip("Measured from the wheel mesh. Also the suspension's rest height.")]
    [SerializeField] float wheelRadius = 0.3f;

    [Header("Tire visuals (cosmetic only)")]
    [SerializeField] Transform visual; // parent of the tires - leaned, never the Rigidbody
    [SerializeField] Transform frontLeftTire;
    [SerializeField] Transform frontRightTire;
    [SerializeField] Transform rearLeftTire;
    [SerializeField] Transform rearRightTire;
    [SerializeField] float maxTireSteerAngle = 30f;

    [Header("Cosmetic body lean (visual only)")]
    [SerializeField] float maxLeanAngle = 12f;
    [SerializeField] float leanSpring = 8f;

    // Drive state, replicated so it is restored on rollback (mirrors DriveState).
    // Declaration order is the network layout - keep it stable (new fields go at the end).
    [Networked] float YawRate { get; set; }
    [Networked] float BrakeHoldSeconds { get; set; }
    [Networked] float SteerInput { get; set; } // so every peer can turn this car's front wheels
    [Networked] int SpinoutTicksRemaining { get; set; }
    [Networked] int ImmunityTicksRemaining { get; set; }
    [Networked] float SettleHeading { get; set; }
    [Networked] float SpinDegrees { get; set; }

    // Drift & boost state (mirrors DriftBoostState). Appended after the drive state.
    [Networked] int DriftPhaseValue { get; set; }          // DriftPhase as int
    [Networked] int DriftPhaseTicks { get; set; }
    [Networked] int DriftDirection { get; set; }
    [Networked] float DriftReserve { get; set; }
    [Networked] NetworkBool DriftHopHeld { get; set; }
    [Networked] int BoostTicksRemaining { get; set; }
    [Networked] float BoostMultiplier { get; set; }
    [Networked] float BoostBaseSpeed { get; set; }
    [Networked] int ChainGraceTicksRemaining { get; set; }
    [Networked] int ChainLinks { get; set; }
    [Networked] int LastBoostStartTick { get; set; }
    [Networked] NetworkBool PowerUpKeyWasPressed { get; set; }
    // Repulse Pulse: ticks left with reduced grip after being shoved. Appended - keep it last.
    [Networked] int ShoveTicksRemaining { get; set; }
    // Hold-to-Boost (drift v0.1). Appended - keep them last, in this order.
    [Networked] NetworkBool DriftBoostHeld { get; set; }
    [Networked] int DriftStageReachedValue { get; set; }
    [Networked] int DriftWindowStageValue { get; set; }
    [Networked] int DriftWindowTicks { get; set; }
    [Networked] int DriftNotSlidingTicks { get; set; }
    [Networked] NetworkBool OverdriveActive { get; set; }  // the boost Overdrive started is still running

    public bool IsSpinningOut => SpinoutTicksRemaining > 0;
    public bool HasContactImmunity => ImmunityTicksRemaining > 0;
    public bool IsGrounded => driveModel.IsGrounded;
    public float ForwardSpeed => driveModel.ForwardSpeed;
    public SurfaceType CurrentSurface => driveModel.Surface;

    // True while a Repulse shove is carrying this car. Contact code reads it: a shove is physics
    // only and never makes anyone an aggressor (FD-04).
    public bool IsBeingShoved => ShoveTicksRemaining > 0;

    // Drift & boost, read by contact code, UI and VFX.
    public DriftPhase CurrentDriftPhase => (DriftPhase)DriftPhaseValue;
    public bool IsSliding => ReadDriftState().IsSliding;
    public bool IsBoosting => ReadDriftState().IsBoosting;
    public bool IsOverdriveActive => OverdriveActive;
    public int LastBoostTick => LastBoostStartTick;          // changes on every new boost / stage / chain (for visuals)
    public float SteerValue => SteerInput;                   // applied steer, networked (audio: wheel scrub)
    public float BoostMultiplierValue => BoostMultiplier;    // current boost's multiplier, networked (audio: stage)
    public bool IsChained => ReadDriftState().IsChained;
    public int DriftStage => DriftBoost.CurrentStage(ReadDriftState(), handling);
    public float DriftReserveValue => DriftReserve;
    public int DriftDirectionValue => DriftDirection;        // -1 left, +1 right, 0 not sliding
    public int DriftStageReached => DriftStageReachedValue;  // stages crossed this chain (0..3)
    public int DriftWindowStage => DriftWindowStageValue;    // > 0 while a "press Shift now" window is open
    public bool IsInStageWindow => ReadDriftState().InWindow;

    // Multiplies the arcade bonus component of a contact when this car is the aggressor (1.6x while
    // Boosting or Chained). The collision code owns the rest of the impulse.
    public float BumpMultiplier => DriftBoost.BumpMultiplier(ReadDriftState(), handling);

    // Cosmetic/audio only: what the last simulated tick did. Never feed back into the simulation.
    public DriftBoostEvents LastDriftEvents { get; private set; }

    Rigidbody body;
    PlayerMatchState matchState;
    VehicleDriveModel driveModel;
    VehicleVisuals visuals;
    PowerUpInventory powerUpInventory;

    // Per-car runtime copy of the handling values. The drive model reads this one, so Layer C can
    // modulate grip, yaw authority and the boost target each tick without touching the serialized profile.
    HandlingValues driveHandling;

    // Set from physics callbacks (wall / car contacts only, not the ground), consumed next tick.
    bool contactSinceLastTick;
    // Prevents a held F key from activating repeatedly.
    bool powerUpKeyWasPressed;
    void Awake()
    {
        body = GetComponent<Rigidbody>();
        matchState = GetComponent<PlayerMatchState>();
        powerUpInventory = GetComponent<PowerUpInventory>();
        handling = HandlingValuesProvider.Current;

        if (handling == null)
        {
            Debug.LogError(
                "HandlingValuesProvider has not been initialized!"
            );
            enabled = false;
            return;
        }
        ChassisPhysicsSetup.Apply(body);
        BuildModels();
    }

    // Lets inspector tweaks during Play Mode take effect immediately.
    void OnValidate()
    {
        if (Application.isPlaying && body != null) BuildModels();
    }

    void BuildModels()
    {
        driveHandling = Newtonsoft.Json.JsonConvert
                        .DeserializeObject<HandlingValues>
                        (Newtonsoft.Json.JsonConvert.SerializeObject(handling));
        driveModel = new VehicleDriveModel(body, driveHandling, probeOffsets, wheelRadius, groundMask);
        driveModel.SurfaceAt = SurfaceAt;
        visuals = new VehicleVisuals(VisualRig());
    }

    VehicleVisuals.Rig VisualRig() => new VehicleVisuals.Rig
    {
        Body = visual,
        FrontLeft = frontLeftTire,
        FrontRight = frontRightTire,
        RearLeft = rearLeftTire,
        RearRight = rearRightTire,
        WheelRadius = wheelRadius,
        MaxTireSteerAngle = maxTireSteerAngle,
        MaxLeanAngle = maxLeanAngle,
        LeanSpring = leanSpring,
    };

    // Lobby robot swap (CarRobotAppearance): animate the active robot's wheels. Cosmetic only.
    public void SetTireVisuals(Transform frontLeft, Transform frontRight, Transform rearLeft, Transform rearRight)
    {
        frontLeftTire = frontLeft;
        frontRightTire = frontRight;
        rearLeftTire = rearLeft;
        rearRightTire = rearRight;
        if (visuals != null) visuals = new VehicleVisuals(VisualRig());
    }

    // Hold bookkeeping for a solo pause or the freeze after a host migration (Halted).
    bool pauseHeld;
    Vector3 velocityBeforePause, angularBeforePause;

    public override void FixedUpdateNetwork()
    {
        var session = MatchmakingSessionState.Local;
        if (session != null && session.Halted)
        {
            // Remember how the car was moving, hold it still, and give it all back on resume. After a host
            // migration the first held tick sees the speed restored from the old host's snapshot, so the
            // car drives off at that speed once the shared countdown ends. Every countdown in this script
            // (spin-out, boost, drift, shove) stays where it was, because nothing below runs while held.
            if (!pauseHeld)
            {
                pauseHeld = true;
                velocityBeforePause = body.linearVelocity;
                angularBeforePause = body.angularVelocity;
            }
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            return;
        }
        if (pauseHeld)
        {
            pauseHeld = false;
            // The host's restored speed reaches everyone by replication; a client's own prediction of
            // the held speed could be stale, so only the state authority puts it back.
            if (Object.HasStateAuthority)
            {
                body.linearVelocity = velocityBeforePause;
                body.angularVelocity = angularBeforePause;
            }
        }

        if (!TryGetDriveInput(out var input)) return;

        // Before the match starts the car still simulates (settles on its suspension) with neutral input.
        SimulateTick(matchState.CanMove && MatchTimerState.AllowsDriving ? input : default, Runner.DeltaTime);
    }

    // A player's input arrives via GetInput; a car with no player is driven by BotDriver on the host.
    // Clients receive bot-driven cars by replication like any other proxy.
    bool TryGetDriveInput(out PlayerNetInput input)
    {
        if (GetInput(out input)) return true;
        if (!Object.HasStateAuthority || !matchState.IsBot) return false;

        input = BotDriver.Think(this);
        return true;
    }

    // Public so any input source (player or bot) goes through the same simulation.
    public void SimulateTick(PlayerNetInput input, float deltaTime)
    {

        ProcessPowerUpInput(input);

        // 1. Layer C first: decide this tick's drift/boost state and the modifiers it implies.
        DriftBoostState drift = ReadDriftState();
        var driftInput = new DriftBoostInput
        {
            Hop = input.Hop,                 // Space (keyboard) / A-Cross (gamepad), HELD
            Boost = input.Boost,             // Left Shift / right shoulder, HELD
            Steer = input.SteerAxis,
            ForwardSpeed = driveModel.ForwardSpeed,
            LateralSpeed = body.transform.InverseTransformDirection(body.linearVelocity).x,
            Grounded = driveModel.IsGrounded,
            Collided = contactSinceLastTick || driveModel.TouchingWall, // ignored: contact never costs the slide
            SurfaceChargeFactor = 1f,        // TODO: read the surface's drift-charge channel when surfaces exist
            Tick = Runner.Tick.Raw,
            AutoBoost = input.AutoBoost,     // FD-11 touch only; false for keyboard and bots
        };
        contactSinceLastTick = false;

        LastDriftEvents = DriftBoost.Tick(ref drift, driftInput, handling);

        if (LastDriftEvents.HopStarted)
            body.AddForce(Vector3.up * handling.HopVelocity, ForceMode.VelocityChange);

        WriteDriftState(drift);

        // Overdrive lasts as long as the boost it started (including any chain on top of it).
        if (OverdriveActive && !drift.IsBoosting)
            OverdriveActive = false;

        // 2. Hand the modifiers to the drive model. Grip and yaw are applied automatically while
        //    Sliding (not a button). Boost raises the target speed with no clamp; the drive model's
        //    overspeed_decay brings the car back down afterwards.
        driveHandling.GripRate = handling.GripRate * DriftBoost.GripMultiplier(drift, handling);

        // Repulse shove: grip drops for a moment so the push carries instead of being scrubbed off by
        // the tyres within a few ticks. Steering is untouched - a shove never takes control away.
        if (ShoveTicksRemaining > 0)
        {
            driveHandling.GripRate *= handling.ShoveGripMultiplier;
            ShoveTicksRemaining--;
        }
        driveHandling.MaxYawRate = handling.MaxYawRate * DriftBoost.YawAuthority(drift, handling);
        driveHandling.BoostMultiplier = drift.IsBoosting
            ? DriftBoost.BoostTargetSpeed(drift) / Mathf.Max(0.01f, handling.TopSpeed)
            : handling.BoostMultiplier;

        // Direction lock: while Sliding, A/D only shape the arc - the car always rotates the locked way
        // (steer against = widest arc, never a flip).
        input.SteerAxis = DriftBoost.SlideSteer(drift, input.SteerAxis, handling);

        // The drive model's Boost input now means "Layer C says boosting", not "Left Shift is down".
        // The old Left Ctrl grip button is not in the model, so it is never passed through.
        input.Boost = drift.IsBoosting;
        input.Drift = false;

        // 3. The normal drive tick.
        DriveState state = ReadDriveState();
        SteerInput = driveModel.Simulate(input, ref state, deltaTime);
        WriteDriveState(state);
    }

    // Runtime surfaces: Oil Slick patches on this runner. Everything else is Default until the arena
    // gets authored surface tags (FD-06). Read at simulation time, so a resimulated tick sees the
    // patches that exist on this peer now.
    SurfaceType SurfaceAt(Vector3 groundPoint) =>
        Runner != null && OilSurfaceRegistry.IsOilAt(Runner, groundPoint) ? SurfaceType.Oil : SurfaceType.Default;

    // Overdrive power-up: fires a boost directly through the same system - no drift, no window, no
    // press timing. Stage 2 strength (provisional), enters Boosting so it carries the bump multiplier
    // and can extend a chain. Call from the power-up activation code (host / state authority).
    // Repulse Pulse (host only): a push from outside the tick. Added to the body's velocity, which the
    // drive model reads back next tick, and replicated by NetworkRigidbody like any other motion.
    public void ApplyShove(Vector3 velocityChange, float seconds)
    {
        if (!Object.HasStateAuthority) return;

        body.linearVelocity += velocityChange;

        int ticks = Mathf.CeilToInt(seconds * Runner.TickRate);
        if (ticks > ShoveTicksRemaining) ShoveTicksRemaining = ticks;
    }

    // Overdrive power-up: fires a boost directly through the same system - no drift, no window, no
    // press timing. Stage 2 strength (provisional), enters Boosting so it carries the bump multiplier
    // and can extend a chain. Call from the power-up activation code (host / state authority).
    public void GrantOverdrive()
    {
        DriftBoostState drift = ReadDriftState();
        DriftBoost.StartBoost(ref drift, 3, driveModel.ForwardSpeed, handling, Runner.Tick.Raw);
        WriteDriftState(drift);
        OverdriveActive = true;
    }

    // Respawn clears both reserve and chain. Call from the respawn code.
    public void ResetDrift()
    {
        DriftBoostState drift = ReadDriftState();
        DriftBoost.Reset(ref drift);
        WriteDriftState(drift);
        OverdriveActive = false;
        contactSinceLastTick = false;
    }

    // Entered by a hard wall impact (inside the tick) or, later, by a slam from another car.
    public void EnterSpinout(Vector3 travelDirection, float spinSign)
    {
        DriveState state = ReadDriveState();
        driveModel.EnterSpinout(ref state, travelDirection, spinSign);
        WriteDriveState(state);
    }

    // Contact must never cost a player their charge: it just opens the release window next tick.
    // Ground contacts are ignored - only walls and other cars count.
    void OnCollisionEnter(Collision c) => NoteContact(c);
    void OnCollisionStay(Collision c) => NoteContact(c);

    void NoteContact(Collision c)
    {
        for (int k = 0; k < c.contactCount; k++)
        {
            if (c.GetContact(k).normal.y < 0.5f)
            {
                contactSinceLastTick = true;
                return;
            }
        }
    }

    void LateUpdate()
    {
        if (!matchState.HasState) return; // networked SteerInput isn't readable without state
        visuals.Animate(ForwardSpeed, SteerInput, driveModel.Probes, Time.deltaTime);
    }
    void ProcessPowerUpInput(PlayerNetInput input)
    {
        if (!Object.HasStateAuthority)
            return;

        bool pressed = input.UsePowerUp;

        // Activate once when F changes from released to pressed.
        if (pressed && !PowerUpKeyWasPressed)
        {
            if (powerUpInventory != null)
                powerUpInventory.TryActivateHeldItem();
        }

        PowerUpKeyWasPressed = pressed;
    }
    DriveState ReadDriveState() => new DriveState
    {
        YawRate = YawRate,
        BrakeHoldSeconds = BrakeHoldSeconds,
        SpinoutTicksRemaining = SpinoutTicksRemaining,
        ImmunityTicksRemaining = ImmunityTicksRemaining,
        SettleHeading = SettleHeading,
        SpinDegrees = SpinDegrees,
    };

    void WriteDriveState(in DriveState state)
    {
        YawRate = state.YawRate;
        BrakeHoldSeconds = state.BrakeHoldSeconds;
        SpinoutTicksRemaining = state.SpinoutTicksRemaining;
        ImmunityTicksRemaining = state.ImmunityTicksRemaining;
        SettleHeading = state.SettleHeading;
        SpinDegrees = state.SpinDegrees;
    }

    DriftBoostState ReadDriftState() => new DriftBoostState
    {
        Phase = (DriftPhase)DriftPhaseValue,
        PhaseTicks = DriftPhaseTicks,
        Direction = DriftDirection,
        Reserve = DriftReserve,
        HopHeldLastTick = DriftHopHeld,
        BoostTicksRemaining = BoostTicksRemaining,
        BoostMultiplier = BoostMultiplier,
        BoostBaseSpeed = BoostBaseSpeed,
        ChainGraceTicksRemaining = ChainGraceTicksRemaining,
        ChainLinks = ChainLinks,
        LastBoostStartTick = LastBoostStartTick,
        BoostHeldLastTick = DriftBoostHeld,
        StageReached = DriftStageReachedValue,
        WindowStage = DriftWindowStageValue,
        WindowTicksRemaining = DriftWindowTicks,
        NotSlidingTicks = DriftNotSlidingTicks,
    };

    void WriteDriftState(in DriftBoostState s)
    {
        DriftPhaseValue = (int)s.Phase;
        DriftPhaseTicks = s.PhaseTicks;
        DriftDirection = s.Direction;
        DriftReserve = s.Reserve;
        DriftHopHeld = s.HopHeldLastTick;
        BoostTicksRemaining = s.BoostTicksRemaining;
        BoostMultiplier = s.BoostMultiplier;
        BoostBaseSpeed = s.BoostBaseSpeed;
        ChainGraceTicksRemaining = s.ChainGraceTicksRemaining;
        ChainLinks = s.ChainLinks;
        LastBoostStartTick = s.LastBoostStartTick;
        DriftBoostHeld = s.BoostHeldLastTick;
        DriftStageReachedValue = s.StageReached;
        DriftWindowStageValue = s.WindowStage;
        DriftWindowTicks = s.WindowTicksRemaining;
        DriftNotSlidingTicks = s.NotSlidingTicks;
    }
}