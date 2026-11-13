using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FYP.UA.MatchCore;
using FYP.UA.Networking;

public sealed class UANetworkBattleBinding : IDisposable
{
    private readonly UANetworkCoordinator coordinator;
    private readonly UABattlePresenter presenter;
    private readonly UAInputCommandAdapter inputAdapter;
    private readonly UAEffectSessionPresenter effectPresenter;
    private readonly Action<string> statusSink;
    private bool disposed;
    private bool hasSnapshot;
    private bool presenterRecoveryPending;

    public UANetworkBattleBinding(UANetworkCoordinator coordinator,
        PlayerId localPlayer, UABattlePresenter presenter,
        UAInputCommandAdapter inputAdapter,
        UAEffectSessionPresenter effectPresenter,
        UAInMemoryMatchHost inMemoryHost, Action<string> statusSink,
        Func<Task> returnToLobby = null)
    {
        this.coordinator = coordinator ??
            throw new ArgumentNullException(nameof(coordinator));
        this.presenter = presenter ??
            throw new ArgumentNullException(nameof(presenter));
        this.inputAdapter = inputAdapter ??
            throw new ArgumentNullException(nameof(inputAdapter));
        this.effectPresenter = effectPresenter ??
            throw new ArgumentNullException(nameof(effectPresenter));
        this.statusSink = statusSink;

        if (inMemoryHost != null)
            inMemoryHost.enabled = false;
        presenter.ConfigureLocalPlayer(localPlayer);
        presenter.ConfigureReturnToLobby(returnToLobby);
        inputAdapter.Configure(command =>
        {
            if (!coordinator.Submit(command)) HandleCommandRejected(RejectReason.InvalidState);
        }, localPlayer.Value);
        presenter.BeginRecovery();
        presenterRecoveryPending = true;
        inputAdapter.SetInputEnabled(false);
        effectPresenter.SetInteractionEnabled(false);
        coordinator.SnapshotReceived += HandleSnapshot;
        coordinator.RecoverySnapshotReceived += HandleRecoverySnapshot;
        coordinator.CommandRejected += HandleCommandRejected;
        coordinator.ConnectionStatusChanged += HandleConnectionStatus;
        if (coordinator.TryGetLatestSnapshot(out PlayerSnapshot snapshot,
                out IReadOnlyList<MatchEvent> events, out bool isRecovery))
        {
            if (isRecovery)
                HandleRecoverySnapshot(snapshot);
            else
                HandleSnapshot(snapshot, events);
        }
        HandleConnectionStatus(coordinator.ConnectionStatus);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        coordinator.SnapshotReceived -= HandleSnapshot;
        coordinator.RecoverySnapshotReceived -= HandleRecoverySnapshot;
        coordinator.CommandRejected -= HandleCommandRejected;
        coordinator.ConnectionStatusChanged -= HandleConnectionStatus;
        presenter.ConfigureReturnToLobby(null);
        presenter.BeginRecovery();
        effectPresenter.SetInteractionEnabled(false);
        inputAdapter.SetInputEnabled(false);
    }

    private void HandleSnapshot(PlayerSnapshot snapshot,
        IReadOnlyList<MatchEvent> events)
    {
        if (disposed)
            return;
        presenter.ApplyEvents(events ?? Array.Empty<MatchEvent>());
        if (hasSnapshot)
            presenter.ApplySnapshot(snapshot);
        else
        {
            presenter.ApplyRecoverySnapshot(snapshot);
            presenterRecoveryPending = false;
        }
        hasSnapshot = true;
        RefreshInteractionAvailability();
    }

    private void HandleRecoverySnapshot(PlayerSnapshot snapshot)
    {
        if (!disposed)
        {
            presenter.ApplyRecoverySnapshot(snapshot);
            presenterRecoveryPending = false;
            hasSnapshot = true;
            RefreshInteractionAvailability();
        }
    }

    private void HandleCommandRejected(RejectReason reason)
    {
        if (!disposed)
        {
            inputAdapter.NotifyCommandRejected(reason);
            effectPresenter.NotifyCommandRejected(reason);
        }
    }

    private void HandleConnectionStatus(string status)
    {
        if (disposed)
            return;
        statusSink?.Invoke(status);
        presenter.ShowConnectionStatus(status);
        if (coordinator.IsMatchPaused || coordinator.IsMatchEndedSafely)
        {
            presenter.BeginRecovery();
            presenterRecoveryPending = true;
        }
        else if (presenterRecoveryPending && hasSnapshot &&
                 coordinator.TryGetLatestSnapshot(out PlayerSnapshot snapshot,
                     out _, out _))
        {
            presenter.ApplyRecoverySnapshot(snapshot);
            presenterRecoveryPending = false;
        }
        RefreshInteractionAvailability();
    }

    private void RefreshInteractionAvailability()
    {
        bool enabled = hasSnapshot && !coordinator.IsMatchPaused &&
            !coordinator.IsMatchEndedSafely && presenter.AllowsInteraction;
        effectPresenter.SetInteractionEnabled(enabled);
        inputAdapter.SetInputEnabled(enabled);
    }
}
