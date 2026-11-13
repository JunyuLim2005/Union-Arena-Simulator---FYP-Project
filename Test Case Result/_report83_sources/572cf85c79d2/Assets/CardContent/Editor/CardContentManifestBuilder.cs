using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace FYP.CardContent.Editor
{
    public sealed class CardContentManifestBundleInput
    {
        public CardContentManifestBundleInput(string sourcePath, string hash128, string publishedName = null)
        {
            SourcePath = sourcePath;
            Hash128 = hash128;
            PublishedName = string.IsNullOrWhiteSpace(publishedName) ? Path.GetFileName(sourcePath) : publishedName;
        }

        public string SourcePath { get; }
        public string Hash128 { get; }
        public string PublishedName { get; }
    }

    public sealed class CardContentManifestBundlePlan
    {
        public CardContentManifestBundlePlan(
            CardContentManifestBundleInput input,
            CardBundleRecord record,
            bool isCurrentRelease)
        {
            Input = input;
            Record = record ?? throw new ArgumentNullException(nameof(record));
            IsCurrentRelease = isCurrentRelease;
        }

        public CardContentManifestBundleInput Input { get; }
        public CardBundleRecord Record { get; }
        public bool IsCurrentRelease { get; }
    }

    public sealed class CardContentCatalogRewriteResult
    {
        public CardContentCatalogRewriteResult(
            IEnumerable<CardContentManifestBundlePlan> plans)
        {
            Plans = (plans ?? throw new ArgumentNullException(nameof(plans)))
                .ToArray();
        }

        public IReadOnlyList<CardContentManifestBundlePlan> Plans { get; }
    }

    public sealed class CardContentManifestBuildRequest
    {
        public CardContentManifestBuildRequest(string tag, string platform, string catalogSourcePath, IEnumerable<CardContentManifestBundleInput> bundles, string outputDirectory)
        {
            Tag = tag;
            Platform = platform;
            CatalogSourcePath = catalogSourcePath;
            Bundles = bundles == null ? null : bundles.ToArray();
            OutputDirectory = outputDirectory;
        }

        public CardContentManifestBuildRequest(
            string tag,
            string platform,
            string catalogSourcePath,
            IEnumerable<CardContentManifestBundlePlan> plans,
            CardContentManifest previousManifest,
            string outputDirectory)
        {
            Tag = tag;
            Platform = platform;
            CatalogSourcePath = catalogSourcePath;
            Plans = plans == null ? null : plans.ToArray();
            PreviousManifest = previousManifest;
            OutputDirectory = outputDirectory;
        }

        public string Tag { get; }
        public string Platform { get; }
        public string CatalogSourcePath { get; }
        public IReadOnlyList<CardContentManifestBundleInput> Bundles { get; }
        public IReadOnlyList<CardContentManifestBundlePlan> Plans { get; }
        public CardContentManifest PreviousManifest { get; }
        public string OutputDirectory { get; }
    }

    /// <summary>Creates the exact GitHub Release assets consumed by the runtime manifest contract.</summary>
    public static class CardContentManifestBuilder
    {
        private const string Repository = "JunyuLim2005/FYP-CardContent";
        private static readonly Regex TagPattern = new Regex("^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.CultureInvariant);
        private static readonly Regex Hash128Pattern = new Regex("^[0-9a-f]{32}$", RegexOptions.CultureInvariant);
        private static readonly Regex Sha256Pattern = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);

        public static CardContentManifest BuildAndCopy(CardContentManifestBuildRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            ValidateRequest(request);

            string sourceRoot = Path.GetDirectoryName(Path.GetFullPath(request.CatalogSourcePath));
            string catalogPath = Path.GetFullPath(request.CatalogSourcePath);
            CardContentManifestBundlePlan[] plans;
            if (request.PreviousManifest == null)
            {
                CardContentManifestBundleInput[] bundles = request.Bundles
                    .OrderBy(input => input.PublishedName, StringComparer.Ordinal)
                    .ToArray();
                ValidateBundleInputs(bundles, sourceRoot);
                plans = bundles.Select(input =>
                {
                    var record = new CardBundleRecord
                    {
                        Name = input.PublishedName,
                        Url = ReleaseUrl(request.Tag, input.PublishedName),
                        SizeBytes = new FileInfo(input.SourcePath).Length,
                        Hash128 = input.Hash128,
                        Sha256 = Sha256File(input.SourcePath)
                    };
                    return new CardContentManifestBundlePlan(input, record, true);
                }).ToArray();
            }
            else
            {
                plans = request.Plans
                    .OrderBy(plan => plan.Record.Name, StringComparer.Ordinal)
                    .ToArray();
                ValidateBundlePlans(plans, sourceRoot);
            }

            string catalogAssetName = CatalogAssetName(request.Platform);
            var reservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                catalogAssetName,
                ManifestAssetName(request.Platform)
            };
            var records = new List<CardBundleRecord>(plans.Length);
            long totalBytes = 0;
            foreach (CardContentManifestBundlePlan plan in plans)
            {
                string name = plan.Record.Name;
                if (!reservedNames.Add(name))
                {
                    throw new InvalidOperationException("duplicate publish asset name: " + name);
                }

                totalBytes = checked(totalBytes + plan.Record.SizeBytes);
                records.Add(plan.Record);
            }

            byte[] catalogBytes = File.ReadAllBytes(catalogPath);
            var manifest = new CardContentManifest
            {
                SchemaVersion = request.PreviousManifest == null ? 1 : 2,
                ContentVersion = request.Tag,
                PreviousContentVersion = request.PreviousManifest?.ContentVersion,
                Platform = request.Platform,
                CatalogUrl = ReleaseUrl(request.Tag, catalogAssetName),
                CatalogHash = CatalogArtifactHash.Compute(catalogBytes),
                TotalBytes = totalBytes,
                Bundles = records
            };

            string outputDirectory = Path.GetFullPath(request.OutputDirectory);
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllBytes(Path.Combine(outputDirectory, catalogAssetName), catalogBytes);
            foreach (CardContentManifestBundlePlan plan in plans.Where(
                         plan => plan.IsCurrentRelease))
            {
                File.Copy(
                    plan.Input.SourcePath,
                    Path.Combine(outputDirectory, plan.Record.Name),
                    false);
            }

            string manifestJson = JsonConvert.SerializeObject(manifest, Formatting.None);
            File.WriteAllText(Path.Combine(outputDirectory, ManifestAssetName(request.Platform)), manifestJson, new UTF8Encoding(false));
            return manifest;
        }

        public static string CatalogAssetName(string platform)
        {
            if (string.Equals(platform, "WindowsPlayer", StringComparison.Ordinal)) return "catalog-windows.json";
            if (string.Equals(platform, "Android", StringComparison.Ordinal)) return "catalog-android.json";
            throw new InvalidOperationException("unsupported content platform: " + platform);
        }

        public static string ManifestAssetName(string platform)
        {
            if (string.Equals(platform, "WindowsPlayer", StringComparison.Ordinal)) return "content-manifest-windows.json";
            if (string.Equals(platform, "Android", StringComparison.Ordinal)) return "content-manifest-android.json";
            throw new InvalidOperationException("unsupported content platform: " + platform);
        }

        private static void ValidateRequest(CardContentManifestBuildRequest request)
        {
            ValidateTag(request.Tag);
            CatalogAssetName(request.Platform);
            if (string.IsNullOrWhiteSpace(request.CatalogSourcePath) || !File.Exists(request.CatalogSourcePath))
                throw new InvalidOperationException("catalog source file is missing.");
            if (request.PreviousManifest == null)
            {
                if (request.Bundles == null)
                    throw new InvalidOperationException("bundle inputs are required.");
            }
            else
            {
                if (request.Plans == null)
                    throw new InvalidOperationException("bundle plans are required.");
                if (!string.Equals(
                        request.PreviousManifest.Platform,
                        request.Platform,
                        StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "predecessor manifest platform does not match the build platform.");
                if (string.Equals(
                        request.PreviousManifest.ContentVersion,
                        request.Tag,
                        StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "predecessor content version must differ from the candidate tag.");
            }
            if (string.IsNullOrWhiteSpace(request.OutputDirectory))
                throw new InvalidOperationException("output directory is required.");
        }

        public static void ValidateTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag) || !TagPattern.IsMatch(tag))
                throw new InvalidOperationException("tag must be a safe immutable release tag.");
        }

        private static void ValidateBundleInputs(IEnumerable<CardContentManifestBundleInput> bundles, string sourceRoot)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string rootWithSeparator = AppendDirectorySeparator(Path.GetFullPath(sourceRoot));
            foreach (CardContentManifestBundleInput input in bundles)
            {
                if (input == null || string.IsNullOrWhiteSpace(input.SourcePath) || !File.Exists(input.SourcePath))
                    throw new InvalidOperationException("bundle source file is missing.");
                string fullPath = Path.GetFullPath(input.SourcePath);
                if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("bundle source is outside the catalog build root: " + fullPath);
                string name = input.PublishedName;
                if (!IsSafeFileName(name)) throw new InvalidOperationException("bundle has an unsafe publish asset name: " + name);
                if (!names.Add(name)) throw new InvalidOperationException("duplicate bundle publish asset name: " + name);
                if (string.IsNullOrEmpty(input.Hash128) || !Hash128Pattern.IsMatch(input.Hash128))
                    throw new InvalidOperationException("bundle Hash128 must be 32 lowercase hexadecimal characters: " + name);
            }
        }

        private static void ValidateBundlePlans(
            IEnumerable<CardContentManifestBundlePlan> plans,
            string sourceRoot)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string rootWithSeparator = AppendDirectorySeparator(Path.GetFullPath(sourceRoot));
            foreach (CardContentManifestBundlePlan plan in plans)
            {
                if (plan == null || plan.Record == null)
                    throw new InvalidOperationException("bundle plan and record are required.");
                CardBundleRecord record = plan.Record;
                if (!IsSafeFileName(record.Name) || !names.Add(record.Name))
                    throw new InvalidOperationException(
                        "bundle plan has an unsafe or duplicate publish asset name: " +
                        record.Name);
                if (record.SizeBytes < 0 ||
                    !Hash128Pattern.IsMatch(record.Hash128 ?? string.Empty) ||
                    !Sha256Pattern.IsMatch(record.Sha256 ?? string.Empty))
                    throw new InvalidOperationException(
                        "bundle plan metadata is invalid: " + record.Name);
                if (!plan.IsCurrentRelease)
                    continue;
                if (plan.Input == null ||
                    string.IsNullOrWhiteSpace(plan.Input.SourcePath) ||
                    !File.Exists(plan.Input.SourcePath))
                    throw new InvalidOperationException(
                        "current-release bundle plan has no source file: " + record.Name);
                string fullPath = Path.GetFullPath(plan.Input.SourcePath);
                if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        "bundle source is outside the catalog build root: " + fullPath);
                if (!string.Equals(plan.Input.Hash128, record.Hash128, StringComparison.Ordinal) ||
                    new FileInfo(fullPath).Length != record.SizeBytes ||
                    !string.Equals(Sha256File(fullPath), record.Sha256, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "current-release bundle bytes do not match their planned metadata: " +
                        record.Name);
            }
        }

        private static string ReleaseUrl(string tag, string assetName)
        {
            return "https://github.com/" + Repository + "/releases/download/" + tag + "/" + assetName;
        }

        internal static string Sha256File(string path)
        {
            using (SHA256 sha256 = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] digest = sha256.ComputeHash(stream);
                var text = new StringBuilder(digest.Length * 2);
                foreach (byte value in digest) text.Append(value.ToString("x2"));
                return text.ToString();
            }
        }

        internal static bool IsSafeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) ||
                name.IndexOf('/') >= 0 ||
                name.IndexOf('\\') >= 0 ||
                name.IndexOf("..", StringComparison.Ordinal) >= 0 ||
                name.EndsWith(".", StringComparison.Ordinal) ||
                name.EndsWith(" ", StringComparison.Ordinal) ||
                IsWindowsReservedDeviceName(name.Split('.')[0]))
            {
                return false;
            }

            foreach (char character in name)
            {
                if (character < 32 || "<>:\"|?*".IndexOf(character) >= 0) return false;
            }

            return true;
        }

        private static bool IsWindowsReservedDeviceName(string baseName)
        {
            string upper = baseName.ToUpperInvariant();
            if (upper == "CON" || upper == "PRN" || upper == "AUX" || upper == "NUL") return true;
            if ((upper.StartsWith("COM", StringComparison.Ordinal) || upper.StartsWith("LPT", StringComparison.Ordinal)) && upper.Length == 4)
            {
                char suffix = upper[3];
                return (suffix >= '1' && suffix <= '9') || suffix == '¹' || suffix == '²' || suffix == '³';
            }

            return false;
        }

        private static string AppendDirectorySeparator(string path)
        {
            return path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? path
                : path + Path.DirectorySeparatorChar;
        }
    }
}
