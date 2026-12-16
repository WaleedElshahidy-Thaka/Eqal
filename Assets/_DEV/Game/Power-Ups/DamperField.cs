using Fusion;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class DamperField : NetworkBehaviour
{
    // Tuning lives in HandlingValues (handling_values.json), next to Grapple Field and the Crown
    // rules. Read live, so a changed JSON applies on the next activation. The JSON skips [Range],
    // so the value is clamped here to the FD-04 range.
    private static float DurationSeconds =>
        Mathf.Clamp(HandlingValuesProvider.Current.damperDurationSeconds, 3f, 7f);

    [Header("Visuals")]
    [SerializeField]
    private GameObject ringVisual;

    // A countdown, not a TickTimer: it stops while the match is halted (host migration freeze, solo
    // pause) and survives a host migration, whose new host counts ticks from elsewhere.
    [Networked]
    private int ActiveTicksRemaining { get; set; }

    [Networked]
    public NetworkBool IsActive { get; private set; }

    public bool TryActivate()
    {
        if (Object == null || !Object.HasStateAuthority)
            return false;

        // Damper Field is only useful for the Crown holder.
        CrownMatchState crown = CrownMatchState.Instance;

        if (crown == null /*|| !crown.IsHolder(Object)*/)// uncomment this line to restrict to Crown holders only
            return false;

        if (IsActive)
            return false;

        IsActive = true;
        ActiveTicksRemaining = Mathf.Max(1, Mathf.CeilToInt(DurationSeconds * Runner.TickRate));

        Debug.Log($"[DamperField] Activated on {name} for {DurationSeconds:F1}s.");
        RefreshVisual();
        return true;
    }

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority || !IsActive)
            return;

        var session = MatchmakingSessionState.Local;
        if (session != null && session.Halted)
            return;

        if (--ActiveTicksRemaining <= 0)
        {
            IsActive = false;
            Debug.Log($"[DamperField] Expired on {name}.");
        }
    }

    public override void Render()
    {
        RefreshVisual();
    }

    private void RefreshVisual()
    {
        if (ringVisual != null)
            ringVisual.SetActive(IsActive);
    }
}