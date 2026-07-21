namespace UniGame.Attribution
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    public static class AttributionLinkParser
    {
        public const int MaxUrlLength = 2048;
        public const int MaxValueLength = 256;
        public const int MaxProviderParameters = 16;

        private static readonly string[] CampaignKeys =
        {
            "utm_source", "utm_medium", "utm_campaign", "campaign_id", "adgroup_id",
            "creative_id", "utm_term", "utm_content"
        };

        private static readonly string[] ClickKeys = { "gclid", "gbraid", "wbraid", "tracking_id" };

        public static bool TryNormalize(AttributionSignal signal, out string error)
        {
            error = string.Empty;
            if (signal == null)
            {
                error = "Attribution signal is null.";
                return false;
            }

            signal.campaign ??= new AttributionCampaign();
            signal.clickIdentifiers ??= new List<AttributionClickIdentifier>();
            signal.providerParameters ??= new List<AttributionParameter>();

            if (signal.link == null || string.IsNullOrWhiteSpace(signal.link.url))
                return NormalizeCollections(signal, out error);

            var rawUrl = signal.link.url.Trim();
            if (rawUrl.Length > MaxUrlLength ||
                !Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) ||
                !string.IsNullOrEmpty(uri.UserInfo))
            {
                error = "Attribution URL is invalid or exceeds the supported length.";
                return false;
            }

            if (string.Equals(uri.Scheme, "app", StringComparison.OrdinalIgnoreCase))
            {
                error = "Service callback URL is not an attribution link.";
                return false;
            }

            var query = ParseQuery(uri.Query);
            ApplyCampaign(query, signal.campaign);
            ApplyClickIdentifiers(query, signal.clickIdentifiers);
            signal.link.url = BuildSanitizedUrl(uri, query);
            return NormalizeCollections(signal, out error);
        }

        public static void ApplyReferrerQuery(string rawQuery, AttributionSignal signal)
        {
            if (signal == null)
                return;

            signal.campaign ??= new AttributionCampaign();
            signal.clickIdentifiers ??= new List<AttributionClickIdentifier>();
            var query = ParseQuery(rawQuery);
            ApplyCampaign(query, signal.campaign);
            ApplyClickIdentifiers(query, signal.clickIdentifiers);
        }

        public static bool IsNonOrganic(AttributionSignal signal)
        {
            if (signal == null)
                return false;

            if (signal.clickIdentifiers is { Count: > 0 })
                return true;

            var campaign = signal.campaign;
            if (campaign == null || !campaign.HasValues)
                return false;

            return !string.Equals(campaign.medium, "organic", StringComparison.OrdinalIgnoreCase) &&
                   !string.Equals(campaign.source, "organic", StringComparison.OrdinalIgnoreCase);
        }

        private static Dictionary<string, string> ParseQuery(string query)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(query))
                return result;

            foreach (var part in query.TrimStart('?').Split('&'))
            {
                if (string.IsNullOrWhiteSpace(part))
                    continue;

                var separator = part.IndexOf('=');
                var rawKey = separator < 0 ? part : part.Substring(0, separator);
                var rawValue = separator < 0 ? string.Empty : part.Substring(separator + 1);
                var key = Decode(rawKey);
                if (string.IsNullOrWhiteSpace(key) || result.ContainsKey(key))
                    continue;

                result[key] = Limit(Decode(rawValue));
            }

            return result;
        }

        private static void ApplyCampaign(IReadOnlyDictionary<string, string> values, AttributionCampaign campaign)
        {
            campaign.source = Get(values, "utm_source", campaign.source);
            campaign.medium = Get(values, "utm_medium", campaign.medium);
            campaign.campaign = Get(values, "utm_campaign", campaign.campaign);
            campaign.campaignId = Get(values, "campaign_id", campaign.campaignId);
            campaign.adGroupId = Get(values, "adgroup_id", campaign.adGroupId);
            campaign.creativeId = Get(values, "creative_id", campaign.creativeId);
            campaign.term = Get(values, "utm_term", campaign.term);
            campaign.content = Get(values, "utm_content", campaign.content);
        }

        private static void ApplyClickIdentifiers(
            IReadOnlyDictionary<string, string> values,
            ICollection<AttributionClickIdentifier> identifiers)
        {
            foreach (var key in ClickKeys)
            {
                if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                    continue;

                var exists = false;
                foreach (var identifier in identifiers)
                {
                    if (!string.Equals(identifier.type, key, StringComparison.OrdinalIgnoreCase))
                        continue;
                    exists = true;
                    break;
                }

                if (!exists)
                    identifiers.Add(new AttributionClickIdentifier { type = key, value = value });
            }
        }

        private static string BuildSanitizedUrl(Uri uri, IReadOnlyDictionary<string, string> values)
        {
            var builder = new StringBuilder(uri.GetLeftPart(UriPartial.Path));
            var added = false;
            foreach (var key in CampaignKeys)
            {
                if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                    continue;

                builder.Append(added ? '&' : '?');
                added = true;
                builder.Append(Uri.EscapeDataString(key));
                builder.Append('=');
                builder.Append(Uri.EscapeDataString(value));
            }

            return builder.ToString();
        }

        private static bool NormalizeCollections(AttributionSignal signal, out string error)
        {
            error = string.Empty;
            if (signal.providerParameters.Count > MaxProviderParameters)
            {
                error = "Attribution provider parameters exceed the supported count.";
                return false;
            }

            foreach (var parameter in signal.providerParameters)
            {
                parameter.key = Limit(parameter.key);
                parameter.value = Limit(parameter.value);
            }

            foreach (var identifier in signal.clickIdentifiers)
            {
                identifier.type = Limit(identifier.type);
                identifier.value = Limit(identifier.value);
            }

            return true;
        }

        private static string Get(IReadOnlyDictionary<string, string> values, string key, string fallback) =>
            values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;

        private static string Decode(string value)
        {
            try
            {
                return Uri.UnescapeDataString((value ?? string.Empty).Replace("+", " "));
            }
            catch (UriFormatException)
            {
                return string.Empty;
            }
        }

        private static string Limit(string value) =>
            string.IsNullOrEmpty(value) || value.Length <= MaxValueLength
                ? value ?? string.Empty
                : value.Substring(0, MaxValueLength);
    }
}
