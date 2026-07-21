namespace UniGame.Attribution.Unity
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using global::UnityEngine;

    public sealed class UnityApplicationLinkProvider : IAttributionProvider
    {
        public const string Id = "unity_application_link";

        private IAttributionLinkReceiver _receiver;
        private bool _subscribed;

        public string ProviderId => Id;

        public Task<AttributionProviderResult> InitializeAsync(
            IAttributionSink sink,
            CancellationToken cancellationToken)
        {
            _receiver = sink as IAttributionLinkReceiver ??
                throw new ArgumentException("Attribution sink must also receive links.", nameof(sink));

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

            _receiver.ReportLink(url, new AttributionLinkContext(
                Id,
                kind,
                ResolvePlatform(),
                activation,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        }

        private static string ResolvePlatform()
        {
#if UNITY_ANDROID
            return "android";
#elif UNITY_IOS
            return "ios";
#elif UNITY_WEBGL
            return "web";
#else
            return "editor";
#endif
        }
    }
}
