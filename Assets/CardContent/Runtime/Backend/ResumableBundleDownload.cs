using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace FYP.CardContent
{
    internal delegate Task<BundleRangeResponse> BundleRangeRequest(
        string url, string destination, long offset, IProgress<long> progress, CancellationToken cancellationToken);

    internal sealed class BundleRangeResponse
    {
        internal long StatusCode;
        internal string ContentRange;
        internal string Error;
        internal bool Cancelled;
    }

    internal sealed class BundleDownloadException : Exception
    {
        internal BundleDownloadException(CardContentBackendStatus status, string message) : base(message) { Status = status; }
        internal CardContentBackendStatus Status { get; }
    }

    internal sealed class ResumableBundleDownload
    {
        private readonly BundleRangeRequest request;

        internal ResumableBundleDownload(BundleRangeRequest request = null)
        {
            this.request = request ?? RequestAsync;
        }

        internal async Task<string> DownloadAsync(CardBundleRecord record, string stagingRoot,
            IProgress<CardDownloadProgress> progress, CancellationToken cancellationToken)
        {
            string fullRoot = Path.GetFullPath(stagingRoot);
            string partName = record.Name + "." + record.Sha256 + ".part";
            string path = Path.GetFullPath(Path.Combine(fullRoot, partName));
            if (!string.Equals(Path.GetFileName(partName), partName, StringComparison.Ordinal) ||
                !string.Equals(Path.GetDirectoryName(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                fullRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.Ordinal))
                throw new BundleDownloadException(CardContentBackendStatus.IntegrityFailure, "The bundle part path must stay directly inside its staging root.");
            Directory.CreateDirectory(fullRoot);
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                long originalLength = File.Exists(path) ? new FileInfo(path).Length : 0;
                progress?.Report(new CardDownloadProgress(originalLength, record.SizeBytes));
                if (originalLength > record.SizeBytes)
                    FailIntegrity(path, "Staged bundle exceeds the manifest size.");
                if (File.Exists(path) && originalLength == record.SizeBytes)
                {
                    Validate(record, path);
                    return path;
                }

                BundleRangeResponse response;
                try
                {
                    response = await request(record.Url, path, originalLength,
                        new ByteProgress(value => progress?.Report(new CardDownloadProgress(value, record.SizeBytes))), cancellationToken);
                }
                catch
                {
                    Truncate(path, originalLength);
                    throw;
                }

                bool validRange = response.StatusCode == 206 && ValidRange(response.ContentRange, originalLength, record.SizeBytes, path);
                if (response.Cancelled || cancellationToken.IsCancellationRequested || !string.IsNullOrEmpty(response.Error) ||
                    (response.StatusCode != 200 && response.StatusCode != 206))
                {
                    if (!validRange && !(originalLength == 0 && response.StatusCode == 200))
                        Truncate(path, originalLength);
                    if (response.Cancelled || cancellationToken.IsCancellationRequested)
                        throw new OperationCanceledException(cancellationToken);
                    throw new BundleDownloadException(CardContentBackendStatus.NetworkFailure,
                        "HTTP " + response.StatusCode + ": " + response.Error);
                }

                if (originalLength > 0 && response.StatusCode == 200)
                {
                    File.Delete(path);
                    continue; // A server ignoring Range gets exactly one retry, now at offset zero.
                }
                if (response.StatusCode == 206 && !validRange)
                    FailIntegrity(path, "The bundle Content-Range does not match the requested range.");

                Validate(record, path);
                progress?.Report(new CardDownloadProgress(record.SizeBytes, record.SizeBytes));
                return path;
            }
        }

        private static bool ValidRange(string contentRange, long offset, long size, string path)
        {
            Match match = Regex.Match(contentRange ?? "", @"\Abytes ([0-9]+)-([0-9]+)/([0-9]+)\z", RegexOptions.CultureInvariant);
            long start, end, total;
            if (!match.Success || !long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out start) ||
                !long.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out end) ||
                !long.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out total))
                return false;
            long length = File.Exists(path) ? new FileInfo(path).Length : 0;
            return start == offset && total == size && end >= start && end < total && length >= offset && length <= end + 1;
        }

        private static void Validate(CardBundleRecord record, string path)
        {
            if (!File.Exists(path) || new FileInfo(path).Length != record.SizeBytes)
                FailIntegrity(path, "Downloaded bundle size does not match the manifest.");
            string actual;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.SequentialScan))
            using (SHA256 sha = SHA256.Create())
                actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            if (!string.Equals(actual, record.Sha256, StringComparison.OrdinalIgnoreCase))
                FailIntegrity(path, "Downloaded bundle SHA-256 does not match the manifest.");
        }

        private static void FailIntegrity(string path, string message)
        {
            File.Delete(path);
            throw new BundleDownloadException(CardContentBackendStatus.IntegrityFailure, message);
        }

        private static void Truncate(string path, long length)
        {
            if (File.Exists(path))
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write)) stream.SetLength(length);
        }

        private static async Task<BundleRangeResponse> RequestAsync(string url, string destination, long offset,
            IProgress<long> progress, CancellationToken cancellationToken)
        {
            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
            {
                var response = new BundleRangeResponse();
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (offset > 0) request.SetRequestHeader("Range", "bytes=" + offset + "-");
                    request.downloadHandler = new DownloadHandlerFile(destination, offset > 0) { removeFileOnAbort = false };
                    UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                    bool aborted = false;
                    while (!operation.isDone)
                    {
                        if (!aborted && cancellationToken.IsCancellationRequested)
                        {
                            request.Abort();
                            aborted = true;
                        }
                        progress.Report(offset + (long)request.downloadedBytes);
                        await Awaitable.NextFrameAsync();
                    }
                    progress.Report(offset + (long)request.downloadedBytes);
                    if (request.result != UnityWebRequest.Result.Success) response.Error = request.error;
                }
                catch (OperationCanceledException) { response.Cancelled = true; }
                catch (Exception exception) { response.Error = exception.Message; }
                // Capture while the native request still exists, also after Abort or a transport failure.
                response.StatusCode = request.responseCode;
                response.ContentRange = request.GetResponseHeader("Content-Range");
                response.Cancelled |= cancellationToken.IsCancellationRequested;
                return response;
            }
        }

        private sealed class ByteProgress : IProgress<long>
        {
            private readonly Action<long> report;
            internal ByteProgress(Action<long> report) { this.report = report; }
            public void Report(long value) { report(value); }
        }
    }
}
