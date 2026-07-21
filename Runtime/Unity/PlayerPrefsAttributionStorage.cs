namespace UniGame.Attribution.Unity
{
    using System;
    using global::UnityEngine;

    public sealed class PlayerPrefsAttributionStorage : IAttributionStorage
    {
        public const string StorageKey = "mtt.attribution.state.v1";

        public AttributionLoadResult Load()
        {
            if (!PlayerPrefs.HasKey(StorageKey))
                return new AttributionLoadResult(AttributionProviderStatus.Uninitialized, new AttributionEnvelope());

            try
            {
                var json = PlayerPrefs.GetString(StorageKey);
                var envelope = JsonUtility.FromJson<AttributionEnvelope>(json);
                if (envelope == null)
                    return Corrupted("Attribution state is empty or malformed.");

                if (envelope.schemaVersion != AttributionState.CurrentSchemaVersion ||
                    envelope.state == null ||
                    envelope.state.schemaVersion != AttributionState.CurrentSchemaVersion)
                {
                    return new AttributionLoadResult(
                        AttributionProviderStatus.Unsupported,
                        envelope,
                        $"Unsupported attribution schema {envelope.schemaVersion}/{envelope.state?.schemaVersion}.");
                }

                return new AttributionLoadResult(AttributionProviderStatus.Completed, envelope);
            }
            catch (Exception exception)
            {
                return Corrupted($"Attribution state cannot be restored: {exception.Message}");
            }
        }

        public bool Save(AttributionEnvelope envelope)
        {
            try
            {
                PlayerPrefs.SetString(StorageKey, JsonUtility.ToJson(envelope));
                PlayerPrefs.Save();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static AttributionLoadResult Corrupted(string error) =>
            new(AttributionProviderStatus.RetryableFailure, null, error);
    }
}
