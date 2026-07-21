namespace UniGame.Attribution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    public interface IAttributionSink
    {
        bool Report(AttributionSignal signal);
    }

    public interface IAttributionLinkReceiver
    {
        bool ReportLink(string url, AttributionLinkContext context);
    }

    public interface IAttributionProvider : IDisposable
    {
        string ProviderId { get; }
        Task<AttributionProviderResult> InitializeAsync(IAttributionSink sink, CancellationToken cancellationToken);
    }

    public interface IAttributionService : IAttributionSink, IAttributionLinkReceiver
    {
        AttributionState State { get; }
        long Revision { get; }
        long SyncedRevision { get; }
        event Action<AttributionState> StateChanged;
        event Action<AttributionSignal> SignalAccepted;
    }

    public interface IAttributionStorage
    {
        AttributionLoadResult Load();
        bool Save(AttributionEnvelope envelope);
    }

    public interface IAttributionDiagnostics
    {
        void Warning(string message);
        void Error(string message);
    }
}
