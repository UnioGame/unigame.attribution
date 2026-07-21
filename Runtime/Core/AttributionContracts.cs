namespace UniGame.Attribution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    public interface IAttributionSink
    {
        bool Report(AttributionSignal signal);
    }

    public interface IAttributionProvider : IDisposable
    {
        string ProviderId { get; }
        Task<AttributionProviderResult> InitializeAsync(IAttributionSink sink, CancellationToken cancellationToken);
    }

    public interface IAttributionService
    {
        AttributionState State { get; }
        event Action<AttributionState> StateChanged;
        event Action<AttributionSignal> SignalAccepted;
    }

    public interface IAttributionStorage
    {
        bool TryLoad(out AttributionEnvelope envelope, out string error);
        bool Save(AttributionEnvelope envelope);
    }

    public interface IAttributionDiagnostics
    {
        void Warning(string message);
        void Error(string message);
    }
}
