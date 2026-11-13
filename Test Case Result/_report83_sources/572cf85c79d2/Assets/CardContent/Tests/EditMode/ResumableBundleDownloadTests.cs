using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class ResumableBundleDownloadTests
    {
        private readonly byte[] bytes = { 0, 1, 2, 3, 4, 5, 6, 7 };
        private string root;
        private CardBundleRecord record;
        private string Part => Path.Combine(root, record.Name + "." + record.Sha256 + ".part");

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "card-resume-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            using (SHA256 sha = SHA256.Create())
                record = new CardBundleRecord
                {
                    Name = "cards.bundle", Url = "https://cdn.example.com/cards.bundle",
                    SizeBytes = bytes.Length,
                    Sha256 = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant()
                };
        }

        [TearDown]
        public void TearDown() { Directory.Delete(root, true); }

        [Test]
        public async Task No_part_requests_offset_zero_and_returns_validated_part()
        {
            BundleRangeRequest request = (url, path, offset, progress, token) =>
            {
                Assert.That(url, Is.EqualTo(record.Url));
                Assert.That(path, Is.EqualTo(Part));
                Assert.That(offset, Is.Zero);
                File.WriteAllBytes(path, bytes);
                progress.Report(bytes.Length);
                return Task.FromResult(new BundleRangeResponse { StatusCode = 200 });
            };
            Assert.That(await Download(request), Is.EqualTo(Part));
            Assert.That(File.ReadAllBytes(Part), Is.EqualTo(bytes));
        }

        [TestCase("../escaped", null)]
        [TestCase(null, "/../../escaped")]
        [TestCase("sub/../cards.bundle", null)]
        public void Part_path_must_be_a_direct_file_in_staging_root(string unsafeName, string unsafeSha)
        {
            if (unsafeName != null) record.Name = unsafeName;
            if (unsafeSha != null) record.Sha256 = unsafeSha;
            string staging = Path.Combine(root, "staging");
            BundleRangeRequest request = (url, path, offset, progress, token) =>
                throw new AssertionException("An unsafe part path reached the transport: " + path);

            BundleDownloadException exception = Assert.ThrowsAsync<BundleDownloadException>(async () =>
                await new ResumableBundleDownload(request).DownloadAsync(record, staging, null, CancellationToken.None));

            Assert.That(exception.Status, Is.EqualTo(CardContentBackendStatus.IntegrityFailure));
            Assert.That(Directory.GetFiles(root, "*", SearchOption.AllDirectories), Is.Empty);
        }

        [Test]
        public async Task Valid_prefix_requests_its_length_and_appends_matching_206()
        {
            Prefix(3);
            Assert.That(await Download(Appending(3, 206, "bytes 3-7/8", bytes.Skip(3).ToArray())), Is.EqualTo(Part));
            Assert.That(File.ReadAllBytes(Part), Is.EqualTo(bytes));
        }

        [Test]
        public async Task Range_200_discards_contaminated_part_and_retries_once_at_zero()
        {
            Prefix(3);
            var offsets = new List<long>();
            BundleRangeRequest request = (url, path, offset, progress, token) =>
            {
                offsets.Add(offset);
                if (offset > 0) Append(path, bytes);
                else
                {
                    Assert.That(File.Exists(path), Is.False);
                    File.WriteAllBytes(path, bytes);
                }
                return Task.FromResult(new BundleRangeResponse { StatusCode = 200 });
            };
            await Download(request);
            Assert.That(offsets, Is.EqualTo(new long[] { 3, 0 }));
            Assert.That(File.ReadAllBytes(Part), Is.EqualTo(bytes));
        }

        [Test]
        public async Task Complete_valid_part_avoids_request()
        {
            Prefix(bytes.Length);
            await Download((url, path, offset, progress, token) => throw new AssertionException("Unexpected request"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Interrupted_valid_206_retains_received_prefix(bool cancelled)
        {
            Prefix(3);
            BundleRangeRequest request = Appending(3, 206, "bytes 3-7/8", new byte[] { 3, 4 }, cancelled, "connection closed");
            if (cancelled) Assert.CatchAsync<OperationCanceledException>(async () => await Download(request));
            else Assert.ThrowsAsync<BundleDownloadException>(async () => await Download(request));
            Assert.That(File.ReadAllBytes(Part), Is.EqualTo(bytes.Take(5)));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Interrupted_initial_200_retains_prefix_and_next_call_resumes_to_validated_bundle(bool cancelled)
        {
            Assert.That(File.Exists(Part), Is.False);
            BundleRangeRequest interrupted = Appending(0, 200, null, bytes.Take(3).ToArray(),
                cancelled, cancelled ? null : "connection closed");
            if (cancelled) Assert.CatchAsync<OperationCanceledException>(async () => await Download(interrupted));
            else
            {
                BundleDownloadException exception = Assert.ThrowsAsync<BundleDownloadException>(async () => await Download(interrupted));
                Assert.That(exception.Status, Is.EqualTo(CardContentBackendStatus.NetworkFailure));
            }
            Assert.That(File.ReadAllBytes(Part), Is.EqualTo(bytes.Take(3)));

            Assert.That(await Download(Appending(3, 206, "bytes 3-7/8", bytes.Skip(3).ToArray())), Is.EqualTo(Part));
            Assert.That(File.ReadAllBytes(Part), Is.EqualTo(bytes));
        }

        [TestCase(0, 0, true)]
        [TestCase(0, 0, false)]
        [TestCase(0, 503, true)]
        [TestCase(0, 503, false)]
        [TestCase(3, 200, true)]
        [TestCase(3, 200, false)]
        [TestCase(3, 206, true)]
        [TestCase(3, 206, false)]
        public void Interrupted_response_without_trusted_prefix_truncates_to_original_length(int originalLength, long status, bool cancelled)
        {
            Prefix(originalLength);
            BundleRangeRequest request = Appending(originalLength, status, null, new byte[] { 9, 9 }, cancelled, "connection closed");
            if (cancelled) Assert.CatchAsync<OperationCanceledException>(async () => await Download(request));
            else Assert.ThrowsAsync<BundleDownloadException>(async () => await Download(request));
            Assert.That(File.ReadAllBytes(Part), Is.EqualTo(bytes.Take(originalLength)));
        }

        [TestCase(null)]
        [TestCase("bytes 2-7/8")]
        [TestCase("bytes 3-7/9")]
        [TestCase("bytes 3-8/8")]
        [TestCase("bytes 3-2/8")]
        [TestCase("bytes 3-7/*")]
        [TestCase("bytes 3-7/8garbage")]
        public void Invalid_content_range_deletes_contaminated_part(string range)
        {
            Prefix(3);
            BundleDownloadException exception = Assert.ThrowsAsync<BundleDownloadException>(async () =>
                await Download(Appending(3, 206, range, bytes.Skip(3).ToArray())));
            Assert.That(exception.Status, Is.EqualTo(CardContentBackendStatus.IntegrityFailure));
            Assert.That(File.Exists(Part), Is.False);
        }

        [Test]
        public void Oversized_existing_part_is_deleted_without_request()
        {
            File.WriteAllBytes(Part, bytes.Concat(new byte[] { 8 }).ToArray());
            BundleDownloadException exception = Assert.ThrowsAsync<BundleDownloadException>(async () =>
                await Download((url, path, offset, progress, token) => throw new AssertionException("Unexpected request")));
            Assert.That(exception.Status, Is.EqualTo(CardContentBackendStatus.IntegrityFailure));
            Assert.That(File.Exists(Part), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Wrong_final_size_or_hash_deletes_part(bool wrongHash)
        {
            byte[] response = wrongHash ? new byte[bytes.Length] : bytes.Take(7).ToArray();
            BundleDownloadException exception = Assert.ThrowsAsync<BundleDownloadException>(async () =>
                await Download(Appending(0, 200, null, response)));
            Assert.That(exception.Status, Is.EqualTo(CardContentBackendStatus.IntegrityFailure));
            Assert.That(File.Exists(Part), Is.False);
        }

        [Test]
        public void Complete_part_with_wrong_hash_is_deleted_without_request()
        {
            File.WriteAllBytes(Part, new byte[bytes.Length]);
            Assert.ThrowsAsync<BundleDownloadException>(async () =>
                await Download((url, path, offset, progress, token) => throw new AssertionException("Unexpected request")));
            Assert.That(File.Exists(Part), Is.False);
        }

        [Test]
        public async Task First_progress_is_existing_length_and_final_progress_is_full_size()
        {
            Prefix(3);
            var progress = new Recorder();
            await new ResumableBundleDownload(Appending(3, 206, "bytes 3-7/8", bytes.Skip(3).ToArray()))
                .DownloadAsync(record, root, progress, CancellationToken.None);
            Assert.That(progress.Values.First().DownloadedBytes, Is.EqualTo(3));
            Assert.That(progress.Values.Last().DownloadedBytes, Is.EqualTo(8));
            Assert.That(progress.Values.All(value => value.TotalBytes == 8), Is.True);
        }

        private Task<string> Download(BundleRangeRequest request) =>
            new ResumableBundleDownload(request).DownloadAsync(record, root, null, CancellationToken.None);

        private void Prefix(int length) { File.WriteAllBytes(Part, bytes.Take(length).ToArray()); }

        private static void Append(string path, byte[] addition)
        {
            using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write))
                stream.Write(addition, 0, addition.Length);
        }

        private static BundleRangeRequest Appending(long expectedOffset, long status, string range, byte[] addition,
            bool cancelled = false, string error = null)
        {
            return (url, path, offset, progress, token) =>
            {
                Assert.That(offset, Is.EqualTo(expectedOffset));
                Append(path, addition);
                progress.Report(offset + addition.Length);
                return Task.FromResult(new BundleRangeResponse
                    { StatusCode = status, ContentRange = range, Cancelled = cancelled, Error = error });
            };
        }

        private sealed class Recorder : IProgress<CardDownloadProgress>
        {
            internal readonly List<CardDownloadProgress> Values = new List<CardDownloadProgress>();
            public void Report(CardDownloadProgress value) { Values.Add(value); }
        }
    }
}
