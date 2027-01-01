using Fusion;
using UnityEngine;

public class DataCrown : NetworkBehaviour
{
    [Header("Visuals")]
    [SerializeField] private GameObject crownVisual;
    [SerializeField] private GameObject telegraphVisual;
    [SerializeField] private Collider pickupTrigger;

    [Networked]
    public NetworkBool IsTelegraphing { get; set; }

    [Networked]
    public NetworkBool IsPickupAvailable { get; set; }

    // Ticks left of the telegraph. A countdown, not a TickTimer: it stops while the match is halted
    // and survives a host migration (the new host's ticks start elsewhere).
    [Networked]
    private int TelegraphTicksRemaining { get; set; }

    private CrownMatchState matchState;

    public override void Spawned()
    {
        matchState = FindFirstObjectByType<CrownMatchState>();

        if (Object.HasStateAuthority && Runner.IsResume)
        {
            // Re-spawned by the new host from the old host's snapshot (host migration): the copied
            // state is the truth, telegraph countdown included. "Not telegraphing, not available"
            // here means a car holds the Crown - restarting the telegraph would show a second Crown.
        }
        else if (Object.HasStateAuthority && !IsTelegraphing &&
                 !IsPickupAvailable)
        {
            // The State Authority starts the replicated telegraph.
            // Safety fallback if InitializeTelegraph was not called.
            InitializeTelegraph(3f);
        }

        RefreshVisuals();
    }

    public void InitializeTelegraph(float duration)
    {
        if (Object == null || !Object.HasStateAuthority)
            return;

        IsTelegraphing = true;
        IsPickupAvailable = false;
        TelegraphTicksRemaining = Mathf.Max(1, Mathf.CeilToInt(duration * Runner.TickRate));

        RefreshVisuals();
    }

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority)
            return;

        var session = MatchmakingSessionState.Local;
        if (session != null && session.Halted)
            return;

        if (IsTelegraphing && TelegraphTicksRemaining > 0)
            TelegraphTicksRemaining--;

        if (IsTelegraphing && TelegraphTicksRemaining <= 0)
        {
            IsTelegraphing = false;
            IsPickupAvailable = true;

            Debug.Log("[Crown] Telegraph complete. Crown is available.");
        }
    }

    public override void Render()
    {
        if (matchState == null)
            matchState = FindFirstObjectByType<CrownMatchState>();

        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        if (crownVisual != null)
            crownVisual.SetActive(IsPickupAvailable);

        if (telegraphVisual != null)
            telegraphVisual.SetActive(IsTelegraphing);

        if (pickupTrigger != null)
            pickupTrigger.enabled =
                IsPickupAvailable &&
                matchState != null &&
                matchState.HasHolder == false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (Object == null || !Object.HasStateAuthority)
            return;

        if (!IsPickupAvailable)
            return;

        if (matchState == null)
            matchState = FindFirstObjectByType<CrownMatchState>();

        if (matchState == null || matchState.HasHolder)
            return;

        PlayerMatchState player =
            other.GetComponentInParent<PlayerMatchState>();

        if (player == null || player.Object == null)
            return;

        if (matchState.TryPickup(player.Object))
        {
            IsPickupAvailable = false;

            Debug.Log(
                $"[Crown] Picked up by {player.name}.");

            RefreshVisuals();
        }
    }
}