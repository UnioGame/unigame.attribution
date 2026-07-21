namespace UniGame.Attribution
{
    using System;
    using System.Collections.Generic;

    public enum AttributionSignalKind
    {
        Install = 0,
        LinkOpen = 1,
        WebLanding = 2,
        DeferredLink = 3,
    }

    public enum AttributionProviderStatus
    {
        Uninitialized = 0,
        Completed = 1,
        RetryableFailure = 2,
        Unsupported = 3,
    }

    [Serializable]
    public sealed class AttributionCampaign
    {
        public string source = string.Empty;
        public string medium = string.Empty;
        public string campaign = string.Empty;
        public string campaignId = string.Empty;
        public string adGroupId = string.Empty;
        public string creativeId = string.Empty;
        public string term = string.Empty;
        public string content = string.Empty;

        public bool HasValues =>
            !string.IsNullOrWhiteSpace(source) ||
            !string.IsNullOrWhiteSpace(medium) ||
            !string.IsNullOrWhiteSpace(campaign) ||
            !string.IsNullOrWhiteSpace(campaignId) ||
            !string.IsNullOrWhiteSpace(adGroupId) ||
            !string.IsNullOrWhiteSpace(creativeId) ||
            !string.IsNullOrWhiteSpace(term) ||
            !string.IsNullOrWhiteSpace(content);
    }

    [Serializable]
    public sealed class AttributionClickIdentifier
    {
        public string type = string.Empty;
        public string value = string.Empty;
    }

    [Serializable]
    public sealed class AttributionParameter
    {
        public string key = string.Empty;
        public string value = string.Empty;
    }

    [Serializable]
    public sealed class AttributionLink
    {
        public string url = string.Empty;
        public string activation = string.Empty;
    }

    [Serializable]
    public sealed class AttributionSignal
    {
        public string signalId = string.Empty;
        public string providerId = string.Empty;
        public AttributionSignalKind kind;
        public string platform = string.Empty;
        public long receivedAt;
        public AttributionLink link;
        public AttributionCampaign campaign = new();
        public List<AttributionClickIdentifier> clickIdentifiers = new();
        public List<AttributionParameter> providerParameters = new();
    }

    [Serializable]
    public sealed class AttributionProviderState
    {
        public string providerId = string.Empty;
        public AttributionProviderStatus status;
    }

    [Serializable]
    public sealed class AttributionState
    {
        public const int CurrentSchemaVersion = 1;

        public int schemaVersion = CurrentSchemaVersion;
        public AttributionSignal firstTouch;
        public AttributionSignal lastTouch;
        public AttributionSignal installAttribution;
    }

    [Serializable]
    public sealed class AttributionEnvelope
    {
        public int schemaVersion = AttributionState.CurrentSchemaVersion;
        public long revision;
        public long syncedRevision;
        public AttributionState state = new();
        public List<string> processedSignalIds = new();
        public List<AttributionProviderState> providers = new();
    }

    public readonly struct AttributionLinkContext
    {
        public AttributionLinkContext(
            string providerId,
            AttributionSignalKind kind,
            string platform,
            string activation,
            long receivedAt)
        {
            ProviderId = providerId;
            Kind = kind;
            Platform = platform;
            Activation = activation;
            ReceivedAt = receivedAt;
        }

        public string ProviderId { get; }
        public AttributionSignalKind Kind { get; }
        public string Platform { get; }
        public string Activation { get; }
        public long ReceivedAt { get; }
    }

    public readonly struct AttributionProviderResult
    {
        public AttributionProviderResult(AttributionProviderStatus status, string error = "")
        {
            Status = status;
            Error = error ?? string.Empty;
        }

        public AttributionProviderStatus Status { get; }
        public string Error { get; }
    }

    public readonly struct AttributionLoadResult
    {
        public AttributionLoadResult(AttributionProviderStatus status, AttributionEnvelope envelope, string error = "")
        {
            Status = status;
            Envelope = envelope;
            Error = error ?? string.Empty;
        }

        public AttributionProviderStatus Status { get; }
        public AttributionEnvelope Envelope { get; }
        public string Error { get; }
    }
}
