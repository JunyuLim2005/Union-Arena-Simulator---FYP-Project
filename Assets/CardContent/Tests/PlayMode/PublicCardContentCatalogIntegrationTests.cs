using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.TestTools;

namespace FYP.CardContent.Tests.PlayMode
{
    public sealed class PublicCardContentCatalogIntegrationTests
    {
        private const string CatalogEnvironmentVariable = "FYP_CARD_CONTENT_PUBLIC_WINDOWS_CATALOG";
        private const string ManifestEnvironmentVariable = "FYP_CARD_CONTENT_PUBLIC_WINDOWS_MANIFEST";
        private const string RegressionAddress =
            "images/UA44BT_EVA-1-084C";

        [UnityTest]
        public IEnumerator Active_catalog_data_location_loads_without_undefined_dependency()
        {
            string catalogPath = RequiredFixture(CatalogEnvironmentVariable);
            string catalogUri = new Uri(Path.GetFullPath(catalogPath)).AbsoluteUri;
            AsyncOperationHandle<IResourceLocator> catalogOperation =
                Addressables.LoadContentCatalogAsync(catalogUri, false);
            IResourceLocator locator = null;
            AsyncOperationHandle<TextAsset> dataOperation = default;
            try
            {
                yield return Await(catalogOperation.Task, 120f);
                Assert.That(catalogOperation.Status,
                    Is.EqualTo(AsyncOperationStatus.Succeeded),
                    catalogOperation.OperationException?.ToString());
                locator = catalogOperation.Result;
                Assert.That(locator, Is.Not.Null);
                Assert.That(locator.Locate(
                    CardContentData.Address,
                    typeof(TextAsset),
                    out IList<IResourceLocation> locations), Is.True);
                Assert.That(locations, Is.Not.Null.And.Not.Empty);

                string[] internalIds = Flatten(locations[0])
                    .Select(location => location.InternalId)
                    .ToArray();
                Debug.Log("[CardContentPublicCatalog] data locations=" +
                          string.Join(" | ", internalIds));
                Assert.That(internalIds,
                    Has.None.Contains("<undefined>"));

                dataOperation = Addressables.LoadAssetAsync<TextAsset>(
                    locations[0]);
                yield return Await(dataOperation.Task, 120f);
                Assert.That(dataOperation.Status,
                    Is.EqualTo(AsyncOperationStatus.Succeeded),
                    dataOperation.OperationException?.ToString());
                Assert.That(dataOperation.Result, Is.Not.Null);
                Assert.That(dataOperation.Result.text, Is.Not.Empty);
            }
            finally
            {
                if (dataOperation.IsValid())
                    Addressables.Release(dataOperation);
                if (locator != null)
                    Addressables.RemoveResourceLocator(locator);
                if (catalogOperation.IsValid())
                    Addressables.Release(catalogOperation);
            }
        }

        [UnityTest]
        public IEnumerator Anonymous_downloaded_file_catalog_loads_with_a_real_sprite_location()
        {
            string catalogPath = RequiredFixture(CatalogEnvironmentVariable);
            string catalogUri = new Uri(Path.GetFullPath(catalogPath)).AbsoluteUri;
            AsyncOperationHandle<IResourceLocator> operation = Addressables.LoadContentCatalogAsync(catalogUri, false);
            IResourceLocator locator = null;
            try
            {
                yield return Await(operation.Task, 120f);
                Assert.That(operation.Status, Is.EqualTo(AsyncOperationStatus.Succeeded), operation.OperationException?.ToString());
                locator = operation.Result;
                Assert.That(locator, Is.Not.Null);

                IList<IResourceLocation> locations;
                Assert.That(
                    locator.Locate(RegressionAddress, typeof(Sprite), out locations),
                    Is.True,
                    RegressionAddress + " is not a Sprite location in the public catalog.");
                Assert.That(locations, Is.Not.Null.And.Not.Empty);

                string address = FindSpriteAddress(new[] { locator });
                Assert.That(address, Is.Not.Null, "The public Windows catalog contains no locatable images/... Sprite address.");
                Debug.Log(
                    "[CardContentPublicCatalog] file catalog locator=" + locator.LocatorId +
                    ", regressionSpriteAddress=" + RegressionAddress +
                    ", spriteAddress=" + address);
            }
            finally
            {
                if (locator != null)
                {
                    Addressables.RemoveResourceLocator(locator);
                }

                if (operation.IsValid())
                {
                    Addressables.Release(operation);
                }
            }
        }

