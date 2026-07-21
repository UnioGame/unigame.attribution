namespace UniGame.Attribution.Unity
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using global::UnityEngine;

    public sealed class UnityApplicationLinkProvider : IAttributionProvider
    {
        public const string Id = "unity_application_link";

        private IAttributionSink _sink;
        private bool _subscribed;

        public string ProviderId => Id;

        public Task<AttributionProviderResult> InitializeAsync(
            IAttributionSink sink,
            CancellationToken cancellationToken)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));

#if UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL || UNITY_EDITOR
            if (!_subscribed)
            {
                Application.deepLinkActivated += OnDeepLinkActivated;
                _subscribed = true;
            }

            if (!string.IsNullOrWhiteSpace(Application.absoluteURL))
                Report(Application.absoluteURL, "cold_start");

            return Task.FromResult(new AttributionProviderResult(AttributionProviderStatus.Completed));
#else
            return Task.FromResult(new AttributionProviderResult(AttributionProviderStatus.Unsupported));
#endif
        }

        public void Dispose()
        {
            if (!_subscribed)
                return;

            Application.deepLinkActivated -= OnDeepLinkActivated;
            _subscribed = false;
        }

        private void OnDeepLinkActivated(string url) => Report(url, "warm_start");

        private void Report(string url, string activation)
        {
            var kind = Application.platform == RuntimePlatform.WebGLPlayer
                ? AttributionSignalKind.WebLanding
                : AttributionSignalKind.LinkOpen;

            _sink.Report(new AttributionSignal
            {
                signalId = Guid.NewGuid().ToString("N"),
                providerId = Id,
                kind = kind,
                receivedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                link = new AttributionLink { url = url, activation = activation },
            });
        }
    }
}
