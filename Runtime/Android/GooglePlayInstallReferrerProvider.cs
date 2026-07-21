namespace UniGame.Attribution.Android
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Threading;
    using System.Threading.Tasks;

    public sealed class GooglePlayInstallReferrerProvider : IAttributionProvider
    {
        public const string Id = "google_play_install_referrer";

        private readonly IInstallReferrerClient _client;

        public GooglePlayInstallReferrerProvider(IInstallReferrerClient client = null)
        {
            _client = client ?? new InstallReferrerClient();
        }

        public string ProviderId => Id;

        public async Task<AttributionProviderResult> InitializeAsync(
            IAttributionSink sink,
            CancellationToken cancellationToken)
        {
            var result = await _client.GetAsync(cancellationToken);
            if (result.Status != AttributionProviderStatus.Completed || result.Data == null)
                return new AttributionProviderResult(result.Status, result.Error);

            var data = result.Data;
            var signal = new AttributionSignal
            {
                signalId = BuildSignalId(data),
                providerId = Id,
                kind = AttributionSignalKind.Install,
                platform = "android",
                receivedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                providerParameters = new List<AttributionParameter>
                {
                    Parameter("google_play.click_timestamp", data.ClickTimestampSeconds),
                    Parameter("google_play.install_timestamp", data.InstallTimestampSeconds),
                    new() { key = "google_play.install_version", value = data.InstallVersion ?? string.Empty },
                    new() { key = "google_play.instant", value = data.IsInstant ? "true" : "false" },
                },
            };

            AttributionLinkParser.ApplyReferrerQuery(data.Referrer, signal);
            if (!signal.campaign.HasValues && signal.clickIdentifiers.Count == 0)
            {
                signal.campaign.source = "google_play";
                signal.campaign.medium = "organic";
            }
            else if (string.IsNullOrWhiteSpace(signal.campaign.source) && HasClickId(signal, "gclid"))
            {
                signal.campaign.source = "google_ads";
                signal.campaign.medium = "cpc";
            }

            if (!sink.Report(signal))
                return new AttributionProviderResult(
                    AttributionProviderStatus.RetryableFailure,
                    "Install attribution signal was rejected by the sink.");

            return new AttributionProviderResult(AttributionProviderStatus.Completed);
        }

        public void Dispose() { }

        private static string BuildSignalId(InstallReferrerData data) =>
            $"google-play-install:{data.InstallTimestampSeconds}:{data.InstallVersion}";

        private static AttributionParameter Parameter(string key, long value) => new()
        {
            key = key,
            value = value.ToString(CultureInfo.InvariantCulture),
        };

        private static bool HasClickId(AttributionSignal signal, string type) =>
            signal.clickIdentifiers.Exists(x => string.Equals(x.type, type, StringComparison.OrdinalIgnoreCase));
    }
}
