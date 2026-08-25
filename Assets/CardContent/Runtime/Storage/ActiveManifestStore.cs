using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace FYP.CardContent
{
    public sealed class ActiveManifestStore : IActiveManifestStore
    {
        private readonly object gate = new object();
        private readonly string path;
        private readonly string temporaryPath;

        public ActiveManifestStore() : this(Path.Combine(Application.persistentDataPath, "CardContent", "active-manifest.json")) { }

        public ActiveManifestStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Storage path is required.", nameof(path));
            this.path = path;
            temporaryPath = path + ".tmp";
        }

        public CardContentManifest Load(RuntimePlatform platform)
        {
            lock (gate)
            {
                if (!File.Exists(path)) return null;
                try { return CardContentManifest.ParseAndValidate(File.ReadAllText(path), platform); }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is CardContentManifestException || exception is JsonException || exception is ArgumentException)
                {
                    return null;
                }
            }
        }

        public void Save(CardContentManifest manifest, RuntimePlatform platform)
        {
            if (manifest == null) throw new ArgumentNullException(nameof(manifest));
            string json = JsonConvert.SerializeObject(manifest, Formatting.None);
            CardContentManifest.ParseAndValidate(json, platform);
            lock (gate)
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temporaryPath, path, null);
                else File.Move(temporaryPath, path);
            }
        }

        public void Clear()
        {
            lock (gate)
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
        }
    }
}
