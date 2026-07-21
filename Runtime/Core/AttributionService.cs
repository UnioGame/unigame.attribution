namespace UniGame.Attribution
{
    using System;
    using System.Collections.Generic;

    public sealed class AttributionService : IAttributionService, IAttributionSink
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

            _canWrite = _storage.TryLoad(out _envelope, out var error);
            _envelope ??= new AttributionEnvelope();
            _envelope.state ??= new AttributionState();
            _envelope.processedSignalIds ??= new List<string>();

            if (!_canWrite)
                _diagnostics.Error($"Attribution storage is not writable: {error}");
        }

        public AttributionState State => _envelope.state;
        public bool IsWritable => _canWrite;

        public event Action<AttributionState> StateChanged;
        public event Action<AttributionSignal> SignalAccepted;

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

            var isTouch = signal.kind == AttributionSignalKind.LinkOpen ||
                          signal.kind == AttributionSignalKind.WebLanding;
            var isFirstTouch = isTouch && _envelope.state.firstTouch == null &&
                               AttributionLinkParser.IsNonOrganic(signal);
            if (isFirstTouch)
                _envelope.state.firstTouch = signal;

            if (isTouch && !isFirstTouch)
                _envelope.state.lastTouch = signal;

            if (signal.kind == AttributionSignalKind.Install && _envelope.state.installAttribution == null)
                _envelope.state.installAttribution = signal;

            Remember(signal.signalId);
            if (!Persist())
                return false;

            SignalAccepted?.Invoke(signal);
            StateChanged?.Invoke(_envelope.state);
            return true;
        }

        public void MergeRemote(AttributionState remote)
        {
            if (!_canWrite || remote == null)
                return;

            var local = _envelope.state;
            local.firstTouch = remote.firstTouch ?? local.firstTouch;
            local.installAttribution = remote.installAttribution ?? local.installAttribution;
            if (remote.lastTouch != null &&
                (local.lastTouch == null || remote.lastTouch.receivedAt > local.lastTouch.receivedAt))
                local.lastTouch = remote.lastTouch;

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
