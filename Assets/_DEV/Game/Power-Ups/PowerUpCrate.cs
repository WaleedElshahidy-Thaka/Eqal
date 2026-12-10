
using Fusion;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class PowerUpCrate : NetworkBehaviour
{
    [Header("Timing")]
    [SerializeField, Min(0f)]
    private float armDelaySeconds = 1f;

    [SerializeField, Min(0f)]
    private float respawnSeconds = 12f;

    [Header("References")]
    [SerializeField]
    private Collider pickupTrigger;

    [SerializeField]
    private GameObject crateVisual;

    // Countdowns, not TickTimers: they stop while the match is halted (host migration freeze, solo
    // pause) and survive a host migration, whose new host counts ticks from elsewhere. 0 = not running.
    [Networked]
    private int ArmTicksRemaining { get; set; }

    [Networked]
    private int RespawnTicksRemaining { get; set; }

    [Networked]
    public NetworkBool IsAvailable { get; private set; }

    [Networked]
    private NetworkBool IsVisible { get; set; }

    /// <summary>True while the crate is in the world (false between a pickup and its respawn). For visuals.</summary>
    public bool IsShown => IsVisible;

    [Networked]
    private NetworkBool PickupPending { get; set; }

    [Networked]
    private NetworkId PendingCarId { get; set; }
    public override void Spawned()
    {
        if (Object.HasStateAuthority && Runner.IsResume)
        {
            // Restored by the new host from the old host's snapshot: keep its state (a picked-up crate
            // stays gone, with its respawn countdown). Only a pickup that was mid-request is dropped -
            // its RPC went to the old host and will never be answered.
            PickupPending = false;
            PendingCarId = default;
        }
        else if (Object.HasStateAuthority)
        {
            IsAvailable = false;
            IsVisible = true;
            PickupPending = false;
            PendingCarId = default;
            ArmTicksRemaining = SecondsToTicks(armDelaySeconds);
            RespawnTicksRemaining = 0;
        }

        RefreshVisuals();
    }

    int SecondsToTicks(float seconds) => Mathf.Max(1, Mathf.CeilToInt(seconds * Runner.TickRate));

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority)
            return;

        var session = MatchmakingSessionState.Local;
        if (session != null && session.Halted)
            return;

        // The crate is visible but cannot be collected yet.
        if (IsVisible && !IsAvailable)
        {
            if (--ArmTicksRemaining <= 0)
            {
                ArmTicksRemaining = 0;
                IsAvailable = true;

                Debug.Log("[PowerUpCrate] Ready for pickup.");
            }

            return;
        }

        // Respawn the crate after its cooldown.
        if (!IsVisible && --RespawnTicksRemaining <= 0)
        {
            RespawnTicksRemaining = 0;

            IsVisible = true;
            IsAvailable = false;

            ArmTicksRemaining = SecondsToTicks(armDelaySeconds);

            Debug.Log("[PowerUpCrate] Respawned.");
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (Object == null ||
            !Object.HasStateAuthority ||
            !IsAvailable)
        {
            return;
        }

        PlayerMatchState player =
            other.GetComponentInParent<PlayerMatchState>();

        if (player == null || player.Object == null)
            return;

        NetworkObject carObject = player.Object;

        PowerUpInventory inventory =
            carObject.GetComponent<PowerUpInventory>();

        if (inventory == null || inventory.HasItem)
            return;

        bool isCrownHolder =
            CrownMatchState.Instance != null &&
            CrownMatchState.Instance.IsHolder(carObject);


        bool isTrailing = PowerUpCatchUpCalculator.IsTrailing(player);

        PowerUpType item = PowerUpRoller.Roll(
                                        Runner.Tick,
                                        player.Object.InputAuthority,
                                        carObject.Id,
                                        isCrownHolder,
                                        isTrailing);

        TryBeginPickup(carObject, item);
    }

    public override void Render()
    {
        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        if (crateVisual != null &&
            crateVisual.activeSelf != IsVisible)
        {
            crateVisual.SetActive(IsVisible);
        }

        if (pickupTrigger != null &&
            pickupTrigger.enabled != IsAvailable)
        {
            pickupTrigger.enabled = IsAvailable;
        }
    }

    public bool TryBeginPickup(
    NetworkObject carObject,
    PowerUpType item)
    {
        if (Object == null ||
            !Object.HasStateAuthority ||
            !IsAvailable ||
            PickupPending ||
            carObject == null ||
            item == PowerUpType.None)
        {
            return false;
        }

        PowerUpPickupReceiver receiver =
            carObject.GetComponent<PowerUpPickupReceiver>();

        if (receiver == null)
        {
            Debug.LogError(
                "[PowerUpCrate] Car is missing PowerUpPickupReceiver.");
            return false;
        }

        // Reserve this crate so another car cannot claim it
        // while the first pickup request is being processed.
        PickupPending = true;
        PendingCarId = carObject.Id;

        receiver.RPC_RequestStoreItem(Object.Id, item);

        return true;
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_ResolvePickup(
    NetworkId carId,
    NetworkBool stored)
    {
        if (!Object.HasStateAuthority ||
            !PickupPending ||
            carId != PendingCarId)
        {
            return;
        }

        PickupPending = false;
        PendingCarId = default;

        if (!stored)
        {
            // Inventory was full or storage failed.
            // Keep the crate available.
            Debug.Log("[PowerUpCrate] Pickup rejected; crate remains available.");
            return;
        }

        // Only successful storage consumes the crate.
        IsAvailable = false;
        IsVisible = false;

        ArmTicksRemaining = 0;
        RespawnTicksRemaining = SecondsToTicks(respawnSeconds);

        Debug.Log("[PowerUpCrate] Item stored; crate will respawn.");
    }
}
