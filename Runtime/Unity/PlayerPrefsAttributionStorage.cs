namespace UniGame.Attribution.Unity
{
    using System;
    using global::UnityEngine;
    using Newtonsoft.Json;

    public sealed class PlayerPrefsAttributionStorage : IAttributionStorage
    {
        public const string StorageKey = "mtt.attribution.state.v1";

        public bool TryLoad(out AttributionEnvelope envelope, out string error)
        {
            error = string.Empty;
            if (!PlayerPrefs.HasKey(StorageKey))
            {
                envelope = new AttributionEnvelope();
                return true;
            }

            try
            {
                var json = PlayerPrefs.GetString(StorageKey);
                var header = JsonConvert.DeserializeObject<SchemaHeader>(json);
                if (header == null || header.schemaVersion != AttributionEnvelope.CurrentSchemaVersion)
                    return Fail(out envelope, out error, $"Unsupported attribution schema {header?.schemaVersion}.");

                envelope = JsonConvert.DeserializeObject<AttributionEnvelope>(json);
                if (envelope == null)
                    return Fail(out envelope, out error, "Attribution state is empty or malformed.");

                if (envelope.state == null)
                    return Fail(out envelope, out error, "Attribution state is missing.");

                return true;
            }
            catch (Exception exception)
            {
                return Fail(out envelope, out error, $"Attribution state cannot be restored: {exception.Message}");
            }
        }

        public bool Save(AttributionEnvelope envelope)
        {
            try
            {
                PlayerPrefs.SetString(StorageKey, JsonConvert.SerializeObject(envelope));
                PlayerPrefs.Save();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool Fail(
            out AttributionEnvelope envelope,
            out string error,
            string message)
        {
            envelope = null;
            error = message;
            return false;
        }

        [Serializable]
        private sealed class SchemaHeader
        {
            public int schemaVersion;
        }
    }
}
