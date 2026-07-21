namespace UniGame.Attribution
{
    using System;
    using System.Collections.Generic;

    public sealed class AttributionService : IAttributionService
    {
        private const int MaxProcessedSignals = 64;

        private readonly IAttributionStorage _storage;
        private readonly IAttributionDiagnostics _diagnostics;
        private AttributionEnvelope _envelope;
        private bool _canWrite;

        public AttributionService(IAttributionStorage storage, IAttributionDiagnostics diagnostics = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _diagnostics = diagnostics ?? NullDiagnostics.Instance;

            var loadResult = _storage.Load();
            _canWrite = loadResult.Status is AttributionProviderStatus.Completed or AttributionProviderStatus.Uninitialized;
            _envelope = loadResult.Envelope ?? new AttributionEnvelope();
            _envelope.state ??= new AttributionState();
            _envelope.processedSignalIds ??= new List<string>();
            _envelope.providers ??= new List<AttributionProviderState>();

            if (!_canWrite)
                _diagnostics.Error($"Attribution storage is not writable: {loadResult.Error}");
        }

        public AttributionState State => _envelope.state;
        public long Revision => _envelope.revision;
        public long SyncedRevision => _envelope.syncedRevision;
        public bool IsWritable => _canWrite;

        public event Action<AttributionState> StateChanged;
        public event Action<AttributionSignal> SignalAccepted;

        public bool ReportLink(string url, AttributionLinkContext context)
        {
            return Report(new AttributionSignal
            {
                signalId = Guid.NewGuid().ToString("N"),
                providerId = context.ProviderId,
                kind = context.Kind,
                platform = context.Platform,
                receivedAt = context.ReceivedAt,
                link = new AttributionLink { url = url, activation = context.Activation },
            });
        }

        public bool Report(AttributionSignal signal)
        {
            if (!_canWrite)
                return false;

            if (signal == null || string.IsNullOrWhiteSpace(signal.signalId) ||
                string.IsNullOrWhiteSpace(signal.providerId))
            {
                _diagnostics.Warning("Rejected attribution signal without required identity fields.");
                return false;
            }

            if (_envelope.processedSignalIds.Contains(signal.signalId))
                return true;

            if (!AttributionLinkParser.TryNormalize(signal, out var error))
            {
                _diagnostics.Warning($"Rejected attribution signal from {signal.providerId}: {error}");
                return false;
            }

            if (signal.receivedAt <= 0)
                signal.receivedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            if (_envelope.state.firstTouch == null && AttributionLinkParser.IsNonOrganic(signal))
                _envelope.state.firstTouch = signal;

            _envelope.state.lastTouch = signal;
            if (signal.kind == AttributionSignalKind.Install && _envelope.state.installAttribution == null)
                _envelope.state.installAttribution = signal;

            Remember(signal.signalId);
            _envelope.revision++;
            if (!Persist())
                return false;

            SignalAccepted?.Invoke(signal);
            StateChanged?.Invoke(_envelope.state);
            return true;
        }

        public AttributionProviderStatus GetProviderStatus(string providerId)
        {
            var state = FindProvider(providerId);
            return state?.status ?? AttributionProviderStatus.Uninitialized;
        }

        public void SetProviderStatus(string providerId, AttributionProviderStatus status)
        {
            if (!_canWrite || string.IsNullOrWhiteSpace(providerId))
                return;

            var state = FindProvider(providerId);
            if (state == null)
            {
                state = new AttributionProviderState { providerId = providerId };
                _envelope.providers.Add(state);
            }

            state.status = status;
            Persist();
        }

        public void MergeRemote(AttributionState remote)
        {
            if (!_canWrite || remote == null || remote.schemaVersion != AttributionState.CurrentSchemaVersion)
                return;

            var local = _envelope.state;
            local.firstTouch = remote.firstTouch ?? local.firstTouch;
            local.installAttribution = remote.installAttribution ?? local.installAttribution;
            if (remote.lastTouch != null &&
                (local.lastTouch == null || remote.lastTouch.receivedAt > local.lastTouch.receivedAt))
                local.lastTouch = remote.lastTouch;

            Persist();
        }

        public void MarkSynced(long revision)
        {
            if (!_canWrite || revision <= _envelope.syncedRevision)
                return;

            _envelope.syncedRevision = revision;
            Persist();
        }

        private bool Persist()
        {
            if (_storage.Save(_envelope))
                return true;

            _canWrite = false;
            _diagnostics.Error("Failed to persist attribution state; further writes are disabled for this session.");
            return false;
        }

        private AttributionProviderState FindProvider(string providerId) =>
            _envelope.providers.Find(x => string.Equals(x.providerId, providerId, StringComparison.Ordinal));

        private void Remember(string signalId)
        {
            _envelope.processedSignalIds.Add(signalId);
            if (_envelope.processedSignalIds.Count > MaxProcessedSignals)
                _envelope.processedSignalIds.RemoveAt(0);
        }

        private sealed class NullDiagnostics : IAttributionDiagnostics
        {
            public static readonly NullDiagnostics Instance = new();
            public void Warning(string message) { }
            public void Error(string message) { }
        }
    }
}
