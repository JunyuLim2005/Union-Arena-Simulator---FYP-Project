using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FYP.CardContent
{
    internal interface IActiveCatalogArtifactStore
    {
        bool TryRead(string hash, out byte[] bytes);
        void Save(string hash, byte[] bytes);
        void Delete(string hash);
        Uri GetUri(string hash);
    }

    internal sealed class ActiveCatalogArtifactStore : IActiveCatalogArtifactStore
    {
        private readonly string root;
        public ActiveCatalogArtifactStore(string root) { this.root = root ?? throw new ArgumentNullException(nameof(root)); }
        public bool TryRead(string hash, out byte[] bytes)
        {
            try { string path = PathFor(hash); if (!File.Exists(path)) { bytes = null; return false; } bytes = File.ReadAllBytes(path); return true; }
            catch (Exception) { bytes = null; return false; }
        }
        public void Save(string hash, byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            Directory.CreateDirectory(root);
            string path = PathFor(hash); string temp = path + ".tmp";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
        public void Delete(string hash) { string path = PathFor(hash); if (File.Exists(path)) File.Delete(path); string temp = path + ".tmp"; if (File.Exists(temp)) File.Delete(temp); }
        public Uri GetUri(string hash) { return new Uri(PathFor(hash)); }
        private string PathFor(string hash) { if (string.IsNullOrEmpty(hash) || !Regex.IsMatch(hash, "^[0-9a-f]{32}$")) throw new ArgumentException("Catalog hash is invalid.", nameof(hash)); return Path.Combine(root, hash + ".json"); }
    }

    internal interface ICatalogBytesDownloader
    {
        System.Threading.Tasks.Task<byte[]> DownloadAsync(string url, System.Threading.CancellationToken cancellationToken);
    }

    internal sealed class UnityCatalogBytesDownloader : ICatalogBytesDownloader
    {
        public async System.Threading.Tasks.Task<byte[]> DownloadAsync(string url, System.Threading.CancellationToken cancellationToken)
        {
            using (var request = UnityEngine.Networking.UnityWebRequest.Get(url))
            {
                return await UnityWebRequestTask.SendAsync(request, cancellationToken, completed =>
                {
                    if (completed.result != UnityEngine.Networking.UnityWebRequest.Result.Success) throw new IOException(completed.error);
                    return completed.downloadHandler.data;
                });
            }
        }
    }
}
