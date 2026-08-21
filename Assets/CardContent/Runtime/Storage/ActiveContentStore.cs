using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace FYP.CardContent
{
    [Serializable]
    public sealed class ActiveContentVersion
    {
        public string ContentVersion;
        public string CatalogUrl;
        public string CatalogHash;
        public DateTime InstalledAtUtc;
    }

    public sealed class ActiveContentStore : IActiveContentStore
    {
        private static readonly string[] RecordFields = { "ContentVersion", "CatalogUrl", "CatalogHash", "InstalledAtUtc" };
        private readonly object gate = new object();
        private readonly string path;
        private readonly string temporaryPath;

        public ActiveContentStore()
            : this(Path.Combine(Application.persistentDataPath, "CardContent", "active-version.json"))
        {
        }

        public ActiveContentStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("Storage path is required.", nameof(path));
            }

            this.path = path;
            temporaryPath = path + ".tmp";
        }

        public ActiveContentVersion Load()
        {
            lock (gate)
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                try
                {
                    return ParseRecord(File.ReadAllText(path));
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is JsonException || exception is FormatException || exception is InvalidCastException || exception is OverflowException || exception is ArgumentException)
                {
                    return null;
                }
            }
        }

        public void Save(ActiveContentVersion version)
        {
            Validate(version);
            string json = JsonConvert.SerializeObject(version, Formatting.None, new JsonSerializerSettings
            {
                DateFormatHandling = DateFormatHandling.IsoDateFormat,
                DateTimeZoneHandling = DateTimeZoneHandling.Utc
            });

            lock (gate)
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(temporaryPath, path, null);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
            }
        }

        public void Clear()
        {
            lock (gate)
            {
                DeleteOwnedFile(path);
                DeleteOwnedFile(temporaryPath);
            }
        }

        private static ActiveContentVersion ParseRecord(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            JObject record;
            using (var stringReader = new StringReader(json))
            using (var reader = new JsonTextReader(stringReader) { DateParseHandling = DateParseHandling.None })
            {
                JToken token = JToken.Load(reader, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
                if (reader.Read() || token.Type != JTokenType.Object)
                {
                    return null;
                }

                record = (JObject)token;
            }

            if (record.Properties().Count() != RecordFields.Length)
            {
                return null;
            }

            foreach (string field in RecordFields)
            {
                JToken ignored;
                if (!record.TryGetValue(field, StringComparison.Ordinal, out ignored) || ignored.Type == JTokenType.Null)
                {
                    return null;
                }
            }

            string contentVersion = ReadNonEmptyString(record, "ContentVersion");
            string catalogUrl = ReadNonEmptyString(record, "CatalogUrl");
            string catalogHash = ReadNonEmptyString(record, "CatalogHash");
            JToken installedToken = record["InstalledAtUtc"];
            if (installedToken.Type != JTokenType.String)
            {
                return null;
            }

            DateTime installedAtUtc;
            if (!DateTime.TryParse((string)installedToken, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out installedAtUtc))
            {
                return null;
            }

            var version = new ActiveContentVersion
            {
                ContentVersion = contentVersion,
                CatalogUrl = catalogUrl,
                CatalogHash = catalogHash,
                InstalledAtUtc = installedAtUtc
            };
            Validate(version);
            return version;
        }

        private static string ReadNonEmptyString(JObject record, string field)
        {
            JToken token = record[field];
            if (token.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)token))
            {
                throw new FormatException(field + " must be a non-empty string.");
            }

            return (string)token;
        }

        private static void Validate(ActiveContentVersion version)
        {
            if (version == null)
            {
                throw new ArgumentNullException(nameof(version));
            }

            if (string.IsNullOrWhiteSpace(version.ContentVersion))
            {
                throw new ArgumentException("ContentVersion is required.", nameof(version));
            }

            if (string.IsNullOrWhiteSpace(version.CatalogUrl))
            {
                throw new ArgumentException("CatalogUrl is required.", nameof(version));
            }

            if (string.IsNullOrWhiteSpace(version.CatalogHash))
            {
                throw new ArgumentException("CatalogHash is required.", nameof(version));
            }

            if (version.InstalledAtUtc.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException("InstalledAtUtc must have DateTimeKind.Utc.", nameof(version));
            }
        }

        private static void DeleteOwnedFile(string filePath)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }
}