        [UnityTest]
        public IEnumerator Real_backend_downloads_activates_and_reloads_the_content_addressed_catalog_without_network()
        {
            string catalogPath = RequiredFixture(CatalogEnvironmentVariable);
            string manifestPath = RequiredFixture(ManifestEnvironmentVariable);
            CardContentManifest manifest = CardContentManifest.ParseAndValidate(
                File.ReadAllText(manifestPath),
                RuntimePlatform.WindowsPlayer);
            Assert.That(CatalogArtifactHash.Compute(File.ReadAllBytes(catalogPath)), Is.EqualTo(manifest.CatalogHash));

            string root = Path.Combine(Path.GetTempPath(), "FYP-PublicCatalog-" + Guid.NewGuid().ToString("N"));
            var artifacts = new ActiveCatalogArtifactStore(Path.Combine(root, "catalogs"));
            Directory.CreateDirectory(root);
            try
            {
                using (var activationBackend = new AddressablesCardContentBackend(
                    Path.Combine(root, "staging"),
                    RuntimePlatform.WindowsPlayer,
                    new AddressablesCatalogLoader(),
                    null,
                    artifacts,
                    new UnityCatalogBytesDownloader()))
                {
                    Task<CardContentBackendResult> activation = activationBackend.ActivateCatalogAsync(manifest, CancellationToken.None);
                    yield return Await(activation, 180f);
                    Assert.That(activation.Result.Status, Is.EqualTo(CardContentBackendStatus.Success), activation.Result.ErrorMessage);
                }

                string artifactPath = artifacts.GetUri(manifest.CatalogHash).LocalPath;
                Assert.That(File.Exists(artifactPath), Is.True);
                Assert.That(File.ReadAllBytes(artifactPath), Is.EqualTo(File.ReadAllBytes(catalogPath)));

                var offlineGuard = new FailIfCalledCatalogDownloader();
                var baselineLocators = new HashSet<IResourceLocator>(Addressables.ResourceLocators);
                using (var restartBackend = new AddressablesCardContentBackend(
                    Path.Combine(root, "restart-staging"),
                    RuntimePlatform.WindowsPlayer,
                    new AddressablesCatalogLoader(),
                    null,
                    artifacts,
                    offlineGuard))
                {
                    var active = new ActiveContentVersion
                    {
                        ContentVersion = manifest.ContentVersion,
                        CatalogUrl = "http://127.0.0.1:1/offline-catalog-must-not-be-requested.json",
                        CatalogHash = manifest.CatalogHash,
                        InstalledAtUtc = DateTime.UtcNow
                    };
                    Task<CardContentBackendResult> reload = restartBackend.LoadActiveCatalogAsync(active, CancellationToken.None);
                    yield return Await(reload, 120f);

                    Assert.That(reload.Result.Status, Is.EqualTo(CardContentBackendStatus.Success), reload.Result.ErrorMessage);
                    Assert.That(offlineGuard.CallCount, Is.EqualTo(0), "Restart attempted a network catalog download.");
                    IResourceLocator[] addedLocators = Addressables.ResourceLocators
                        .Where(locator => !baselineLocators.Contains(locator))
                        .ToArray();
                    string address = FindSpriteAddress(addedLocators);
                    Assert.That(address, Is.Not.Null, "The restarted local artifact locator cannot locate an images/... Sprite address.");
                    Debug.Log(
                        "[CardContentPublicCatalog] http activation saved=" + artifactPath +
                        ", restart=file:, networkCalls=" + offlineGuard.CallCount +
                        ", spriteAddress=" + address);
                }
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        private static string RequiredFixture(string environmentVariable)
        {
            string path = Environment.GetEnvironmentVariable(environmentVariable);
            if (string.IsNullOrWhiteSpace(path))
            {
                Assert.Ignore(environmentVariable + " is not set; the public catalog integration fixture is opt-in.");
            }

            path = Path.GetFullPath(path);
            Assert.That(File.Exists(path), Is.True, environmentVariable + " does not point to a file: " + path);
            return path;
        }

        private static string FindSpriteAddress(IEnumerable<IResourceLocator> locators)
        {
            foreach (IResourceLocator locator in locators.Where(value => value != null))
            {
                foreach (string address in locator.Keys.OfType<string>()
                    .Where(key => key.StartsWith("images/", StringComparison.Ordinal))
                    .OrderBy(key => key, StringComparer.Ordinal))
                {
                    IList<IResourceLocation> locations;
                    if (locator.Locate(address, typeof(Sprite), out locations) && locations != null && locations.Count > 0)
                    {
                        return address;
                    }
                }
            }

            return null;
        }

        private static IEnumerable<IResourceLocation> Flatten(
            IResourceLocation root)
        {
            var pending = new Stack<IResourceLocation>();
            var seen = new HashSet<IResourceLocation>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                IResourceLocation current = pending.Pop();
                if (current == null || !seen.Add(current)) continue;
                yield return current;
                if (!current.HasDependencies) continue;
                foreach (IResourceLocation dependency in current.Dependencies)
                    pending.Push(dependency);
            }
        }

        private static IEnumerator Await(Task task, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!task.IsCompleted)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Timed out waiting for the real catalog operation.");
                yield return null;
            }

            if (task.IsFaulted)
            {
                throw task.Exception;
            }
        }

        private sealed class FailIfCalledCatalogDownloader : ICatalogBytesDownloader
        {
            public int CallCount { get; private set; }

            public Task<byte[]> DownloadAsync(string url, CancellationToken cancellationToken)
            {
                CallCount++;
                throw new InvalidOperationException("Offline restart must not download " + url);
            }
        }
    }
}
